using System;
using System.Collections.Generic;

namespace Tstd.Core;

/// 规则修正引擎：把一层层的 RuleModifier 叠加到一个基础值上。
/// 引擎只吃调用方传入的 modifier 列表，自己不读 JSON（便于单测）。
/// 叠加顺序 = 传入顺序（主题层 → 契包层 → 其他来源层），后层覆盖/叠加前层。
public static class RuleEngine
{
    /// 数值型 op 的 value 合法区间（闭区间）。bool 型修正不受此约束。
    public const double MinFactor = 0.25;
    public const double MaxFactor = 4.0;

    /// 取数值修正后的结果：add → base+value，mul → base*value，set → value。
    /// 只处理 target 匹配且 op 为数值型（add/mul/set）的修正器；bool 型修正被忽略（归 GetFlag）。
    /// 数值型 op 的 value 必须落在 [0.25, 4]，越界抛 ArgumentOutOfRangeException；
    /// 非法 op 抛 ArgumentException。
    public static double GetNumber(string target, double baseValue, IEnumerable<RuleModifier>? mods)
    {
        double v = baseValue;
        if (mods == null) return v;

        foreach (var m in mods)
        {
            if (m == null) continue;
            if (!TargetMatch(m.Target, target)) continue;
            if (m.IsBoolOp) continue;   // 布尔型修正归 GetFlag 处理

            switch (m.Op)
            {
                case RuleModifier.OpAdd:
                case RuleModifier.OpMul:
                case RuleModifier.OpSet: break;
                default: throw new ArgumentException("非法的规则修正 op: '" + m.Op + "'");
            }

            double d = m.ReadNumber();
            if (d < MinFactor || d > MaxFactor)
                throw new ArgumentOutOfRangeException(
                    "规则修正[" + m.Id + "] 的 value=" + d + " 越界（允许 " + MinFactor + "~" + MaxFactor + "）");

            switch (m.Op)
            {
                case RuleModifier.OpAdd: v += d; break;
                case RuleModifier.OpMul: v *= d; break;
                default: v = d; break;   // set
            }
        }
        return v;
    }

    /// 取布尔修正后的结果：**任一 bool 型为 false 即 false**（一票否决，与顺序无关）；
    /// 若有 bool 型修正且全为 true，则结果为 true（true 表示"启用"）；
    /// 没有任何 bool 型修正时返回 baseValue。数值型修正在布尔语境下被忽略。
    public static bool GetFlag(string target, bool baseValue, IEnumerable<RuleModifier>? mods)
    {
        bool v = baseValue;
        if (mods == null) return v;

        foreach (var m in mods)
        {
            if (m == null) continue;
            if (!TargetMatch(m.Target, target)) continue;
            if (!m.IsBoolOp) continue;   // 数值型修正归 GetNumber 处理

            if (!m.ReadBool()) return false;   // false 一票否决
            v = true;
        }
        return v;
    }

    /// target 名匹配（大小写不敏感）。
    private static bool TargetMatch(string? a, string? b) =>
        string.Equals(a ?? "", b ?? "", StringComparison.OrdinalIgnoreCase);
}
