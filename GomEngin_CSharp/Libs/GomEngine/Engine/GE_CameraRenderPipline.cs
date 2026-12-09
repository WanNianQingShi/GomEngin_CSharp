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
    /// 所属相机。
    /// </summary>
    public GE_Camera Camera;

    public GE_Scene Scene;

    /// <summary>
    /// 最终渲染结果（整条管线渲染完成的颜色缓冲）。
    /// </summary>
    public GE_2DRenderTexture CameraTargetColorRT;

    private GE_Material presentMaterial;

    public GE_CameraRenderPipline(GE_Camera camera,GE_Scene scene)
    {
        Camera = camera;
        Scene = scene;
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
