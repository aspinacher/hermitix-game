using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;

namespace Wanxiang.Core;

/// <summary>
/// 游戏规则配置（CL-30）：原散落于代码中的硬编码规则值（价格/节奏/上限/公式除数/开局设置）
/// 统一外置到 data/rules.json——行为值不变仅搬家；调整规则只动 JSON，不动代码。
///
/// 用法：Rules.Load()（Main._Ready 显式调；此后访问器懒加载自足）。
/// 缺省值与合法域校验见 <see cref="Validate"/>；rules.json 缺失/损坏 → Assets.Errors +
/// 内置缺省兜底（selftest「规则清单零违例」拦截），游戏仍可启动但语义显式降级。
/// </summary>
public static class Rules
{
    public static List<string> Errors { get; } = new();
    public static bool Loaded { get; private set; }

    private static RulesDef? _def;

    private static readonly JsonSerializerOptions Opt = new()
    { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip };

    /// <summary>规则数据契约（分区缺省值=CL-30 搬家前的代码字面量）。</summary>
    public sealed class RulesDef
    {
        public ViewportDef Viewport { get; set; } = new();
        public MapRuleDef Map { get; set; } = new();
        public CameraRuleDef Camera { get; set; } = new();
        public TextRuleDef Text { get; set; } = new();
        public TitleRuleDef Title { get; set; } = new();
        public CursorRuleDef Cursor { get; set; } = new();
        public ShopRuleDef Shop { get; set; } = new();
        public PartyRuleDef Party { get; set; } = new();
        public DefeatRuleDef Defeat { get; set; } = new();
        public ReviveRuleDef Revive { get; set; } = new();
        public BattleRuleDef Battle { get; set; } = new();
        public GrowthRuleDef Growth { get; set; } = new();
        public IntroRuleDef Intro { get; set; } = new();
        public NewGameRuleDef NewGame { get; set; } = new();
        /// <summary>CL-158 记录码界面布局（原 RecordCodeScene.cs 硬编码）。</summary>
        public RecordCodeRuleDef RecordCode { get; set; } = new();
        /// <summary>CL-158 UI 窗口默认几何与列表排版（原 UiStack.cs 硬编码）。</summary>
        public UiRuleDef Ui { get; set; } = new();
    }

    public sealed class ViewportDef { public int W { get; set; } = 1440; public int H { get; set; } = 900; }
    /// <summary>地图节奏与图元（CL-30 搬家 / CL-56 图元外置）。<para/>
    /// FigureCells=有名角色全身立绘占格高度倍率（CL-62-B2 改 2.0=FC 原作 16×16px=2×2 格比例；CL-56 期 1.25 为半幅）：
    /// 取 1.25 使身体实高≈1 格（脚踩格底、头探格顶 0.25 格）——原作地图人物「一格高」风貌，
    /// 御座/大殿立绘探入上方格亦成自然构图（Sprites.Figure 消费本键）。</summary>
    public sealed class MapRuleDef { public float MoveTime { get; set; } = 0.15f; public float FigureCells { get; set; } = 2.0f; }
    /// <summary>相机视野（CL-41）：地图 view.zoom 合法域=运行时 [ ] 调整域；步长/按住重复/提示时长驱动 MapScene。</summary>
    public sealed class CameraRuleDef
    {
        public float ZoomMin { get; set; } = 0.5f;
        public float ZoomMax { get; set; } = 4f;
        public float ZoomStep { get; set; } = 0.1f;
        public float ZoomRepeatSec { get; set; } = 0.15f;
        public float ZoomHintSec { get; set; } = 1.5f;
    }
    public sealed class TextRuleDef
    {
        public float CharsPerSecond { get; set; } = 42f;
        public float PageHold { get; set; } = 1.1f;
        /// <summary>「快/中/慢」三档速度倍率（记录码界面 SpeedIndex 下标）。</summary>
        public List<float> SpeedScale { get; set; } = new() { 0.5f, 1f, 1.8f };
        /// <summary>序章版式（CL-42-R6）：插图带/文字框几何外置；改版式只动 JSON。</summary>
        public IntroRuleDef Intro { get; set; } = new();
    }

