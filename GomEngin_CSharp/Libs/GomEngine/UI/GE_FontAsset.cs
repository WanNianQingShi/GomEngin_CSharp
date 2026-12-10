using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using OpenTK.Graphics.OpenGL4;
using StbTrueTypeSharp;

namespace GomEngin_CSharp.Libs.GomEngine.UI;

/// <summary>
/// 单个字形在图集中的矩形与排版度量（像素单位）。
/// </summary>
public struct GE_GlyphMetrics
{
    public char Codepoint;
    public int X, Y, W, H;      // 图集内像素矩形
    public float Advance;       // 水平步进
    public float BearingX;      // 位图相对笔位的水平偏移
    public float BearingY;      // 位图顶部相对基线的垂直偏移（向上为正）
}

/// <summary>
/// 字体资源：用 StbTrueTypeSharp 按需栅格化字形，行式装箱到单张 R8 图集纹理。
/// 注意：内部用 GCHandle 固定字体字节数组（StbTrueType 保存裸指针），实例创建后托管数组不可移动；
/// 同 (路径, 字体索引, 栅格化字号) 会复用静态缓存，避免重复加载与重复建纹理。
/// </summary>
public unsafe class GE_FontAsset
{
    public string Name { get; private set; } = "Font";

    /// <summary>
    /// 栅格化字号（像素）。与显示字号不同时，绘制端按比例缩放顶点。
    /// </summary>
    public int RasterizedSize { get; private set; } = 16;

    /// <summary>
    /// 基线到顶的距离（像素，正）。
    /// </summary>
    public float Ascent { get; private set; }

    /// <summary>
    /// 基线到底的距离（像素，负）。
    /// </summary>
    public float Descent { get; private set; }

    public float LineGap { get; private set; }

    public float LineHeight => Ascent - Descent + LineGap;

    /// <summary>
    /// 图集边长（正方形）。
    /// </summary>
    public int AtlasSize { get; private set; } = 1024;

    /// <summary>
    /// 图集 GL 纹理 id（≤0 表示尚未创建）。
    /// </summary>
    public int AtlasTextureId { get; private set; }

    /// <summary>
    /// 防线性采样串色的留白（像素）。
    /// </summary>
    private const int GlyphPadding = 2;

    private readonly Dictionary<char, GE_GlyphMetrics> glyphs = new();
    private readonly byte[] atlasPixels;
    private readonly GCHandle fontDataHandle;
    private readonly byte* fontDataPtr;
    private readonly StbTrueType.stbtt_fontinfo fontInfo = new();
    private readonly float pixelScale;
    private readonly int missingGlyphIndex;

    private int cursorX;
    private int cursorY;
    private int rowHeight;

    private static readonly Dictionary<string, GE_FontAsset> cache = new();

    private GE_FontAsset(string path, int fontIndex, int rasterSize)
    {
        if (rasterSize <= 0)
        {
            rasterSize = 16;
        }

        RasterizedSize = rasterSize;
        Name = Path.GetFileName(path);

        byte[] fontData = File.ReadAllBytes(path);
        fontDataHandle = GCHandle.Alloc(fontData, GCHandleType.Pinned);
        fontDataPtr = (byte*)fontDataHandle.AddrOfPinnedObject();

        int offset = StbTrueType.stbtt_GetFontOffsetForIndex(fontDataPtr, fontIndex);
        if (offset < 0 || StbTrueType.stbtt_InitFont(fontInfo, fontDataPtr, offset) == 0)
        {
            fontDataHandle.Free();
            throw new Exception($"GE_FontAsset: 字体加载失败 {path} (fontIndex={fontIndex})");
        }

        pixelScale = StbTrueType.stbtt_ScaleForPixelHeight(fontInfo, rasterSize);

        int ascent, descent, lineGap;
        StbTrueType.stbtt_GetFontVMetrics(fontInfo, &ascent, &descent, &lineGap);
        Ascent = ascent * pixelScale;
        Descent = descent * pixelScale;
        LineGap = lineGap * pixelScale;

        missingGlyphIndex = StbTrueType.stbtt_FindGlyphIndex(fontInfo, '?');

        atlasPixels = new byte[AtlasSize * AtlasSize];
    }

    /// <summary>
    /// 加载字体（带缓存）。path 为 .ttf/.ttc 绝对或相对路径，fontIndex 用于 .ttc 集合。
    /// </summary>
    public static GE_FontAsset Load(string path, int fontIndex, int rasterSize)
    {
        string key = $"{path}|{fontIndex}|{rasterSize}";
        if (cache.TryGetValue(key, out GE_FontAsset existing))
        {
            return existing;
        }

        GE_FontAsset asset = new GE_FontAsset(path, fontIndex, rasterSize);
        cache[key] = asset;
        return asset;
    }

