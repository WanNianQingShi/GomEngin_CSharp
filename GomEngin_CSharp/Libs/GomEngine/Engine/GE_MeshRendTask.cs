using System;
using System.Collections.Generic;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using GomEngin_CSharp.Libs.GomEngine.BuiltinComponent;

namespace GomEngin_CSharp.Libs.GomEngine;

public class GE_MeshRendTask : GE_RendTask
{
    public GE_SceneAssets SceneAssets;
    public int Width = 1024;
    public int Height = 768;

    private int VAO;
    private int VBO;
    private int EBO;

    public GE_MeshRendTask(int width, int height)
    {
        Width = width;
        Height = height;
        OutputRT0 = new GE_2DRenderTexture();
        OutputRT0.QuickInit(Width, Height, PixelType.UnsignedByte, PixelInternalFormat.Rgba8, PixelFormat.Rgba, true);
        OutputRT0.Create();
    }

    public override void Rend()
    {
        if (SceneAssets == null || SceneAssets.gameObjectList == null) return;

        GE_Camera camera = GE_Camera.Main;
        if (camera == null) return;

        EnsureOutputSize();

        GL.BindFramebuffer(FramebufferTarget.Framebuffer, OutputRT0.FBO);
        GL.Viewport(0, 0, Width, Height);
        camera.SetViewportSize(Width, Height);

        switch (camera.clearFlags)
        {
            case CameraClearFlags.SolidColor:
                GL.ClearColor(camera.backgroundColor);
                GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
                break;
            case CameraClearFlags.Depth:
                GL.Clear(ClearBufferMask.DepthBufferBit);
                break;
            case CameraClearFlags.Nothing:
                break;
        }

        GL.Enable(EnableCap.DepthTest);
        GL.DepthFunc(DepthFunction.Less);

        Matrix4 viewMatrix = camera.ViewMatrix;
        Matrix4 projectionMatrix = camera.ProjectionMatrix;
        Matrix4 vpMatrix = camera.VPMatrix;

        foreach (GE_GameObject gameObject in SceneAssets.gameObjectList)
        {
            if (!gameObject.active) continue;

            GE_MeshFilter meshFilter = gameObject.getComponent<GE_MeshFilter>();
            GE_MeshRenderer meshRenderer = gameObject.getComponent<GE_MeshRenderer>();
            GE_GameObjectProps gameObjectProps = gameObject.getComponent<GE_GameObjectProps>();

            if (meshFilter == null || meshRenderer == null) continue;
            if (meshFilter.Mesh == null || meshRenderer.Material == null) continue;
            if (!meshFilter.active || !meshRenderer.active) continue;
            if (camera.cullingMask != -1 && ((1<<gameObjectProps.Layer) & camera.cullingMask)==0x0) continue;

            GE_Transform transform = gameObject.getComponent<GE_Transform>();
            if (transform == null) continue;

            Matrix4 modelMatrix = transform.WorldMatrix;
            Matrix4 mvpMatrix = modelMatrix * vpMatrix;
            meshRenderer.Material.Shader.Use();
            meshRenderer.Material.Shader.SetMatrix4("uMVP", mvpMatrix);
            meshRenderer.Material.Shader.SetMatrix4("uModel", modelMatrix);
            meshRenderer.Material.Shader.SetMatrix4("uView", viewMatrix);
            meshRenderer.Material.Shader.SetMatrix4("uProjection", projectionMatrix);

            meshRenderer.Material.ExecuteAllDeliverPropertyToShaderActions();

            BindMeshAndDraw(meshFilter.Mesh, meshRenderer.Material);
        }

        GL.Disable(EnableCap.DepthTest);
        GraphicTool.ClearAllBinding();
    }

    private void EnsureOutputSize()
    {
        if (OutputRT0 != null && OutputRT0.Width == Width && OutputRT0.Height == Height)
        {
            return;
        }

        OutputRT0?.Destroy();
        OutputRT0 = new GE_2DRenderTexture();
        OutputRT0.QuickInit(Width, Height, PixelType.UnsignedByte, PixelInternalFormat.Rgba8, PixelFormat.Rgba, true);
        OutputRT0.Create();
    }

    private void BindMeshAndDraw(GE_Mesh mesh, GE_Material material)
    {
        if (mesh.vertices.Count == 0 || mesh.frags.Count == 0) return;

        VAO = GL.GenVertexArray();
        GL.BindVertexArray(VAO);

        VBO = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ArrayBuffer, VBO);

        float[] vertexData = new float[mesh.vertices.Count * (3 + 3 + 3 + 2)];
        int index = 0;

        for (int i = 0; i < mesh.vertices.Count; i++)
        {
            vertexData[index++] = mesh.vertices[i].X;
            vertexData[index++] = mesh.vertices[i].Y;
            vertexData[index++] = mesh.vertices[i].Z;

            if (i < mesh.normals.Count)
            {
                vertexData[index++] = mesh.normals[i].X;
                vertexData[index++] = mesh.normals[i].Y;
                vertexData[index++] = mesh.normals[i].Z;
            }
            else
            {
                vertexData[index++] = 0;
                vertexData[index++] = 1;
                vertexData[index++] = 0;
            }

            if (i < mesh.tangents.Count)
            {
                vertexData[index++] = mesh.tangents[i].X;
                vertexData[index++] = mesh.tangents[i].Y;
                vertexData[index++] = mesh.tangents[i].Z;
            }
            else
            {
                vertexData[index++] = 1;
                vertexData[index++] = 0;
                vertexData[index++] = 0;
            }

            if (i < mesh.uv0.Count)
            {
                vertexData[index++] = mesh.uv0[i].X;
                vertexData[index++] = mesh.uv0[i].Y;
            }
            else
            {
                vertexData[index++] = 0;
                vertexData[index++] = 0;
            }
        }

        GL.BufferData(BufferTarget.ArrayBuffer, vertexData.Length * sizeof(float), vertexData, BufferUsageHint.StaticDraw);

        var vertexAttribProfiles = new List<GE_VertexAttribProfile>
        {
            new ("aPos", 3),
            new ("aNormal", 3),
            new ("aTangent", 3),
            new ("aUV", 2)
        };

        material.Shader.QiuckSetVertexAttribPointer(vertexAttribProfiles);

        EBO = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ElementArrayBuffer, EBO);

        uint[] indices = new uint[mesh.frags.Count * 3];
        for (int i = 0; i < mesh.frags.Count; i++)
        {
            indices[i * 3] = (uint)mesh.frags[i].X;
            indices[i * 3 + 1] = (uint)mesh.frags[i].Y;
            indices[i * 3 + 2] = (uint)mesh.frags[i].Z;
        }

        GL.BufferData(BufferTarget.ElementArrayBuffer, indices.Length * sizeof(uint), indices, BufferUsageHint.StaticDraw);

        GL.DrawElements(PrimitiveType.Triangles, indices.Length, DrawElementsType.UnsignedInt, 0);

        GL.DeleteBuffer(VBO);
        GL.DeleteBuffer(EBO);
        GL.DeleteVertexArray(VAO);
    }
}