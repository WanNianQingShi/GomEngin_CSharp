using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using GomEngin_CSharp.Libs.GomEngine;
using GomEngin_CSharp.Libs.GomEngine.BuiltinComponent;
using GomEngin_CSharp.Libs.GomEngine.Input;
using GomEngin_CSharp.Libs.GomEngine.UI;
using GomEngin_CSharp.Program;
using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace GomEngin_CSharp.AICommand;

/// <summary>
/// ShaderToy 个人收藏合集（新 Program）。
/// 主页展示收藏卡片（缩略图由着色器实时渲染），点击卡片进入播放页，整屏运行 ShaderToy 着色器。
/// 交互状态（当前播放项、悬停强度、布局矩形）都保存在这里，渲染管线只读取不修改，
/// 点击检测与绘制共用同一份 GE_UIBox，保证「所见即所点」。
/// </summary>
public class GE_ShaderToyGalleryProgram : GE_GameProgram
{
    /// <summary>
    /// 主页状态（没有正在播放的项目）。
    /// </summary>
    public const int HomeIndex = -1;

    /// <summary>
    /// 当前播放的收藏下标，HomeIndex 表示在主页。
    /// </summary>
    public int ActiveIndex { get; private set; } = HomeIndex;

    /// <summary>
    /// 页面过渡动画进度：0=完全主页，1=完全播放页。随时间朝目标值（主页=0，播放页=1）缓动逼近。
    /// </summary>
    public float TransitionProgress { get; private set; }

    /// <summary>
    /// 过渡期间需要渲染的播放项目下标（关闭时 ActiveIndex 已切回主页，用它保持淡出画面）。
    /// </summary>
    public int TransitionDetailIndex { get; private set; } = HomeIndex;

    /// <summary>
    /// 页面切换过渡动画总时长（秒）。
    /// </summary>
    public const float TransitionDuration = 0.45f;

    /// <summary>
    /// 是否正处于页面切换过渡中（过渡结束前禁止再次触发打开/关闭）。
    /// </summary>
    public bool IsTransitioning => ActiveIndex >= 0
        ? TransitionProgress < 1f - 0.001f
        : TransitionProgress > 0.001f;

    /// <summary>
    /// 应用总运行时间（驱动背景与缩略图动画）。
    /// </summary>
    public float GlobalTime { get; private set; }

    /// <summary>
    /// 当前播放项已播放时间（打开时归零）。
    /// </summary>
    public float DetailTime { get; private set; }

    /// <summary>
    /// 帧计数（作为 ShaderToy 的 iFrame）。
    /// </summary>
    public int Frame { get; private set; }

    /// <summary>
    /// 传给着色器的 iMouse（y 向上、按下时有效，否则为 0）。
    /// </summary>
    public Vector4 ShaderMouse { get; private set; } = Vector4.Zero;

    /// <summary>
    /// 当前布局使用的屏幕尺寸（像素）。
    /// </summary>
    public Vector2 ScreenSize { get; private set; }

    /// <summary>
    /// 卡片矩形（像素，左上原点、Y 向下）。绘制与点击检测共用。
    /// </summary>
    public List<GE_UIBox> CardBoxes { get; } = new List<GE_UIBox>();

    /// <summary>
    /// 卡片内部缩略图矩形。
    /// </summary>
    public List<GE_UIBox> CardThumbBoxes { get; } = new List<GE_UIBox>();

    /// <summary>
    /// 每张卡片的悬停强度 0..1（插值平滑）。
    /// </summary>
    public float[] CardHover { get; } = new float[GE_ShaderToyLibrary.Entries.Count];

    /// <summary>
    /// 播放页「返回」按钮矩形。
    /// </summary>
    public GE_UIBox BackBox { get; private set; }

    /// <summary>
    /// 返回按钮悬停强度 0..1。
    /// </summary>
    public float BackHover { get; private set; }

    /// <summary>
    /// 主页文字（渲染管线按列表顺序绘制）。
    /// </summary>
    public List<GE_CrispTextRenderer> HomeTexts { get; } = new List<GE_CrispTextRenderer>();

