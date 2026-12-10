using OpenTK.Mathematics;

namespace GomEngin_CSharp.Libs.GomEngine.UI;

/// <summary>
/// 屏幕锚点：元素相对屏幕边界定位的参考点。
/// </summary>
public enum GE_UIAnchor
{
    TopLeft,
    TopCenter,
    TopRight,
    MiddleLeft,
    Center,
    MiddleRight,
    BottomLeft,
    BottomCenter,
    BottomRight
}

/// <summary>
/// 锚点换算工具：把「锚点 + 像素偏移」换算成屏幕中心坐标系或左上原点像素坐标。
/// </summary>
public static class GE_UIAnchorUtil
{
    /// <summary>
    /// 锚点在屏幕中心坐标系（原点为屏幕中心，Y 向上）下的位置。
    /// </summary>
    public static Vector2 GetAnchorPoint(GE_UIAnchor anchor, float screenWidth, float screenHeight)
    {
        float x = anchor switch
        {
            GE_UIAnchor.TopLeft or GE_UIAnchor.MiddleLeft or GE_UIAnchor.BottomLeft => -screenWidth * 0.5f,
            GE_UIAnchor.TopRight or GE_UIAnchor.MiddleRight or GE_UIAnchor.BottomRight => screenWidth * 0.5f,
            _ => 0f,
        };

        float y = anchor switch
        {
            GE_UIAnchor.TopLeft or GE_UIAnchor.TopCenter or GE_UIAnchor.TopRight => screenHeight * 0.5f,
            GE_UIAnchor.BottomLeft or GE_UIAnchor.BottomCenter or GE_UIAnchor.BottomRight => -screenHeight * 0.5f,
            _ => 0f,
        };

        return new Vector2(x, y);
    }

    /// <summary>
    /// 面板中心点（屏幕中心坐标系，Y 向上）：锚点 + offset（X 向右、Y 向上）。
    /// </summary>
    public static Vector2 ResolveCentered(GE_UIAnchor anchor, Vector2 offset, float screenWidth, float screenHeight)
    {
        return GetAnchorPoint(anchor, screenWidth, screenHeight) + offset;
    }

    /// <summary>
    /// 文本块左上角（像素，左上原点，Y 向下）：锚点 + offset（X 向右、Y 向下）。
    /// </summary>
    public static Vector2 ResolveTopLeft(GE_UIAnchor anchor, Vector2 offset, float screenWidth, float screenHeight)
    {
        Vector2 anchorPoint = GetAnchorPoint(anchor, screenWidth, screenHeight);
        return new Vector2(screenWidth * 0.5f + anchorPoint.X, screenHeight * 0.5f - anchorPoint.Y) + offset;
    }
}
