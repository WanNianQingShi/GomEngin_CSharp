using System.Text;
using GomEngin_CSharp.Libs.GomEngine;
using GomEngin_CSharp.Libs.GomEngine.BuiltinComponent;
using GomEngin_CSharp.Libs.GomEngine.CustomComponent;
using GomEngin_CSharp.Libs.GomEngine.Input;
using GomEngin_CSharp.Libs.GomEngine.UI;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;

namespace GomEngin_CSharp.Program;

public class GE_SimpleMeshRendProgram:GE_GameProgram
{
    public int GamepadIndex = 0;
    public float GamepadDeadZone = 0.15f;
    public bool InvertGamepadStickY = true;

    /// <summary>
    /// 调试面板文字刷新间隔（秒）。
    /// </summary>
    private const float OverlayRefreshInterval = 0.5f;

    private GE_CrispTextRenderer? fpsText;
    private GE_CrispTextRenderer? sceneInfoText;
    private float overlayTimer;
    private int overlayFrameCount;

    /// <summary>
    /// 层级验证：最高级物体绕 Y 轴自转速度（度/秒）。
    /// </summary>
    private const float HierarchyRootSpinSpeed = 45f;

    /// <summary>
    /// 层级验证日志刷新间隔（秒）。
    /// </summary>
    private const float HierarchyLogInterval = 1.0f;

    private GE_GameObject? hierarchyRoot;
    private GE_GameObject? hierarchyChild;
    private GE_GameObject? hierarchyGrandchild;
    private GE_Transform? hierarchyRootTransform;
    private float hierarchyLogTimer;
    
    public GE_SimpleMeshRendProgram(GE_GameProgramProfile profile):base(profile)
    {
    }

