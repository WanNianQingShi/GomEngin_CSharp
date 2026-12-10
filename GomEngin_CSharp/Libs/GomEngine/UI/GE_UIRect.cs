using GomEngin_CSharp.Libs.GomEngine.BuiltinComponent;
using OpenTK.Mathematics;

namespace GomEngin_CSharp.Libs.GomEngine.UI;

/// <summary>
/// UI 矩形定位组件：按「屏幕锚点 + 像素偏移」绝对定位，窗口尺寸变化时每帧重新换算。
/// 面板中心贴到 Anchor + Offset；坐标为屏幕中心坐标系（Y 向上），1 单位 = 1 像素。
/// </summary>
public class GE_UIRect : GE_Component
{
    /// <summary>
    /// 定位锚点（面板中心贴到该锚点 + Offset）。
    /// </summary>
    public GE_UIAnchor Anchor = GE_UIAnchor.TopLeft;

    /// <summary>
    /// 相对锚点的偏移（像素，X 向右、Y 向上）。
    /// </summary>
    public Vector2 Offset = Vector2.Zero;

    /// <summary>
    /// 面板尺寸（像素）。
    /// </summary>
    public Vector2 Size = new Vector2(100f, 100f);

    private GE_Transform? transform;

    public GE_UIRect()
    {
        this.name = "UI Rect";
    }

    public override void Start()
    {
        base.Start();

        transform = gameObject.getComponent<GE_Transform>();
        Apply();
    }

    public override void Updata(GameTime gameTime)
    {
        base.Updata(gameTime);

        // 每帧按当前窗口尺寸重算，窗口缩放后仍贴住锚点
        Apply();
    }

    /// <summary>
    /// 按当前屏幕尺寸重新计算面板中心与缩放。
    /// </summary>
    public void Apply()
    {
        if (transform == null)
        {
            return;
        }

        Vector2 center = GE_UIAnchorUtil.ResolveCentered(Anchor, Offset, GE_Camera.ScreenWidth, GE_Camera.ScreenHeight);
        transform.position = new Vector3(center.X, center.Y, 0f);
        transform.scale = new Vector3(Size.X, Size.Y, 1f);
    }
}