    /// <summary>序章文字框几何（CL-42-R6）：FC 实证 768×720 屏 x≈153-614 / y≈441-662 等比放大到 1440×900）。</summary>
    public sealed class IntroBoxDef
    {
        public float X { get; set; } = 287f;
        public float Y { get; set; } = 551f;
        public float W { get; set; } = 864f;
        public float H { get; set; } = 277f;
    }
    /// <summary>▼ 续页标记：框内右下偏移（负值）与闪烁半周期（CL-42-R6 外置）。</summary>
    public sealed class IntroMarkerDef
    {
        public float Dx { get; set; } = -60f;
        public float Dy { get; set; } = -28f;
        public float FlashMs { get; set; } = 400f;
        public float Size { get; set; } = 34f;
    }
    /// <summary>
    /// 序章版式（CL-42-R6，用户 2026-12-05 报障「文字框与插图重合 + 换行别扭」重构）：
    /// 插图带居中置于顶部 [IllusTop,IllusBottom]，与底部文字框恒不重叠；
    /// 文本块按字体度量垂直居中（RecordCodeScene.BoxListBaseline 同公式），
    /// 首行缩进一格=代码按全角槽宽实测（ROM 实证「每页至三行，首行缩进一格」）。
    /// </summary>
    public sealed class IntroRuleDef
    {
        public float IllusTop { get; set; } = 40f;
        public float IllusBottom { get; set; } = 520f;
        public float IllusMaxW { get; set; } = 1344f;
        public float PadX { get; set; } = 40f;
        public IntroBoxDef Box { get; set; } = new();
        public float LinePitch { get; set; } = 64f;
        public float FontSize { get; set; } = 40f;
        public IntroMarkerDef Marker { get; set; } = new();

        /// <summary>CL-144 序章页数与插图分组（原先硬编码在 IntroSequence.IllusFor 与 i<=21）。</summary>
        public int PageCount { get; set; } = 21;
        public List<IntroIllusGroup> IllusGroups { get; set; } = new();

        /// <summary>按 1 基页号查插图序号；无匹配返回 0（不画插图）。</summary>
        public int IllusFor(int page)
        {
            foreach (var g in IllusGroups)
                if (page >= g.PageFrom && page <= g.PageTo) return g.Illus;
            return 0;
        }
    }

