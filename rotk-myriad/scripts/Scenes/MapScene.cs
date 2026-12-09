using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Wanxiang.Core;
using Wanxiang.Ui;
using Input = Wanxiang.Core.Input;

namespace Wanxiang.Scenes;

/// <summary>
/// 地图场景（CL-30：布局基准=Rules.ViewportW×H，默认 1440×900；CL-34：相机视野倍率 view.zoom 配置化）：
/// 60px 瓦片为贴图原生格；有效格=Cell×view.zoom。zoom>1 时图幅超视口——相机跟随玩家并钳于图幅内，
/// 视口只见地图局部。**倍率实证口径**（界面取证_20261201 §3：原作 32×30 NT 网格 = 256×240 合成屏、
/// 瓦片 16×16 → 每屏横向 16 格；CL-40 用户指令「视角稍拉高」：宫殿由 1.5（有效格 90=每屏 16 格、
/// 与原作精确同比例）调为 **1.4**（有效格 84=每屏约 17.1×10.7 格），原作比例基准让位于可读性调校）。
/// 宫殿 30×58@1.4 → 视口容纳 17.1×10.7 = 10.6% 面积：入门只见甬道阶下，北行相机跟随逐层揭晓御座殿堂，
/// 不见整个宫殿、更不见大部分（符合原作室内呈现）；
/// zoom=1.0 时行为不变：城镇整屏 24×15 适配，大地图跟随相机裁边际。
/// 原作风貌：地图整屏无 HUD；消息/菜单全部走 UiStack 模态层；
/// 设施（宿屋/武器店/道具店/训练所/民居存档）、出口、事件触发器、区域遇敌即核心流程。
/// </summary>
public partial class MapScene : Node2D
{
    public const int Cell = 64;   // 贴图原生格边长（用户裁决：FC 8×8 tile ×8 = 64×64；tiles.json 64×64 制作基准）

    private MapDef _map = null!;
    private Vector2 _fromPx;      // 移动起点（格）
    private float _mt;            // 插值进度 0..1
    private bool _moving;
    private float _anim;
    private int _fx, _fy;         // CL-11 M3 面向（最近一次移动方向；默认面朝下）
    private float _cell;          // CL-34 有效格边长 = Cell × view.zoom
    private float _zoom;          // CL-34 视野缩放倍率（地图 view.zoom，未配置=1.0）
    private float _zoomHint;      // CL-41 视野调整瞬显剩余秒（>0 时绘制当前倍率）
    private float _zoomHold; 

    // CL-207 跑入演出状态（null=无演出进行中）
    private RunInDef? _runIn;
    private Vector2 _runInPx;        // 当前像素位置（格坐标）
    private Vector2 _runInFrom;      // 起点（格）
    private Vector2 _runInTo;        // 终点（格）
    private float _runInT;           // 进度 0..1
    private bool _runInActive;
    private bool _runInDone;         // 已演完（到达终点、等待后续对白）
     // CL-41 按住连续调整的重复计时（≤0 时可再调）

    public override void _Ready()
    {
        var st = Main.I.State;
        _map = Main.I.Db.GetMap(st.Map) ?? throw new InvalidOperationException("地图缺失: " + st.Map);
        // CL-34：相机缩放就近邻过滤——放大像素贴图不糊（60→90 保持硬边，FC 风貌）
        TextureFilter = TextureFilterEnum.Nearest;
        _zoom = _map.ViewZoom;
        _cell = Cell * _zoom;
        _fromPx = new Vector2(st.X, st.Y);
        // CL-11：默认面朝下（M3 はなす 面向人说话）；CL-42-R1：地图 spawn 配 fx/fy 时按出生朝向初始化
        // （宫殿 spawn 朝北=序章终即御前面北正对献帝，ROM 同构；未配置的地图行为不变）
        _fx = _map.Spawn?.Fx ?? 0;
        _fy = _map.Spawn?.Fy ?? 1;
    }

    // ===== 坐标工具 =====

    private Vector2 PlayerTile => new(Main.I.State.X, Main.I.State.Y);

    /// <summary>玩家像素左上角（走动时插值，静止时呼吸浮动）。世界坐标=有效格（CL-34：Cell×zoom）。</summary>
    private Vector2 PlayerPixel()
    {
        var st = Main.I.State;
        if (_moving)
        {
            var a = _fromPx * _cell;
            var b = new Vector2(st.X, st.Y) * _cell;
            return a.Lerp(b, Ease(_mt));
        }
        return new Vector2(st.X * _cell, st.Y * _cell + Mathf.RoundToInt(Mathf.Sin(_anim * 2.4f) * 1.5f));
    }

    private static float Ease(float t) => t * t * (3f - 2f * t);

    private Vector2 CamOffset() => CameraOffset(_map, PlayerPixel(), _zoom);

    /// <summary>
    /// CL-34 相机偏移（静态纯函数，供 selftest 复用）：玩家世界像素位置 → 视口左上对应的世界偏移。
    /// 相机以玩家为中心，钳于 [0, 图幅-视口]；图幅≤视口（zoom=1 城镇）时钳为 0=整图适配，
    /// 图幅>视口（zoom>1 宫殿/大地图）时产生滚动=视口只见局部并跟随聚焦。
    /// CL-41：zoom 缺省读地图配置（静态口径不变）；MapScene 运行时调整传当前倍率。
    /// </summary>
    public static Vector2 CameraOffset(MapDef map, Vector2 playerWorldPx, float? zoom = null)
    {
        float z = zoom ?? map.ViewZoom;
        float cell = Cell * z;
        float mx = Mathf.Max(0, map.W * cell - Rules.ViewportW);
        float my = Mathf.Max(0, map.H * cell - Rules.ViewportH);
        // CL-42-R1：图幅窄于视口（mx=0，如宫殿@0.5=900px<1440）时横向居中——ROM 神殿横向恒定居中构图
        // （复刻实证 scroll_x 恒 240 无横滚；clean00_ref_labeled 大堂占满屏宽居中），杜绝大堂贴左缘+右侧黑边
        float ox = mx > 0f
            ? Mathf.Clamp(playerWorldPx.X + cell * 0.5f - Rules.ViewportW * 0.5f, 0, mx)
            : (map.W * cell - Rules.ViewportW) * 0.5f;   // 负偏移：图幅左缘由负 half-gap 起，大堂居中于视口
        return new Vector2(ox,
                           Mathf.Clamp(playerWorldPx.Y + cell * 0.5f - Rules.ViewportH * 0.5f, 0, my));
    }

    /// <summary>
    /// CL-41 视野倍率钳制（静态纯函数，供 selftest 复用）：合法域 = rules.json camera.zoomMin/Max
    /// （与 Data.Validate 同源——地图配置与运行时调整共用一域）。
    /// </summary>
    public static float ClampZoom(float z) => Mathf.Clamp(z, Rules.CameraZoomMin, Rules.CameraZoomMax);

