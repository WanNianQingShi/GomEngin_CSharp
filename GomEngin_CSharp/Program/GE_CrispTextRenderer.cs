using System;
using System.Collections.Generic;
using GomEngin_CSharp.Libs.GomEngine;
using GomEngin_CSharp.Libs.GomEngine.UI;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace GomEngin_CSharp.Program;

/// <summary>
/// 像素对齐文字渲染器（演示层实现，不改动引擎底层）。
/// 排版、字形图集、着色器（Assets/Shader/UI/UIText）全部复用引擎的 GE_FontAsset / GE_Shader，
/// 与引擎 GE_TextRenderer 的差别只有三点，都是为了解决文字发虚：
/// 1. 原点、基线、笔位、字形四边形四条边全部取整到整数像素，保证图集 1:1 采样；
/// 2. 步进（Advance）逐字取整，避免浮点累加让后续字形落在亚像素上；
/// 3. 显示字号等于栅格化字号时图集改用 Nearest 过滤，线性插值只会把已对齐的字形再糊一次。
/// </summary>
public class GE_CrispTextRenderer
{
    public GE_FontAsset Font;
    public int FontSize;
    public Vector4 Color = Vector4.One;

    /// <summary>
    /// 定位锚点：文本块左上角贴到该屏幕锚点 + Position 偏移。
    /// </summary>
    public GE_UIAnchor Anchor = GE_UIAnchor.TopLeft;

    /// <summary>
    /// 相对锚点的偏移（像素，X 向右、Y 向下）。
    /// </summary>
    public Vector2 Position = Vector2.Zero;

    public float LineSpacing = 0f;
    public float CharacterSpacing = 0f;

    private const int VertexFloats = 8; // aPos(2) + aUV(2) + aColor(4)

    private static GE_Shader? sharedShader;
    private static readonly List<GE_VertexAttribProfile> VertexAttribProfiles = new()
    {
        new("aPos", 2),
        new("aUV", 2),
        new("aColor", 4),
    };

    private string text = "";
    private int vao;
    private int vbo;
    private int ebo;
    private float[] vertices = Array.Empty<float>();
    private uint[] indices = Array.Empty<uint>();
    private bool uploadDirty = true;

    // 网格快照：与当前参数不一致时重建
    private string snapshotText = "";
    private GE_UIAnchor snapshotAnchor;
    private int snapshotFontSize;
    private Vector4 snapshotColor;
    private Vector2 snapshotPosition;
    private float snapshotLineSpacing;
    private float snapshotCharacterSpacing;
    private int snapshotWidth;
    private int snapshotHeight;

    public GE_CrispTextRenderer(GE_FontAsset font, string text, int fontSize)
    {
        Font = font;
        this.text = text ?? string.Empty;
        FontSize = fontSize;
    }

    public string Text
    {
        get => text;
        set => text = value ?? string.Empty;
    }

    /// <summary>
    /// 把文字绘制到当前绑定的渲染目标。targetWidth/Height 为目标像素尺寸（用于像素→NDC）。
    /// 调用方需保证已开启混合（Alpha）并关闭深度测试。
    /// </summary>
    public void Draw(int targetWidth, int targetHeight)
    {
        if (Font == null || targetWidth <= 0 || targetHeight <= 0)
        {
            return;
        }

        if (Color.W <= 0f)
        {
            return;
        }

        if (IsMeshOutdated(targetWidth, targetHeight))
        {
            RebuildMesh(targetWidth, targetHeight);
            uploadDirty = true;
            SaveSnapshot(targetWidth, targetHeight);
        }

        if (indices.Length == 0)
        {
            return;
        }

        EnsureBuffers();

        GE_Shader shader = SharedShader;
        shader.Use();
        shader.SetInt("uTexture0", 0);

        GL.BindVertexArray(vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);
        GL.BindBuffer(BufferTarget.ElementArrayBuffer, ebo);

        if (uploadDirty)
        {
            GL.BufferData(BufferTarget.ArrayBuffer, vertices.Length * sizeof(float), vertices, BufferUsageHint.DynamicDraw);
            GL.BufferData(BufferTarget.ElementArrayBuffer, indices.Length * sizeof(uint), indices, BufferUsageHint.DynamicDraw);
            uploadDirty = false;
        }

        shader.QiuckSetVertexAttribPointer(VertexAttribProfiles);

        GL.ActiveTexture(TextureUnit.Texture0);
        GL.BindTexture(TextureTarget.Texture2D, Font.AtlasTextureId);
        ApplyAtlasFilter();

        GL.DrawElements(PrimitiveType.Triangles, indices.Length, DrawElementsType.UnsignedInt, 0);

        GL.BindVertexArray(0);
    }

