using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace GomEngin_CSharp.Libs.GomEngine;

public class GE_ColorAdjustmentRendTask : GE_RendTask
{
    public int Width = 1024;
    public int Height = 768;

    public bool Enable = true;

    private GE_Shader blitShader;
    private GE_Material blitMaterial;

    public float PostExposure = 0.0f;
    public float Contrast = 1.0f;
    public Vector3 ColorFilter = Vector3.One;
    public float HueShift = 0.0f;
    public float Saturation = 0.0f;

    public GE_ColorAdjustmentRendTask(int width, int height)
    {
        Width = width;
        Height = height;

        OutputRT0.Destroy();
        OutputRT0 = new GE_2DRenderTexture();
        OutputRT0.QuickInit(Width, Height, PixelType.UnsignedByte, PixelInternalFormat.Rgba8, PixelFormat.Rgba, false);
        OutputRT0.Create();

        shader0.Dispose();
        shader0 = new GE_Shader("Assets/Shader/PostProcess/ColorAdjustments/ColorAdjustments.vert",
            "Assets/Shader/PostProcess/ColorAdjustments/ColorAdjustments.frag");
        material0 = new GE_Material(shader0);

        blitShader = new GE_Shader("Assets/Shader/BlitTexture/BlitTexture.vert",
            "Assets/Shader/BlitTexture/BlitTexture.frag");
        blitMaterial = new GE_Material(blitShader);
    }

    public override void Rend()
    {
        if (InputRT0 == null) return;

        EnsureOutputSize();

        if (!Enable)
        {
            GraphicTool.Blit(blitMaterial, InputRT0, OutputRT0);
            return;
        }

        material0.Properties.FloatProperties["uPostExposure"] = PostExposure;
        material0.Properties.FloatProperties["uContrast"] = Contrast;
        material0.Properties.Vector3Properties["uColorFilter"] = ColorFilter;
        material0.Properties.FloatProperties["uHueShift"] = HueShift;
        material0.Properties.FloatProperties["uSaturation"] = Saturation;

        GraphicTool.Blit(material0, InputRT0, OutputRT0);
    }

    private void EnsureOutputSize()
    {
        if (OutputRT0 != null && OutputRT0.Width == Width && OutputRT0.Height == Height)
        {
            return;
        }

        OutputRT0?.Destroy();
        OutputRT0 = new GE_2DRenderTexture();
        OutputRT0.QuickInit(Width, Height, PixelType.UnsignedByte, PixelInternalFormat.Rgba8, PixelFormat.Rgba, false);
        OutputRT0.Create();
    }
}