    /// <summary>
    /// 通行判定（CL-30 配置化）：界外=阻断；格字符经 <see cref="Assets.TileBlocked"/> 读
    /// tiles.json 的 blocked 字段（未登记=阻断）。原硬编码阻断集 '~T^#HWBRC' 已逐字符迁入 tiles.json。
    /// 静态纯函数（同 <see cref="NpcFacing"/>）供地图初始化校验与 selftest 走查复用。
    /// </summary>
    public static bool Blocked(MapDef map, int x, int y)
    {
        if (x < 0 || y < 0 || x >= map.W || y >= map.H) return true;
        // CL-165：NPC 占位格=阻断（FC 原作人物不可穿越）。原实现只判瓦片，
        // 玩家可径直穿过献帝/曹操等 NPC——用户报障「人没有碰撞体积」。
        // 对话仍走「面向格 + 确认键」（NpcFacing），不受本判格影响。
        foreach (var n in map.Npcs)
            if (n.X == x && n.Y == y) return true;
        return Assets.TileBlocked(map.Tiles[y][x]);
    }

    // ===== 主循环 =====

    public override void _Process(double delta)
    {
        _anim += (float)delta;
        QueueRedraw();
        if (Main.I.Ui.IsBlocked) { if (_runIn != null) QueueRedraw(); return; }
        if (_runIn != null)
        {
            // CL-213：跑入演出期间锁玩家输入（原作：角色跑近时玩家不能走开）。
            // 原实现仅播演出、不锁输入 → 玩家可在此期间走离触发格甚至离开地图，演出与是否框被中断（实测复现）。
            TickRunIn((float)delta);
            if (!_runInDone) { QueueRedraw(); return; }
        }


        // CL-41：相机视野实时调整（[ ] 拉高/降低，会话级；UI 模态时不响应）——移动中亦可调
        HandleZoomInput((float)delta);
        if (_zoomHint > 0f) _zoomHint = Mathf.Max(0f, _zoomHint - (float)delta);

        if (_moving)
        {
            // CL-15：步进耗时吃坐骑移动倍率（赤兎馬 2 倍=每步耗时减半；地图相机随插值跟随，无需另改）
            float mul = (float)Main.I.State.MoveSpeedMul(Main.I.Db);
            _mt += (float)delta / (Rules.MoveTime / Math.Max(0.25f, mul));
            if (_mt >= 1f) FinishStep();
            return;
        }

        var (dx, dy) = Input.DirHeld();
        if (dx != 0 || dy != 0)
        {
            TryStep(dx, dy);
            return;
        }
        if (Input.JustPressed(GAct.Confirm)) { Interact(); return; }
        if (Input.JustPressed(GAct.Menu)) OpenFieldMenu();
    }

    /// <summary>
    /// CL-41 视野调整（[ 拉高 / ] 降低）：点按一步（rules camera.zoomStep），按住连续重复
    /// （camera.zoomRepeatSec）。倍率钳于 <see cref="ClampZoom"/>（域与 Data.Validate 同源），
    /// 命中域端即不跳变、不刷提示；同按双键取「拉高」优先。UI 模态时不响应（_Process 入口拦），
    /// 移动插值中亦可调——_cell 同帧重算，绘制/相机/NPC 贴图偏移全部跟随。
    /// </summary>
    private void HandleZoomInput(float delta)
    {
        bool outHeld = Input.Down(GAct.ZoomOut);   // [ = zoom↓（见更多）
        bool inHeld = Input.Down(GAct.ZoomIn);     // ] = zoom↑（见更少）
        if (!outHeld && !inHeld) { _zoomHold = 0f; return; }   // 全松即复位：下次点按立即生效一步
        _zoomHold -= delta;
        bool tap = Input.JustPressed(GAct.ZoomOut) || Input.JustPressed(GAct.ZoomIn);
        if (!tap && _zoomHold > 0f) return;                   // 按住未到重复周期
        _zoomHold = Rules.CameraZoomRepeatSec;
        float dir = outHeld ? -1f : 1f;
        float z = ClampZoom(_zoom + dir * Rules.CameraZoomStep);
        if (Math.Abs(z - _zoom) <= 1e-6f) return;             // 已抵域端（[0.5,4]）：不动不提示
        _zoom = z;
        _cell = Cell * _zoom;
        _zoomHint = Rules.CameraZoomHintSec;
    }

    private void TryStep(int dx, int dy)
    {
        if (dx != 0 && dy != 0) { dy = 0; }   // 斜向归一为横向（面向只认四向）
        _fx = dx; _fy = dy;                   // CL-11：面向=最近一次移动方向
        var st = Main.I.State;
        int nx = st.X + dx, ny = st.Y + dy;
        if (Blocked(_map, nx, ny)) return;
        _fromPx = new Vector2(st.X, st.Y);
        st.X = nx; st.Y = ny;
        _mt = 0f;
        _moving = true;
    }

    /// <summary>一步踩实：出口 → 事件触发器 → 区域遇敌（原作流程顺序）。</summary>
    private void FinishStep()
    {
        _moving = false;
        var st = Main.I.State;
        char tile = _map.Tiles[st.Y][st.X];

        var ex = _map.Exits.FirstOrDefault(e => e.X == st.X && e.Y == st.Y);
        if (ex != null)
        {
            Main.I.EnterMap(ex.ToMap, ex.ToX, ex.ToY);
            return;
        }
        // CL-30：触发区域=（X..X+W, Y..Y+H），缺省 1×1=踩单格触发（行为不变）
        var tg = _map.Triggers.FirstOrDefault(t =>
            st.X >= t.X && st.X < t.X + t.W && st.Y >= t.Y && st.Y < t.Y + t.H);
        if (tg != null && !st.HasFlag(tg.Flag))
        {
            FireTrigger(tg);
            return;
        }
        TryEncounter(tile);
    }

    // ===== 交互：NPC 设施 =====

    /// <summary>CL-11 面向格 NPC 解析（M3 はなす/わたす 共用；纯函数供 selftest 走查面向链）。</summary>
    public static NpcDef? NpcFacing(MapDef map, int x, int y, int fx, int fy) =>
        map.Npcs.FirstOrDefault(n => n.X == x + fx && n.Y == y + fy);

    /// <summary>CL-11 M3 はなす（面向人说话）：确认键=与面向格 NPC 交互（旧实现四邻扫描——面向语义废止，
    /// 差异登记见变更日志；踩格触发器语义另行保留，见 FinishStep）。菜单「对话」口令同走本方法。</summary>
    private void Interact()
    {
        var st = Main.I.State;
        var npc = NpcFacing(_map, st.X, st.Y, _fx, _fy);
        if (npc != null) TalkTo(npc);
        else Main.I.Ui.ShowMessages(new List<string> { T2.T("field.nobody") });   // 面前无人（E 提示语）
    }

    /// <summary>CL-11 M3 しらべる（调查）：调查面向格。宝箱数据=CL-12（取证前不上数据），
    /// 当前无内容即「什么也没有」；调查不吃回合、不改战斗/地图态。</summary>
    private void Investigate()
    {
        // CL-16：面向格宝箱（chests 清单；一次性旗标 chest:X:Y）
        var ch = ChestAt(_fx, _fy);
        if (ch != null)
        {
            OpenChest(ch);
            return;
        }
        Main.I.Ui.ShowMessages(new List<string> { T2.T("field.nothingFound") });
    }