    /// <summary>
    /// 播放页文字。
    /// </summary>
    public List<GE_CrispTextRenderer> DetailTexts { get; } = new List<GE_CrispTextRenderer>();

    private GE_FontAsset? font;
    private string? fontPath;

    private GE_CrispTextRenderer? headerTitle;
    private GE_CrispTextRenderer? headerSubtitle;
    private GE_CrispTextRenderer? footerHint;
    private GE_CrispTextRenderer? backLabel;
    private GE_CrispTextRenderer? detailTitle;
    private GE_CrispTextRenderer? detailAuthor;
    private GE_CrispTextRenderer? detailHint;
    private GE_CrispTextRenderer? detailTime;
    private GE_CrispTextRenderer?[] cardTitles = Array.Empty<GE_CrispTextRenderer>();
    private GE_CrispTextRenderer?[] cardMetas = Array.Empty<GE_CrispTextRenderer>();

    private int layoutWidth;
    private int layoutHeight;
    private float layoutMargin;

    public GE_ShaderToyGalleryProgram(GE_GameProgramProfile profile) : base(profile)
    {
    }

    public override void RunComponentQueue(GE_Component.GameTime gameTime)
    {
        // 输入快照必须先于组件更新注入，点击检测与渲染都依赖它
        GE_Input.Update(JoystickStates, KeyboardState, MouseState);

        UpdateInteraction(gameTime);

        base.RunComponentQueue(gameTime);
    }

    public override void InitializeGame()
    {
        GE_GameObject cameraObject = new GE_GameObject("ShaderToyCamera");
        GE_Camera camera = cameraObject.appendComponent<GE_Camera>();
        camera.cameraName = "ShaderToyCamera";
        camera.isMainCamera = true;
        camera.projection = CameraProjection.Orthographic;
        camera.clearFlags = CameraClearFlags.SolidColor;

        // 单相机单管线：背景 / 着色器 / UI 都在同一次 Execute 里完成，Present 上屏
        GE_ShaderToyGalleryPipline pipline = new GE_ShaderToyGalleryPipline(this);
        camera.AddRenderPiplineAuto(pipline);

        Scene.sceneAssets.appendGameObject(cameraObject);

        ScreenSize = new Vector2(GE_Camera.ScreenWidth, GE_Camera.ScreenHeight);
        InitUi();
        BuildLayout();
    }

    #region 交互

