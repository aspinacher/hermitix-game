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
        public NewGameRuleDef NewGame { get; set; } = new();
    }

    public sealed class ViewportDef { public int W { get; set; } = 1440; public int H { get; set; } = 900; }
    public sealed class MapRuleDef { public float MoveTime { get; set; } = 0.15f; }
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
    }
    public sealed class TitleRuleDef { public float LogoCycle { get; set; } = 1.2f; public float PushCycle { get; set; } = 0.8f; }
    public sealed class CursorRuleDef { public float BlinkHalfPeriod { get; set; } = 16f / 60f; }
    public sealed class ShopRuleDef { public int InnPrice { get; set; } = 10; public int TrainingPrice { get; set; } = 100; }
    public sealed class PartyRuleDef { public int MoveMax { get; set; } = 7; public int BattleMax { get; set; } = 5; }
    public sealed class DefeatRuleDef { public int GoldDivisor { get; set; } = 2; public string FallbackMap { get; set; } = "world1"; }
    public sealed class ReviveRuleDef { public int HpDivisor { get; set; } = 2; }
    public sealed class BattleRuleDef { public int DefendDamageDivisor { get; set; } = 2; }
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
            string file = ProjectSettings.GlobalizePath(Assets.Path("rules"));
            if (!File.Exists(file))
            {
                Errors.Add("规则表缺失: data/rules.json（内置缺省兜底；请落盘后复跑）");
                return;
            }
            var def = JsonSerializer.Deserialize<RulesDef>(File.ReadAllText(file), Opt);
            if (def == null) { Errors.Add("rules.json 解析为空"); return; }
            Validate(def);
            _def = def;
        }
        catch (Exception ex) { Errors.Add("规则表解析失败: " + ex.Message); }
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
        if (r.Camera.ZoomMin <= 0 || r.Camera.ZoomMax <= 0 || r.Camera.ZoomMin >= r.Camera.ZoomMax) Errors.Add("规则 camera.zoom 域非法（min 须 >0 且 < max）");
        if (r.Camera.ZoomStep <= 0) Errors.Add("规则 camera.zoomStep ≤0");
        if (r.Camera.ZoomRepeatSec <= 0) Errors.Add("规则 camera.zoomRepeatSec ≤0");
        if (r.Camera.ZoomHintSec < 0) Errors.Add("规则 camera.zoomHintSec <0");
        if (r.Text.CharsPerSecond <= 0) Errors.Add("规则 text.charsPerSecond ≤0");
        if (r.Text.PageHold < 0) Errors.Add("规则 text.pageHold <0");
        if (r.Text.SpeedScale.Count == 0 || r.Text.SpeedScale.Exists(s => s <= 0)) Errors.Add("规则 text.speedScale 非法");
        if (r.Title.LogoCycle <= 0 || r.Title.PushCycle <= 0) Errors.Add("规则 title 周期 ≤0");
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

    // ===== 访问器（值语义直读；缺省兜底已在 Def()）=====

    public static int ViewportW => Def().Viewport.W;
    public static int ViewportH => Def().Viewport.H;
    public static float MoveTime => Def().Map.MoveTime;
        public static float CameraZoomMin => Def().Camera.ZoomMin;
        public static float CameraZoomMax => Def().Camera.ZoomMax;
        public static float CameraZoomStep => Def().Camera.ZoomStep;
        public static float CameraZoomRepeatSec => Def().Camera.ZoomRepeatSec;
        public static float CameraZoomHintSec => Def().Camera.ZoomHintSec;
    public static float CharsPerSecond => Def().Text.CharsPerSecond;
    public static float PageHold => Def().Text.PageHold;
    public static List<float> SpeedScale => Def().Text.SpeedScale;
    public static float LogoCycle => Def().Title.LogoCycle;
    public static float PushCycle => Def().Title.PushCycle;
    public static float BlinkHalfPeriod => Def().Cursor.BlinkHalfPeriod;
    public static int InnPrice => Def().Shop.InnPrice;
    public static int TrainingPrice => Def().Shop.TrainingPrice;
    public static int PartyMoveMax => Def().Party.MoveMax;
    public static int PartyBattleMax => Def().Party.BattleMax;
    public static int DefeatGoldDivisor => Def().Defeat.GoldDivisor;
    public static string DefeatFallbackMap => Def().Defeat.FallbackMap;
    public static int ReviveHpDivisor => Def().Revive.HpDivisor;
    public static int DefendDamageDivisor => Def().Battle.DefendDamageDivisor;
    public static int GrowthHpBase => Def().Growth.HpBase;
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
}