    /// <summary>面向格（前方一格）是否有未开宝箱。</summary>
    private ChestDef? ChestAt(int fx, int fy)
    {
        int tx = Main.I.State.X + fx, ty = Main.I.State.Y + fy;
        foreach (var c in _map.Chests)
        {
            if (c.X == tx && c.Y == ty)
            {
                string flag = $"chest:{c.X}:{c.Y}";
                if (!Main.I.State.HasFlag(flag)) return c;
            }
        }
        return null;
    }

    /// <summary>开箱：金币/道具入账 + 一次性旗标 + 消息。</summary>
    private void OpenChest(ChestDef ch)
    {
        Main.I.State.AddFlag($"chest:{ch.X}:{ch.Y}");
        var msgs = new List<string>();
        if (ch.Gold > 0)
        {
            Main.I.State.Gold += ch.Gold;
            msgs.Add(T2.T("field.chestGold", ch.Gold));
        }
        foreach (var it in ch.Items)
        {
            Main.I.State.AddItem(it, 1);
            var def = Main.I.Db.Items.FirstOrDefault(x => x.Id == it);
            msgs.Add(T2.T("field.chestItem", def?.Name ?? it));
        }
        if (msgs.Count == 0) msgs.Add(T2.T("field.chestEmpty"));
        // CL-92：隐藏箱线索命中=「正如传言」惊喜（传闻链闭环）
        if (ch.Clue.Length > 0) msgs.Add(T2.T("field.chestClue", ch.Clue));
        Main.I.Ui.ShowMessages(msgs);
    }

    private void TalkTo(NpcDef npc)
    {
        switch (npc.Role)
        {
            case "inn": Inn(); break;
            case "weapon": Shop(T2.T("shop.weapon"), Main.I.Db.Items.Where(it => it.Type == "weapon" || it.Type == "mount").ToList()); break;
            case "item": Shop(T2.T("shop.item"), Main.I.Db.Items.Where(it => it.Type == "consume").ToList()); break;
            case "training": Training(); break;
            case "formation": Formation(); break;
            case "depot": Archive(); break;
            default:
                // CL-199：NPC 对话可入队（用户实测原版御座曹操→朱灵/露昭）；入队提示接在对白之后
                if (npc.JoinIds.Count == 0)
                {
                    if (npc.Dialog.Count > 0) Main.I.Ui.ShowMessages(npc.Dialog);
                }
                else
                {
                    var lines2 = new List<string>(npc.Dialog);
                    foreach (var id in npc.JoinIds)
                    {
                        Main.I.State.AddGeneral(Main.I.Db, id);
                        lines2.Add(T2.T("field.joinMsg", Main.I.Db.GetGeneral(id)?.Name ?? id));
                    }
                    Main.I.Ui.ShowMessages(lines2);
                }
                break;
        }
    }

    /// <summary>役所史書官存档（CL-05）：两段式确认——「记录在案吗」是/否 → 存档 + 「继续旅程吗」续/终（终=回标题，E 假设）。</summary>
    /// <summary>役所史書官（CL-05 两段式存档 + CL-13 預かり所存取）。</summary>
    private void Archive()
    {
        Main.I.Ui.ShowMenu(T2.T("save.depotMenu"), new List<string> { T2.T("save.record"), T2.T("store.deposit"), T2.T("store.withdraw"), T2.T("common.leave") }, pick =>
        {
            switch (pick)
            {
                case 0: ArchiveSave(); break;
                case 1: DepositItem(); break;
                case 2: WithdrawItem(); break;
            }
        });
    }

    /// <summary>CL-05：存档两段式确认（是/否 → 继续/终）。</summary>
    private void ArchiveSave()
    {
        Main.I.Ui.ShowMenu(T2.T("save.ask1"), new List<string> { T2.T("common.yes"), T2.T("common.no") }, pick =>
        {
            if (pick != 0) { Archive(); return; }
            Main.I.SaveGame();
            Main.I.Ui.ShowMessages(new List<string> { T2.T("shop.depotSaved") }, () =>
                Main.I.Ui.ShowMenu(T2.T("save.ask2"), new List<string> { T2.T("save.continue"), T2.T("save.quit") }, i =>
                {
                    if (i == 1) Main.I.ShowTitle();   // やめる=回标题（E 假设，随 Q-13 取证复核）
                }));
        });
    }

    /// <summary>CL-13 預かり所：寄存行囊消耗品。</summary>
    private void DepositItem()
    {
        var st = Main.I.State;
        var goods = st.Bag.Where(kv =>
        {
            var it = Main.I.Db.GetItem(kv.Key);
            return it != null && it.Type == "consume" && kv.Value > 0;
        }).ToList();
        if (goods.Count == 0) { Main.I.Ui.ShowMessages(new List<string> { T2.T("store.nothingDeposit") }, Archive); return; }
        var opts = goods.ConvertAll(kv => $"{Main.I.Db.GetItem(kv.Key)?.Name ?? kv.Key}x{kv.Value}");
        opts.Add(T2.T("common.leave"));
        Main.I.Ui.ShowMenu(T2.T("store.deposit"), opts, i =>
        {
            if (i >= goods.Count) { Archive(); return; }
            var kv = goods[i];
            st.Bag[kv.Key] = kv.Value - 1;
            if (st.Bag[kv.Key] <= 0) st.Bag.Remove(kv.Key);
            st.Storage[kv.Key] = st.Storage.GetValueOrDefault(kv.Key) + 1;
            Main.I.Ui.ShowMessages(new List<string> { T2.T("store.deposited", Main.I.Db.GetItem(kv.Key)?.Name ?? kv.Key) }, DepositItem);
        }, Archive);
    }

    /// <summary>CL-13 預かり所：取回寄存消耗品。</summary>
    private void WithdrawItem()
    {
        var st = Main.I.State;
        var goods = st.Storage.Where(kv => kv.Value > 0).ToList();
        if (goods.Count == 0) { Main.I.Ui.ShowMessages(new List<string> { T2.T("store.storageEmpty") }, Archive); return; }
        var opts = goods.ConvertAll(kv => $"{Main.I.Db.GetItem(kv.Key)?.Name ?? kv.Key}x{kv.Value}");
        opts.Add(T2.T("common.leave"));
        Main.I.Ui.ShowMenu(T2.T("store.withdraw"), opts, i =>
        {
            if (i >= goods.Count) { Archive(); return; }
            var kv = goods[i];
            st.Storage[kv.Key] = kv.Value - 1;
            if (st.Storage[kv.Key] <= 0) st.Storage.Remove(kv.Key);
            st.Bag[kv.Key] = st.Bag.GetValueOrDefault(kv.Key) + 1;
            Main.I.Ui.ShowMessages(new List<string> { T2.T("store.withdrawn", Main.I.Db.GetItem(kv.Key)?.Name ?? kv.Key) }, WithdrawItem);
        }, Archive);
    }