    public override void RunComponentQueue(GE_Component.GameTime gameTime)
    {
        GE_Input.Update(JoystickStates, KeyboardState, MouseState);
        RotateHierarchyRoot(gameTime);
        base.RunComponentQueue(gameTime);
        ApplyCursorRequest();
        UpdateDebugOverlay(gameTime);
        LogHierarchyState(gameTime);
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
        // 主相机不渲染 UI 层（UI 由独立的 UI 相机负责）
        cameraComponent.cullingMask = ~GE_RenderLayers.MaskOf(GE_RenderLayers.UI);
        cameraComponent.projection=CameraProjection.Perspective;

        // WASD 移动 + 鼠标视角
        var cameraController = camera.appendComponent<GE_FirstPersonController>();
        cameraController.moveSpeed = 3f;
        cameraController.mouseSensitivity = 0.12f;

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
        // testCube.appendComponent<GE_WasdRotateComponent>();
        var testCubeMeshRenderer = testCube.appendComponent<GE_MeshRenderer>();
        var testCubeMeshFilter = testCube.appendComponent<GE_MeshFilter>();
        var testCubeTransform = testCube.getComponent<GE_Transform>();
        var testCubeProps = testCube.appendComponent<GE_GameObjectProps>();
        testCubeProps.SetLayer(1);
        
        testCubeTransform.position = new Vector3(0, 0, -2);
        testCubeTransform.Rotate(new Vector3(45, 0, 0));
        testCubeTransform.scale = new Vector3(1, 1, 1);
        
        testCubeMeshFilter.Mesh = GE_BuiltinMesh.CubeMesh;
        
        GE_Shader diffShader=new GE_Shader("Assets/Shader/LightModel/Diffuse/Lambert");
        GE_Material diffMaterial0 = new GE_Material(diffShader);
        GE_Material diffMaterial1 = new GE_Material(diffShader);
        testCubeMeshRenderer.Material = diffMaterial0;
        //////////////////////

        // ===== 层级验证：HierarchyRoot（自转）→ HierarchyChild → HierarchyGrandchild =====
        hierarchyRoot = CreateHierarchyCube("HierarchyRoot", diffShader, new Vector3(1f, 0.85f, 0.2f));
        hierarchyChild = CreateHierarchyCube("HierarchyChild", diffShader, new Vector3(0.2f, 0.8f, 1f));
        hierarchyGrandchild = CreateHierarchyCube("HierarchyGrandchild", diffShader, new Vector3(0.3f, 1f, 0.4f));

        // worldPositionStays:false —— 直接把现有本地值当作相对新父对象的值
        hierarchyRoot.AddChild(hierarchyChild, false);
        hierarchyChild.AddChild(hierarchyGrandchild, false);

        hierarchyRootTransform = hierarchyRoot.getComponent<GE_Transform>();
        hierarchyRootTransform.position = new Vector3(2.5f, 0f, -2f);

        GE_Transform hierarchyChildTransform = hierarchyChild.getComponent<GE_Transform>();
        hierarchyChildTransform.position = new Vector3(2f, 0f, 0f);   // 相对 Root
        hierarchyChildTransform.scale = new Vector3(0.5f, 0.5f, 0.5f);

        GE_Transform hierarchyGrandchildTransform = hierarchyGrandchild.getComponent<GE_Transform>();
        hierarchyGrandchildTransform.position = new Vector3(0f, 1.2f, 0f); // 相对 Child
        hierarchyGrandchildTransform.scale = new Vector3(0.5f, 0.5f, 0.5f);
        //////////////////////

        var mainLight = new GE_GameObject("MainLight");
        var mainLightTransform = mainLight.getComponent<GE_Transform>();
        mainLightTransform.Rotate(new Vector3(-90, 0, 0));
        var mainLightComponent = mainLight.appendComponent<GE_Light>();
        mainLightComponent.type = LightType.Directional;
        mainLightComponent.color = new Vector3(1f, 1f, 1f);
        mainLightComponent.intensity = 1f;

        // // uLightDirWS = -Forward，绕 X 轴 -60° 让光从顶部略偏前斜射下来
        // GE_Transform mainLightTransform = mainLight.getComponent<GE_Transform>();
        // mainLightTransform.rotation = Quaternion.FromEulerAngles(
        //     MathHelper.DegreesToRadians(-60f), 0f, 0f);
        //
        // var pointLight = new GE_GameObject("PointLight");
        // var pointLightComponent = pointLight.appendComponent<GE_Light>();
        // pointLightComponent.type = LightType.Point;
        // pointLightComponent.color = new Vector3(1f, 0.35f, 0.15f);
        // pointLightComponent.intensity = 1f;
        // pointLightComponent.range = 6f;
        //
        // // Forward 朝下，即 uLightDirWS 朝正上方（当前契约下点光按方向近似）
        // GE_Transform pointLightTransform = pointLight.getComponent<GE_Transform>();
        // pointLightTransform.position = new Vector3(2f, 2f, -2f);
        // pointLightTransform.rotation = Quaternion.FromEulerAngles(
        //     MathHelper.DegreesToRadians(-90f), 0f, 0f);
        //
        // var spotLight = new GE_GameObject("SpotLight");
        // var spotLightComponent = spotLight.appendComponent<GE_Light>();
        // spotLightComponent.type = LightType.Spot;
        // spotLightComponent.color = new Vector3(0.2f, 0.7f, 1f);
        // spotLightComponent.intensity = 0f;
        // spotLightComponent.range = 5f;
        // spotLightComponent.spotAngle = 30f;
        // spotLightComponent.spotInnerRatio = 0.7f;
        //
        // // 从左上方向下斜射
        // GE_Transform spotLightTransform = spotLight.getComponent<GE_Transform>();
        // spotLightTransform.position = new Vector3(-2f, 2f, 0f);
        // spotLightTransform.rotation = Quaternion.FromEulerAngles(
        //     MathHelper.DegreesToRadians(-45f), MathHelper.DegreesToRadians(30f), 0f);
        
        
        // ===== UI 相机：正交投影 + 只渲染 UI 层 + 主相机之后叠加到屏幕 =====
        var uiCamera = new GE_GameObject("UICamera");
        var uiCameraComponent = uiCamera.appendComponent<GE_Camera>();
        uiCameraComponent.cameraName = "UICamera";
        uiCameraComponent.isMainCamera = false;
        uiCameraComponent.projection = CameraProjection.Orthographic;
        uiCameraComponent.clearFlags = CameraClearFlags.Nothing;
        uiCameraComponent.cullingMask = GE_RenderLayers.MaskOf(GE_RenderLayers.UI);

        GE_UIRenderPipline uiRenderPipline = new GE_UIRenderPipline(this);
        uiCameraComponent.AddRenderPiplineAuto(uiRenderPipline);

        GE_Transform uiCameraTransform = uiCamera.getComponent<GE_Transform>();
        uiCameraTransform.position = new Vector3(0, 0, 10);

        // ===== 调试面板：右侧帧率，左侧 SceneAssets 信息（面板坐标为像素，原点在屏幕中心）=====
        GE_Mesh uiQuadMesh = GE_UIMeshUtil.CreateQuad();

        // 右侧小面板：当前帧率（贴右上角，面板中心距右 / 上边缘各 10px）
        var uiPanelFPS = CreateUIPanel("UIPanel_FPS", uiQuadMesh, uiRenderPipline,
            GE_UIAnchor.TopRight, new Vector2(-90f, -38f), new Vector2(160, 56),
            new Vector4(0f, 0f, 0f, 0.6f));

        // 左侧面板：SceneAssets 信息（贴左边缘 10px、垂直居中）
        var uiPanelSceneInfo = CreateUIPanel("UIPanel_SceneInfo", uiQuadMesh, uiRenderPipline,
            GE_UIAnchor.MiddleLeft, new Vector2(170f, 0f), new Vector2(320, 300),
            new Vector4(0f, 0f, 0f, 0.6f));

        // 文字坐标为像素、左上原点；文本内容由 UpdateDebugOverlay 定时刷新。
        // 字体按显示字号栅格化，保证 scale == 1（配合像素对齐渲染器 1:1 采样不发虚）。
        string fontPath = ResolveSystemFontPath();
        if (fontPath != null)
        {
            fpsText = new GE_CrispTextRenderer(GE_FontAsset.Load(fontPath, 0, 24), "FPS: --", 24)
            {
                Anchor = GE_UIAnchor.TopRight,
                Position = new Vector2(-154f, 18f),
                Color = new Vector4(0.4f, 1f, 0.5f, 1f),
            };
            uiRenderPipline.CrispTexts.Add(fpsText);

            sceneInfoText = new GE_CrispTextRenderer(GE_FontAsset.Load(fontPath, 0, 25), "SceneAssets", 25)
            {
                Anchor = GE_UIAnchor.MiddleLeft,
                Position = new Vector2(26f, -140f),
                Color = new Vector4(0.9f, 0.9f, 0.9f, 1f),
            };
            uiRenderPipline.CrispTexts.Add(sceneInfoText);
        }
        else
        {
            Console.WriteLine("调试面板：未找到可用的系统字体，跳过文字绘制");
        }

        Scene.sceneAssets.appendGameObject(camera);
        Scene.sceneAssets.appendGameObject(mainLight);
        // Scene.sceneAssets.appendGameObject(pointLight);
        // Scene.sceneAssets.appendGameObject(spotLight);
        Scene.sceneAssets.appendGameObject(testCube);

        Scene.sceneAssets.appendGameObject(hierarchyRoot);
        Scene.sceneAssets.appendGameObject(hierarchyChild);
        Scene.sceneAssets.appendGameObject(hierarchyGrandchild);

        Scene.sceneAssets.appendGameObject(uiPanelFPS);
        Scene.sceneAssets.appendGameObject(uiPanelSceneInfo);

        // UI 相机最后加入场景：相机渲染顺序 = 场景列表顺序，保证 UI 在主相机之后渲染
        Scene.sceneAssets.appendGameObject(uiCamera);
    }