    public sealed class IntroIllusGroup
    {
        public int PageFrom { get; set; }
        public int PageTo { get; set; }
        public int Illus { get; set; }
    }
    public sealed class TitleRuleDef
    {
        public float LogoCycle { get; set; } = 1.2f;
        public float PushCycle { get; set; } = 0.8f;
        public TitleLayoutDef Layout { get; set; } = new();
    }
    /// <summary>标题 logo 版式（CL-47 三方案）：1=两行式 / 2=错落同行 / 3=分色同行；参数外置 rules.json title.layout。</summary>
    public sealed class TitleLayoutDef
    {
        public int Scheme { get; set; } = 1;
        public TitleSwordDef Sword { get; set; } = new();
        public TitleTwoLineDef S1 { get; set; } = new();
        public TitleSameLineDef S2 { get; set; } = new();
        public TitleSameLineDef S3 { get; set; } = new();
    }
    /// <summary>横置宝剑（CL-48，横置替代原笔触横线）：length=剑长 px（贴图长轴，粗细按 64:192 等比），cycle=摆动周期秒。<para/>
    /// CL-42-R4：HoldSec=横置静止时长（秒）、SpinSec=旋转一周时长（秒）——静止位姿=水平横置、位置恒不动，
    /// 静止结束后绕自身中心匀速旋转一周回到横置（用户指令「横着不动 然后剑旋转」；替代 CL-51 往复摆动）。</summary>
    public sealed class TitleSwordDef { public float Length { get; set; } = 240f; public float HoldSec { get; set; } = 2f; public float SpinSec { get; set; } = 2f; }
    /// <summary>方案 1 两行式：主名上行呼吸 + 「万象书」下行静态（ink=NES 码）。</summary>
    public sealed class TitleTwoLineDef
    {
        public int MainSize { get; set; } = 120;
        public int MainBaseline { get; set; } = 268;
        public int SubSize { get; set; } = 76;
        public int SubBaseline { get; set; } = 388;
        public int SwordTop { get; set; } = 520;
        public int SubInk { get; set; } = 0x30;
    }
    /// <summary>方案 2/3 同行分段：副组降位 drop、可配字号；SubInk 非空=固定色（NES 码），空=跟随主名呼吸。</summary>
    public sealed class TitleSameLineDef
    {
        public int SegASize { get; set; } = 132;
        public int SegABaseline { get; set; } = 268;
        public int SegBSize { get; set; } = 96;
        public int SegBDrop { get; set; } = 28;
        public int SwordTop { get; set; } = 410;
        public int? SubInk { get; set; } = null;
    }
    public sealed class CursorRuleDef { public float BlinkHalfPeriod { get; set; } = 16f / 60f; }
    public sealed class ShopRuleDef { public int InnPrice { get; set; } = 10; public int TrainingPrice { get; set; } = 100; }
    public sealed class PartyRuleDef
    {
        public int MoveMax { get; set; } = 7;
        public int BattleMax { get; set; } = 5;
        /// <summary>CL-146 存档缺员兜底：编队为空时按此顺序补入（原硬编码在 GameState.Load）。</summary>
        public List<string> FallbackIds { get; set; } = new() { "liuBei", "guanYu", "zhangFei" };
    }
    public sealed class DefeatRuleDef { public int GoldDivisor { get; set; } = 2; public string FallbackMap { get; set; } = "world1"; }
    public sealed class ReviveRuleDef { public int HpDivisor { get; set; } = 2; }
    /// <summary>CL-158 战斗界面布局（说明书 p19）：原 BattleScene.cs private const 全量外置。
    /// 单位 px，基准=viewport 1440×900；改布局只动 rules.json battle.layout。</summary>
    public sealed class BattleLayoutDef
    {
        public float ListRowH { get; set; } = 62f;
        public float ListTop { get; set; } = 96f;
        public float AllyX { get; set; } = 210f;
        public float AllyBarX { get; set; } = 250f;
        public float AllyIconX { get; set; } = 470f;
        public float EnemyIconX { get; set; } = 600f;
        public float EnemyBarX { get; set; } = 660f;
        public float EnemyX { get; set; } = 1000f;
        public float ListIconSize { get; set; } = 52f;
        public float ListBarW { get; set; } = 190f;
        public float ListBarH { get; set; } = 16f;
        public float FaceX { get; set; } = 96f;
        public float FaceY { get; set; } = 470f;
        public float FaceSize { get; set; } = 190f;
        public float FaceSizeBig { get; set; } = 140f;
        public float CmdX { get; set; } = 330f;
        public float CmdY { get; set; } = 452f;
        public float CmdW { get; set; } = 1010f;
        public float CmdH { get; set; } = 236f;
        public float MenuX { get; set; } = 790f;
        public float MenuY { get; set; } = 380f;
        public float MenuW { get; set; } = 560f;
        public float MenuH { get; set; } = 376f;
        public float MsgX { get; set; } = 64f;
        public float MsgY { get; set; } = 722f;
        public float MsgW { get; set; } = 1312f;
        public float MsgH { get; set; } = 150f;
        public float GroundY { get; set; } = 706f;
        public float NameSize { get; set; } = 30f;
        public float HpSize { get; set; } = 26f;
        public float MarkerSize { get; set; } = 26f;
        public float CursorSize { get; set; } = 22f;
        public float IconYOffset { get; set; } = -6f;
        public float HpYOffset { get; set; } = 26f;
        public float BarYOffset { get; set; } = 34f;
        public float MarkerYOffset { get; set; } = -40f;
        public float CursorBob { get; set; } = 3f;
        public float CursorSpeed { get; set; } = 6f;
    }

    /// <summary>CL-158 战场单位（DrawBattler）偏移/尺寸：c=脚下中心点；我军 vs 敌军两套值。</summary>
    public sealed class BattleStandbyDef
    {
        public float PlayerIconDx { get; set; } = -60f;
        public float PlayerIconDy { get; set; } = -74f;
        public float PlayerIconSize { get; set; } = 120f;
        public float EnemyIconDx { get; set; } = -70f;
        public float EnemyIconDy { get; set; } = -70f;
        public float EnemyIconSize { get; set; } = 140f;
        public float PlayerNameDy { get; set; } = 74f;
        public float EnemyNameDy { get; set; } = 84f;
        public float PlayerHpBarDy { get; set; } = 84f;
        public float EnemyHpBarDy { get; set; } = 94f;
        public float BarW { get; set; } = 120f;
        public float PlayerHpTextDy { get; set; } = 100f;
        public float EnemyHpTextDy { get; set; } = 110f;
        public float MpBarDy { get; set; } = 124f;
        public float PlayerCursorDy { get; set; } = -128f;
        public float EnemyCursorDy { get; set; } = -152f;
        public float NameSize { get; set; } = 22f;
        public float DeadMarkSize { get; set; } = 30f;
        public float HpMeasureSize { get; set; } = 16f;
        public float HpTextSize { get; set; } = 18f;
    }