    private void UpdateInteraction(GE_Component.GameTime gameTime)
    {
        float deltaTime = gameTime.deltaTime;

        GlobalTime += deltaTime;
        Frame++;

        // 页面过渡进度：以 TransitionDuration 为时间常数的指数缓动向目标逼近
        // （打开=1、主页=0），帧率无关；趋近目标时收敛到精确值，让交互锁按预期释放
        float transitionTarget = ActiveIndex >= 0 ? 1f : 0f;
        float transitionAlpha = 1f - MathF.Exp(-4f * MathF.Max(deltaTime, 0f) / TransitionDuration);
        TransitionProgress += (transitionTarget - TransitionProgress) * transitionAlpha;
        if (MathF.Abs(transitionTarget - TransitionProgress) < 0.001f)
        {
            TransitionProgress = transitionTarget;
        }

        // 播放页可见状态：正在播放，或过渡尚未结束（淡出期间画面仍需继续播放并响应输入）
        bool showingDetail = ActiveIndex >= 0 || IsTransitioning;

        if (showingDetail)
        {
            DetailTime += deltaTime;
        }

        EnsureLayout();

        Vector2 mouse = GE_Input.MousePosition;
        bool inside = GE_UIHitTest.IsPointInsideScreen(mouse, ScreenSize.X, ScreenSize.Y);

        // 悬停强度插值：用指数衰减，帧率变化时观感一致
        float lerpFactor = 1f - MathF.Exp(-12f * MathF.Max(deltaTime, 0f));

        for (int i = 0; i < CardHover.Length; i++)
        {
            bool hovering = ActiveIndex == HomeIndex && inside && GE_UIHitTest.ContainsPoint(mouse, CardBoxes[i]);
            float target = hovering ? 1f : 0f;
            CardHover[i] += (target - CardHover[i]) * lerpFactor;
        }

        bool hoveringBack = showingDetail && inside && GE_UIHitTest.ContainsPoint(mouse, BackBox);
        BackHover += ((hoveringBack ? 1f : 0f) - BackHover) * lerpFactor;

        // iMouse：播放页可见期间按 ShaderToy 约定上传（原点左下），否则清零
        if (showingDetail && inside && GE_Input.IsMouseDown(MouseButton.Left))
        {
            float y = ScreenSize.Y - mouse.Y;
            ShaderMouse = new Vector4(mouse.X, y, mouse.X, y);
        }
        else
        {
            ShaderMouse = Vector4.Zero;
        }

        // 左键点击：播放页命中返回按钮则关闭（淡出期间忽略，正在回主页）；
        // 主页且无过渡时才允许命中卡片打开（过渡期间禁止重复触发）
        if (inside && GE_Input.IsMousePressed(MouseButton.Left))
        {
            if (showingDetail && GE_UIHitTest.ContainsPoint(mouse, BackBox))
            {
                if (ActiveIndex >= 0)
                {
                    CloseProject();
                }
            }
            else if (ActiveIndex == HomeIndex && !IsTransitioning)
            {
                int hit = GE_UIHitTest.FindTopmostHit(mouse, CardBoxes);
                if (hit >= 0)
                {
                    OpenProject(hit);
                }
            }
        }

        // 播放页右键快速返回（ESC 被引擎用于关闭窗口，这里提供不退出程序的返回方式）
        if (ActiveIndex >= 0 && GE_Input.IsMousePressed(MouseButton.Right))
        {
            CloseProject();
        }

        // 键盘快捷：主页 1..N 打开，播放页退格返回；过渡期间锁定键盘，避免连打错乱
        if (ActiveIndex == HomeIndex)
        {
            if (!IsTransitioning)
            {
                int count = Math.Min(GE_ShaderToyLibrary.Entries.Count, 9);
                for (int i = 0; i < count; i++)
                {
                    if (GE_Input.IsKeyPressed((Keys)((int)'1' + i)))
                    {
                        OpenProject(i);
                        break;
                    }
                }
            }
        }
        else if (GE_Input.IsKeyPressed(Keys.Backspace))
        {
            CloseProject();
        }

        if (ActiveIndex >= 0 && detailTime != null)
        {
            detailTime.Text = $"TIME  {DetailTime:0.0}s";
            detailTime.Position = new Vector2(
                ScreenSize.X - layoutMargin - MeasureWidth(detailTime.Text, detailTime.FontSize),
                layoutMargin + 14f);
        }
    }

    private void OpenProject(int index)
    {
        if (index < 0 || index >= GE_ShaderToyLibrary.Entries.Count)
        {
            return;
        }

        TransitionDetailIndex = index;
        ActiveIndex = index;

        // 从主页新开项目才归零播放时间；取消淡出时保持画面连续不跳变
        if (!IsTransitioning)
        {
            DetailTime = 0f;
        }
        BackHover = 0f;

        GE_ShaderToyEntry entry = GE_ShaderToyLibrary.Entries[index];

        if (detailTitle != null)
        {
            detailTitle.Text = entry.Title;
        }

        if (detailAuthor != null)
        {
            detailAuthor.Text = $"{entry.Author}   ·   {entry.Category}";
        }

        if (detailHint != null)
        {
            detailHint.Text = entry.Description;
        }

        if (detailTime != null)
        {
            detailTime.Text = "TIME  0.0s";
        }
    }

    private void CloseProject()
    {
        if (ActiveIndex >= 0)
        {
            TransitionDetailIndex = ActiveIndex;
        }

        ActiveIndex = HomeIndex;
        ShaderMouse = Vector4.Zero;

        for (int i = 0; i < CardHover.Length; i++)
        {
            CardHover[i] = 0f;
        }
    }

    #endregion

    #region 布局

    private void EnsureLayout()
    {
        ScreenSize = new Vector2(GE_Camera.ScreenWidth, GE_Camera.ScreenHeight);

        if ((int)ScreenSize.X == layoutWidth && (int)ScreenSize.Y == layoutHeight)
        {
            return;
        }

        BuildLayout();
    }

