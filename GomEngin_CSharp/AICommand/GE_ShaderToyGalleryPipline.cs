using System.Collections.Generic;
using GomEngin_CSharp.Libs.GomEngine;
using GomEngin_CSharp.Program;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace GomEngin_CSharp.AICommand;

/// <summary>
/// ShaderToy 收藏合集渲染管线（单相机一次渲染完成全部内容，不改动引擎底层）：
///   主页：程序化动态背景 → 每张卡片缩略图（把着色器渲染进小尺寸离屏纹理）→ 卡片面板 → 文字
///   播放：整屏运行 ShaderToy 着色器 → 顶部压暗 → 返回按钮 → 文字
///   过渡：主页作为底图实时绘制，播放页渲染进全屏离屏 RT，按 smoothstep(TransitionProgress)
///         以「透明度 + 中心缩放」交叉淡化叠加，打开（0→1）与关闭（1→0）共用同一进度值
/// 最终结果写入 CameraTargerColorRT，由基类 Present() 上屏。
/// 布局矩形与命中检测的 GE_UIBox 全部来自 GE_ShaderToyGalleryProgram，绘制与点击共用一份数据。
/// </summary>
public class GE_ShaderToyGalleryPipline : GE_CameraRenderPipline
{
    /// <summary>
    /// 缩略图分辨率：卡片缩略图区域按 5:3 渲染，低分辨率足够且开销很小。
    /// </summary>
    private const int ThumbWidth = 320;
    private const int ThumbHeight = 192;

    public GE_ShaderToyGalleryProgram Gallery { get; }

    private GE_UIPainter? painter;
    private GE_Shader? backgroundShader;
    private readonly Dictionary<string, GE_Shader> toyShaders = new Dictionary<string, GE_Shader>();
    private readonly Dictionary<string, GE_2DRenderTexture> thumbnails = new Dictionary<string, GE_2DRenderTexture>();

    /// <summary>
    /// 页面过渡用的全屏离屏渲染纹理：缓存播放页画面，叠加到主页上做交叉淡化。
    /// </summary>
    private GE_2DRenderTexture? transitionRT;

    public GE_ShaderToyGalleryPipline(GE_ShaderToyGalleryProgram program) : base(program)
    {
        Gallery = program;
    }

    public override void InitPipline()
    {
        painter = new GE_UIPainter();

        backgroundShader = new GE_Shader(
            "Assets/Shader/Custom/ShaderToy/Fullscreen.vert",
            "Assets/Shader/Custom/ShaderToy/Background.frag");

        foreach (GE_ShaderToyEntry entry in GE_ShaderToyLibrary.Entries)
        {
            EnsureThumbnail(entry.ShaderPath);
        }
    }

    public override void Execute()
    {
        int width = Width;
        int height = Height;

        if (width <= 0 || height <= 0 || painter == null)
        {
            return;
        }

        EnsureCameraTarget(width, height, false);

        GL.BindFramebuffer(FramebufferTarget.Framebuffer, CameraTargetColorRT.FBO);
        GL.Viewport(0, 0, width, height);
        GL.ClearColor(0.004f, 0.005f, 0.010f, 1f);
        GL.Clear(ClearBufferMask.ColorBufferBit);

        // 全屏着色器与 UI 面板都不需要深度/背面剔除
        GL.Disable(EnableCap.DepthTest);
        GL.Disable(EnableCap.CullFace);
        GL.Disable(EnableCap.Blend);

        Vector2 screenSize = new Vector2(width, height);
        float progress = Gallery.TransitionProgress;

        if (progress <= 0.001f)
        {
            // 完全在主页
            DrawHome(screenSize);
        }
        else if (progress >= 1f - 0.001f)
        {
            // 完全在播放页（过渡已结束），直接整屏绘制
            DrawDetail(GE_ShaderToyLibrary.Entries[Gallery.TransitionDetailIndex], screenSize, width, height);
        }
        else
        {
            // 过渡期：主页实时绘制做底，播放页渲染进全屏离屏 RT，再按缓动进度叠加
            DrawHome(screenSize);

            GE_2DRenderTexture detail = EnsureTransitionRT(width, height);
            GL.BindFramebuffer(FramebufferTarget.Framebuffer, detail.FBO);
            GL.Viewport(0, 0, width, height);
            GL.ClearColor(0.004f, 0.005f, 0.010f, 1f);
            GL.Clear(ClearBufferMask.ColorBufferBit);
            GL.Disable(EnableCap.DepthTest);
            GL.Disable(EnableCap.CullFace);
            GL.Disable(EnableCap.Blend);

            DrawDetail(GE_ShaderToyLibrary.Entries[Gallery.TransitionDetailIndex], screenSize, width, height);

            GL.Disable(EnableCap.Blend);
            CompositeTransition(screenSize, detail, progress);
        }

        GL.Disable(EnableCap.Blend);
        GraphicTool.ClearAllBinding();
    }