    /// <summary>CL-158 战斗规则：
    /// <see cref="TerrainBg"/> 地形背景瓦片（说明书 p19「戦闘地形背景」，地形语义→ROM 直搬瓦片路径）；
    /// <see cref="TerrainTileSize"/> 背景瓦片边长 px。<para/>
    /// 旧代码把这三项（路径+边长）硬编码在 BattleScene.DrawTerrain，且用的是素材搬迁前旧路径，
    /// 导致地形背景根本不渲染——CL-158 一并外置。</summary>
    public sealed class BattleRuleDef
    {
        public int DefendDamageDivisor { get; set; } = 2;
        /// <summary>地形语义 → 背景瓦片路径（assets/tiles/fc/*.png）。</summary>
        public Dictionary<string, string> TerrainBg { get; set; } = new()
        {
            ["water"] = "assets/tiles/fc/fcTile_CE_g1.png",
            ["mountain"] = "assets/tiles/fc/fcTile_80_g0.png",
            ["forest"] = "assets/tiles/fc/fcTile_88_g2.png",
            ["plain"] = "assets/tiles/fc/fcTile_CD_g1.png",
        };
        public int TerrainTileSize { get; set; } = 60;
        /// <summary>战斗界面布局（说明书 p19）：位置/尺寸/字号全量外置。</summary>
        public BattleLayoutDef Layout { get; set; } = new();
        /// <summary>CL-158 战场单位（立绘/名牌/兵力条）偏移尺寸。</summary>
        public BattleStandbyDef Standby { get; set; } = new();
    }
    /// <summary>CL-158 UI 窗口默认几何与列表排版（rules.json ui）。</summary>
    public sealed class UiRuleDef
    {
        public float MenuDefaultX { get; set; } = 440f;
        public float MenuDefaultY { get; set; } = 220f;
        public float MenuDefaultW { get; set; } = 560f;
        public float MenuRowH { get; set; } = 56f;
        public float MenuItemH { get; set; } = 64f;
        public float MenuHeaderH { get; set; } = 100f;
        public float MsgDefaultX { get; set; } = 107f;
        public float MsgDefaultY { get; set; } = 551f;
        public float MsgDefaultW { get; set; } = 1328f;
        public float MsgDefaultH { get; set; } = 278f;
        /// <summary>CL-164 消息框文字几何（与 text.intro 同口径）：左边距/字号/行距/续页标记偏移。
        /// 逐字机必须左对齐固定起点——居中式排版会随字数增加左右移动（用户报障「文字漂移」）。</summary>
        public float MsgTopPad { get; set; } = 18f;
        public float MsgPadX { get; set; } = 24f;
        public float MsgFontSize { get; set; } = 48f;
        public float MsgLinePitch { get; set; } = 76f;
        public float MsgMoreDx { get; set; } = -60f;
        public float MsgMoreDy { get; set; } = -26f;
        public float MenuTitleDy { get; set; } = 4f;
        public float MenuTitleDx { get; set; } = 18f;
        public float MenuTitleSize { get; set; } = 24f;
        public float ListTopY { get; set; } = 74f;
        public float ListRowH { get; set; } = 56f;
        public float ListMarkX { get; set; } = 28f;
        public float ListTextX { get; set; } = 76f;
        public float ListTextSize { get; set; } = 30f;
        public float ListRightPad { get; set; } = 120f;
    }

