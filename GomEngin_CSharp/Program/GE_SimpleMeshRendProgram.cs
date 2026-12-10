using GomEngin_CSharp.Libs.GomEngine;
using GomEngin_CSharp.Libs.GomEngine.BuiltinComponent;
using GomEngin_CSharp.Libs.GomEngine.CustomComponent;
using GomEngin_CSharp.Libs.GomEngine.Input;
using OpenTK.Mathematics;

namespace GomEngin_CSharp.Program;

public class GE_SimpleMeshRendProgram:GE_GameProgram
{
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

        // 给相机挂载渲染管线：网格渲染 → 颜色调整 → 上屏
        // 构造时传入当前游戏程序（this），管线从程序的 Scene 取场景资源，
        // 不依赖相机是否已加入场景
        GE_MeshColorAdjustRenderPipline meshColorAdjustRenderPipline = new GE_MeshColorAdjustRenderPipline(this);
        cameraComponent.AddRenderPiplineAuto(meshColorAdjustRenderPipline);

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
        testCubeTransform.scale = new Vector3(3, 3, 3);
        
        testCubeMeshFilter.Mesh = GE_BuiltinMesh.SphereMesh;
        
        GE_Shader diffShader=new GE_Shader("Assets/Shader/LightModel/Diffuse/Lambert");
        GE_Material diffMaterial0 = new GE_Material(diffShader);
        GE_Material diffMaterial1 = new GE_Material(diffShader);
        testCubeMeshRenderer.Material = diffMaterial0;
        //////////////////////

        var mainLight = new GE_GameObject("MainLight");
        var mainLightComponent = mainLight.appendComponent<GE_Light>();
        mainLightComponent.type = LightType.Directional;
        mainLightComponent.color = new Vector3(1f, 1f, 1f);
        mainLightComponent.intensity = 0f;

        // uLightDirWS = -Forward，绕 X 轴 -60° 让光从顶部略偏前斜射下来
        GE_Transform mainLightTransform = mainLight.getComponent<GE_Transform>();
        mainLightTransform.rotation = Quaternion.FromEulerAngles(
            MathHelper.DegreesToRadians(-60f), 0f, 0f);

        var pointLight = new GE_GameObject("PointLight");
        var pointLightComponent = pointLight.appendComponent<GE_Light>();
        pointLightComponent.type = LightType.Point;
        pointLightComponent.color = new Vector3(1f, 0.35f, 0.15f);
        pointLightComponent.intensity = 1f;
        pointLightComponent.range = 6f;

        // Forward 朝下，即 uLightDirWS 朝正上方（当前契约下点光按方向近似）
        GE_Transform pointLightTransform = pointLight.getComponent<GE_Transform>();
        pointLightTransform.position = new Vector3(2f, 2f, -2f);
        pointLightTransform.rotation = Quaternion.FromEulerAngles(
            MathHelper.DegreesToRadians(-90f), 0f, 0f);

        var spotLight = new GE_GameObject("SpotLight");
        var spotLightComponent = spotLight.appendComponent<GE_Light>();
        spotLightComponent.type = LightType.Spot;
        spotLightComponent.color = new Vector3(0.2f, 0.7f, 1f);
        spotLightComponent.intensity = 0f;
        spotLightComponent.range = 5f;
        spotLightComponent.spotAngle = 30f;
        spotLightComponent.spotInnerRatio = 0.7f;

        // 从左上方向下斜射
        GE_Transform spotLightTransform = spotLight.getComponent<GE_Transform>();
        spotLightTransform.position = new Vector3(-2f, 2f, 0f);
        spotLightTransform.rotation = Quaternion.FromEulerAngles(
            MathHelper.DegreesToRadians(-45f), MathHelper.DegreesToRadians(30f), 0f);

        Scene.sceneAssets.appendGameObject(camera);
        Scene.sceneAssets.appendGameObject(mainLight);
        Scene.sceneAssets.appendGameObject(pointLight);
        Scene.sceneAssets.appendGameObject(spotLight);
        Scene.sceneAssets.appendGameObject(testCube);
    }
}