    private void BuildLayout()
    {
        float width = ScreenSize.X;
        float height = ScreenSize.Y;

        layoutWidth = (int)width;
        layoutHeight = (int)height;

        float margin = MathF.Max(28f, width * 0.045f);
        float gap = MathF.Max(16f, width * 0.018f);
        layoutMargin = margin;

        int count = GE_ShaderToyLibrary.Entries.Count;
        int columns = count <= 2 ? Math.Max(count, 1) : (width >= 1180f ? 3 : 2);

        float cardWidth = (width - margin * 2f - gap * (columns - 1)) / columns;
        float thumbHeight = cardWidth * 0.6f;
        float cardHeight = thumbHeight + 96f;
        float gridTop = margin + 148f;

        CardBoxes.Clear();
        CardThumbBoxes.Clear();

        for (int i = 0; i < count; i++)
        {
            int column = i % columns;
            int row = i / columns;

            float x = margin + column * (cardWidth + gap);
            float y = gridTop + row * (cardHeight + gap);

            CardBoxes.Add(new GE_UIBox(new Vector2(x, y), new Vector2(cardWidth, cardHeight)));
            CardThumbBoxes.Add(new GE_UIBox(
                new Vector2(x + 12f, y + 12f),
                new Vector2(cardWidth - 24f, thumbHeight)));
        }

        BackBox = new GE_UIBox(new Vector2(margin, margin), new Vector2(126f, 46f));

        if (headerTitle != null)
        {
            headerTitle.Position = new Vector2(margin + 2f, margin - 8f);
        }

        if (headerSubtitle != null)
        {
            headerSubtitle.Position = new Vector2(margin + 4f, margin + 48f);
        }

        if (footerHint != null)
        {
            footerHint.Position = new Vector2(
                (width - MeasureWidth(footerHint.Text, footerHint.FontSize)) * 0.5f,
                height - 40f);
        }

        for (int i = 0; i < cardTitles.Length; i++)
        {
            GE_UIBox card = CardBoxes[i];

            if (cardTitles[i] != null)
            {
                cardTitles[i].Text = FitText(GE_ShaderToyLibrary.Entries[i].Title, cardWidth - 36f, cardTitles[i].FontSize);
                cardTitles[i].Position = new Vector2(card.Left + 18f, card.Top + 12f + thumbHeight + 16f);
            }

            if (cardMetas[i] != null)
            {
                cardMetas[i].Text = FitText(
                    $"{GE_ShaderToyLibrary.Entries[i].Author} · {GE_ShaderToyLibrary.Entries[i].Category}",
                    cardWidth - 36f, cardMetas[i].FontSize);
                cardMetas[i].Position = new Vector2(card.Left + 18f, card.Top + 12f + thumbHeight + 44f);
            }
        }

        if (backLabel != null)
        {
            backLabel.Position = BackBox.TopLeft + new Vector2(20f, 13f);
        }

        if (detailTitle != null)
        {
            detailTitle.Position = new Vector2(margin + 146f, margin - 10f);
        }

        if (detailAuthor != null)
        {
            detailAuthor.Position = new Vector2(margin + 148f, margin + 34f);
        }

        if (detailHint != null)
        {
            detailHint.Position = new Vector2(
                (width - MeasureWidth(detailHint.Text, detailHint.FontSize)) * 0.5f,
                height - 44f);
        }

        if (detailTime != null)
        {
            detailTime.Position = new Vector2(
                width - margin - MeasureWidth(detailTime.Text, detailTime.FontSize),
                margin + 14f);
        }
    }

    #endregion

    #region 文字