    // ===== 编成所（CL-06，说明书 M4：加/减/排序/任命军师/能力浏览）=====
// 数据落点（编成所 NPC 坐标/哪些城有此设施）待 Q-17（game1 走查）取证，取证前不落世界坐标。

private void Formation()
    {
        Main.I.Ui.ShowMenu(T2.T("formation.title"), new List<string>
        {
            T2.T("formation.add"), T2.T("formation.remove"), T2.T("formation.sort"),
            T2.T("formation.strategist"), T2.T("formation.ability"), T2.T("common.leave"),
        }, pick =>
        {
            switch (pick)
            {
                case 0: FormationAdd(); break;
                case 1: FormationRemove(); break;
                case 2: FormationSort(); break;
                case 3: FormationStrategist(); break;
                case 4: FormationAbility(); break;
            }
        }, () => { });
    }

    /// <summary>CL-11 M3 たいれつ（队列·军师）：排序/任命军师/武将数据三项复用编成所实现，
    /// 仅返回目标不同（回たいれつ菜单而非编成所设施菜单）。</summary>
    private void TeamMenu()
    {
        Main.I.Ui.ShowMenu(T2.T("field.tairetsu"), new List<string>
        {
            T2.T("formation.sort"), T2.T("formation.strategist"), T2.T("formation.ability"), T2.T("common.leave"),
        }, pick =>
        {
            switch (pick)
            {
                case 0: FormationSort(TeamMenu); break;
                case 1: FormationStrategist(TeamMenu); break;
                case 2: FormationAbility(TeamMenu); break;
            }
        }, () => { });
    }

    private void FormationAdd()
    {
        var st = Main.I.State;
        if (st.Party.Count >= GameState.PartyMoveMax)
        {
            Main.I.Ui.ShowMessages(new List<string> { T2.T("formation.full", GameState.PartyMoveMax) }, Formation);
            return;
        }
        var pool = st.Reserve.ToList();
        if (pool.Count == 0)
        {
            Main.I.Ui.ShowMessages(new List<string> { T2.T("formation.noReserve") }, Formation);
            return;
        }
        var opts = pool.ConvertAll(g => $"{g.Name}　Lv{g.Level}");
        opts.Add(T2.T("common.leave"));
        Main.I.Ui.ShowMenu(T2.T("formation.add"), opts, i =>
        {
            if (i >= pool.Count) { Formation(); return; }
            var g = pool[i];
            st.PromoteFromReserve(g.Id);
            Main.I.Ui.ShowMessages(new List<string> { T2.T("formation.added", g.Name) }, Formation);
        }, () => Formation());
    }

    private void FormationRemove()
    {
        var st = Main.I.State;
        var opts = st.Party.ConvertAll(g => g.Id == st.Party[0].Id ? $"{g.Name}（{T2.T("formation.leader")}）" : $"{g.Name}　Lv{g.Level}");
        opts.Add(T2.T("common.leave"));
        Main.I.Ui.ShowMenu(T2.T("formation.remove"), opts, i =>
        {
            if (i >= st.Party.Count) { Formation(); return; }
            var g = st.Party[i];
            if (st.DemoteToReserve(g.Id))
                Main.I.Ui.ShowMessages(new List<string> { T2.T("formation.removed", g.Name) }, Formation);
            else
                Main.I.Ui.ShowMessages(new List<string> { T2.T("formation.leaderLock", g.Name) }, Formation);
        }, () => Formation());
    }

    private void FormationSort(Action? back = null)
    {
        Action ret = back ?? Formation;
        var st = Main.I.State;
        if (st.Party.Count < 2) { Main.I.Ui.ShowMessages(new List<string> { T2.T("formation.tooFew") }, ret); return; }
        var opts = st.Party.ConvertAll(g => $"{g.Name}　Lv{g.Level}");
        opts.Add(T2.T("common.leave"));
        Main.I.Ui.ShowMenu(T2.T("formation.sort"), opts, i =>
        {
            if (i >= st.Party.Count) { ret(); return; }
            string a = st.Party[i].Id;
            var opts2 = st.Party.ConvertAll(g => $"{g.Name}　Lv{g.Level}");
            opts2.Add(T2.T("common.leave"));
            Main.I.Ui.ShowMenu(T2.T("formation.sortWith"), opts2, j =>
            {
                if (j >= st.Party.Count) { ret(); return; }
                string b = st.Party[j].Id;
                if (st.SwapOrder(a, b)) Main.I.Ui.ShowMessages(new List<string> { T2.T("formation.swapped") }, ret);
                else ret();
            }, () => ret());
        }, () => ret());
    }

    private void FormationStrategist(Action? back = null)
    {
        Action ret = back ?? Formation;
        var st = Main.I.State;
        var lines = new List<string>();
        if (st.StrategistId.Length > 0)
            lines.Add(T2.T("formation.curStrategist", st.FindGeneral(st.StrategistId)?.Name ?? st.StrategistId));
        lines.Add(T2.T("formation.chooseStrategist"));
        var pool = st.Party.Concat(st.Reserve).ToList();
        // CL-44：mark 移至行尾——雅黑 ★27.7/◆20.4px ≠ 全角空格 34px，行首 mark 使文本列参差
        // （有标行比无标行前移 6.3/13.6px，PIL 四字体实测）；文本列由 MenuWindow 固定 76 恒定。
        var opts = pool.ConvertAll(g => $"{g.Name}　Lv{g.Level}{(st.IsStrategist(g.Id) ? "　★" : "")}");
        opts.Add(T2.T("common.leave"));
        Main.I.Ui.ShowMessages(lines, () =>
            Main.I.Ui.ShowMenu(T2.T("formation.strategist"), opts, i =>
            {
                if (i >= pool.Count) { ret(); return; }
                var g = pool[i];
                if (st.IsStrategist(g.Id)) { st.DismissStrategist(); Main.I.Ui.ShowMessages(new List<string> { T2.T("formation.strategistCleared", g.Name) }, ret); return; }
                st.AppointStrategist(g.Id);
                Main.I.Ui.ShowMessages(new List<string> { T2.T("formation.strategistSet", g.Name) }, ret);
            }, () => ret()));
    }

    private void FormationAbility(Action? back = null)
    {
        Action ret = back ?? Formation;
        var st = Main.I.State;
        var pool = st.Party.Concat(st.Reserve).ToList();
        var opts = pool.ConvertAll(g => $"{g.Name}　Lv{g.Level}");
        opts.Add(T2.T("common.leave"));
        Main.I.Ui.ShowMenu(T2.T("formation.ability"), opts, i =>
        {
            if (i >= pool.Count) { ret(); return; }
            var g = pool[i];
            var lines = new List<string>
            {
                T2.T("formation.abilityLine", g.Name, g.Level, g.Hp, g.MaxHp, g.Def.Str, g.Def.Def, g.Def.Spd, g.Def.Int),
            };
            if (st.IsStrategist(g.Id)) lines.Add(T2.T("formation.isStrategist"));
            Main.I.Ui.ShowMessages(lines, () => FormationAbility(back));
        }, () => ret());
    }

