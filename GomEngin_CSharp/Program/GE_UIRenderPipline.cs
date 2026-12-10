using GomEngin_CSharp.Libs.GomEngine;
using GomEngin_CSharp.Libs.GomEngine.BuiltinComponent;
using GomEngin_CSharp.Libs.GomEngine.UI;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace GomEngin_CSharp.Program;

/// <summary>
/// 正交 UI 渲染管线（挂在独立的 UI 相机上）：
/// 1. 只渲染 UI 层（GE_GameObjectProps.Layer == UILayer）的对象；
/// 2. 关闭深度测试，按 alpha 混合绘制到独立的 CameraTargetColorRT；
/// 3. IgnorePresentLimit = true，Present() 时不清理屏幕，直接把 UI 结果叠加到主相机画面上。
/// 渲染顺序由相机在场景列表中的顺序决定：UI 相机应最后加入场景，从而在主相机之后渲染。
/// </summary>
public class GE_UIRenderPipline : GE_CameraRenderPipline
{
    /// <summary>
    /// 本管线负责渲染的 Layer（与 GE_GameObjectProps.Layer 对应）。
    /// </summary>
    public int UILayer = GE_RenderLayers.UI;

    /// <summary>
    /// UI 着色器：供演示代码创建“只承载 uColor 数据”的材质时复用。
    /// </summary>
    public GE_Shader UIShader => uiShader;

    /// <summary>
    /// 叠加在 UI 层面的文字（按列表顺序绘制，坐标单位为像素、左上原点）。
    /// </summary>
    public List<GE_TextRenderer> Texts = new List<GE_TextRenderer>();

    /// <summary>
    /// 像素对齐文字（演示层实现，绘制顺序在 Texts 之后）：四边形取整到整数像素、1:1 时用 Nearest 采样，避免发虚。
    /// </summary>
    public List<GE_CrispTextRenderer> CrispTexts = new List<GE_CrispTextRenderer>();

    private GE_Shader uiShader;
    private GE_Material uiMaterial;
    private GE_Material presentMaterial;

    public GE_UIRenderPipline(GE_GameProgram program) : base(program)
    {
        // UI 相机不参与“主相机才能上屏”的限制，强制输出到屏幕
        IgnorePresentLimit = true;
    }

    public override void InitPipline()
    {
        uiShader = new GE_Shader("Assets/Shader/UI/UISolid");
        uiMaterial = new GE_Material(uiShader);

        GE_Shader presentShader = new GE_Shader("Assets/Shader/BlitTexture/BlitTexture");
        presentMaterial = new GE_Material(presentShader);
    }

    public override void Execute()
    {
        int width = Width;
        int height = Height;

        if (width <= 0 || height <= 0)
        {
            return;
        }

        // 正交投影按像素对齐：y ∈ [-height/2, height/2]，x 按宽高比自动扩展
        Camera.SetViewportSize(width, height);
        Camera.orthographicSize = height * 0.5f;
        Camera.UpdateProjectionMatrix();

        // UI 不需要深度缓冲
        EnsureCameraTarget(width, height, false);

        GL.BindFramebuffer(FramebufferTarget.Framebuffer, CameraTargetColorRT.FBO);
        GL.Viewport(0, 0, width, height);
        GL.ClearColor(0f, 0f, 0f, 0f);
        GL.Clear(ClearBufferMask.ColorBufferBit);

        // 忽略深度测试，按 alpha 混合绘制。
        // 用 BlendFuncSeparate：RGB 预乘、alpha 正确累加，RT 内即预乘 alpha，
        // 供 Present() 阶段用 (One, OneMinusSrcAlpha) 上屏，避免覆盖率被平方导致文字边缘发虚变细。
        GL.Disable(EnableCap.DepthTest);
        GL.Enable(EnableCap.Blend);
        GL.BlendFuncSeparate(BlendingFactorSrc.SrcAlpha, BlendingFactorDest.OneMinusSrcAlpha,
            BlendingFactorSrc.One, BlendingFactorDest.OneMinusSrcAlpha);

        DrawUIObjects();

        // 文字与 UI 共用同一张渲染目标：深度测试已关闭，按 alpha 混合叠加
        foreach (GE_TextRenderer text in Texts)
        {
            text.Draw(width, height);
        }

        foreach (GE_CrispTextRenderer text in CrispTexts)
        {
            text.Draw(width, height);
        }

        GL.Disable(EnableCap.Blend);
        GraphicTool.ClearAllBinding();
    }

    public override void Present()
    {
        if (!IgnorePresentLimit)
        {
            base.Present();
            return;
        }

        if (CameraTargetColorRT == null)
        {
            return;
        }

        // 叠加到主相机画面：不清理屏幕，只做一次全屏混合。
        // RT 内已是预乘 alpha（见 Execute），因此上屏用预乘混合。
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        GL.Viewport(0, 0, GE_Camera.ScreenWidth, GE_Camera.ScreenHeight);
        GL.Disable(EnableCap.DepthTest);
        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.One, BlendingFactor.OneMinusSrcAlpha);

        DrawFullscreenQuad(CameraTargetColorRT);

