using GomEngin_CSharp.Libs.GomEngine;
using GomEngin_CSharp.Libs.GomEngine.BuiltinComponent;
using OpenTK.Mathematics;
using StbImageSharp;

namespace GomEngin_CSharp.Program;

public class GE_ImageViewPrograme:GE_GameProgram
{
    GE_Material blitMaterial;

    GE_RendTask blitRendTask;
    private GE_Shader blitShader;
    GE_2DRenderTexture  renderTexture;
    
    public GE_ImageViewPrograme(GE_GameProgramProfile profile):base(profile)
    {
    }

    public override void PrepareRenderQueue()
    {
        base.PrepareRenderQueue();
        blitRendTask = new GE_RendTask();
        blitShader = new GE_Shader("Assets/Shader/BlitTexture/BlitTexture.vert",
            "Assets/Shader/BlitTexture/BlitTexture.frag");
        blitMaterial = new GE_Material(blitShader);

        StbImage.stbi_set_flip_vertically_on_load(1);
        ImageResult image = ImageResult.FromStream(File.OpenRead("Assets/a.png"), ColorComponents.RedGreenBlueAlpha);

        renderTexture = new GE_2DRenderTexture(image);
        renderTexture.Create();
        blitRendTask.InputRT0 = renderTexture;
    }

    public override void RunRenderQueue()
    {
        base.RunRenderQueue();
        blitRendTask.Rend();
        GraphicTool.RenderToScreen(blitMaterial, blitRendTask.OutputRT0, WindowWidth, WindowHeight);
    }

    public override void InitializeGame()
    {
        var camera = new GE_GameObject("Camera");
        camera.appendComponent<GE_Camera>();
        GE_Transform cameraTransform = camera.getComponent<GE_Transform>();
        cameraTransform.LookAt(new Vector3(0,0,1),new Vector3(0,1,0));
        
        var testCube = new GE_GameObject("TestCube");
        var testCubeMeshRenderer = testCube.appendComponent<GE_MeshRenderer>();
        var testCubeMeshFilter = testCube.appendComponent<GE_MeshFilter>();
        testCubeMeshFilter.Mesh = GE_BuiltinMesh.CubeMesh;
        
        GE_Shader diffShader=new GE_Shader("Assets/Shader/LightModel/Diffuse/Lambert.vert","Assets/Shader/LightModel/Diffuse/Lambert.frag");
        GE_Material diffMaterial = new GE_Material(diffShader);
        testCubeMeshRenderer.Material = diffMaterial;
        
        Scene.sceneAssets.appendGameObject(camera);
        Scene.sceneAssets.appendGameObject(testCube);
    }
}