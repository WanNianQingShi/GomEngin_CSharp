namespace GomEngin_CSharp.Libs.GomEngine;

/// <summary>
/// 网格渲染 + 颜色调整的相机渲染管线。
/// 由原 GE_SimpleMeshRendProgram 中的渲染流程迁移而来：
/// GE_MeshRendTask 渲染场景网格 → GE_ColorAdjustmentRendTask 做后处理 → 结果写入 CameraTargerColorRT。
/// </summary>
public class GE_MeshColorAdjustRenderPipline : GE_CameraRenderPipline
{
    /// <summary>
    /// 场景网格渲染任务。
    /// </summary>
    public GE_MeshRendTask MeshRendTask;

    /// <summary>
    /// 颜色调整（后处理）任务。
    /// </summary>
    public GE_ColorAdjustmentRendTask ColorAdjustTask;

    public GE_MeshColorAdjustRenderPipline(GE_Camera camera, GE_Scene scene) : base(camera,scene)
    {
        MeshRendTask = new GE_MeshRendTask(Width, Height)
        {
            SceneAssets = scene.sceneAssets,
        };

        ColorAdjustTask = new GE_ColorAdjustmentRendTask(Width, Height)
        {
            PostExposure = 2,
            Enable = false,
        };

        CameraTargetColorRT = ColorAdjustTask.OutputRT0;
    }

    public override void Execute()
    {
        int width = Width;
        int height = Height;

        if (width <= 0 || height <= 0)
        {
            return;
        }

        MeshRendTask.Width = width;
        MeshRendTask.Height = height;
        MeshRendTask.Rend();

        ColorAdjustTask.Width = width;
        ColorAdjustTask.Height = height;
        ColorAdjustTask.InputRT0 = MeshRendTask.OutputRT0;
        ColorAdjustTask.Rend();

        CameraTargetColorRT = ColorAdjustTask.OutputRT0;
    }
}
