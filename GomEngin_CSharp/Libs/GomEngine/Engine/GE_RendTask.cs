using System.Net.Mime;

namespace GomEngin_CSharp.Libs.GomEngine;

public class GE_RendTask
{
    public static bool DebugLogged = false;

    public GE_2DRenderTexture InputRT0;
    public GE_2DRenderTexture OutputRT0;
    public GE_Shader shader0;
    public GE_Material material0;
    
    public GE_RendTask()
    {
        OutputRT0 = new GE_2DRenderTexture();
        OutputRT0.Create();
        shader0 = new GE_Shader("Assets/Shader/BlitTexture/BlitTexture.vert", "Assets/Shader/BlitTexture/BlitTexture.frag");
        material0 = new GE_Material(shader0);
    }

    public virtual void Rend()
    {
        GraphicTool.Blit(material0, InputRT0, OutputRT0);
    }
}