    /// <summary>
    /// 取得字形度量，首次访问时按需栅格化并写入图集。
    /// </summary>
    public bool TryGetGlyph(char c, out GE_GlyphMetrics glyph)
    {
        if (glyphs.TryGetValue(c, out glyph))
        {
            return glyph.Advance > 0f || glyph.W > 0;
        }

        glyph = RasterizeGlyph(c);
        glyphs[c] = glyph;
        return glyph.Advance > 0f || glyph.W > 0;
    }

    public void Dispose()
    {
        if (AtlasTextureId != 0)
        {
            GL.DeleteTexture(AtlasTextureId);
            AtlasTextureId = 0;
        }

        if (fontDataHandle.IsAllocated)
        {
            fontDataHandle.Free();
        }

        glyphs.Clear();
    }

    private GE_GlyphMetrics RasterizeGlyph(char c)
    {
        GE_GlyphMetrics glyph = new GE_GlyphMetrics { Codepoint = c };

        int glyphIndex = StbTrueType.stbtt_FindGlyphIndex(fontInfo, c);
        if (glyphIndex == 0 && c != '?')
        {
            glyphIndex = missingGlyphIndex;
        }

        if (glyphIndex == 0)
        {
            return glyph;
        }

        int advance, leftSideBearing;
        StbTrueType.stbtt_GetGlyphHMetrics(fontInfo, glyphIndex, &advance, &leftSideBearing);
        glyph.Advance = advance * pixelScale;

        int x0, y0, x1, y1;
        StbTrueType.stbtt_GetGlyphBitmapBox(fontInfo, glyphIndex, pixelScale, pixelScale, &x0, &y0, &x1, &y1);

        int w = x1 - x0;
        int h = y1 - y0;

        // 空格等无位图字形：只贡献 Advance
        if (w <= 0 || h <= 0)
        {
            return glyph;
        }

        if (!TryAlloc(w + GlyphPadding * 2, h + GlyphPadding * 2, out int px, out int py))
        {
            Console.WriteLine($"GE_FontAsset: 图集已满，字形 '{c}' 被跳过");
            return glyph;
        }

        int gx = px + GlyphPadding;
        int gy = py + GlyphPadding;

        EnsureAtlasTexture();

        fixed (byte* atlasPtr = atlasPixels)
        {
            byte* dst = atlasPtr + gy * AtlasSize + gx;
            StbTrueType.stbtt_MakeGlyphBitmap(fontInfo, dst, w, h, AtlasSize, pixelScale, pixelScale, glyphIndex);
        }

        UploadGlyphRegion(gx, gy, w, h);

        glyph.X = gx;
        glyph.Y = gy;
        glyph.W = w;
        glyph.H = h;
        glyph.BearingX = x0;
        glyph.BearingY = -y0;   // y0 向上为负 → 顶部相对基线的正向偏移
        return glyph;
    }

    private bool TryAlloc(int w, int h, out int x, out int y)
    {
        x = 0;
        y = 0;

        if (w > AtlasSize || h > AtlasSize)
        {
            return false;
        }

        if (cursorX + w > AtlasSize)
        {
            cursorX = 0;
            cursorY += rowHeight;
            rowHeight = 0;
        }

        if (cursorY + h > AtlasSize)
        {
            return false;
        }

        x = cursorX;
        y = cursorY;
        cursorX += w;
        rowHeight = Math.Max(rowHeight, h);
        return true;
    }

    private void EnsureAtlasTexture()
    {
        if (AtlasTextureId != 0)
        {
            return;
        }

        AtlasTextureId = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, AtlasTextureId);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.R8, AtlasSize, AtlasSize, 0,
            PixelFormat.Red, PixelType.UnsignedByte, IntPtr.Zero);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        GL.BindTexture(TextureTarget.Texture2D, 0);
    }

    private void UploadGlyphRegion(int x, int y, int w, int h)
    {
        // glTexSubImage2D 没有行距参数：源数据每行跨度是图集宽度（UnpackRowLength），
        // 且字形行字节数通常不是 4 的倍数，必须把解包对齐改为 1
        GL.PixelStore(PixelStoreParameter.UnpackRowLength, AtlasSize);
        GL.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
        GL.BindTexture(TextureTarget.Texture2D, AtlasTextureId);
        fixed (byte* p = &atlasPixels[y * AtlasSize + x])
        {
            GL.TexSubImage2D(TextureTarget.Texture2D, 0, x, y, w, h, PixelFormat.Red, PixelType.UnsignedByte, (IntPtr)p);
        }
        GL.BindTexture(TextureTarget.Texture2D, 0);
        GL.PixelStore(PixelStoreParameter.UnpackRowLength, 0);
        GL.PixelStore(PixelStoreParameter.UnpackAlignment, 4);
    }
}