    private void Inn()
    {
        Main.I.Ui.ShowMenu(T2.T("shop.inn"), new List<string> { T2.T("field.innPrice", Rules.InnPrice), T2.T("common.leave") }, pick =>
        {
            if (pick != 0) return;
            var st = Main.I.State;
            if (st.Gold < Rules.InnPrice) { Main.I.Ui.ShowMessages(new List<string> { T2.T("field.goldLack") }); return; }
            st.Gold -= Rules.InnPrice;
            st.HealAll();
            Main.I.Ui.ShowMessages(new List<string> { T2.T("field.restOk") });
        });
    }

    private void Training()
    {
        Main.I.Ui.ShowMenu(T2.T("shop.training"), new List<string> { T2.T("field.trainPrice", Rules.TrainingPrice), T2.T("common.leave") }, pick =>
        {
            if (pick != 0) return;
            var st = Main.I.State;
            if (st.Gold < Rules.TrainingPrice) { Main.I.Ui.ShowMessages(new List<string> { T2.T("field.goldLack") }); return; }
            st.Gold -= Rules.TrainingPrice;
            var msgs = new List<string> { T2.T("field.trainOk") };
            foreach (var g in st.Party)
            {
                int lv = g.Level;
                g.LevelUp();
                if (g.Level > lv) msgs.Add($"{g.Name}升到了 Lv {g.Level}！");
            }
            Main.I.Ui.ShowMessages(msgs);
        });
    }

    /// <summary>商店：购得入行囊；兵器甲胄选武将直接装备（数值原创）。</summary>
    /// <summary>商店（CL-15）：消耗品入行囊；兵器/甲胄/坐骑选武将直接装备（数值原创）。
    /// 兵器受 M10 类别限定（weaponKind 不匹配即拒、※未装备）；甲胄/坐骑替换同型允许；
    /// 拒绝一律不扣币（CL-U1 修：旧实现在拒绝前已扣币=漏洞）。</summary>
    private void Shop(string title, List<ItemDef> goods)
    {
        if (goods.Count == 0) { Main.I.Ui.ShowMessages(new List<string> { T2.T("field.noGoods") }); return; }
        var opts = goods.ConvertAll(it => $"{it.Name}　{it.Price} 金币");
        opts.Add(T2.T("common.leave"));
        Main.I.Ui.ShowMenu(title, opts, pick =>
        {
            if (pick >= goods.Count) return;
            var it = goods[pick];
            var st = Main.I.State;
            if (st.Gold < it.Price) { Main.I.Ui.ShowMessages(new List<string> { T2.T("field.goldLack") }); return; }
            if (it.Type == "consume")
            {
                st.Gold -= it.Price;
                st.AddItem(it.Id, 1);
                Main.I.Ui.ShowMessages(new List<string> { T2.T("field.bought", it.Name) });
                return;
            }
            // 兵器/甲胄/坐骑：选择装备者
            var names = st.Party.ConvertAll(g => $"{g.Name}　Lv{g.Level}");
            names.Add(T2.T("common.leave"));
            Main.I.Ui.ShowMenu(T2.T("field.equipChoose"), names, i =>
            {
                if (i >= st.Party.Count) return;
                var g = st.Party[i];
                // M10 类别限定（CL-15）：※未装备语义=不入槽、不扣币（同说明书注意栏）
                if (it.Type == "weapon" && g.Def.WeaponKind != it.Kind)
                {
                    Main.I.Ui.ShowMessages(new List<string> { T2.T("field.kindMismatch", g.Name, it.Name) });
                    return;
                }
                if (it.Type != "mount")
                {
                    var oldDef = st.EquipItem(Main.I.Db, g.Id, it.Type);
                    if (oldDef != null && oldDef.Value >= it.Value)
                    {
                        string kind = it.Type == "weapon" ? T2.T("kind.weapon") : T2.T("kind.armor");
                        Main.I.Ui.ShowMessages(new List<string> { T2.T("field.equipBetter", g.Name, kind) });
                        return;   // 拒绝即不扣币（旧实现在此前已扣币=漏洞，CL-U1 修）
                    }
                }
                // 坐骑槽唯一：直接替换（新马替旧马，不设 equipBetter 拒绝）
                st.Gold -= it.Price;   // 扣币仅发生在成交路径（拒绝分支之后）
                if (!st.EquipTo(Main.I.Db, g.Id, it)) return;   // 安全网：拒绝路径不扣币
                Main.I.Ui.ShowMessages(new List<string> { T2.T("field.equipped", g.Name, it.Name) });
            });
        });
    }

    // ===== 事件触发器 =====

    private void FireTrigger(TriggerDef t)
    {
        var st = Main.I.State;
        // CL-137 前置条件：RequireFlag 非空时，必须该 flag 已触发过本触发器才生效
        // （否则玩家乱走可直达章节推进点，跳过整章剧情）
        if (!string.IsNullOrEmpty(t.RequireFlag) && !st.HasFlag(t.RequireFlag)) return;
        st.AddFlag(t.Flag);
        if (t.Before.Count > 0)
        {
            Main.I.Ui.ShowMessages(t.Before, () => TriggerBody(t));
            return;
        }
        TriggerBody(t);
    }

    private void TriggerBody(TriggerDef t)
    {
        if (t.Battle != null && t.Battle.Enemies.Count > 0)
        {
            // CL-158：脚本战地形=地形语义（tiles.json terrain 字段），取代原先的字符字面量
            t.Battle.Terrain = Assets.TerrainAt(_map, t.X, t.Y);
            Main.I.StartBattle(t.Battle, _ => TriggerReward(t));
            return;
        }
        TriggerReward(t);
    }


    /// <summary>CL-207 跑入演出开始：记录起点终点，锁输入，播完前不响应玩家移动。</summary>
    private void StartRunIn(TriggerDef t)
    {
        var r = t.RunIn!;
        _runIn = r;
        _runInFrom = new Vector2(r.FromX, r.FromY);
        _runInTo = new Vector2(r.ToX, r.ToY);
        _runInPx = _runInFrom;
        _runInT = 0f;
        _runInActive = true;
        _runInDone = false;
        GD.Print("[RUNIN] start npc=" + r.Npc + " from=" + r.FromX + "," + r.FromY + " to=" + r.ToX + "," + r.ToY + " ask=" + r.AskJoin);
        // 若跑入前有对白，先播对白再跑
        if (r.Before.Count > 0)
        {
            _runInActive = false;   // 对白期间暂停跑动
            Main.I.Ui.ShowMessages(r.Before, () => { _runInActive = true; });
        }
    }

    /// <summary>CL-207 跑入推进：每帧按 Speed 前进；到达终点后处理是否框/入队。</summary>
    private void TickRunIn(float dt)
    {
        if (_runIn == null || _runInDone) return;
        if (!_runInActive) return;
        var dir = _runInTo - _runInFrom;
        float len = dir.Length();
        if (len < 0.001f) { FinishRunIn(); return; }
        _runInT += dt * _runIn!.Speed / len;
        if (_runInT >= 1f)
        {
            _runInT = 1f;
            _runInPx = _runInTo;
            FinishRunIn();
            return;
        }
        _runInPx = _runInFrom + dir * _runInT;
    }