    /// <summary>CL-158 记录码「登记哪个记录」+ 槽位框布局。</summary>
    public sealed class RecordSlotSelectDef
    {
        public float BoxX { get; set; } = 600f;
        public float BoxY { get; set; } = 170f;
        public float BoxW { get; set; } = 240f;
        public float BoxH { get; set; } = 150f;
        public float ItemDx { get; set; } = 28f;
        public float RowH { get; set; } = 56f;
        public float ItemSize { get; set; } = 34f;
        public float AskBoxY { get; set; } = 520f;
        public float AskBoxH { get; set; } = 96f;
        public float AskSize { get; set; } = 40f;
        public float AskPadX { get; set; } = 40f;
    }
    /// <summary>CL-158 记录码录入阶梯网格布局。</summary>
    public sealed class RecordCodeEntryDef
    {
        public float PromptY { get; set; } = 120f;
        public float PromptSize { get; set; } = 40f;
        public float CellW { get; set; } = 54f;
        public float OriginY { get; set; } = 180f;
        public float CellH { get; set; } = 70f;
        public float UnderlineDy { get; set; } = 64f;
        public float UnderlineInset { get; set; } = 6f;
        public float UnderlineThickness { get; set; } = 4f;
        public float CodeSize { get; set; } = 44f;
        public float GridX { get; set; } = 330f;
        public float GridY { get; set; } = 320f;
        public float GridCellW { get; set; } = 60f;
        public float GridCellH { get; set; } = 30f;
        public float GridTextSize { get; set; } = 24f;
    }
    /// <summary>CL-158 记录管理菜单布局。</summary>
    public sealed class RecordMenuDef
    {
        public float BoxX { get; set; } = 560f;
        public float BoxY { get; set; } = 210f;
        public float BoxW { get; set; } = 320f;
        public float BoxH { get; set; } = 330f;
        public float ItemDx { get; set; } = 30f;
        public float RowH { get; set; } = 70f;
        public float ItemSize { get; set; } = 36f;
        public float NoteDy { get; set; } = 44f;
        public float NoteSize { get; set; } = 26f;
        public float NoteRightMargin { get; set; } = 24f;
    }
    /// <summary>CL-158 「从哪个记录开始」+ 槽位框布局。</summary>
    public sealed class RecordWhichStartDef
    {
        public float AskY { get; set; } = 260f;
        public float AskSize { get; set; } = 40f;
        public float BoxX { get; set; } = 360f;
        public float BoxY { get; set; } = 360f;
        public float BoxW { get; set; } = 500f;
        public float BoxH { get; set; } = 76f;
        public float ItemDx { get; set; } = 20f;
        public float ItemSize { get; set; } = 32f;
    }
    /// <summary>CL-158 记录码速度选择布局。</summary>
    public sealed class RecordSpeedDef
    {
        public float BoxX { get; set; } = 960f;
        public float BoxY { get; set; } = 330f;
        public float BoxW { get; set; } = 140f;
        public float BoxH { get; set; } = 190f;
        public float ItemDx { get; set; } = 20f;
        public float RowH { get; set; } = 52f;
        public float ItemSize { get; set; } = 32f;
    }
    /// <summary>CL-158 记录码界面布局总成（rules.json recordCode）。</summary>
    public sealed class RecordCodeRuleDef
    {
        public RecordSlotSelectDef SlotSelect { get; set; } = new();
        public RecordCodeEntryDef CodeEntry { get; set; } = new();
        public RecordMenuDef Menu { get; set; } = new();
        public RecordWhichStartDef WhichStart { get; set; } = new();
        public RecordSpeedDef Speed { get; set; } = new();
    }
    /// <summary>成长公式系数（CL-30；数值原创，正本导入后回验——值不动仅搬家）。</summary>
    public sealed class GrowthRuleDef
    {
        public int HpBase { get; set; } = 16;
        public int HpPerLv { get; set; } = 10;
        public int HpPerStr { get; set; } = 3;
        public int MpBase { get; set; } = 4;
        public int MpPerLv { get; set; } = 2;
        public int MpPerInt { get; set; } = 2;
        public int LvUpHp { get; set; } = 10;
        public int StatPerLvDivisor { get; set; } = 2;
        /// <summary>CL-146 等级上限（原硬编码在 BattleScene 结算）。</summary>
        public int LevelCap { get; set; } = 50;
    }
    public sealed class NewGameRuleDef
    {
        public string ChapterId { get; set; } = "ch1";
        public int Gold { get; set; } = 100;
        public List<string> PartyIds { get; set; } = new() { "liuBei" };
        public Dictionary<string, int> Bag { get; set; } = new() { ["chiXinDan"] = 3 };
        public List<string> Tactics { get; set; } = new() { "lianHuo" };
        public string FallbackMap { get; set; } = "xuzhou_palace";
    }

