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

    public GE_MeshColorAdjustRenderPipline() : base()
    {
        
    }

    /// <summary>
    /// 创建管线并绑定所属游戏程序（场景资源的权威来源）。
    /// </summary>
    public GE_MeshColorAdjustRenderPipline(GE_GameProgram program) : base(program)
    {
        
    }
    
    public override void InitPipline()
    {
        // 重复 InitPipline 时先释放旧的渲染目标，避免 GL 资源泄漏
        MeshRendTask?.OutputRT0?.Destroy();
        ColorAdjustTask?.OutputRT0?.Destroy();

        MeshRendTask = new GE_MeshRendTask(Width, Height);

        ColorAdjustTask = new GE_ColorAdjustmentRendTask(Width, Height)
        {
            Enable = false,
        };

        // 场景资源直接取自 GE_GameProgram：程序构造时 Scene 已存在，挂载管线即可拿到，
        // 与相机 GameObject 是否已加入场景无关。
        GE_SceneAssets? sceneAssets = SceneAssets;
        if (sceneAssets != null)
        {
            MeshRendTask.SceneAssets = sceneAssets;
        }
        else
        {
            Console.WriteLine("GE_MeshColorAdjustRenderPipline: 管线未绑定有效的 GE_GameProgram，场景渲染将被跳过。");
        }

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
