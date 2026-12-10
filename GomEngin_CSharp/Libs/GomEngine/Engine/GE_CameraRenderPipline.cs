using OpenTK.Graphics.OpenGL4;

namespace GomEngin_CSharp.Libs.GomEngine;

/// <summary>
/// 可挂载在 GE_Camera 上的相机渲染管线基类。
/// 相机每帧 Updata() 时调用 Execute() 把画面渲染到 CameraTargerColorRT，
/// 随后调用 Present() 把结果输出（非主相机输出到 targetTexture，主相机输出到屏幕）。
/// </summary>
public class GE_CameraRenderPipline
{
    /// <summary>
    /// 所属游戏程序：场景（GE_Scene）的唯一权威来源。
    /// GE_GameProgram 在构造时就已创建 Scene，因此挂载管线时就能直接拿到场景资源，
    /// 不再依赖 GameObject.linkScene（相机可能还没加入场景）。
    /// </summary>
    public GE_GameProgram? Program;

    /// <summary>
    /// 所属相机。
    /// </summary>
    public GE_Camera Camera;

    /// <summary>
    /// 所属场景，跟随 Program（Program 为空时为 null）。
    /// </summary>
    public GE_Scene? Scene => Program?.Scene;

    /// <summary>
    /// 场景资源：渲染任务的唯一数据源。
    /// </summary>
    public GE_SceneAssets? SceneAssets => Scene?.sceneAssets;

    /// <summary>
    /// 最终渲染结果（整条管线渲染完成的颜色缓冲）。
    /// </summary>
    public GE_2DRenderTexture CameraTargetColorRT;

    private GE_Material presentMaterial;
    
    public bool IgnorePresentLimit = false;

    /// <summary>
    /// 创建管线并绑定所属游戏程序；InitPipline 由 GE_Camera 挂载管线时调用（那时相机已确定）。
    /// </summary>
    public GE_CameraRenderPipline(GE_GameProgram program)
    {
        Program = program;
    }

    public GE_CameraRenderPipline()
    {
    }
    
    public virtual void InitPipline()
    {
    }

    /// <summary>
    /// 渲染目标宽度（像素），默认跟随窗口尺寸。
    /// </summary>
    public virtual int Width => GE_Camera.ScreenWidth;

    /// <summary>
    /// 渲染目标高度（像素），默认跟随窗口尺寸。
    /// </summary>
    public virtual int Height => GE_Camera.ScreenHeight;

    /// <summary>
    /// 执行渲染逻辑，派生类在此编写渲染流程，并把结果写入 CameraTargerColorRT。
    /// </summary>
    public virtual void Execute()
    {
    }

    /// <summary>
    /// 输出最终结果：相机设置了 targetTexture 时输出到该纹理，主相机则输出到屏幕。
    /// </summary>
    public virtual void Present()
    {
        if (!IgnorePresentLimit)
        {
            if (CameraTargetColorRT == null)
            {
                return;
            }

            if (Camera.targetTexture != null)
            {
                EnsurePresentMaterial();
                GraphicTool.Blit(presentMaterial, CameraTargetColorRT, Camera.targetTexture);
                return;
            }

            if (!Camera.isMainCamera)
            {
                return;
            }
        }

        EnsurePresentMaterial();
        GraphicTool.RenderToScreen(presentMaterial, CameraTargetColorRT, GE_Camera.ScreenWidth, GE_Camera.ScreenHeight);
    }

    /// <summary>
    /// 确保 CameraTargerColorRT 存在且尺寸与渲染尺寸一致，尺寸变化时自动重建。
    /// </summary>
    protected GE_2DRenderTexture EnsureCameraTarget(int width, int height, bool enableDepth = true)
    {
        if (CameraTargetColorRT != null && CameraTargetColorRT.Width == width && CameraTargetColorRT.Height == height)
        {
            return CameraTargetColorRT;
        }

        CameraTargetColorRT?.Destroy();
        CameraTargetColorRT = new GE_2DRenderTexture();
        CameraTargetColorRT.QuickInit(width, height, PixelType.UnsignedByte, PixelInternalFormat.Rgba8, PixelFormat.Rgba, enableDepth);
        CameraTargetColorRT.Create();
        return CameraTargetColorRT;
    }

    private void EnsurePresentMaterial()
    {
        if (presentMaterial != null)
        {
            return;
        }

        GE_Shader blitShader = new GE_Shader("Assets/Shader/BlitTexture/BlitTexture");
        presentMaterial = new GE_Material(blitShader);
    }
}
