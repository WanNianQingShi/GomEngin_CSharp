using System.Collections.Generic;
using GomEngin_CSharp.Libs.GomEngine;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace GomEngin_CSharp.AICommand;

/// <summary>
/// UI 绘制器（应用层实现，不改动引擎底层）。
/// 用一张全屏四边形 + 圆角矩形 SDF 片元着色器（Assets/Shader/Custom/ShaderToy/UIPanel）画出：
/// 圆角面板、渐变、描边、悬停光晕，以及把离屏纹理（ShaderToy 缩略图）贴进卡片。
/// 每个元素都是一次全屏四边形绘制，矩形由 uRect 传入，着色器在矩形外 discard。
/// </summary>
public class GE_UIPainter
{
    private readonly GE_Shader panelShader;
    private readonly GE_Material panelMaterial;

    private int vao;
    private int vbo;
    private int ebo;

    private static readonly List<GE_VertexAttribProfile> VertexAttribProfiles = new List<GE_VertexAttribProfile>
    {
        new GE_VertexAttribProfile("aPos", 2),
    };

    public GE_UIPainter()
    {
        panelShader = new GE_Shader(
            "Assets/Shader/Custom/ShaderToy/Fullscreen.vert",
            "Assets/Shader/Custom/ShaderToy/UIPanel.frag");
        panelMaterial = new GE_Material(panelShader);

        float[] vertices =
        {
            -1f, 1f,
            -1f, -1f,
            1f, -1f,
            1f, 1f,
        };
        uint[] indices = { 0, 1, 2, 0, 2, 3 };

        vao = GL.GenVertexArray();
        vbo = GL.GenBuffer();
        ebo = GL.GenBuffer();

        GL.BindVertexArray(vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);
        GL.BufferData(BufferTarget.ArrayBuffer, vertices.Length * sizeof(float), vertices, BufferUsageHint.StaticDraw);
        GL.BindBuffer(BufferTarget.ElementArrayBuffer, ebo);
        GL.BufferData(BufferTarget.ElementArrayBuffer, indices.Length * sizeof(uint), indices, BufferUsageHint.StaticDraw);
        panelShader.QiuckSetVertexAttribPointer(VertexAttribProfiles);
        GL.BindVertexArray(0);
    }

    /// <summary>
    /// 用任意着色器画一张铺满当前视口的全屏四边形（顶点属性契约 aPos）。
    /// 调用方负责绑定 FBO、设置视口与清理颜色，以及上传该着色器自己的 uniform。
    /// </summary>
    public void DrawFullscreen(GE_Shader shader)
    {
        GL.BindVertexArray(vao);
        // 必须重新绑定 VBO：VertexAttribPointer 捕获的是当前绑定的 ArrayBuffer，
        // 若此时绑的是 0（引擎 Blit 后会 ClearAllBinding），顶点属性会指向空缓冲导致 DrawElements 崩溃。
        GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);
        GL.BindBuffer(BufferTarget.ElementArrayBuffer, ebo);
        shader.QiuckSetVertexAttribPointer(VertexAttribProfiles);
        GL.DrawElements(PrimitiveType.Triangles, 6, DrawElementsType.UnsignedInt, 0);
        GL.BindVertexArray(0);
    }

    /// <summary>
    /// 画一个圆角面板。坐标单位为像素、左上原点、Y 向下。
    /// </summary>
    /// <param name="screenSize">当前渲染目标尺寸（像素）。</param>
    /// <param name="box">面板矩形。</param>
    /// <param name="colorTop">顶部颜色（含 alpha）。</param>
    /// <param name="colorBottom">底部颜色（含 alpha），与顶部做垂直渐变。</param>
    /// <param name="radius">圆角半径（像素）。</param>
    /// <param name="borderWidth">描边宽度（像素，0 表示无描边）。</param>
    /// <param name="borderColor">描边颜色（alpha 控制强度）。</param>
    /// <param name="hover">悬停强度 0..1，产生内发光。</param>
    /// <param name="texture">可选：贴到面板上的离屏纹理（如 ShaderToy 缩略图）。</param>
    /// <param name="tint">纹理色调（alpha 为纹理不透明度）。</param>
    /// <param name="scrim">纹理底部压暗强度 0..1。</param>
    public void DrawPanel(
        Vector2 screenSize,
        GE_UIBox box,
        Vector4 colorTop,
        Vector4 colorBottom,
        float radius = 16f,
        float borderWidth = 0f,
        Vector4 borderColor = default,
        float hover = 0f,
        GE_2DRenderTexture? texture = null,
        Vector4 tint = default,
        float scrim = 0f)
    {
        if (box.Size.X <= 0f || box.Size.Y <= 0f)
        {
            return;
        }

        if (borderColor == default)
        {
            borderColor = new Vector4(1f, 1f, 1f, 0.08f);
        }

        if (tint == default)
        {
            tint = Vector4.One;
        }

        GE_Material.MaterialProperty props = panelMaterial.Properties;

        props.Vector2Properties["uResolution"] = screenSize;
        props.Vector4Properties["uRect"] = new Vector4(box.TopLeft.X, box.TopLeft.Y, box.Size.X, box.Size.Y);
        props.Vector4Properties["uColorTop"] = colorTop;
        props.Vector4Properties["uColorBottom"] = colorBottom;
        props.FloatProperties["uRadius"] = radius;
        props.FloatProperties["uBorderWidth"] = borderWidth;
        props.Vector4Properties["uBorderColor"] = borderColor;
        props.FloatProperties["uHover"] = hover;
        props.IntProperties["uUseTexture"] = texture != null ? 1 : 0;
        props.Vector4Properties["uTint"] = tint;
        props.FloatProperties["uScrim"] = scrim;

        props.RenderTextureProperties.Clear();
        if (texture != null)
        {
            props.RenderTextureProperties["uTexture0"] = texture;
        }

        panelShader.Use();
        panelMaterial.DeliverPropertyToShader(props);
        DrawFullscreen(panelShader);
    }
}