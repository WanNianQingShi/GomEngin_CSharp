using System;
using OpenTK.Graphics.OpenGL4;
using StbImageSharp;

namespace GomEngin_CSharp.Libs.GomEngine;

public class GE_2DRenderTexture {
    
    public bool EnableDepth = true;
    public int Height = 512;
    public int Width = 512;
    public PixelFormat PixelFormat = PixelFormat.Rgba;
    public PixelInternalFormat PixelInternalFormat = PixelInternalFormat.Rgba8;
    public PixelType PixelType = PixelType.UnsignedByte;
    public TextureWrapMode TextureWrapMode = TextureWrapMode.ClampToEdge;
    public TextureMagFilter TextureMagFilter = TextureMagFilter.Linear;
    public ImageResult ImageResource;
    
    public int GLTextureID { get; private set; }
    public int FBO { get; private set; } = 0;
    public int DepthRBO { get; private set; } = 0;

    public GE_2DRenderTexture(ImageResult imageResource=null)
    {
        ImageResource = imageResource;
        if (imageResource != null)
        {
            // Make sure texture dimensions and formats match the source image
            Width = imageResource.Width;
            Height = imageResource.Height;
            PixelFormat = PixelFormat.Rgba;
            PixelInternalFormat = PixelInternalFormat.Rgba8;
            PixelType = PixelType.UnsignedByte;
        }
    }
    

    public void QuickInit(int Width, int Height, PixelType PixelType, PixelInternalFormat PixelInternalFormat,
        PixelFormat PixelFormat, bool EnableDepth)
    {
        this.Width = Width;
        this.Height = Height;
        this.PixelInternalFormat = PixelInternalFormat;
        this.PixelFormat = PixelFormat;
        this.PixelType = PixelType;
        this.EnableDepth = EnableDepth;
    }

    public void Create()
    {
        if (GLTextureID != 0 || FBO != 0)
        {
            Destroy();
        }

        GLTextureID = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, GLTextureID);
        
        if (ImageResource != null)
        {
            GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat, Width, Height, 0, PixelFormat, PixelType, ImageResource.Data);
        }
        else
        {
            GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat, Width, Height, 0, PixelFormat, PixelType, IntPtr.Zero);
        }

        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)this.TextureMagFilter);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)this.TextureWrapMode);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)this.TextureWrapMode);

        // Create framebuffer and attach texture
        FBO = GL.GenFramebuffer();
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, FBO);
        GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0,
            TextureTarget.Texture2D, GLTextureID, 0);

        // Optional depth renderbuffer
        if (EnableDepth)
        {
            DepthRBO = GL.GenRenderbuffer();
            GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, DepthRBO);
            GL.RenderbufferStorage(RenderbufferTarget.Renderbuffer, RenderbufferStorage.DepthComponent24, Width,
                Height);
            GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment,
                RenderbufferTarget.Renderbuffer, DepthRBO);
            GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, 0);
        }

        // Check completeness
        CheckFBOStatus();

        // Unbind
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        GL.BindTexture(TextureTarget.Texture2D, 0);
    }

    public void Destroy()
    {
        if (DepthRBO != 0)
        {
            GL.DeleteRenderbuffer(DepthRBO);
            DepthRBO = 0;
        }

        if (FBO != 0)
        {
            GL.DeleteFramebuffer(FBO);
            FBO = 0;
        }

        if (GLTextureID != 0)
        {
            GL.DeleteTexture(GLTextureID);
            GLTextureID = 0;
        }
    }

    private void CheckFBOStatus()
    {
        FramebufferErrorCode status = GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
        if (status != FramebufferErrorCode.FramebufferComplete)
        {
            // 处理错误
            throw new Exception($"FBO Error: {status}");
        }
    }
    
}



public class GraphicTool
{
    private static dynamic VertexAttribProfiles = new List<GE_VertexAttribProfile>
    {
        new("aPos", 2),
        new("aUV", 2)
    };
    
    //将贴图source复制给贴图destination
    public static void Blit(GE_Material material, GE_2DRenderTexture source, GE_2DRenderTexture destination)
    {
        float[] vertices =
        {
            -1.0f, 1.0f, 0.0f, 1.0f,
            -1.0f, -1.0f, 0.0f, 0.0f,
            1.0f, -1.0f, 1.0f, 0.0f,
            1.0f, 1.0f, 1.0f, 1.0f
        };
        uint[] indices = { 0, 1, 2, 0, 2, 3 };

        int VBO = GL.GenBuffer();
        int VAO = GL.GenVertexArray();
        int EBO = GL.GenBuffer();

        GL.BindVertexArray(VAO);

        GL.BindBuffer(BufferTarget.ArrayBuffer, VBO);
        GL.BufferData(BufferTarget.ArrayBuffer, vertices.Length * sizeof(float), vertices, BufferUsageHint.StaticDraw);

        GL.BindBuffer(BufferTarget.ElementArrayBuffer, EBO);
        GL.BufferData(BufferTarget.ElementArrayBuffer, indices.Length * sizeof(uint), indices, BufferUsageHint.StaticDraw);

        material.Shader.QiuckSetVertexAttribPointer(VertexAttribProfiles);

        // Bind destination framebuffer and set viewport
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, destination.FBO);
        GL.Viewport(0, 0, destination.Width, destination.Height);