    /// <summary>
    /// 创建一个带颜色的立方体（用于层级验证）。
    /// </summary>
    private GE_GameObject CreateHierarchyCube(string name, GE_Shader shader, Vector3 baseColor)
    {
        var cube = new GE_GameObject(name);

        var meshFilter = cube.appendComponent<GE_MeshFilter>();
        meshFilter.Mesh = GE_BuiltinMesh.CubeMesh;

        var material = new GE_Material(shader);
        material.Properties.Vector3Properties["uBaseColor"] = baseColor;

        var meshRenderer = cube.appendComponent<GE_MeshRenderer>();
        meshRenderer.Material = material;

        cube.getComponent<GE_GameObjectProps>().SetLayer(1);

        return cube;
    }

    /// <summary>
    /// 让层级最高级物体绕 Y 轴自转（affectChildren 默认 true，子对象应跟随）。
    /// </summary>
    private void RotateHierarchyRoot(GE_Component.GameTime gameTime)
    {
        if (hierarchyRootTransform == null)
        {
            return;
        }

        hierarchyRootTransform.Rotate(
            new Vector3(0f, HierarchyRootSpinSpeed * gameTime.deltaTime, 0f),
            GE_Transform.Space.Self);
    }

    /// <summary>
    /// 定时打印层级验证信息：本地值应保持不变，世界位置应随父对象旋转。
    /// </summary>
    private void LogHierarchyState(GE_Component.GameTime gameTime)
    {
        if (hierarchyRoot == null || hierarchyChild == null || hierarchyGrandchild == null)
        {
            return;
        }

        hierarchyLogTimer += gameTime.deltaTime;
        if (hierarchyLogTimer < HierarchyLogInterval)
        {
            return;
        }

        hierarchyLogTimer = 0f;

    }