    #region 主页

    private void DrawHome(Vector2 screenSize)
    {
        DrawBackground(screenSize);

        List<GE_ShaderToyEntry> entries = GE_ShaderToyLibrary.Entries;

        // 先把每张卡片的缩略图渲染到离屏纹理（会切换 FBO 与视口）
        foreach (GE_ShaderToyEntry entry in entries)
        {
            RenderThumbnail(entry);
        }

        // 恢复主渲染目标
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, CameraTargetColorRT.FBO);
        GL.Viewport(0, 0, CameraTargetColorRT.Width, CameraTargetColorRT.Height);
        GL.Disable(EnableCap.Blend);

        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

        for (int i = 0; i < entries.Count; i++)
        {
            GE_ShaderToyEntry entry = entries[i];
            float hover = Gallery.CardHover[i];
            Vector2 lift = new Vector2(0f, -6f * hover);

            GE_UIBox card = Gallery.CardBoxes[i].Offset(lift);
            GE_UIBox thumb = Gallery.CardThumbBoxes[i].Offset(lift);

            Vector4 accentA = entry.AccentA;
            Vector4 accentB = entry.AccentB;

            // 卡片光晕：略微外扩的圆角矩形，悬停时增强
            Vector4 haloTop = new Vector4(accentA.X, accentA.Y, accentA.Z, accentA.W * (0.55f + 0.9f * hover));
            Vector4 haloBottom = new Vector4(accentB.X, accentB.Y, accentB.Z, accentB.W * (0.55f + 0.9f * hover));
            painter!.DrawPanel(screenSize, card.Inset(-9f), haloTop, haloBottom, 26f, 0f,
                new Vector4(accentA.X, accentA.Y, accentA.Z, 1f), hover);

            // 卡片主体
            Vector4 cardTop = new Vector4(0.075f, 0.085f, 0.135f, 0.94f);
            Vector4 cardBottom = new Vector4(0.035f, 0.042f, 0.075f, 0.96f);
            Vector4 border = new Vector4(accentA.X, accentA.Y, accentA.Z, 0.16f + 0.55f * hover);
            painter.DrawPanel(screenSize, card, cardTop, cardBottom, 20f, 1f, border, hover);

            // 缩略图（着色器实时渲染结果）
            thumbnails.TryGetValue(entry.ShaderPath, out GE_2DRenderTexture? texture);
            painter.DrawPanel(screenSize, thumb, Vector4.One, Vector4.One, 14f, 0f, default, 0f,
                texture, Vector4.One, 0.30f);
        }

