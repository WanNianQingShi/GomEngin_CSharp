namespace GomEngin_CSharp.Program;

/// <summary>
/// 渲染层约定：Layer 编号与 GE_GameObjectProps.Layer 对应，供相机的 cullingMask 过滤。
/// Render layer conventions: layer index matches GE_GameObjectProps.Layer, filtered by camera cullingMask.
/// </summary>
public static class GE_RenderLayers
{
    /// <summary>
    /// 默认层。
    /// </summary>
    public const int Default = 0;

    /// <summary>
    /// 3D 场景物体层。
    /// </summary>
    public const int Scene3D = 1;

    /// <summary>
    /// UI 层：只由 UI 相机渲染。
    /// </summary>
    public const int UI = 2;

    /// <summary>
    /// 把 Layer 编号转换为 cullingMask 位掩码。
    /// </summary>
    public static int MaskOf(int layer)
    {
        return 1 << layer;
    }
}
