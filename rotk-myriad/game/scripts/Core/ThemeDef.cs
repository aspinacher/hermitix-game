using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tstd.Core;

// ===== worldthemes.json 的反序列化目标（DTO）=====
// 与 data/worldthemes.json 一一对应。JSON 键为 snake_case / camelCase 混排，
// 故每个属性显式标注 [JsonPropertyName]（不依赖命名策略，避免与 Data.cs 的加载选项耦合）。
// 可空性：JSON 允许显式 null（如 tint / realm_entrance）与缺项，故嵌套对象与集合一律可空，
// 由 WorldTheme 装载期兜底成空值，避免运行期 NRE。
//
// RuleModifierDef.Value 的类型选择：用 JsonElement（而非 double? + bool? 双字段）——
//   1) 数字与布尔同处一个字段，反序列化零歧义，不需要自定义 JsonConverter；
//   2) 保留原始 JSON 值种类，RuleEngine 侧可据 op 判定该取 GetDouble() 还是 GetBoolean()；
//   3) 能表达"第三种值"（字符串/缺失），便于在装载期报错而不是静默取默认值。
//   代价是取值处需要显式判 ValueKind——这正是规则值本就该被校验的地方。

/// 单个周目的世界主题定义（JSON 一条 = 一个周目）。
public class ThemeDef
{
    [JsonPropertyName("cycle")] public int Cycle { get; set; }
    [JsonPropertyName("tag")] public string Tag { get; set; } = "";
    [JsonPropertyName("theme")] public string Theme { get; set; } = "";
    [JsonPropertyName("form")] public string Form { get; set; } = "";
    [JsonPropertyName("realm")] public string Realm { get; set; } = "";
    [JsonPropertyName("intro")] public string Intro { get; set; } = "";
    [JsonPropertyName("envStyle")] public WorldEnvStyleDef? EnvStyle { get; set; }
    [JsonPropertyName("artStyle")] public WorldArtStyleDef? ArtStyle { get; set; }
    [JsonPropertyName("enemySkin")] public WorldEnemySkinDef? EnemySkin { get; set; }
    [JsonPropertyName("pact_pack")] public string PactPack { get; set; } = "";
    [JsonPropertyName("realm_entrance")] public string? RealmEntrance { get; set; }
    [JsonPropertyName("scenario_dungeon")] public string? ScenarioDungeon { get; set; }
    [JsonPropertyName("artifact_ids")] public List<string>? ArtifactIds { get; set; }
    [JsonPropertyName("heavens")] public List<int>? Heavens { get; set; }
    [JsonPropertyName("flag_hooks")] public List<string>? FlagHooks { get; set; }
    [JsonPropertyName("rule_modifiers")] public List<RuleModifierDef>? RuleModifiers { get; set; }
    [JsonPropertyName("annotation_profile")] public AnnotationProfileDef? AnnotationProfile { get; set; }
    [JsonPropertyName("heaven_variant")] public string? HeavenVariant { get; set; }
}

/// 场景风格定义（JSON 侧的参数层；与 EnvStyles.cs 的 EnvStyleDef 是两套东西，不要混用）。
public class WorldEnvStyleDef
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("ambient")] public string Ambient { get; set; } = "";
    [JsonPropertyName("tint")] public string? Tint { get; set; }
    [JsonPropertyName("light")] public WorldLightDef? Light { get; set; }
    [JsonPropertyName("tileVariants")] public WorldTileVariantsDef? TileVariants { get; set; }
}

/// 光照参数（dir 仅 cycle1 提供）。
public class WorldLightDef
{
    [JsonPropertyName("dir")] public List<double>? Dir { get; set; }
    [JsonPropertyName("ambient")] public double Ambient { get; set; }
    [JsonPropertyName("fog")] public double Fog { get; set; }
}

/// 地形变体数量（缺项 = 0）。
public class WorldTileVariantsDef
{
    [JsonPropertyName("grass")] public int Grass { get; set; }
    [JsonPropertyName("floor")] public int Floor { get; set; }
    [JsonPropertyName("wall")] public int Wall { get; set; }
    [JsonPropertyName("water")] public int Water { get; set; }
    [JsonPropertyName("tree")] public int Tree { get; set; }
    [JsonPropertyName("mountain")] public int Mountain { get; set; }
}

/// 画风定义（JSON 侧的参数层；与 ArtStyles.cs 的 ArtStyleDef 是两套东西，不要混用）。
public class WorldArtStyleDef
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("outline")] public WorldOutlineDef? Outline { get; set; }
    [JsonPropertyName("colorMap")] public WorldColorMapDef? ColorMap { get; set; }
    [JsonPropertyName("particles")] public WorldParticlesDef? Particles { get; set; }
    [JsonPropertyName("proportionScale")] public double ProportionScale { get; set; } = 1.0;
}

public class WorldOutlineDef
{
    [JsonPropertyName("color")] public string Color { get; set; } = "";
    [JsonPropertyName("width")] public int Width { get; set; }
}

public class WorldColorMapDef
{
    [JsonPropertyName("mode")] public string Mode { get; set; } = "";
    [JsonPropertyName("amount")] public double? Amount { get; set; }
    [JsonPropertyName("shadowBias")] public double? ShadowBias { get; set; }
}

public class WorldParticlesDef
{
    [JsonPropertyName("tone")] public string Tone { get; set; } = "";
    [JsonPropertyName("ambient")] public string Ambient { get; set; } = "";
    [JsonPropertyName("density")] public double Density { get; set; }
}

/// 敌人皮肤名映射（huangJinBing = 杂兵，其余 = 精锐）。
public class WorldEnemySkinDef
{
    [JsonPropertyName("huangJinBing")] public string HuangJinBing { get; set; } = "";
    [JsonPropertyName("elite")] public string Elite { get; set; } = "";
    [JsonPropertyName("overrides")] public Dictionary<string, bool>? Overrides { get; set; }
}

/// 批注档案（opening/scene 为档位，density 为疏密档）。
public class AnnotationProfileDef
{
    [JsonPropertyName("opening")] public int Opening { get; set; }
    [JsonPropertyName("scene")] public int Scene { get; set; }
    [JsonPropertyName("density")] public string Density { get; set; } = "";
}

/// 规则修正器定义（JSON 一条）。value 可能是数字，也可能是布尔。
public class RuleModifierDef
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("target")] public string Target { get; set; } = "";
    [JsonPropertyName("op")] public string Op { get; set; } = "";
    [JsonPropertyName("value")] public JsonElement Value { get; set; }
}
