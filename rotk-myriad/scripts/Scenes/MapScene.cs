using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Wanxiang.Core;
using Wanxiang.Ui;
using Input = Wanxiang.Core.Input;

namespace Wanxiang.Scenes;

/// <summary>
/// 地图场景（1440×900 基准）：60px 瓦片，城镇整屏 24×15，大地图跟随相机裁边际。
/// 原作风貌：地图整屏无 HUD；消息/菜单全部走 UiStack 模态层；
/// 设施（宿屋/武器店/道具店/训练所/民居存档）、出口、事件触发器、区域遇敌即核心流程。
/// </summary>
public partial class MapScene : Node2D
{
    public const int Cell = 60;
    private const float MoveTime = 0.15f;

    private MapDef _map = null!;
    private Vector2 _fromPx;      // 移动起点（格）
    private float _mt;            // 插值进度 0..1
    private bool _moving;
    private float _anim;
    private int _fx, _fy;         // CL-11 M3 面向（最近一次移动方向；默认面朝下）

    public override void _Ready()
    {
        var st = Main.I.State;
        _map = Main.I.Db.GetMap(st.Map) ?? throw new InvalidOperationException("地图缺失: " + st.Map);
        _fromPx = new Vector2(st.X, st.Y);
        _fx = 0; _fy = 1;   // CL-11：默认面朝下（M3 はなす 面向人说话）
    }

    // ===== 坐标工具 =====

    private Vector2 PlayerTile => new(Main.I.State.X, Main.I.State.Y);

    /// <summary>玩家像素左上角（走动时插值，静止时呼吸浮动）。</summary>
    private Vector2 PlayerPixel()
    {
        var st = Main.I.State;
        if (_moving)
        {
            var a = _fromPx * Cell;
            var b = new Vector2(st.X, st.Y) * Cell;
            return a.Lerp(b, Ease(_mt));
        }
        return new Vector2(st.X * Cell, st.Y * Cell + Mathf.RoundToInt(Mathf.Sin(_anim * 2.4f) * 1.5f));
    }

    private static float Ease(float t) => t * t * (3f - 2f * t);

    private Vector2 CamOffset()
    {
        var p = PlayerPixel();
        float mx = Mathf.Max(0, _map.W * Cell - 1440f);
        float my = Mathf.Max(0, _map.H * Cell - 900f);
        return new Vector2(Mathf.Clamp(p.X + Cell * 0.5f - 720f, 0, mx),
                           Mathf.Clamp(p.Y + Cell * 0.5f - 450f, 0, my));
    }

    private bool Blocked(int x, int y)
    {
        if (x < 0 || y < 0 || x >= _map.W || y >= _map.H) return true;
        char c = _map.Tiles[y][x];
        // CL-28：宫殿瓦片宫墙/华带/重檐/廊柱/宝座阻断；汉白玉地/红毯/台阶/宫门可走
        return c is '~' or 'T' or '^' or '#' or 'H' or 'W' or 'B' or 'R' or 'C';
    }

    // ===== 主循环 =====