    /// <summary>显式加载（Main._Ready 调，Assets.Load 之后）；幂等。</summary>
    public static void Load()
    {
        if (Loaded) return;
        Errors.Clear();
        _def = null;
        try
        {
            string file = Assets.Path("rules");   // CL-53：res:// 直读（Io 层）
            if (!Io.FileExists(file))
            {
                Errors.Add("规则表缺失: data/rules.json（内置缺省兜底；请落盘后复跑）");
                return;
            }
            var def = JsonSerializer.Deserialize<RulesDef>(Io.ReadAllText(file), Opt);
            if (def == null) { Errors.Add("rules.json 解析为空"); return; }
            Validate(def);
            _def = def;
        }
        catch (Exception ex) { Errors.Add("规则表解析失败: " + ex.Message); }
        Loaded = true;   // 一次加载尝试即完成（幂等契约；此前漏置该标志=每次访问器调用都重读盘重校验）
    }

    private static void EnsureLoaded() { if (!Loaded) Load(); }

    private static RulesDef Def()
    {
        EnsureLoaded();
        return _def ?? new RulesDef();   // 缺省兜底（缺失路径已在 Errors 显式记录）
    }

    /// <summary>规则合法域校验（CL-30）：节奏/上限/除数/价格不得非正；倍率档与开局清单非空。</summary>
    private static void Validate(RulesDef r)
    {
        if (r.Viewport.W <= 0 || r.Viewport.H <= 0) Errors.Add("规则 viewport 非正");
        if (r.Map.MoveTime <= 0) Errors.Add("规则 map.moveTime ≤0");
        if (r.Map.FigureCells <= 0) Errors.Add("规则 map.figureCells ≤0");
        if (r.Camera.ZoomMin <= 0 || r.Camera.ZoomMax <= 0 || r.Camera.ZoomMin >= r.Camera.ZoomMax) Errors.Add("规则 camera.zoom 域非法（min 须 >0 且 < max）");
        if (r.Camera.ZoomStep <= 0) Errors.Add("规则 camera.zoomStep ≤0");
        if (r.Camera.ZoomRepeatSec <= 0) Errors.Add("规则 camera.zoomRepeatSec ≤0");
        if (r.Camera.ZoomHintSec < 0) Errors.Add("规则 camera.zoomHintSec <0");
        if (r.Text.CharsPerSecond <= 0) Errors.Add("规则 text.charsPerSecond ≤0");
        if (r.Text.PageHold < 0) Errors.Add("规则 text.pageHold <0");
        if (r.Text.SpeedScale.Count == 0 || r.Text.SpeedScale.Exists(s => s <= 0)) Errors.Add("规则 text.speedScale 非法");
        var it = r.Text.Intro;
        if (it.IllusTop < 0 || it.IllusBottom <= it.IllusTop) Errors.Add("规则 text.intro 插图带非法（top≥0 且 bottom>top）");
        if (it.IllusBottom > it.Box.Y) Errors.Add("规则 text.intro 插图带底越过文字框顶（CL-42-R6：插图与文字框必须恒不重叠）");
        if (it.IllusMaxW <= 0 || it.IllusMaxW > r.Viewport.W) Errors.Add("规则 text.intro.illusMaxW 非法");
        if (it.Box.X < 0 || it.Box.Y < 0 || it.Box.X + it.Box.W > r.Viewport.W || it.Box.Y + it.Box.H > r.Viewport.H) Errors.Add("规则 text.intro.box 越界");
        if (it.LinePitch <= 0 || it.FontSize <= 0 || it.PadX < 0) Errors.Add("规则 text.intro 行距/字号/padX 非法");
        if (it.Marker.Dx >= 0 || it.Marker.Dy >= 0 || it.Marker.FlashMs <= 0 || it.Marker.Size <= 0) Errors.Add("规则 text.intro.marker 非法（dx/dy 须为框内负偏移）");
        if (r.Title.LogoCycle <= 0 || r.Title.PushCycle <= 0) Errors.Add("规则 title 周期 ≤0");
        ValidateTitleLayout(r.Title.Layout, r.Viewport.H);
        if (r.Cursor.BlinkHalfPeriod <= 0) Errors.Add("规则 cursor.blinkHalfPeriod ≤0");
        if (r.Shop.InnPrice < 0 || r.Shop.TrainingPrice < 0) Errors.Add("规则 shop 价格负值");
        if (r.Party.MoveMax < 1 || r.Party.BattleMax < 1) Errors.Add("规则 party 上限 <1");
        if (r.Party.BattleMax > r.Party.MoveMax) Errors.Add("规则 party.battleMax > moveMax（M4：战斗先头 ≤ 移动队）");
        if (r.Defeat.GoldDivisor < 1) Errors.Add("规则 defeat.goldDivisor <1");
        if (string.IsNullOrEmpty(r.Defeat.FallbackMap)) Errors.Add("规则 defeat.fallbackMap 空");
        if (r.Revive.HpDivisor < 1) Errors.Add("规则 revive.hpDivisor <1");
        if (r.Battle.DefendDamageDivisor < 1) Errors.Add("规则 battle.defendDamageDivisor <1");
        if (r.Growth.HpBase < 0 || r.Growth.HpPerLv < 0 || r.Growth.HpPerStr < 0) Errors.Add("规则 growth HP 系数负值");
        if (r.Growth.MpBase < 0 || r.Growth.MpPerLv < 0 || r.Growth.MpPerInt < 0) Errors.Add("规则 growth MP 系数负值");
        if (r.Growth.LvUpHp < 0) Errors.Add("规则 growth.lvUpHp <0");
        if (r.Growth.StatPerLvDivisor < 1) Errors.Add("规则 growth.statPerLvDivisor <1");
        if (r.NewGame.Gold < 0) Errors.Add("规则 newGame.gold 负值");
        if (r.NewGame.PartyIds.Count == 0) Errors.Add("规则 newGame.partyIds 空");
        if (string.IsNullOrEmpty(r.NewGame.ChapterId)) Errors.Add("规则 newGame.chapterId 空");
        if (string.IsNullOrEmpty(r.NewGame.FallbackMap)) Errors.Add("规则 newGame.fallbackMap 空");
    }

