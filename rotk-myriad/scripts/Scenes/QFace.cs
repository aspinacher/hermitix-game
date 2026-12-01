using System;
using System.Collections.Generic;
using Godot;
using Wanxiang.Core;

namespace Wanxiang.Scenes;

/// <summary>
/// Q 版头像（48×48 逻辑网格，5 色）：大脸盘 + 豆豆眼 + 小身板（2 头身比例）。
/// 字符即调色板索引：'0'=底(透底) '1'=白 '2'=肤 '3'=深褐(眉眼/须) '4'=角色主色(巾/袍/肤)。
/// 全部程序化自绘（复刻四原则素材原创），非 ROM 提取物。
/// CL-24：角色主色码与配方（faceColor/hat/beard/angry）改由 data/assets/characters.json
/// （经 Assets 模块）驱动，代码只保留渲染算法；新增角色=补清单条目，不再改代码。
/// </summary>
public static class QFace
{
    public const int Size = 48;
    private static readonly Color[] Palette = { Pal.Black, Pal.White, Pal.Skin, Pal.Black, Pal.White };

    /// <summary>角色网格懒建缓存（CL-24：配方来自 characters.json，首访现建）。</summary>
    private static readonly Dictionary<string, char[,]> Faces = new();

    /// <summary>绘制头像。cell=左上角像素坐标，u=每逻辑像素边长；'0' 透底不画。</summary>
    public static void Draw(Node2D d, Vector2 cell, float u, string id)
    {
        if (!TryGrid(id, out var grid)) return;
        Palette[4] = Pal.Nes(Assets.Character(id)!.AccentCode);
        for (int y = 0; y < Size; y++)
        {
            int x = 0;
            while (x < Size)
            {
                char c = grid[y, x];
                if (c == '0') { x++; continue; }
                int run = 1;
                while (x + run < Size && grid[y, x + run] == c) run++;
                d.DrawRect(new Rect2(cell + new Vector2(x * u, y * u), new Vector2(run * u, u)), Palette[c - '0'], true);
                x += run;
            }
        }
    }

    /// <summary>CL-28 自检钩子：角色主色 NES 码（冕冠/服色断言用）。CL-24：改读 characters.json。</summary>
    public static int AccentOf(string id) => Assets.Character(id)?.AccentCode ?? -1;

    /// <summary>CL-28 自检钩子：角色像素网格副本（冠制/胡须断言用；不影响绘制私有态）。</summary>
    public static char[,] FaceGrid(string id)
    {
        if (!TryGrid(id, out var g)) return new char[Size, Size];
        var copy = new char[Size, Size];
        Array.Copy(g, copy, g.Length);
        return copy;
    }

    /// <summary>网格取得：characters.json qface 条目 → BuildOne 配方渲染；未登记/非 qface 返回 false。</summary>
    private static bool TryGrid(string id, out char[,] grid)
    {
        if (Faces.TryGetValue(id, out grid!)) return true;
        var face = Assets.Character(id);
        if (face == null || face.Kind != "qface")
        {
            grid = new char[Size, Size];
            return false;
        }
        grid = BuildOne(face);
        Faces[id] = grid;
        return true;
    }

    private static char[,] BuildOne(CharacterDef f)
    {
        char faceColor = (char)('0' + f.FaceColor);   // 0-4 → 网格色码 '0'-'4'
        string hat = f.Hat;
        bool beard = f.Beard, angry = f.Angry;
        var g = new char[Size, Size];
        void Fill(int x0, int y0, int w, int h, char c)
        {
            for (int y = y0; y < y0 + h; y++)
                for (int x = x0; x < x0 + w; x++)
                    if (x >= 0 && y >= 0 && x < Size && y < Size) g[y, x] = c;
        }
        Fill(0, 0, Size, Size, '0');   // 全网格先铺「透底」色码（char 默认 '\0' 非 '0'）
        void Circle(int cx, int cy, int r, char c)
        {
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r) g[y, x] = c;
        }

        // 大头盘（Q 版核心比例：头占上身 2/3）
        Circle(24, 16, 12, '2');          // 底色肤
        if (faceColor != '2') Circle(24, 16, 11, faceColor);   // 枣脸/黑脸覆面
        // 主公巾/束带/冕冠
        if (hat == "scarf")
        {
            Fill(9, 3, 30, 6, '4');       // 巾带
            Fill(9, 3, 4, 12, '4');       // 左护耳
            Fill(35, 3, 4, 12, '4');      // 右护耳
            Fill(9, 8, 30, 3, '3');       // 巾缘压发
        }
        else if (hat == "crown")
        {
            // CL-28 冕冠（帝王冠制）：玄漆平板冠 + 前后旒珠 + 金衡缝
            Fill(13, 1, 22, 4, '3');      // 冠板（玄色）
            Fill(13, 1, 22, 1, '4');      // 冠板金缝（主色）
            for (int i = 0; i < 5; i++)   // 前旒五珠
                Fill(15 + i * 4, 5, 2, 4, '1');
            Fill(9, 2, 4, 8, '4');        // 左冠耳
            Fill(35, 2, 4, 8, '4');       // 右冠耳
        }
        else
        {
            Fill(12, 4, 24, 4, '3');      // 张飞束发箍
            Fill(12, 4, 24, 2, '4');
        }
        // 豆豆眼（白底深瞳 + 高光点）
        int ey = 16, er = angry ? 3 : 3;
        Circle(18, ey, er, '1'); Circle(18, ey, er - 1, '3'); g[ey - 1, 18] = '1';
        Circle(30, ey, er, '1'); Circle(30, ey, er - 1, '3'); g[ey - 1, 30] = '1';
        if (angry)
        {
            Fill(14, 10, 7, 2, '3'); Fill(27, 10, 7, 2, '3');   // 倒眉
        }
        else
        {
            Fill(14, 10, 8, 1, '3'); Fill(26, 10, 8, 1, '3');   // 平眉
        }
        // 鼻与嘴
        Fill(23, 19, 3, 2, '3');
        Fill(19, 24, 11, 2, '3');        // 嘴
        Fill(20, 25, 9, 1, '1');         // 唇高光
        // 胡须（关羽/张飞）
        if (beard)
        {
            Fill(21, 27, 7, 10, '3');
            Fill(18, 29, 13, 2, '3');
        }
        // 双耳
        Fill(9, 15, 3, 6, '2'); Fill(36, 15, 3, 6, '2');
        // 小身板：袍 + 双手
        Circle(24, 38, 14, '4');         // 袍身
        Fill(11, 34, 4, 12, '4'); Fill(33, 34, 4, 12, '4');   // 广袖
        Circle(13, 45, 3, '2'); Circle(35, 45, 3, '2');       // 手
        Fill(21, 27, 7, 12, '3');         // 衣襟
        Fill(20, 34, 9, 3, '3');
        return g;
    }
}