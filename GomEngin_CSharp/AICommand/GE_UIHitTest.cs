using System.Collections.Generic;
using OpenTK.Mathematics;

namespace GomEngin_CSharp.AICommand;

/// <summary>
/// 屏幕像素矩形（左上原点，Y 向下），UI 布局与点击检测的公共几何类型。
/// </summary>
public struct GE_UIBox
{
    public Vector2 TopLeft;
    public Vector2 Size;

    public GE_UIBox(Vector2 topLeft, Vector2 size)
    {
        TopLeft = topLeft;
        Size = size;
    }

    public float Left => TopLeft.X;
    public float Top => TopLeft.Y;
    public float Right => TopLeft.X + Size.X;
    public float Bottom => TopLeft.Y + Size.Y;
    public Vector2 Center => TopLeft + Size * 0.5f;

    public GE_UIBox Offset(Vector2 delta)
    {
        return new GE_UIBox(TopLeft + delta, Size);
    }

    /// <summary>
    /// 四周向内收缩（负值即向外扩张）。
    /// </summary>
    public GE_UIBox Inset(float amount)
    {
        return new GE_UIBox(TopLeft + new Vector2(amount, amount), Size - new Vector2(amount * 2f, amount * 2f));
    }
}

/// <summary>
/// UI 点击检测工具：所有矩形均为「屏幕像素 + 左上原点 + Y 向下」，与 GE_Input.MousePosition 同一坐标系。
/// 本应用的卡片点击、返回按钮点击都走这里，绘制与命中判定共用同一份 GE_UIBox，
/// 因此不会出现「画在这里、点在那里」的错位。
/// </summary>
public static class GE_UIHitTest
{
    /// <summary>
    /// 点是否落在矩形内（边界算命中）。topLeft/size 均为像素。
    /// </summary>
    public static bool ContainsPoint(Vector2 point, Vector2 topLeft, Vector2 size)
    {
        return point.X >= topLeft.X && point.X <= topLeft.X + size.X &&
               point.Y >= topLeft.Y && point.Y <= topLeft.Y + size.Y;
    }

    /// <summary>
    /// 点是否落在矩形内（边界算命中）。
    /// </summary>
    public static bool ContainsPoint(Vector2 point, GE_UIBox box)
    {
        return ContainsPoint(point, box.TopLeft, box.Size);
    }

    /// <summary>
    /// 按绘制顺序从后往前查找第一个被点中的矩形，返回下标；未命中返回 -1。
    /// 后绘制的元素位于上层，所以命中优先级更高。
    /// </summary>
    public static int FindTopmostHit(Vector2 point, IReadOnlyList<GE_UIBox> boxes)
    {
        if (boxes == null)
        {
            return -1;
        }

        for (int i = boxes.Count - 1; i >= 0; i--)
        {
            if (ContainsPoint(point, boxes[i]))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// 鼠标是否停留在窗口内（避免鼠标移出窗口后仍保持悬停高亮）。
    /// </summary>
    public static bool IsPointInsideScreen(Vector2 point, float screenWidth, float screenHeight)
    {
        return point.X >= 0f && point.Y >= 0f && point.X < screenWidth && point.Y < screenHeight;
    }
}