    /// <summary>标题版式合法域（CL-47/48）：scheme 限 1..3；字号/基线/剑位非负且基线不越视口；NES 色码限 0..63；剑长/周期为正。</summary>
    /// 注意：入参直取 def 内视口高（禁走 ViewportH 访问器——Validate 期间 _def 未就绪，会经 Def() 递归回 Load）。
    private static void ValidateTitleLayout(TitleLayoutDef t, int viewportH)
    {
        if (t.Scheme is < 1 or > 3) { Errors.Add("规则 title.layout.scheme 须为 1..3"); return; }
        if (t.Sword.Length <= 0) Errors.Add("规则 title.layout.sword 剑长 ≤0");
        if (t.Sword.HoldSec < 0 || t.Sword.SpinSec <= 0) Errors.Add("规则 title.layout.sword holdSec/spinSec 非法（hold≥0 且 spin>0）");
        if (t.S1.MainSize <= 0 || t.S1.SubSize <= 0) Errors.Add("规则 title.layout.s1 字号 ≤0");
        if (t.S1.MainBaseline < 0 || t.S1.MainBaseline > viewportH) Errors.Add("规则 title.layout.s1.mainBaseline 越界");
        if (t.S1.SubBaseline < 0 || t.S1.SubBaseline > viewportH) Errors.Add("规则 title.layout.s1.subBaseline 越界");
        if (t.S1.SwordTop < 0 || t.S1.SwordTop > viewportH) Errors.Add("规则 title.layout.s1.swordTop 越界");
        if (t.S1.SubInk is < 0 or > 63) Errors.Add("规则 title.layout.s1.subInk 超 NES 色码域 0..63");
        foreach (var (name, s) in new[] { ("s2", t.S2), ("s3", t.S3) })
        {
            if (s.SegASize <= 0 || s.SegBSize <= 0) Errors.Add($"规则 title.layout.{name} 字号 ≤0");
            if (s.SegABaseline < 0 || s.SegABaseline > viewportH) Errors.Add($"规则 title.layout.{name}.segABaseline 越界");
            if (s.SegBDrop < 0 || s.SegABaseline + s.SegBDrop > viewportH) Errors.Add($"规则 title.layout.{name}.segBDrop 越界");
            if (s.SwordTop < 0 || s.SwordTop > viewportH) Errors.Add($"规则 title.layout.{name}.swordTop 越界");
            if (s.SubInk.HasValue && s.SubInk.Value is < 0 or > 63) Errors.Add($"规则 title.layout.{name}.subInk 超 NES 色码域 0..63");
        }
    }