    private void InitUi()
    {
        fontPath = ResolveSystemFontPath();
        if (fontPath == null)
        {
            Console.WriteLine("[ShaderToyGallery] 未找到可用系统字体，界面文字将被跳过");
            return;
        }

        // 度量用字体：与显示字号无关，仅用于估算宽度（居中/截断）
        font = GE_FontAsset.Load(fontPath, 0, 32);

        headerTitle = CreateText(38, "SHADERTOY COLLECTION", new Vector4(0.96f, 0.97f, 1f, 1f));
        headerSubtitle = CreateText(17, "个人收藏合集 · 点击卡片开始播放", new Vector4(0.60f, 0.66f, 0.80f, 1f));
        footerHint = CreateText(15, "ESC 退出    ·    数字键 1 / 2 / 3 快速打开", new Vector4(0.48f, 0.53f, 0.66f, 1f));

        HomeTexts.Add(headerTitle);
        HomeTexts.Add(headerSubtitle);
        HomeTexts.Add(footerHint);

        int count = GE_ShaderToyLibrary.Entries.Count;
        cardTitles = new GE_CrispTextRenderer?[count];
        cardMetas = new GE_CrispTextRenderer?[count];

        for (int i = 0; i < count; i++)
        {
            GE_ShaderToyEntry entry = GE_ShaderToyLibrary.Entries[i];

            cardTitles[i] = CreateText(20, entry.Title, new Vector4(0.94f, 0.96f, 1f, 1f));
            cardMetas[i] = CreateText(15, $"{entry.Author} · {entry.Category}", new Vector4(0.55f, 0.62f, 0.76f, 1f));

            HomeTexts.Add(cardTitles[i]);
            HomeTexts.Add(cardMetas[i]);
        }

        backLabel = CreateText(19, "←  返回", new Vector4(0.92f, 0.94f, 1f, 1f));
        detailTitle = CreateText(30, "", new Vector4(0.96f, 0.97f, 1f, 1f));
        detailAuthor = CreateText(16, "", new Vector4(0.62f, 0.68f, 0.82f, 1f));
        detailHint = CreateText(15, "", new Vector4(0.56f, 0.62f, 0.76f, 1f));
        detailTime = CreateText(15, "", new Vector4(0.56f, 0.64f, 0.80f, 1f));

        DetailTexts.Add(backLabel);
        DetailTexts.Add(detailTitle);
        DetailTexts.Add(detailAuthor);
        DetailTexts.Add(detailHint);
        DetailTexts.Add(detailTime);
    }

    private GE_CrispTextRenderer CreateText(int fontSize, string text, Vector4 color)
    {
        // 每个字号单独栅格化：显示字号 == 栅格化字号时文字渲染器会用 1:1 采样，笔画最清晰
        GE_FontAsset fontAsset = GE_FontAsset.Load(fontPath!, 0, fontSize);

        return new GE_CrispTextRenderer(fontAsset, text, fontSize)
        {
            Anchor = GE_UIAnchor.TopLeft,
            Position = Vector2.Zero,
            Color = color,
        };
    }

    private int MeasureWidth(string text, int fontSize)
    {
        if (font == null || string.IsNullOrEmpty(text))
        {
            return 0;
        }

        float scale = fontSize / (float)font.RasterizedSize;
        float width = 0f;

        foreach (char c in text)
        {
            if (font.TryGetGlyph(c, out GE_GlyphMetrics glyph))
            {
                width += glyph.Advance * scale;
            }
        }

        return (int)MathF.Round(width);
    }

    private string FitText(string text, float maxWidth, int fontSize)
    {
        if (font == null || MeasureWidth(text, fontSize) <= maxWidth)
        {
            return text;
        }

        float scale = fontSize / (float)font.RasterizedSize;
        float ellipsisWidth = MeasureWidth("…", fontSize);
        StringBuilder builder = new StringBuilder();
        float width = 0f;

        foreach (char c in text)
        {
            if (!font.TryGetGlyph(c, out GE_GlyphMetrics glyph))
            {
                continue;
            }

            float advance = glyph.Advance * scale;
            if (width + advance + ellipsisWidth > maxWidth)
            {
                break;
            }

            builder.Append(c);
            width += advance;
        }

        return builder.ToString() + "…";
    }

    private static string? ResolveSystemFontPath()
    {
        string fontsDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);

        string[] candidates =
        {
            "msyh.ttc",
            "msyhbd.ttc",
            "simhei.ttf",
            "simsun.ttc",
            "arial.ttf",
        };

        foreach (string candidate in candidates)
        {
            string path = Path.Combine(fontsDirectory, candidate);
            if (File.Exists(path))
            {
                return path;
            }
        }

        return null;
    }

    #endregion
}