    /// <summary>
    /// 图集采样方式：像素对齐（显示字号 == 栅格化字号）时用 Nearest，缩放显示时退回 Linear。
    /// 纹理参数是纹理对象自身状态，绑定后设置即可持续生效。
    /// </summary>
    private void ApplyAtlasFilter()
    {
        bool pixelAligned = FontSize == Font.RasterizedSize;

        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter,
            (int)(pixelAligned ? TextureMinFilter.Nearest : TextureMinFilter.Linear));
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter,
            (int)(pixelAligned ? TextureMagFilter.Nearest : TextureMagFilter.Linear));
    }

    private static GE_Shader SharedShader
    {
        get
        {
            if (sharedShader == null)
            {
                sharedShader = new GE_Shader("Assets/Shader/UI/UIText");
            }

            return sharedShader;
        }
    }

    private void RebuildMesh(int targetWidth, int targetHeight)
    {
        List<float> verts = new List<float>();
        List<uint> idxs = new List<uint>();

        if (text.Length > 0)
        {
            float scale = FontSize / (float)Font.RasterizedSize;
            float lineHeight = Font.LineHeight * scale + LineSpacing;

            // 原点、基线、笔位全部取整：字形四边形必须落在整数像素边界上
            Vector2 resolved = GE_UIAnchorUtil.ResolveTopLeft(Anchor, Position, targetWidth, targetHeight);
            int originX = (int)MathF.Round(resolved.X);
            int originY = (int)MathF.Round(resolved.Y);

            int baseline = originY + (int)MathF.Round(Font.Ascent * scale);
            int penX = originX;

            foreach (char c in text)
            {
                if (c == '\r')
                {
                    continue;
                }

                if (c == '\n')
                {
                    penX = originX;
                    baseline += (int)MathF.Round(lineHeight);
                    continue;
                }

                if (!Font.TryGetGlyph(c, out GE_GlyphMetrics glyph))
                {
                    continue;
                }

                if (glyph.W > 0 && glyph.H > 0)
                {
                    int left = penX + (int)MathF.Round(glyph.BearingX * scale);
                    int top = baseline - (int)MathF.Round(glyph.BearingY * scale);
                    int width = Math.Max(1, (int)MathF.Round(glyph.W * scale));
                    int height = Math.Max(1, (int)MathF.Round(glyph.H * scale));

                    float u0 = glyph.X / (float)Font.AtlasSize;
                    float v0 = glyph.Y / (float)Font.AtlasSize;
                    float u1 = (glyph.X + glyph.W) / (float)Font.AtlasSize;
                    float v1 = (glyph.Y + glyph.H) / (float)Font.AtlasSize;

                    uint baseIndex = (uint)(verts.Count / VertexFloats);

                    AddVertex(verts, left, top, u0, v0, targetWidth, targetHeight);
                    AddVertex(verts, left + width, top, u1, v0, targetWidth, targetHeight);
                    AddVertex(verts, left + width, top + height, u1, v1, targetWidth, targetHeight);
                    AddVertex(verts, left, top + height, u0, v1, targetWidth, targetHeight);

                    idxs.Add(baseIndex);
                    idxs.Add(baseIndex + 1);
                    idxs.Add(baseIndex + 2);
                    idxs.Add(baseIndex);
                    idxs.Add(baseIndex + 2);
                    idxs.Add(baseIndex + 3);
                }

                // 步进逐字取整：浮点累加会让后续字形整体漂到亚像素位置
                penX += (int)MathF.Round(glyph.Advance * scale + CharacterSpacing);
            }
        }

        vertices = verts.ToArray();
        indices = idxs.ToArray();
    }

    private void AddVertex(List<float> verts, float x, float y, float u, float v, int targetWidth, int targetHeight)
    {
        // 像素（左上原点、y 向下）→ NDC（y 向上）
        verts.Add(x / targetWidth * 2f - 1f);
        verts.Add(1f - y / targetHeight * 2f);
        verts.Add(u);
        verts.Add(v);
        verts.Add(Color.X);
        verts.Add(Color.Y);
        verts.Add(Color.Z);
        verts.Add(Color.W);
    }

    private void EnsureBuffers()
    {
        if (vao != 0)
        {
            return;
        }

        vao = GL.GenVertexArray();
        vbo = GL.GenBuffer();
        ebo = GL.GenBuffer();

        GL.BindVertexArray(vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);
        GL.BindBuffer(BufferTarget.ElementArrayBuffer, ebo);
        GL.BindVertexArray(0);
    }

    private bool IsMeshOutdated(int targetWidth, int targetHeight)
    {
        return !string.Equals(snapshotText, text, StringComparison.Ordinal)
               || snapshotAnchor != Anchor
               || snapshotFontSize != FontSize
               || snapshotColor != Color
               || snapshotPosition != Position
               || snapshotLineSpacing != LineSpacing
               || snapshotCharacterSpacing != CharacterSpacing
               || snapshotWidth != targetWidth
               || snapshotHeight != targetHeight;
    }

    private void SaveSnapshot(int targetWidth, int targetHeight)
    {
        snapshotText = text;
        snapshotAnchor = Anchor;
        snapshotFontSize = FontSize;
        snapshotColor = Color;
        snapshotPosition = Position;
        snapshotLineSpacing = LineSpacing;
        snapshotCharacterSpacing = CharacterSpacing;
        snapshotWidth = targetWidth;
        snapshotHeight = targetHeight;
    }
}