    // ===== 访问器（值语义直读；缺省兜底已在 Def()）=====

    public static int ViewportW => Def().Viewport.W;
    public static int ViewportH => Def().Viewport.H;
    public static float MoveTime => Def().Map.MoveTime;
    public static float FigureCells => Def().Map.FigureCells;
        public static float CameraZoomMin => Def().Camera.ZoomMin;
        public static float CameraZoomMax => Def().Camera.ZoomMax;
        public static float CameraZoomStep => Def().Camera.ZoomStep;
        public static float CameraZoomRepeatSec => Def().Camera.ZoomRepeatSec;
        public static float CameraZoomHintSec => Def().Camera.ZoomHintSec;
    public static float CharsPerSecond => Def().Text.CharsPerSecond;
    public static float PageHold => Def().Text.PageHold;
    public static List<float> SpeedScale => Def().Text.SpeedScale;
    public static IntroRuleDef Intro => Def().Text.Intro;
    public static float LogoCycle => Def().Title.LogoCycle;
    public static float PushCycle => Def().Title.PushCycle;
    public static TitleLayoutDef TitleLayout => Def().Title.Layout;
    public static float BlinkHalfPeriod => Def().Cursor.BlinkHalfPeriod;
    public static int InnPrice => Def().Shop.InnPrice;
    public static int TrainingPrice => Def().Shop.TrainingPrice;
    public static int PartyMoveMax => Def().Party.MoveMax;
    public static int PartyBattleMax => Def().Party.BattleMax;
    public static IReadOnlyList<string> PartyFallbackIds => Def().Party.FallbackIds;
    public static int DefeatGoldDivisor => Def().Defeat.GoldDivisor;
    public static string DefeatFallbackMap => Def().Defeat.FallbackMap;
    public static int ReviveHpDivisor => Def().Revive.HpDivisor;
    public static int DefendDamageDivisor => Def().Battle.DefendDamageDivisor;
    /// <summary>CL-158 战斗规则全量访问（地形背景/布局等）；Sub-config 形态同 Rules.Camera/Text 的用法。</summary>
    public static BattleRuleDef Battle => Def().Battle;
    /// <summary>CL-158 战斗界面布局（说明书 p19）。</summary>
    public static BattleLayoutDef BattleLayout => Def().Battle.Layout;
    public static int GrowthHpBase => Def().Growth.HpBase;
    public static int LevelCap => Def().Growth.LevelCap;
    public static int GrowthHpPerLv => Def().Growth.HpPerLv;
    public static int GrowthHpPerStr => Def().Growth.HpPerStr;
    public static int GrowthMpBase => Def().Growth.MpBase;
    public static int GrowthMpPerLv => Def().Growth.MpPerLv;
    public static int GrowthMpPerInt => Def().Growth.MpPerInt;
    public static int GrowthLvUpHp => Def().Growth.LvUpHp;
    public static int GrowthStatPerLvDivisor => Def().Growth.StatPerLvDivisor;
    public static string NewGameChapterId => Def().NewGame.ChapterId;
    public static int NewGameGold => Def().NewGame.Gold;
    public static List<string> NewGamePartyIds => Def().NewGame.PartyIds;
    public static Dictionary<string, int> NewGameBag => Def().NewGame.Bag;
    public static List<string> NewGameTactics => Def().NewGame.Tactics;
    public static string NewGameFallbackMap => Def().NewGame.FallbackMap;
    /// <summary>CL-158 记录码界面布局。</summary>
    public static RecordCodeRuleDef RecordCode => Def().RecordCode;
    /// <summary>CL-158 UI 窗口默认几何与列表排版。</summary>
    public static UiRuleDef Ui => Def().Ui;
    public static int IntroPageCount => Def().Intro.PageCount;
    public static int IntroIllusFor(int page) => Def().Intro.IllusFor(page);
}