    public override void _Process(double delta)
    {
        _anim += (float)delta;
        QueueRedraw();
        if (Main.I.Ui.IsBlocked) return;

        if (_moving)
        {
            // CL-15：步进耗时吃坐骑移动倍率（赤兎馬 2 倍=每步耗时减半；地图相机随插值跟随，无需另改）
            float mul = (float)Main.I.State.MoveSpeedMul(Main.I.Db);
            _mt += (float)delta / (MoveTime / Math.Max(0.25f, mul));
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

    private void TryStep(int dx, int dy)
    {
        if (dx != 0 && dy != 0) { dy = 0; }   // 斜向归一为横向（面向只认四向）
        _fx = dx; _fy = dy;                   // CL-11：面向=最近一次移动方向
        var st = Main.I.State;
        int nx = st.X + dx, ny = st.Y + dy;
        if (Blocked(nx, ny)) return;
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
        var tg = _map.Triggers.FirstOrDefault(t => t.X == st.X && t.Y == st.Y);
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
        // CL-12 落 chests:[{x,y,item,count}] 后在此接面向格开箱链（一次性旗标）；当前机制层仅为提示
        Main.I.Ui.ShowMessages(new List<string> { T2.T("field.nothingFound") });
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
                if (npc.Dialog.Count > 0) Main.I.Ui.ShowMessages(npc.Dialog);
                break;
        }
    }

    /// <summary>役所史書官存档（CL-05）：两段式确认——「记录在案吗」是/否 → 存档 + 「继续旅程吗」续/终（终=回标题，E 假设）。</summary>
    private void Archive()
    {
        Main.I.Ui.ShowMenu(T2.T("save.ask1"), new List<string> { T2.T("common.yes"), T2.T("common.no") }, pick =>
        {
            if (pick != 0) return;
            Main.I.SaveGame();
            Main.I.Ui.ShowMessages(new List<string> { T2.T("shop.depotSaved") }, () =>
                Main.I.Ui.ShowMenu(T2.T("save.ask2"), new List<string> { T2.T("save.continue"), T2.T("save.quit") }, i =>
                {
                    if (i == 1) Main.I.ShowTitle();   // やめる=回标题（E 假设，随 Q-13 取证复核）
                }));
        });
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
        var opts = pool.ConvertAll(g => $"{(st.IsStrategist(g.Id) ? "★" : "　")}{g.Name}　Lv{g.Level}");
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
        Main.I.Ui.ShowMenu(T2.T("shop.inn"), new List<string> { T2.T("field.innPrice", 10), T2.T("common.leave") }, pick =>
        {
            if (pick != 0) return;
            var st = Main.I.State;
            if (st.Gold < 10) { Main.I.Ui.ShowMessages(new List<string> { T2.T("field.goldLack") }); return; }
            st.Gold -= 10;
            st.HealAll();
            Main.I.Ui.ShowMessages(new List<string> { T2.T("field.restOk") });
        });
    }

    private void Training()
    {
        Main.I.Ui.ShowMenu(T2.T("shop.training"), new List<string> { T2.T("field.trainPrice", 100), T2.T("common.leave") }, pick =>
        {
            if (pick != 0) return;
            var st = Main.I.State;
            if (st.Gold < 100) { Main.I.Ui.ShowMessages(new List<string> { T2.T("field.goldLack") }); return; }
            st.Gold -= 100;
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
            t.Battle.Terrain = _map.Tiles[t.Y][t.X].ToString();   // CL-09：脚本战地形=触发格字符
            Main.I.StartBattle(t.Battle, _ => TriggerReward(t));
            return;
        }
        TriggerReward(t);
    }

    private void TriggerReward(TriggerDef t)
    {
        var st = Main.I.State;
        if (t.GiveGold > 0) st.Gold += t.GiveGold;
        foreach (var id in t.GiveItems) st.AddItem(id, 1);
        // 入队（原作流程：徐州城朱灵+路昭、宫门关羽、桥头张飞）
        foreach (var id in t.JoinIds)
        {
            st.AddGeneral(Main.I.Db, id);
            t.After.Add(T2.T("field.joinMsg", Main.I.Db.GetGeneral(id)?.Name ?? id));
        }
        // 离队（CL-04：袁术军战后回城朱灵+路昭离队；Q-05 取证后由 CL-17 剧情链落触发器数据）
        foreach (var id in t.LeaveIds)
        {
            if (st.RemoveGeneral(id))
                t.After.Add(T2.T("field.leaveMsg", Main.I.Db.GetGeneral(id)?.Name ?? id));
        }
        if (t.After.Count > 0) Main.I.Ui.ShowMessages(t.After);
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
                Terrain = tile.ToString(),   // CL-09：战斗地形=遭遇格字符（水源='~'；CL-08 落完整地形表）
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
                    g.Hp = Math.Max(1, g.MaxHp / 2);   // 半血还生（E-原创，正本导入后回验）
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
    /// 火/水/落石=战斗限定、特殊族=CL-21）；阵形=摆阵（SP 由大将个人 Mp 垫付，背水水源门=邻格 '~' 判定 interim）。</summary>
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
    /// 背水水源门=玩家四邻格含 '~'，CL-08 落完整地形表后与战斗侧统一）。</summary>
    private void FieldFormation()
    {
        var st = Main.I.State;
        var leader = st.Party.Count > 0 ? st.Party[0] : null;
        var formations = Main.I.Db.Formations;
        var opts = new List<string>();
        foreach (var f in formations)
        {
            string mark = st.FormationId == f.Id ? "◆" : "　";
            opts.Add($"{mark}{T2.T("battle.formationCost", f.Name, f.Sp)}");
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

    /// <summary>邻近水源判定（interim：玩家格四邻含 '~'；与战斗侧 Terrain 判定在 CL-08 统一）。</summary>
    private bool WaterNearby()
    {
        var st = Main.I.State;
        foreach (var (dx, dy) in new[] { (0, 1), (0, -1), (1, 0), (-1, 0) })
        {
            int x = st.X + dx, y = st.Y + dy;
            if (x >= 0 && y >= 0 && x < _map.W && y < _map.H && _map.Tiles[y][x] == '~') return true;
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
        var off = CamOffset();
        var font = FontService.Resolve();

        int x0 = Mathf.FloorToInt(off.X / Cell) - 1;
        int y0 = Mathf.FloorToInt(off.Y / Cell) - 1;
        int x1 = Mathf.CeilToInt((off.X + 1440f) / Cell) + 1;
        int y1 = Mathf.CeilToInt((off.Y + 900f) / Cell) + 1;
        for (int ty = Mathf.Max(0, y0); ty < Mathf.Min(_map.H, y1); ty++)
            for (int tx = Mathf.Max(0, x0); tx < Mathf.Min(_map.W, x1); tx++)
                DrawTile(_map.Tiles[ty][tx], tx, ty, new Vector2(tx * Cell - off.X, ty * Cell - off.Y));

        // NPC（含设施标签）
        foreach (var npc in _map.Npcs)
        {
            var p = new Vector2(npc.X * Cell - off.X, npc.Y * Cell - off.Y);
            if (p.X < -Cell || p.Y < -Cell || p.X > 1440 || p.Y > 900) continue;
            if (npc.Face.Length > 0)
            {
                QFace.Draw(this, p + new Vector2(6, -26), 1.25f, npc.Face);   // 有名有姓角色：Q 版头像
            }
            else
            {
                QPerson.Draw(this, p, Cell, RoleColor(npc.Role), Pal.Skin);
            }
            string tag = RoleTag(npc.Role);
            if (tag.Length > 0) DrawLabel(this, p + new Vector2(Cell * 0.5f, -6f), tag, font);
        }

        // 玩家（Q 版头像资产 48×48 @u=1.25 → 60px，与瓦片同格）
        var pp = PlayerPixel() - off;
        var facePos = pp + new Vector2(0, -4);
        QFace.Draw(this, facePos, 1.25f, Main.I.State.Party.Count > 0 ? Main.I.State.Party[0].Id : "liuBei");
    }

    private static Color RoleColor(string role) => role switch
    {
        "inn" => Pal.Nes(0x16), "weapon" => Pal.Nes(0x10), "item" => Pal.Nes(0x29),
        "training" => Pal.Nes(0x27), "depot" => Pal.Nes(0x12), "formation" => Pal.Nes(0x21), _ => Pal.Nes(0x2D),
    };

    private static string RoleTag(string role) => role switch
    {
        "inn" => "宿屋", "weapon" => "武器店", "item" => "道具店",
        "training" => "训练所", "depot" => "役所", "formation" => "编成所", _ => "",
    };

    /// <summary>居中标签（黑描边保可读）。</summary>
    private static void DrawLabel(Node2D d, Vector2 center, string text, Font font, int size = 16)
    {
        var sz = font.GetStringSize(text, HorizontalAlignment.Left, -1, size);
        var pos = center - new Vector2(sz.X * 0.5f, sz.Y * 0.5f);
        foreach (var o in new[] { new Vector2(-1, 0), new Vector2(1, 0), new Vector2(0, -1), new Vector2(0, 1) })
            d.DrawString(font, pos + o, text, HorizontalAlignment.Left, -1, size, Pal.Black);
        d.DrawString(font, pos, text, HorizontalAlignment.Left, -1, size, Pal.White);
    }

    // ===== 瓦片彩绘（色码全部出自 NES 64 色表）=====

    private void DrawTile(char c, int x, int y, Vector2 p)
    {
        switch (c)
        {
            default:
            case '.':
                DrawRect(new Rect2(p, new Vector2(Cell, Cell)), (x + y) % 2 == 0 ? Pal.Grass : Pal.GrassAlt, true);
                if ((x * 7 + y * 3) % 11 == 0) DrawRect(new Rect2(p + new Vector2(14, 30), new Vector2(6, 4)), Pal.Nes(0x2B), true);
                break;
            case '=':
                DrawRect(new Rect2(p, new Vector2(Cell, Cell)), Pal.Road, true);
                DrawRect(new Rect2(p + new Vector2(10, 20), new Vector2(8, 6)), Pal.Nes(0x07), true);
                DrawRect(new Rect2(p + new Vector2(38, 40), new Vector2(10, 5)), Pal.Nes(0x07), true);
                break;
            case 'b':
                DrawRect(new Rect2(p, new Vector2(Cell, Cell)), Pal.Wood, true);
                DrawRect(new Rect2(p, new Vector2(Cell, 6)), Pal.Nes(0x06), true);
                DrawRect(new Rect2(p + new Vector2(0, Cell - 6f), new Vector2(Cell, 6)), Pal.Nes(0x06), true);
                break;
            case 'D':
                DrawRect(new Rect2(p, new Vector2(Cell, Cell)), Pal.Wall, true);
                DrawRect(new Rect2(p + new Vector2(12, 8), new Vector2(36, 52)), Pal.Wood, true);
                DrawRect(new Rect2(p + new Vector2(12, 8), new Vector2(36, 52)), Pal.Black, false, 2f);
                DrawRect(new Rect2(p + new Vector2(26, 28), new Vector2(8, 8)), Pal.Nes(0x27), true);
                break;
            case '#':
                DrawRect(new Rect2(p, new Vector2(Cell, Cell)), Pal.Wall, true);
                for (int i = 1; i < 3; i++)
                    DrawRect(new Rect2(p + new Vector2(0, i * 20f), new Vector2(Cell, 1f)), Pal.Nes(0x00), true);
                DrawRect(new Rect2(p, new Vector2(1f, Cell)), Pal.Nes(0x00), true);
                break;
            // ===== 宫殿形制（CL-28：一眼可辨的宫殿——朱红/金/琉璃瓦/汉白玉）=====
            case 'W':   // 宫墙：金压顶 + 朱红墙身 + 石灰石础 + 门钉
                DrawRect(new Rect2(p, new Vector2(Cell, Cell)), Pal.Nes(0x16), true);
                DrawRect(new Rect2(p, new Vector2(Cell, 6)), Pal.Nes(0x27), true);
                DrawRect(new Rect2(p + new Vector2(0, Cell - 12f), new Vector2(Cell, 12)), Pal.Nes(0x10), true);
                DrawRect(new Rect2(p + new Vector2(0, Cell - 13f), new Vector2(Cell, 1f)), Pal.Nes(0x00), true);
                DrawRect(new Rect2(p + new Vector2(13, 20), new Vector2(5, 5)), Pal.Nes(0x27), true);
                DrawRect(new Rect2(p + new Vector2(42, 20), new Vector2(5, 5)), Pal.Nes(0x27), true);
                DrawRect(new Rect2(p + new Vector2(0, 6), new Vector2(Cell, 1f)), Pal.Nes(0x07), true);
                break;
            case 'B':   // 华带：深蓝梁枋 + 金回纹带
                DrawRect(new Rect2(p, new Vector2(Cell, Cell)), Pal.Nes(0x02), true);
                DrawRect(new Rect2(p, new Vector2(Cell, 10)), Pal.Nes(0x12), true);
                DrawRect(new Rect2(p + new Vector2(0, 30), new Vector2(Cell, 4)), Pal.Nes(0x27), true);
                DrawColoredPolygon(new[] { p + new Vector2(14, 22), p + new Vector2(20, 16), p + new Vector2(26, 22), p + new Vector2(20, 28) }, Pal.Nes(0x27));
                DrawColoredPolygon(new[] { p + new Vector2(34, 22), p + new Vector2(40, 16), p + new Vector2(46, 22), p + new Vector2(40, 28) }, Pal.Nes(0x27));
                break;
            case 'R':   // 重檐：琉璃瓦垄 + 檐口滴水
                DrawRect(new Rect2(p, new Vector2(Cell, Cell)), Pal.Nes(0x12), true);
                DrawRect(new Rect2(p, new Vector2(Cell, 5)), Pal.Nes(0x21), true);
                for (int i = 0; i < 3; i++)
                    DrawRect(new Rect2(p + new Vector2(9 + i * 19f, 7), new Vector2(6, 38)), Pal.Nes(0x21), true);
                DrawRect(new Rect2(p + new Vector2(0, Cell - 10f), new Vector2(Cell, 8)), Pal.Nes(0x11), true);
                for (int i = 0; i < 4; i++)
                    DrawRect(new Rect2(p + new Vector2(6 + i * 14f, Cell - 10f), new Vector2(4, 3)), Pal.Nes(0x21), true);
                break;
            case 'C':   // 廊柱：朱红柱身 + 高光 + 金柱头 + 石础
                DrawRect(new Rect2(p, new Vector2(Cell, Cell)), Pal.Nes(0x16), true);
                DrawRect(new Rect2(p + new Vector2(18, 6), new Vector2(24, 44)), Pal.Nes(0x16), true);
                DrawRect(new Rect2(p + new Vector2(21, 8), new Vector2(5, 40)), Pal.Nes(0x26), true);
                DrawRect(new Rect2(p + new Vector2(10, 2), new Vector2(40, 8)), Pal.Nes(0x27), true);
                DrawRect(new Rect2(p + new Vector2(12, 50), new Vector2(36, 10)), Pal.Nes(0x10), true);
                DrawRect(new Rect2(p + new Vector2(12, 50), new Vector2(36, 1f)), Pal.Nes(0x00), true);
                break;
            case 'H':   // 金銮宝座（横向连续带纹）：华盖 + 红绒靠背 + 金足
                DrawRect(new Rect2(p, new Vector2(Cell, Cell)), Pal.Nes(0x27), true);
                DrawRect(new Rect2(p + new Vector2(0, 10), new Vector2(Cell, 2f)), Pal.Nes(0x00), true);
                DrawRect(new Rect2(p + new Vector2(2, 14), new Vector2(Cell - 4f, 30)), Pal.Nes(0x16), true);
                for (int i = 0; i < 2; i++)
                    DrawRect(new Rect2(p + new Vector2(12 + i * 28f, 18), new Vector2(6, 22)), Pal.Nes(0x06), true);
                DrawRect(new Rect2(p + new Vector2(2, 14), new Vector2(Cell - 4f, 2f)), Pal.Nes(0x27), true);
                DrawRect(new Rect2(p + new Vector2(4, 46), new Vector2(Cell - 8f, 10)), Pal.Nes(0x27), true);
                DrawRect(new Rect2(p + new Vector2(4, 46), new Vector2(Cell - 8f, 1f)), Pal.Nes(0x00), true);
                break;
            case 'P':   // 汉白玉大理石：白板 + 灰缝 + 淡青石纹
                DrawRect(new Rect2(p, new Vector2(Cell, Cell)), Pal.Nes(0x30), true);
                DrawRect(new Rect2(p + new Vector2(0, Cell - 1f), new Vector2(Cell, 1f)), Pal.Nes(0x10), true);
                DrawRect(new Rect2(p + new Vector2(Cell - 1f, 0), new Vector2(1f, Cell)), Pal.Nes(0x10), true);
                if ((x * 7 + y * 3) % 11 == 0)
                    DrawRect(new Rect2(p + new Vector2(10, 24), new Vector2(16, 2)), Pal.Nes(0x2D), true);
                break;
            case 'K':   // 织金红毯（御道）：大红 + 金菱格边
                DrawRect(new Rect2(p, new Vector2(Cell, Cell)), Pal.Nes(0x16), true);
                DrawRect(new Rect2(p, new Vector2(4, Cell)), Pal.Nes(0x27), true);
                DrawRect(new Rect2(p + new Vector2(Cell - 4f, 0), new Vector2(4, Cell)), Pal.Nes(0x27), true);
                DrawRect(new Rect2(p + new Vector2(0, 6), new Vector2(Cell, 2f)), Pal.Nes(0x06), true);
                DrawRect(new Rect2(p + new Vector2(0, Cell - 8f), new Vector2(Cell, 2f)), Pal.Nes(0x06), true);
                DrawRect(new Rect2(p + new Vector2(24, 30), new Vector2(12, 2)), Pal.Nes(0x27), true);
                break;
            case 'S':   // 台阶：白阶石 + 踏步线 + 金沿
                DrawRect(new Rect2(p, new Vector2(Cell, Cell)), Pal.Nes(0x30), true);
                DrawRect(new Rect2(p, new Vector2(Cell, 4)), Pal.Nes(0x27), true);
                DrawRect(new Rect2(p + new Vector2(0, 22), new Vector2(Cell, 2f)), Pal.Nes(0x10), true);
                DrawRect(new Rect2(p + new Vector2(0, 44), new Vector2(Cell, 2f)), Pal.Nes(0x10), true);
                DrawRect(new Rect2(p + new Vector2(0, Cell - 4f), new Vector2(Cell, 4)), Pal.Nes(0x10), true);
                break;
            case 'G':   // 宫门：朱红双扇 + 金钉 + 门楣
                DrawRect(new Rect2(p, new Vector2(Cell, Cell)), Pal.Nes(0x16), true);
                DrawRect(new Rect2(p + new Vector2(4, 2), new Vector2(Cell - 8f, 10)), Pal.Nes(0x27), true);
                DrawRect(new Rect2(p + new Vector2(10, 14), new Vector2(17, 42)), Pal.Nes(0x26), true);
                DrawRect(new Rect2(p + new Vector2(33, 14), new Vector2(17, 42)), Pal.Nes(0x26), true);
                DrawRect(new Rect2(p + new Vector2(10, 14), new Vector2(17, 42)), Pal.Black, false, 2f);
                DrawRect(new Rect2(p + new Vector2(33, 14), new Vector2(17, 42)), Pal.Black, false, 2f);
                for (int r = 0; r < 3; r++)
                {
                    DrawRect(new Rect2(p + new Vector2(14, 22 + r * 12f), new Vector2(5, 5)), Pal.Nes(0x27), true);
                    DrawRect(new Rect2(p + new Vector2(21, 22 + r * 12f), new Vector2(5, 5)), Pal.Nes(0x27), true);
                    DrawRect(new Rect2(p + new Vector2(37, 22 + r * 12f), new Vector2(5, 5)), Pal.Nes(0x27), true);
                    DrawRect(new Rect2(p + new Vector2(44, 22 + r * 12f), new Vector2(5, 5)), Pal.Nes(0x27), true);
                }
                break;
            case 'T':
                DrawRect(new Rect2(p, new Vector2(Cell, Cell)), (x + y) % 2 == 0 ? Pal.Grass : Pal.GrassAlt, true);
                DrawRect(new Rect2(p + new Vector2(26, 36), new Vector2(8, 20)), Pal.Nes(0x06), true);
                DrawCircle(p + new Vector2(30, 28), 18, Pal.Forest);
                DrawCircle(p + new Vector2(30, 20), 12, Pal.Nes(0x1A));
                break;
            case '^':
                DrawRect(new Rect2(p, new Vector2(Cell, Cell)), Pal.Nes(0x00), true);
                DrawColoredPolygon(new[] { p + new Vector2(4, 56), p + new Vector2(30, 10), p + new Vector2(56, 56) }, Pal.Mountain);
                DrawColoredPolygon(new[] { p + new Vector2(20, 30), p + new Vector2(30, 10), p + new Vector2(40, 30) }, Pal.White);
                break;
            case '~':
                DrawRect(new Rect2(p, new Vector2(Cell, Cell)), Pal.Water, true);
                float w = Mathf.Sin(_anim * 2f + x * 0.7f + y) * 4f;
                DrawRect(new Rect2(p + new Vector2(8 + w, 22), new Vector2(20, 3)), Pal.Nes(0x21), true);
                DrawRect(new Rect2(p + new Vector2(28 - w, 44), new Vector2(16, 3)), Pal.Nes(0x21), true);
                break;
        }
    }
}