        DrawTexts(Gallery.HomeTexts, (int)screenSize.X, (int)screenSize.Y);
    }

    private void DrawBackground(Vector2 screenSize)
    {
        if (backgroundShader == null)
        {
            return;
        }

        backgroundShader.Use();
        backgroundShader.SetVector2("uResolution", screenSize);
        backgroundShader.SetFloat("uTime", Gallery.GlobalTime);
        backgroundShader.SetVector4("uAccentA", new Vector4(0.26f, 0.52f, 1.00f, 0.17f));
        backgroundShader.SetVector4("uAccentB", new Vector4(0.72f, 0.26f, 1.00f, 0.13f));
        painter!.DrawFullscreen(backgroundShader);
    }

    private void RenderThumbnail(GE_ShaderToyEntry entry)
    {
        GE_2DRenderTexture rt = EnsureThumbnail(entry.ShaderPath);

        GL.BindFramebuffer(FramebufferTarget.Framebuffer, rt.FBO);
        GL.Viewport(0, 0, rt.Width, rt.Height);
        GL.ClearColor(0.02f, 0.025f, 0.04f, 1f);
        GL.Clear(ClearBufferMask.ColorBufferBit);

        DrawToyShader(entry.ShaderPath, rt.Width, rt.Height, Gallery.GlobalTime, Gallery.Frame, Vector4.Zero);
    }

    #endregion

    #region 播放

    private void DrawDetail(GE_ShaderToyEntry entry, Vector2 screenSize, int targetWidth, int targetHeight)
    {
        DrawToyShader(entry.ShaderPath, (int)screenSize.X, (int)screenSize.Y,
            Gallery.DetailTime, Gallery.Frame, Gallery.ShaderMouse);

        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

        // 顶部渐变压暗：保证标题与返回按钮在亮色画面下依然清晰
        GE_UIBox topScrim = new GE_UIBox(Vector2.Zero, new Vector2(screenSize.X, 140f));
        painter!.DrawPanel(screenSize, topScrim,
            new Vector4(0f, 0f, 0f, 0.58f), new Vector4(0f, 0f, 0f, 0f),
            0f, 0f, default, 0f);

        // 返回按钮
        float hover = Gallery.BackHover;
        Vector4 accent = entry.AccentA;
        Vector4 pillTop = new Vector4(0.085f, 0.095f, 0.145f, 0.86f + 0.1f * hover);
        Vector4 pillBottom = new Vector4(0.045f, 0.052f, 0.085f, 0.9f);
        Vector4 pillBorder = new Vector4(accent.X, accent.Y, accent.Z, 0.22f + 0.6f * hover);
        painter.DrawPanel(screenSize, Gallery.BackBox, pillTop, pillBottom, 23f, 1f, pillBorder, hover);

        DrawTexts(Gallery.DetailTexts, targetWidth, targetHeight);
    }

    #endregion

    #region 过渡

    private GE_2DRenderTexture EnsureTransitionRT(int width, int height)
    {
        if (transitionRT != null && transitionRT.Width == width && transitionRT.Height == height)
        {
            return transitionRT;
        }

        transitionRT?.Destroy();
        transitionRT = new GE_2DRenderTexture();
        transitionRT.QuickInit(width, height, PixelType.UnsignedByte, PixelInternalFormat.Rgba8, PixelFormat.Rgba, false);
        transitionRT.Create();
        return transitionRT;
    }

    private void CompositeTransition(Vector2 screenSize, GE_2DRenderTexture detailTexture, float progress)
    {
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, CameraTargetColorRT.FBO);
        GL.Viewport(0, 0, CameraTargetColorRT.Width, CameraTargetColorRT.Height);
        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

        // smoothstep 缓动：透明度与中心缩放共用同一进度值，打开（0→1）与关闭（1→0）方向自然对称
        float eased = SmoothStep(progress);
        float scale = 0.94f + 0.06f * eased;

        Vector2 size = screenSize * scale;
        GE_UIBox area = new GE_UIBox((screenSize - size) * 0.5f, size);

        painter!.DrawPanel(screenSize, area, Vector4.One, Vector4.One, 0f, 0f, default, 0f,
            detailTexture, new Vector4(1f, 1f, 1f, eased), 0f);

        GL.Disable(EnableCap.Blend);
    }

    private static float SmoothStep(float t)
    {
        t = t < 0f ? 0f : (t > 1f ? 1f : t);
        return t * t * (3f - 2f * t);
    }

    #endregion

    #region 公共

    private void DrawToyShader(string shaderPath, int width, int height, float time, int frame, Vector4 mouse)
    {
        GE_Shader shader = EnsureToyShader(shaderPath);

        shader.Use();
        shader.SetVector3("iResolution", new Vector3(width, height, 1f));
        shader.SetFloat("iTime", time);
        shader.SetInt("iFrame", frame);
        shader.SetVector4("iMouse", mouse);

        painter!.DrawFullscreen(shader);
    }

    private void DrawTexts(List<GE_CrispTextRenderer> texts, int targetWidth, int targetHeight)
    {
        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

        foreach (GE_CrispTextRenderer text in texts)
        {
            text.Draw(targetWidth, targetHeight);
        }
    }

    private GE_Shader EnsureToyShader(string shaderPath)
    {
        if (toyShaders.TryGetValue(shaderPath, out GE_Shader? cached))
        {
            return cached;
        }

        GE_Shader shader = new GE_Shader(
            "Assets/Shader/Custom/ShaderToy/Fullscreen.vert",
            shaderPath + ".frag");
        toyShaders[shaderPath] = shader;
        return shader;
    }

    private GE_2DRenderTexture EnsureThumbnail(string shaderPath)
    {
        if (thumbnails.TryGetValue(shaderPath, out GE_2DRenderTexture? cached) && cached.GLTextureID != 0)
        {
            return cached;
        }

        GE_2DRenderTexture rt = new GE_2DRenderTexture();
        rt.QuickInit(ThumbWidth, ThumbHeight, PixelType.UnsignedByte,
            PixelInternalFormat.Rgba8, PixelFormat.Rgba, false);
        rt.Create();

        thumbnails[shaderPath] = rt;
        return rt;
    }

    #endregion
}