    /// <summary>CL-207 跑入到达终点：弹是否框（原作关羽/张飞入队均为是/否），选是则入队。</summary>
    private void FinishRunIn()
    {
        _runInDone = true;
        _runInActive = false;
        var r = _runIn!;
        GD.Print("[RUNIN] finish npc=" + r.Npc + " ask=" + r.AskJoin);
        if (!r.AskJoin)
        {
            foreach (var id in r.JoinIds) Main.I.State.AddGeneral(Main.I.Db, id);
            var tail = new List<string>(r.AfterYes);
            foreach (var id in r.JoinIds)
                tail.Add(T2.T("field.joinMsg", Main.I.Db.GetGeneral(id)?.Name ?? id));
            if (tail.Count > 0) Main.I.Ui.ShowMessages(tail);
            _runIn = null;
            return;
        }
        string title = string.IsNullOrEmpty(r.Name)
            ? T2.T("field.joinAsk", r.Npc)
            : T2.T("field.joinAsk", r.Name);
        Main.I.Ui.ShowMenu(title, new List<string> { T2.T("common.yes"), T2.T("common.no") }, pick =>
        {
            GD.Print("[RUNIN] pick=" + pick);
            if (pick == 0)
            {
                var lines = new List<string>(r.AfterYes);
                foreach (var id in r.JoinIds)
                {
                    Main.I.State.AddGeneral(Main.I.Db, id);
                    lines.Add(T2.T("field.joinMsg", Main.I.Db.GetGeneral(id)?.Name ?? id));
                }
                if (lines.Count > 0) Main.I.Ui.ShowMessages(lines);
            }
            else if (r.AfterNo.Count > 0) Main.I.Ui.ShowMessages(r.AfterNo);
            _runIn = null;
        });
    }

    private void TriggerReward(TriggerDef t)
    {
        var st = Main.I.State;
        if (t.GiveGold > 0) st.Gold += t.GiveGold;
        foreach (var id in t.GiveItems) st.AddItem(id, 1);
        // 入队（复刻版实证流程：宫门关羽、桥头张飞；御前朱灵+路昭入队经 E-01 定案删除——实测无此入队）
        foreach (var id in t.JoinIds)
        {
            st.AddGeneral(Main.I.Db, id);
            t.After.Add(T2.T("field.joinMsg", Main.I.Db.GetGeneral(id)?.Name ?? id));
        }
        // 离队（CL-04 机制层保留为通用能力；原「回城朱灵+路昭离队」剧情触发器作废——E-01 定案复刻版无御前入队，无从离队）
        foreach (var id in t.LeaveIds)
        {
            if (st.RemoveGeneral(id))
                t.After.Add(T2.T("field.leaveMsg", Main.I.Db.GetGeneral(id)?.Name ?? id));
        }
        // CL-207 跑入演出：触发器声明 runIn 时，先播演出，演出完成后再走后续对白
        if (t.RunIn != null)
        {
            StartRunIn(t);
            return;
        }
        // 章节推进（CL-127）：触发器声明 chapter 时切章，并播放新章 intro（chapters.json 的 intro 键列表）
        var advanced = ApplyChapterAdvance(st, Main.I.Db, t.Chapter);
        if (advanced != null)
        {
            if (t.After.Count > 0) Main.I.Ui.ShowMessages(t.After, () => Main.I.Ui.ShowMessages(advanced.Intro));
            else Main.I.Ui.ShowMessages(advanced.Intro);
            return;
        }
        if (t.After.Count > 0) Main.I.Ui.ShowMessages(t.After);
    }

    /// <summary>CL-127 章节推进（静态纯函数，供 selftest 复用）：chapterId 非空且与当前章不同时切章，
    /// 返回新章定义（含 intro 供调用方播放）；未推进返回 null。切章只改 state.Chapter，不做 IO。</summary>
    public static ChapterDef? ApplyChapterAdvance(GameState st, Data db, string chapterId)
    {
        if (chapterId.Length == 0 || st.Chapter == chapterId) return null;
        var ch = db.Chapters.Find(c => c.Id == chapterId);
        if (ch == null) return null;            // 未注册章节不推进（防数据笔误静默跳章）
        st.Chapter = chapterId;
        return ch;
    }

    // ===== 区域遇敌 =====

    private void TryEncounter(char tile)
    {
        foreach (var enc in _map.Encounters)
        {
            if (enc.Chars.Length == 0 || enc.Enemies.Count == 0) continue;
            if (enc.Chars.IndexOf(tile) < 0) continue;
            if (GD.RandRange(0f, 100f) >= enc.Rate) continue;
            Main.I.StartBattle(new BattleInfo
            {
                Name = enc.Name,
                CanFlee = true,
                Enemies = enc.Enemies,
                // CL-158：战斗地形=地形语义（取代字符字面量；tactics/阵形按语义判定）
                Terrain = Assets.TerrainOf(tile),
            });
            return;
        }
    }

    // ===== 野外交互菜单（C 键）——CL-11 M3：はなす/しらべる/たいれつ/どうぐ/さくりゃく =====

    private void OpenFieldMenu()
    {
        Main.I.Ui.ShowMenu(T2.T("field.menu"), new List<string>
        {
            T2.T("field.speak"), T2.T("field.search"), T2.T("field.tairetsu"),
            T2.T("field.item"), T2.T("field.sakuryaku"), T2.T("field.status"), T2.T("field.backTitle"),
        }, pick =>
        {
            switch (pick)
            {
                case 0: Interact(); break;               // はなす=与面向格 NPC 说话（同确认键）
                case 1: Investigate(); break;           // しらべる=调查面向格
                case 2: TeamMenu(); break;              // たいれつ=排序/军师/武将数据
                case 3: FieldItems(); break;            // どうぐ（つかう/わたす）
                case 4: FieldStrategem(); break;        // さくりゃく=野外策略/阵形
                case 5: FieldStatus(); break;
                case 6:
                    Main.I.Ui.ShowMenu(T2.T("field.backTitleQ"), new List<string> { T2.T("common.yes"), T2.T("common.no") }, i => { if (i == 0) Main.I.ShowTitle(); });
                    break;
            }
        });
    }

    private void FieldItems()
    {
        var st = Main.I.State;
        var goods = st.Bag.Keys
            .Select(id => (id, def: Main.I.Db.GetItem(id)))
            .Where(kv => kv.def != null && kv.def.Type == "consume")
            .Select(kv => (kv.id, def: kv.def!))
            .ToList();
        if (goods.Count == 0) { Main.I.Ui.ShowMessages(new List<string> { T2.T("field.bagEmpty") }); return; }
        var opts = goods.ConvertAll(kv => $"{kv.def.Name}×{st.Bag[kv.id]}");
        opts.Add(T2.T("common.leave"));
        Main.I.Ui.ShowMenu(T2.T("field.item"), opts, pick =>
        {
            if (pick >= goods.Count) return;
            var (id, def) = goods[pick];
            // CL-11 M3 どうぐ：つかう/わたす（そうび/すてる=P2，CL-15 装备词条落地时补）
            Main.I.Ui.ShowMenu(T2.T("field.itemAct"), new List<string> { T2.T("field.use"), T2.T("field.give"), T2.T("common.leave") }, act =>
            {
                if (act == 0) UseItemOnParty(id, def);
                else if (act == 1) GiveItemToNpc(id, def);
            });
        });
    }

