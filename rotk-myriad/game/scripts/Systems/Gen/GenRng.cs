using System.Collections.Generic;

namespace Tstd.Systems;

/// <summary>
/// 种子确定性随机源（生成系统设计原则 §1：同 seed 同序列，产物可复现）。
/// 生成器一律显式传 seed，禁止隐式全局随机；指纹=FNV-1a 供 selftest 断言。
/// </summary>
public class GenRng
{
    private System.Random _r;
    public int Seed { get; }

    public GenRng(int seed) { Seed = seed; _r = new System.Random(seed); }

    /// 重置到种子初始态（重建/对比场景）。
    public void Reset() => _r = new System.Random(Seed);

    public int Next(int maxExclusive) => _r.Next(maxExclusive);

    public int Next(int minInclusive, int maxExclusive) => _r.Next(minInclusive, maxExclusive);

    public double NextDouble() => _r.NextDouble();

    /// min..max 双闭区间整数。
    public int Range(int min, int max) => _r.Next(min, max + 1);

    /// percent% 概率（0-100）。
    public bool Chance(int percent) => _r.Next(100) < percent;

    public T Pick<T>(IReadOnlyList<T> list) => list[_r.Next(list.Count)];

    public void Shuffle<T>(IList<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = _r.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    /// 加权抽取：weights 与 items 等长，权重>0。
    public T PickWeighted<T>(IReadOnlyList<T> items, IReadOnlyList<int> weights)
    {
        int total = 0;
        foreach (var w in weights) total += w;
        int roll = _r.Next(total);
        for (int i = 0; i < items.Count; i++)
        {
            roll -= weights[i];
            if (roll < 0) return items[i];
        }
        return items[items.Count - 1];
    }

    /// FNV-1a 32 位哈希（字符串指纹：序列化 JSON/Id 串）。
    public static uint Fnv(string s)
    {
        uint h = 2166136261u;
        foreach (char c in s)
        {
            h ^= c;
            h *= 16777619u;
        }
        return h;
    }
}