    /// <summary>
    /// 描述一个节点的父对象、本地位置与世界位置。
    /// </summary>
    private static string DescribeHierarchyNode(GE_GameObject gameObject)
    {
        GE_Transform transform = gameObject.getComponent<GE_Transform>();
        Vector3 world = transform.GetWorldPosition();

        return $"{gameObject.name} parent={(gameObject.parent == null ? "none" : gameObject.parent.name)} " +
               $"children={gameObject.children.Count} " +
               $"local=({transform.position.X:F2},{transform.position.Y:F2},{transform.position.Z:F2}) " +
               $"world=({world.X:F2},{world.Y:F2},{world.Z:F2})";
    }

    /// <summary>
    /// 找一个包含中文字形的系统字体（优先微软雅黑，其次黑体/宋体，最后 Arial）。
    /// </summary>
    private static string ResolveSystemFontPath ()
    {
        string fontsDir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        string[] candidates =
        {
            "msyh.ttc",
            "simhei.ttf",
            "simsun.ttc",
            "arial.ttf",
        };

        foreach (string candidate in candidates)
        {
            string path = Path.Combine(fontsDir, candidate);
            if (File.Exists(path))
            {
                return path;
            }
        }

        return null;
    }

    /// <summary>
    /// 应用组件通过 GE_Input 提交的指针请求：隐藏时锁定光标（鼠标完全受窗口控制），显示时恢复。
    /// </summary>
    private void ApplyCursorRequest()
    {
        if (GE_Input.TryConsumeCursorRequest(out bool visible))
        {
            CursorState = visible ? CursorState.Normal : CursorState.Grabbed;
        }
    }

    /// <summary>
    /// 刷新调试面板文字：右侧帧率、左侧 SceneAssets 信息（每 OverlayRefreshInterval 秒一次）。
    /// </summary>
    private void UpdateDebugOverlay(GE_Component.GameTime gameTime)
    {
        if (fpsText == null && sceneInfoText == null)
        {
            return;
        }

        overlayTimer += gameTime.deltaTime;
        overlayFrameCount++;

        if (overlayTimer < OverlayRefreshInterval)
        {
            return;
        }

        float fps = overlayFrameCount / overlayTimer;
        overlayTimer = 0f;
        overlayFrameCount = 0;

        if (fpsText != null)
        {
            fpsText.Text = $"FPS: {fps:F0}";
        }

        if (sceneInfoText != null)
        {
            sceneInfoText.Text = BuildSceneAssetsInfo();
        }
    }

    /// <summary>
    /// 生成 SceneAssets 信息文本：场景名、GameObject 数量及各对象的组件数。
    /// </summary>
    private string BuildSceneAssetsInfo()
    {
        GE_SceneAssets assets = Scene.sceneAssets;

        StringBuilder sb = new StringBuilder();
        sb.Append("SceneAssets\n");
        sb.Append($"Scene: {Scene.name} (id {Scene.id})\n");
        sb.Append($"GameObjects: {assets.gameObjectList.Count}\n");

        foreach (GE_GameObject gameObject in assets.gameObjectList)
        {
            sb.Append($"- {gameObject.name} [id {gameObject.id}] {gameObject.componentMap.Count} comps\n");
        }

        return sb.ToString();
    }

    /// <summary>
    /// 创建一个 UI 面板：四边形网格 + uColor 材质 + Layer=UI + GE_UIRect 锚点定位。
    /// 面板中心贴到 anchor + offset（像素，屏幕中心坐标系，Y 向上），窗口尺寸变化时自动重算。
    /// </summary>
    private GE_GameObject CreateUIPanel(string name, GE_Mesh quadMesh, GE_UIRenderPipline pipline,
        GE_UIAnchor anchor, Vector2 offset, Vector2 size, Vector4 color)
    {
        var panel = new GE_GameObject(name);

        var panelFilter = panel.appendComponent<GE_MeshFilter>();
        panelFilter.Mesh = quadMesh;

        var panelMaterial = new GE_Material(pipline.UIShader);
        panelMaterial.Properties.Vector4Properties["uColor"] = color;

        var panelRenderer = panel.appendComponent<GE_MeshRenderer>();
        panelRenderer.Material = panelMaterial;

        panel.appendComponent<GE_GameObjectProps>().SetLayer(GE_RenderLayers.UI);

        var panelRect = panel.appendComponent<GE_UIRect>();
        panelRect.Anchor = anchor;
        panelRect.Offset = offset;
        panelRect.Size = size;

        return panel;
    }
}