    /// <summary>つかう：对队员使用消耗品（CL-15 效果分流：heal 回血 / revive 半血还生 /
    /// smoke|gill|map 未实装=P2 拒绝使用）。消耗均发生在生效判定之后。</summary>
    private void UseItemOnParty(string id, ItemDef def)
    {
        var st = Main.I.State;
        var names = st.Party.ConvertAll(g => $"{g.Name}　{g.Hp}/{g.MaxHp}");
        names.Add(T2.T("common.leave"));
        Main.I.Ui.ShowMenu(T2.T("field.chooseUser"), names, i =>
        {
            if (i >= st.Party.Count) return;
            var g = st.Party[i];
            switch (def.Effect)
            {
                case "revive":
                    if (g.Alive) { Main.I.Ui.ShowMessages(new List<string> { T2.T("field.noReviveTarget") }); return; }
                    if (!st.RemoveItem(id, 1)) return;
                    g.Hp = Math.Max(1, g.MaxHp / Rules.ReviveHpDivisor);   // 半血还生（E-原创，正本导入后回验；除数=rules.revive.hpDivisor）
                    Main.I.Ui.ShowMessages(new List<string> { T2.T("field.itemRevived", g.Name, def.Name) });
                    return;
                case "heal":
                    if (!g.Alive) { Main.I.Ui.ShowMessages(new List<string> { T2.T("field.noTarget") }); return; }
                    if (g.Hp >= g.MaxHp) { Main.I.Ui.ShowMessages(new List<string> { T2.T("field.hpFull") }); return; }
                    if (!st.RemoveItem(id, 1)) return;
                    g.Hp = Math.Min(g.MaxHp, g.Hp + def.Value);
                    Main.I.Ui.ShowMessages(new List<string> { T2.T("field.itemUsed", g.Name, def.Value) });
                    return;
                default:
                    Main.I.Ui.ShowMessages(new List<string> { T2.T("field.itemUnavail", def.Name) });
                    return;
            }
        });
    }

    /// <summary>CL-11 M3 わたす（移交道具）：目标=面向格 NPC（E：M3 未载队伍内互移交；
    /// 正确道具-事件对应表待 CL-17 剧情链取证，当前一律拒受、道具不离手）。</summary>
    private void GiveItemToNpc(string id, ItemDef def)
    {
        var st = Main.I.State;
        var npc = NpcFacing(_map, st.X, st.Y, _fx, _fy);
        if (npc == null) { Main.I.Ui.ShowMessages(new List<string> { T2.T("field.noGiveTarget") }); return; }
        Main.I.Ui.ShowMessages(new List<string> { T2.T("field.giveRefused", npc.Name, def.Name) });   // E 拒受（正本导入后逐事件回填）
    }

    /// <summary>CL-11 M3 さくりゃく（野外策略/阵形）：兵法=回復族限 1 人（GameState.UseFieldHeal，
    /// 火/水/落石=战斗限定、特殊族=CL-21）；阵形=摆阵（SP 由大将个人 Mp 垫付，背水水源门=邻格水语义判定 interim）。</summary>
    private void FieldStrategem()
    {
        Main.I.Ui.ShowMenu(T2.T("field.sakuryaku"), new List<string> { T2.T("field.tactic"), T2.T("battle.formation"), T2.T("common.leave") }, pick =>
        {
            if (pick == 0) FieldTacticMenu();
            else if (pick == 1) FieldFormation();
        });
    }

    private void FieldTacticMenu()
    {
        var st = Main.I.State;
        if (!st.CanUseTactics)   // M11：不任命军师无法用策略（同战斗门控）
        {
            Main.I.Ui.ShowMessages(new List<string> { T2.T("battle.noStrategist") }, FieldStrategem);
            return;
        }
        var tacs = st.FieldTactics(Main.I.Db);
        if (tacs.Count == 0) { Main.I.Ui.ShowMessages(new List<string> { T2.T("field.noFieldTactic") }, FieldStrategem); return; }
        var opts = tacs.ConvertAll(t => T2.T("battle.tacticCost", t.Name, t.Sp));
        opts.Add(T2.T("common.leave"));
        Main.I.Ui.ShowMenu(T2.T("field.tactic"), opts, pick =>
        {
            if (pick >= tacs.Count) { FieldStrategem(); return; }
            var tac = tacs[pick];
            var names = st.Party.ConvertAll(g => $"{g.Name}　{g.Hp}/{g.MaxHp}");
            names.Add(T2.T("common.leave"));
            Main.I.Ui.ShowMenu(T2.T("field.chooseUser"), names, i =>
            {
                if (i >= st.Party.Count) { FieldStrategem(); return; }
                var g = st.Party[i];
                if (!st.UseFieldHeal(Main.I.Db, tac.Id, g.Id))
                {
                    // 失败分流：满血/兵力归零；SP 不足在 UseFieldHeal 前判（军师个人 Mp）
                    if (!g.Alive) Main.I.Ui.ShowMessages(new List<string> { T2.T("field.noTarget") }, FieldStrategem);
                    else if (g.Hp >= g.MaxHp) Main.I.Ui.ShowMessages(new List<string> { T2.T("field.hpFull") }, FieldStrategem);
                    else Main.I.Ui.ShowMessages(new List<string> { T2.T("battle.mpLack") }, FieldStrategem);
                    return;
                }
                Main.I.Ui.ShowMessages(new List<string> { T2.T("field.tacticHealed", g.Name, tac.Power) }, FieldStrategem);
            }, () => FieldStrategem());
        }, () => FieldStrategem());
    }

    /// <summary>野外摆阵（M8 十阵；SP 由大将个人 Mp 垫付=CL-20 SP 池前 interim 口径；
    /// 背水水源门=玩家四邻格地形语义为 'water'（CL-158），CL-08 落完整地形表后与战斗侧统一）。</summary>
    private void FieldFormation()
    {
        var st = Main.I.State;
        var leader = st.Party.Count > 0 ? st.Party[0] : null;
        var formations = Main.I.Db.Formations;
        var opts = new List<string>();
        foreach (var f in formations)
        {
            // CL-44：◆ 移至行尾（行首 mark 宽度 20.4px≠34px 致文本列参差，同 strategist 菜单根因）
            string mark = st.FormationId == f.Id ? "　◆" : "";
            opts.Add($"{T2.T("battle.formationCost", f.Name, f.Sp)}{mark}");
        }
        opts.Add(T2.T("common.leave"));
        Main.I.Ui.ShowMenu(T2.T("battle.formation"), opts, i =>
        {
            if (i >= formations.Count) { FieldStrategem(); return; }
            var f = formations[i];
            if (leader == null) return;
            if (f.Id == "sanKai")
            {
                st.FormationId = "";
                Main.I.Ui.ShowMessages(new List<string> { T2.T("battle.formationClear") }, FieldStrategem);
                return;
            }
            if (!st.CanUseFormation(f, WaterNearby()))
            {
                Main.I.Ui.ShowMessages(new List<string> { T2.T("battle.noWater") }, FieldStrategem);
                return;
            }
            if (leader.Mp < f.Sp)
            {
                Main.I.Ui.ShowMessages(new List<string> { T2.T("battle.mpLack") }, FieldStrategem);
                return;
            }
            leader.Mp -= f.Sp;
            st.FormationId = f.Id;
            Main.I.Ui.ShowMessages(new List<string> { T2.T("battle.formationSet", f.Name) }, FieldStrategem);
        }, () => FieldStrategem());
    }

