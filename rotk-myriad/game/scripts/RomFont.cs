using Godot;
using System;

namespace RotkMyriad;

/// <summary>
/// ROM 原始 11×11 中文字库渲染器。字库路径/参数来自 game_config + asset_manifest。
/// </summary>
public static class RomFont
{
    public static int CellW => GameConfig.Num("font.cell_w");
    public static int CellH => GameConfig.Num("font.cell_h");
    public static int Cols => GameConfig.Num("font.cols");
    private static Texture2D? _tex;

    public static Texture2D Texture => _tex ??= GameConfig.Tex("font_hanzi");

    /// <summary>取索引 idx 字形的 AtlasTexture（11×11）。</summary>
    public static AtlasTexture Glyph(int idx)
    {
        int col = idx % Cols;
        int row = idx / Cols;
        return new AtlasTexture
        {
            Atlas = Texture,
            Region = new Rect2(col * CellW, row * CellH, CellW, CellH),
        };
    }

    /// <summary>
    /// 按 char_map 中的 Unicode 字符反查索引，绘制 ROM 字形。
    /// </summary>
    public static void DrawText(Node2D host, string text, float x, float y, float scale,
                                Color color, System.Collections.Generic.Dictionary<char,int> charMap,
                                float maxWidth = 0f)
    {
        float cursor = x;
        float startX = x;
        float cellStep = (CellW + 1) * scale;
        foreach (char ch in Normalize(text))
        {
            if (ch == '\n') { cursor = startX; y += (CellH + 1) * scale; continue; }
            // 自动换行（maxWidth>0 时生效）
            if (maxWidth > 0 && cursor + cellStep > startX + maxWidth)
            { cursor = startX; y += (CellH + 1) * scale; }
            if (!charMap.TryGetValue(ch, out int idx)) { cursor += cellStep; continue; }
            var sp = new Sprite2D
            {
                Centered = false,
                Position = new Vector2(cursor, y),
                Scale = new Vector2(scale, scale),
                Texture = Texture,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,   // 像素级 1:1，禁止插值
                RegionEnabled = true,
                RegionRect = new Rect2((idx % Cols) * CellW, (idx / Cols) * CellH, CellW, CellH),
                Modulate = color,
            };
            host.AddChild(sp);
            cursor += (CellW + 1) * scale;
        }
    }

    /// <summary>ASCII 数字/空格归一为字库自带的全角字形（字库无半角数字）。</summary>
    public static string Normalize(string text)
    {
        bool need = false;
        foreach (char c in text)
            if ((c >= '0' && c <= '9') || c == ' ') { need = true; break; }
        if (!need) return text;
        var sb = new System.Text.StringBuilder(text.Length);
        foreach (char c in text)
        {
            if (c >= '0' && c <= '9') sb.Append((char)('０' + (c - '0')));
            else if (c == ' ') sb.Append('　');
            else sb.Append(c);
        }
        return sb.ToString();
    }
}