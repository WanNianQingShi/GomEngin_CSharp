using GomEngin_CSharp.Libs.GomEngine;
using GomEngin_CSharp.Libs.GomEngine.BuiltinComponent;
using GomEngin_CSharp.Libs.GomEngine.CustomComponent;
using GomEngin_CSharp.Libs.GomEngine.Input;
using OpenTK.Mathematics;
using StbImageSharp;

namespace GomEngin_CSharp.Program;

public class GE_SimpleMeshRendProgram:GE_GameProgram
{
    GE_Material blitMaterial;
    GE_Shader blitShader;

    GE_MeshRendTask RendTask;
    GE_ColorAdjustmentRendTask ColorAdjustTask;

    public int GamepadIndex = 0;
    public float GamepadDeadZone = 0.15f;
    public bool InvertGamepadStickY = true;
    
    public GE_SimpleMeshRendProgram(GE_GameProgramProfile profile):base(profile)
    {
    }

    public override void RunComponentQueue(GE_Component.GameTime gameTime)
    {
        GE_Input.Update(JoystickStates, KeyboardState);
        base.RunComponentQueue(gameTime);
    }

    public override void PrepareRenderQueue()
    {
        base.PrepareRenderQueue();
        
        RendTask = new GE_MeshRendTask(WindowWidth, WindowHeight)
        {
            SceneAssets = Scene.sceneAssets,
            Width = WindowWidth,
            Height = WindowHeight,
        };
        
        blitShader = new GE_Shader("Assets/Shader/BlitTexture/BlitTexture");
        blitMaterial = new GE_Material(blitShader);

        ColorAdjustTask = new GE_ColorAdjustmentRendTask(WindowWidth, WindowHeight);
    }

    public override void RunRenderQueue()
    {
        RendTask.Width = WindowWidth;
        RendTask.Height = WindowHeight;
        RendTask.Rend();

        ColorAdjustTask.Width = WindowWidth;
        ColorAdjustTask.Height = WindowHeight;
        ColorAdjustTask.InputRT0 = RendTask.OutputRT0;
        ColorAdjustTask.PostExposure = 2;
        ColorAdjustTask.Enable = false;
        ColorAdjustTask.Rend();

        GraphicTool.RenderToScreen(blitMaterial, ColorAdjustTask.OutputRT0, WindowWidth, WindowHeight);
    }

    public override void InitializeGame()
    {
        GE_Input.Gamepad.Configure(GamepadIndex, GamepadDeadZone, InvertGamepadStickY);

        GE_GlobalShaderProperty.SetGlobalVector3("uDiffuseColor",new Vector3(1f, 0f, 0f));
        GE_GlobalShaderProperty.EnableEnhanceGlobalShader = false;
        var camera = new GE_GameObject("Camera");
        var cameraComponent = camera.appendComponent<GE_Camera>();
        cameraComponent.isMainCamera = true;
        cameraComponent.fieldOfView = 60;
        cameraComponent.allowHDR = true;
        GE_Transform cameraTransform = camera.getComponent<GE_Transform>();
        cameraTransform.position = new Vector3(0, 0, 3);
        cameraTransform.LookAt(Vector3.Zero, Vector3.UnitY);
        //////////////////////
        var testCube = new GE_GameObject("TestCube");
        testCube.appendComponent<GE_WasdRotateComponent>();
        var testCubeMeshRenderer = testCube.appendComponent<GE_MeshRenderer>();
        var testCubeMeshFilter = testCube.appendComponent<GE_MeshFilter>();
        var testCubeTransform = testCube.getComponent<GE_Transform>();
        
        testCubeTransform.position = new Vector3(0, 0, -3);
        testCubeTransform.Rotate(new Vector3(45, 0, 0));
        
        testCubeMeshFilter.Mesh = GE_BuiltinMesh.CubeMesh;
        
        GE_Shader diffShader=new GE_Shader("Assets/Shader/LightModel/Diffuse/Lambert");
        GE_Material diffMaterial0 = new GE_Material(diffShader);
        GE_Material diffMaterial1 = new GE_Material(diffShader);
        diffMaterial0.Properties.Vector3Properties["uDiffuseColor"] = new Vector3(1f, 1f, 1f);
        diffMaterial1.Properties.Vector3Properties["uDiffuseColor"] = new Vector3(0f, 0f, 1f);
        testCubeMeshRenderer.Material = diffMaterial0;
        //////////////////////
        
        Scene.sceneAssets.appendGameObject(camera);
        Scene.sceneAssets.appendGameObject(testCube);
    }
}