    /// <summary>邻近水源判定（CL-158：玩家格四邻的地形语义 == 'water'；与战斗侧 Terrain 语义判定同源）。</summary>
    private bool WaterNearby()
    {
        var st = Main.I.State;
        foreach (var (dx, dy) in new[] { (0, 1), (0, -1), (1, 0), (-1, 0) })
        {
            int x = st.X + dx, y = st.Y + dy;
            // CL-158：水源判定=地形语义 "water"（tiles.json terrain），取代 '~' 字符字面量
            if (x >= 0 && y >= 0 && x < _map.W && y < _map.H && Assets.TerrainAt(_map, x, y) == "water") return true;
        }
        return false;
    }

    private void FieldStatus()
    {
        var st = Main.I.State;
        var lines = new List<string>();
        foreach (var g in st.Party)
            lines.Add(T2.T("field.statusLine", g.Name, g.Level, g.Hp, g.MaxHp, g.Mp, g.MaxMp));
        lines.Add(T2.T("field.goldLine", st.Gold));
        Main.I.Ui.ShowMessages(lines);
    }

    // ===== 绘制 =====

    public override void _Draw()
    {
        // CL-71：FC 虚空=黑底（图外区域默认灰 #4c4c4c=环境色不对根因）
        DrawRect(new Rect2(new Vector2(-8, -8), new Vector2(Rules.ViewportW + 16, Rules.ViewportH + 16)), new Color(0, 0, 0));
        var off = CamOffset();
        var font = FontService.Resolve();


        int x0 = Mathf.FloorToInt(off.X / _cell) - 1;
        int y0 = Mathf.FloorToInt(off.Y / _cell) - 1;
        int x1 = Mathf.CeilToInt((off.X + Rules.ViewportW) / _cell) + 1;
        int y1 = Mathf.CeilToInt((off.Y + Rules.ViewportH) / _cell) + 1;
        for (int ty = Mathf.Max(0, y0); ty < Mathf.Min(_map.H, y1); ty++)
            for (int tx = Mathf.Max(0, x0); tx < Mathf.Min(_map.W, x1); tx++)
                // CL-29：瓦片=贴图文件（tiles.json 登记，60×60 原生）；缺失记 Assets.Missing，不代码自绘
                // CL-34：size=有效格（Cell×zoom），节点 Nearest 过滤保像素硬边
                Sprites.Tile(this, _map.Tiles[ty][tx], new Vector2(tx * _cell - off.X, ty * _cell - off.Y), _cell);

        // NPC（含设施标签）
        foreach (var npc in _map.Npcs)
        {
            var p = new Vector2(npc.X * _cell - off.X, npc.Y * _cell - off.Y);
            if (p.X < -_cell || p.Y < -_cell || p.X > Rules.ViewportW || p.Y > Rules.ViewportH) continue;
            if (npc.Face.Length > 0)
            {
                // CL-147：NPC 用 parts/bodies 的 120×120 像素小人（4 向×3 帧），不用头像充数；
                // 无行走图的角色不画（不回落），由素材清单补缺。
                Sprites.GroundShadow(this, p, _cell);
                Sprites.Body(this, p, _cell, npc.Face, 0, 1, 0);
            }
            // CL-148：无行走图的设施 NPC 不再画 AI 图标（已全删），只保留文字标签。
            // 设施位置本身由地图瓦片表达（店铺/训练所是建筑），不需要头顶挂一张小图。
            string tag = Assets.RoleLabel(npc.Role);   // CL-24：标签文本键查 npc_roles.json 清单
            if (tag.Length > 0) DrawLabel(this, p + new Vector2(_cell * 0.5f, -6f), tag, font);
        }

        // CL-207 跑入演出 NPC 绘制（跑动中或已到位都画）
        if (_runIn != null)
        {
            var rp2 = new Vector2(_runInPx.X * _cell - off.X, _runInPx.Y * _cell - off.Y);
            Sprites.GroundShadow(this, new Vector2(Mathf.Floor(rp2.X / _cell) * _cell, Mathf.Floor(rp2.Y / _cell) * _cell), _cell);
            var rdir = _runInTo - _runInFrom;
            int rfx = rdir.X > 0.01f ? 1 : (rdir.X < -0.01f ? -1 : 0);
            int rfy = rdir.Y > 0.01f ? 1 : (rdir.Y < -0.01f ? -1 : 0);
            if (rfx == 0 && rfy == 0) rfy = 1;
            int rframe = _runInActive ? (1 + (int)(_anim * 8f) % 2) : 0;
            Sprites.Body(this, rp2, _cell, _runIn.Npc, rfx, rfy, rframe);
        }

        // 玩家（CL-63：姿势组选图=当前朝向 _fx/_fy × 走路帧；走动 2 帧循环、静止站立帧）
        var pp = PlayerPixel() - off;
        int wframe = _moving ? (1 + (int)(_mt * 2f) % 2) : 0;   // 走动：帧 1/2 交替（CL-63 动作组）
        Sprites.GroundShadow(this, new Vector2(Mathf.Floor(pp.X / _cell) * _cell, Mathf.Floor(pp.Y / _cell) * _cell), _cell);
        // CL-147：玩家用 parts/bodies 行走图，按朝向 + 走路帧选图（无图即不画）
        {
            string pid = Main.I.State.Party.Count > 0 ? Main.I.State.Party[0].Id
                       : (Rules.PartyFallbackIds.Count > 0 ? Rules.PartyFallbackIds[0] : "");
            Sprites.Body(this, pp, _cell, pid, _fx, _fy, wframe);
        }

        // CL-41：视野调整瞬显（[ ] 调整后 camera.zoomHintSec 内，顶端居中显示当前倍率；无 HUD 常驻）
        if (_zoomHint > 0f)
            DrawLabel(this, new Vector2(Rules.ViewportW * 0.5f, 28f),
                T2.T("field.zoomHint", _zoom.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)), font);
    }

    /// <summary>居中标签（黑描边保可读）。</summary>
    private static void DrawLabel(Node2D d, Vector2 center, string text, Font font, int size = 16)
    {
        var sz = font.GetStringSize(text, HorizontalAlignment.Left, -1, size);
        var pos = center - new Vector2(sz.X * 0.5f, sz.Y * 0.5f);
        foreach (var o in new[] { new Vector2(-1, 0), new Vector2(1, 0), new Vector2(0, -1), new Vector2(0, 1) })
            d.DrawString(font, pos + o, text, HorizontalAlignment.Left, -1, size, Pal.Black);
        d.DrawString(font, pos, text, HorizontalAlignment.Left, -1, size, Pal.White);
    }
}