        GL.ClearColor(0f, 0f, 0f, 1f);
        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
        
        material.Properties.RenderTextureProperties["uTexture0"] = source;
        
        material.UseShader();

        // Draw
        GL.DrawElements(PrimitiveType.Triangles, indices.Length, DrawElementsType.UnsignedInt, 0);

        // Cleanup bindings
        ClearAllBinding();

        // Delete temporary buffers
        GL.DeleteBuffer(VBO);
        GL.DeleteBuffer(EBO);
        GL.DeleteVertexArray(VAO);
    }
    
    //将贴图source复制给贴图destination(无材质)
    public static void BlitNoMaterial(GE_2DRenderTexture source, GE_2DRenderTexture destination)
    {
        float[] vertices =
        {
            -1.0f, 1.0f, 0.0f, 1.0f,
            -1.0f, -1.0f, 0.0f, 0.0f,
            1.0f, -1.0f, 1.0f, 0.0f,
            1.0f, 1.0f, 1.0f, 1.0f
        };
        uint[] indices = { 0, 1, 2, 0, 2, 3 };

        int VBO = GL.GenBuffer();
        int VAO = GL.GenVertexArray();
        int EBO = GL.GenBuffer();

        GL.BindVertexArray(VAO);

        GL.BindBuffer(BufferTarget.ArrayBuffer, VBO);
        GL.BufferData(BufferTarget.ArrayBuffer, vertices.Length * sizeof(float), vertices, BufferUsageHint.StaticDraw);

        GL.BindBuffer(BufferTarget.ElementArrayBuffer, EBO);
        GL.BufferData(BufferTarget.ElementArrayBuffer, indices.Length * sizeof(uint), indices, BufferUsageHint.StaticDraw);
        
        GE_Shader shader = new GE_Shader("Assets/Shader/BlitTexture/BlitTexture");
        
        GE_Material material = new GE_Material(shader);

        material.Shader.QiuckSetVertexAttribPointer(VertexAttribProfiles);

        // Bind destination framebuffer and set viewport
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, destination.FBO);
        GL.Viewport(0, 0, destination.Width, destination.Height);

        GL.ClearColor(0f, 0f, 0f, 1f);
        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
        
        material.Properties.RenderTextureProperties["uTexture0"] = source;
        
        material.UseShader();

        // Draw
        GL.DrawElements(PrimitiveType.Triangles, indices.Length, DrawElementsType.UnsignedInt, 0);

        // Cleanup bindings
        ClearAllBinding();

        // Delete temporary buffers
        GL.DeleteBuffer(VBO);
        GL.DeleteBuffer(EBO);
        GL.DeleteVertexArray(VAO);
    }
    
    //将贴图source输出到屏幕
    public static void RenderToScreen(GE_Material material, GE_2DRenderTexture source,int screenWidth,int screenHeight)
    {
        float[] vertices =
        {
            -1.0f, 1.0f, 0.0f, 1.0f,
            -1.0f, -1.0f, 0.0f, 0.0f,
            1.0f, -1.0f, 1.0f, 0.0f,
            1.0f, 1.0f, 1.0f, 1.0f
        };
        
        uint[] indices = { 0, 1, 2, 0, 2, 3 };

        int VBO = GL.GenBuffer();
        int VAO = GL.GenVertexArray();
        int EBO = GL.GenBuffer();

        GL.BindVertexArray(VAO);

        GL.BindBuffer(BufferTarget.ArrayBuffer, VBO);
        GL.BufferData(BufferTarget.ArrayBuffer, vertices.Length * sizeof(float), vertices, BufferUsageHint.StaticDraw);

        GL.BindBuffer(BufferTarget.ElementArrayBuffer, EBO);
        GL.BufferData(BufferTarget.ElementArrayBuffer, indices.Length * sizeof(uint), indices, BufferUsageHint.StaticDraw);


        material.Shader.QiuckSetVertexAttribPointer(VertexAttribProfiles);

        // Bind destination framebuffer and set viewport
        GL.Viewport(0, 0, screenWidth, screenHeight);

        GL.ClearColor(0f, 0f, 0f, 1f);
        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

        material.Properties.RenderTextureProperties["uTexture0"] = source;

        material.UseShader();


        // Draw
        GL.DrawElements(PrimitiveType.Triangles, indices.Length, DrawElementsType.UnsignedInt, 0);

        // Cleanup bindings
        ClearAllBinding();

        // Delete temporary buffers
        GL.DeleteBuffer(VBO);
        GL.DeleteBuffer(EBO);
        GL.DeleteVertexArray(VAO);
    }

    public static void ClearAllBinding()
    {
        GL.BindVertexArray(0);
        GL.BindBuffer(BufferTarget.ArrayBuffer, 0);
        GL.BindBuffer(BufferTarget.ElementArrayBuffer, 0);
        GL.BindTexture(TextureTarget.Texture2D, 0);
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
    }


}