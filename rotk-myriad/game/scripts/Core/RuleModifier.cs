using System;
using System.Text.Json;

namespace Tstd.Core;

/// 规则修正器（运行时形态）：一条修正 = 对某个 target 的某个值做一次运算。
/// Id = 修正器标识（如 pt1BattleDisplayCap）；Target = 被修正的量名（如 battleDisplayCap）；
/// Op = 运算（add / mul / set / bool，大小写不敏感）；Value = 运算用的值（数字或布尔）。
///
/// Value 用 JsonElement 承载：数字与布尔同处一字段——与 ThemeDef.RuleModifierDef 保持同构，
/// DTO→运行时零信息损失（无需在两种类型间猜）。代价是取值处要显式判 ValueKind，
/// 这正是规则值本就该被校验的地方（类型不符即抛 ArgumentException，不静默取默认值）。
public class RuleModifier
{
    public const string OpAdd = "add";
    public const string OpMul = "mul";
    public const string OpSet = "set";
    public const string OpBool = "bool";

    private string _op = "";   // 未指定 op 时为空——引擎遇到即判非法（不静默当 set 处理）

    public string Id { get; set; } = "";
    public string Target { get; set; } = "";

    /// 运算名（add/mul/set/bool，赋值时归一化为小写；非法值抛 ArgumentException）。
    public string Op
    {
        get => _op;
        set => _op = NormalizeOp(value);
    }

    /// 运算值（数字或布尔；用 JsonElement 承载以免为两种类型开两个字段）。
    public JsonElement Value { get; set; }

    /// 是否布尔型修正（op=bool，值不受 [0.25,4] 数值区间约束）。
    public bool IsBoolOp => _op == OpBool;

    /// 空构造（op 未指定 → 空串，引擎遇到即判非法 op）。
    public RuleModifier() { }

    /// 构造数值型修正（op=add/mul/set）。
    public RuleModifier(string id, string target, string op, double value)    {
        Id = id;
        Target = target;
        Op = op;
        Value = JsonSerializer.SerializeToElement(value);
    }

    /// 构造布尔型修正（op=bool）。
    public RuleModifier(string id, string target, bool value)
    {
        Id = id;
        Target = target;
        Op = OpBool;
        Value = JsonSerializer.SerializeToElement(value);
    }

    /// 归一化并校验运算名；非法 op 抛 ArgumentException。
    public static string NormalizeOp(string? op)
    {
        var s = (op ?? "").Trim().ToLowerInvariant();
        return s switch
        {
            OpAdd or OpMul or OpSet or OpBool => s,
            _ => throw new ArgumentException("非法的规则修正 op: '" + op + "'（允许 add/mul/set/bool）")
        };
    }

    /// 读取数值（值不是数字 → ArgumentException）。
    public double ReadNumber()
    {
        if (Value.ValueKind != JsonValueKind.Number)
            throw new ArgumentException("规则修正[" + Id + "] 需要数值，但实际是 " + Value.ValueKind);
        return Value.GetDouble();
    }

    /// 读取布尔（值不是布尔 → ArgumentException）。
    public bool ReadBool()
    {
        if (Value.ValueKind != JsonValueKind.True && Value.ValueKind != JsonValueKind.False)
            throw new ArgumentException("规则修正[" + Id + "] 需要布尔值，但实际是 " + Value.ValueKind);
        return Value.GetBoolean();
    }

    /// 从 JSON 定义构造（非法 op / 缺 value 抛 ArgumentException；Value 复制为独立元素，避免引用源文档）。
    public static RuleModifier FromDef(RuleModifierDef def)
    {
        if (def.Value.ValueKind == JsonValueKind.Undefined)
            throw new ArgumentException("规则修正[" + def.Id + "] 缺少 value");
        return new RuleModifier
        {
            Id = def.Id,
            Target = def.Target,
            Op = def.Op,
            Value = def.Value.Clone()
        };
    }
}