        GL.Disable(EnableCap.Blend);
        GraphicTool.ClearAllBinding();
    }

    private void DrawUIObjects()
    {
        GE_SceneAssets sceneAssets = SceneAssets;
        if (sceneAssets == null || sceneAssets.gameObjectList == null)
        {
            return;
        }

        Matrix4 vpMatrix = Camera.VPMatrix;

        foreach (GE_GameObject gameObject in sceneAssets.gameObjectList)
        {
            if (!gameObject.active)
            {
                continue;
            }

            GE_GameObjectProps gameObjectProps = gameObject.getComponent<GE_GameObjectProps>();
            if (gameObjectProps == null || gameObjectProps.Layer != UILayer)
            {
                continue;
            }

            if (!Camera.IsLayerVisible(gameObjectProps.Layer))
            {
                continue;
            }

            GE_MeshFilter meshFilter = gameObject.getComponent<GE_MeshFilter>();
            GE_MeshRenderer meshRenderer = gameObject.getComponent<GE_MeshRenderer>();
            GE_Transform transform = gameObject.getComponent<GE_Transform>();

            if (meshFilter == null || meshRenderer == null || transform == null) continue;
            if (meshFilter.Mesh == null || meshRenderer.Material == null) continue;
            if (!meshFilter.active || !meshRenderer.active) continue;

            // 颜色从物体自身的材质取（uColor），未设置时用不透明白色
            Vector4 color = Vector4.One;
            if (meshRenderer.Material.Properties.Vector4Properties.TryGetValue("uColor", out Vector4 materialColor))
            {
                color = materialColor;
            }

            uiMaterial.Properties.Vector4Properties["uColor"] = color;

            uiShader.Use();
            uiShader.SetMatrix4("uMVP", transform.WorldMatrix * vpMatrix);
            uiMaterial.DeliverPropertyToShader(uiMaterial.Properties);

            DrawMesh(meshFilter.Mesh);
        }
    }

    private void DrawMesh(GE_Mesh mesh)
    {
        if (mesh.vertices.Count == 0 || mesh.frags.Count == 0)
        {
            return;
        }

        int vao = GL.GenVertexArray();
        GL.BindVertexArray(vao);

        int vbo = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);

        // UI 顶点布局：aPos(vec3) + aUV(vec2)
        float[] vertexData = new float[mesh.vertices.Count * 5];
        int index = 0;

        for (int i = 0; i < mesh.vertices.Count; i++)
        {
            vertexData[index++] = mesh.vertices[i].X;
            vertexData[index++] = mesh.vertices[i].Y;
            vertexData[index++] = mesh.vertices[i].Z;

            Vector2 uv = i < mesh.uv0.Count ? mesh.uv0[i] : Vector2.Zero;
            vertexData[index++] = uv.X;
            vertexData[index++] = uv.Y;
        }

        GL.BufferData(BufferTarget.ArrayBuffer, vertexData.Length * sizeof(float), vertexData, BufferUsageHint.StaticDraw);

        var vertexAttribProfiles = new List<GE_VertexAttribProfile>
        {
            new("aPos", 3),
            new("aUV", 2),
        };

        uiShader.QiuckSetVertexAttribPointer(vertexAttribProfiles);

        int ebo = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ElementArrayBuffer, ebo);

        uint[] indices = new uint[mesh.frags.Count * 3];
        for (int i = 0; i < mesh.frags.Count; i++)
        {
            indices[i * 3] = (uint)mesh.frags[i].X;
            indices[i * 3 + 1] = (uint)mesh.frags[i].Y;
            indices[i * 3 + 2] = (uint)mesh.frags[i].Z;
        }

        GL.BufferData(BufferTarget.ElementArrayBuffer, indices.Length * sizeof(uint), indices, BufferUsageHint.StaticDraw);

        GL.DrawElements(PrimitiveType.Triangles, indices.Length, DrawElementsType.UnsignedInt, 0);

        GL.DeleteBuffer(vbo);
        GL.DeleteBuffer(ebo);
        GL.DeleteVertexArray(vao);
    }

    private void DrawFullscreenQuad(GE_2DRenderTexture source)
    {
        float[] vertices =
        {
            -1.0f, 1.0f, 0.0f, 1.0f,
            -1.0f, -1.0f, 0.0f, 0.0f,
            1.0f, -1.0f, 1.0f, 0.0f,
            1.0f, 1.0f, 1.0f, 1.0f
        };
        uint[] indices = { 0, 1, 2, 0, 2, 3 };

        int vao = GL.GenVertexArray();
        GL.BindVertexArray(vao);

        int vbo = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);
        GL.BufferData(BufferTarget.ArrayBuffer, vertices.Length * sizeof(float), vertices, BufferUsageHint.StaticDraw);

        int ebo = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ElementArrayBuffer, ebo);
        GL.BufferData(BufferTarget.ElementArrayBuffer, indices.Length * sizeof(uint), indices, BufferUsageHint.StaticDraw);

        var vertexAttribProfiles = new List<GE_VertexAttribProfile>
        {
            new("aPos", 2),
            new("aUV", 2),
        };

        presentMaterial.Shader.QiuckSetVertexAttribPointer(vertexAttribProfiles);

        presentMaterial.Properties.RenderTextureProperties["uTexture0"] = source;
        presentMaterial.Shader.Use();
        presentMaterial.DeliverPropertyToShader(presentMaterial.Properties);

        GL.DrawElements(PrimitiveType.Triangles, indices.Length, DrawElementsType.UnsignedInt, 0);

        GL.DeleteBuffer(vbo);
        GL.DeleteBuffer(ebo);
        GL.DeleteVertexArray(vao);
    }
}
