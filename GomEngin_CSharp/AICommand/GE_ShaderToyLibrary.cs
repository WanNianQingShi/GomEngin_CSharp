using System.Collections.Generic;
using OpenTK.Mathematics;

namespace GomEngin_CSharp.AICommand;

/// <summary>
/// 一条 ShaderToy 收藏条目：描述、着色器路径与卡片配色。
/// ShaderPath 为不带扩展名的着色器前缀（引擎 GE_Shader 会拼 .vert/.frag），
/// 片元着色器必须是「ShaderToy 适配版」：声明 iResolution/iTime/iFrame/iMouse 并实现 mainImage。
/// </summary>
public class GE_ShaderToyEntry
{
    public string Title = "";
    public string Author = "";
    public string Category = "";
    public string Description = "";
    public string ShaderPath = "";

    /// <summary>
    /// 卡片配色（缩略图加载前的占位渐变 / 悬停光晕颜色），alpha 控制光晕强度。
    /// </summary>
    public Vector4 AccentA = new Vector4(0.25f, 0.6f, 1f, 0.10f);
    public Vector4 AccentB = new Vector4(0.8f, 0.3f, 1f, 0.08f);

    public GE_ShaderToyEntry(string title, string author, string category, string description, string shaderPath)
    {
        Title = title;
        Author = author;
        Category = category;
        Description = description;
        ShaderPath = shaderPath;
    }
}

/// <summary>
/// ShaderToy 收藏库：应用启动时读取的静态目录。
/// 新增收藏只需在这里追加一条，并把翻译好的着色器放进 Assets/Shader/Custom/ShaderToy/。
/// </summary>
public static class GE_ShaderToyLibrary
{
    private const string ShaderRoot = "Assets/Shader/Custom/ShaderToy/";

    public static readonly List<GE_ShaderToyEntry> Entries = new List<GE_ShaderToyEntry>
    {
        new GE_ShaderToyEntry(
            "Raymarching Primitives",
            "Inigo Quilez",
            "3D SDF · Raymarching",
            "基础距离场图元全家福：球、盒、圆环、胶囊、锥体与布尔运算。",
            ShaderRoot + "Raymarching")
        {
            AccentA = new Vector4(0.30f, 0.72f, 1.00f, 0.12f),
            AccentB = new Vector4(0.55f, 0.35f, 1.00f, 0.09f),
        },

        new GE_ShaderToyEntry(
            "Voxel Marching",
            "reinder",
            "Voxel · Noise",
            "体素晶格上的光线步进，用哈希噪声做抖动消除条带。",
            ShaderRoot + "VoxelMarching")
        {
            AccentA = new Vector4(0.35f, 1.00f, 0.78f, 0.12f),
            AccentB = new Vector4(0.20f, 0.60f, 1.00f, 0.09f),
        },

        new GE_ShaderToyEntry(
            "Rainy House",
            "Mic & Friends",
            "2D · Illustration",
            "雨夜小屋：SDF 绘制的扁平插画，雨滴与水面倒影会随时间流动。",
            ShaderRoot + "RainyHouse")
        {
            AccentA = new Vector4(1.00f, 0.62f, 0.32f, 0.12f),
            AccentB = new Vector4(1.00f, 0.30f, 0.55f, 0.09f),
        },
    };
}