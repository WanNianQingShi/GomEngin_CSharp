using System.Collections.Generic;
using OpenTK.Mathematics;
using OpenTK.Graphics.OpenGL4;

namespace GomEngin_CSharp.Libs.GomEngine;

public class GE_Material
{
    public class MaterialProperty
    {
        // Basic scalar types
        public Dictionary<string, int> IntProperties = new Dictionary<string, int>();
        public Dictionary<string, float> FloatProperties = new Dictionary<string, float>();
        public Dictionary<string, bool> BoolProperties = new Dictionary<string, bool>();

        // Vector types (matches GE_Shader.SetVector*)
        public Dictionary<string, Vector2> Vector2Properties = new Dictionary<string, Vector2>();
        public Dictionary<string, Vector3> Vector3Properties = new Dictionary<string, Vector3>();
        public Dictionary<string, Vector4> Vector4Properties = new Dictionary<string, Vector4>();

        // Matrix types (matches GE_Shader.SetMatrix*)
        public Dictionary<string, Matrix3> Matrix3Properties = new Dictionary<string, Matrix3>();
        public Dictionary<string, Matrix4> Matrix4Properties = new Dictionary<string, Matrix4>();

        // Array types (matches GE_Shader.SetFloatArray / SetIntArray)
        public Dictionary<string, float[]> FloatArrayProperties = new Dictionary<string, float[]>();
        public Dictionary<string, int[]> IntArrayProperties = new Dictionary<string, int[]>();

        // Texture references: integer texture unit or direct GL texture id
        public Dictionary<string, int> TextureProperties = new Dictionary<string, int>();
        // Render textures (helper wrapper type defined in the engine)
        public Dictionary<string, GE_2DRenderTexture> RenderTextureProperties = new Dictionary<string, GE_2DRenderTexture>();
    }

    public string Name = "New Material";
    public GE_Shader Shader;
    public MaterialProperty Properties = new MaterialProperty();

    public GE_Material(GE_Shader shader)
    {
        Shader = shader;
    }

    public void DeliverPropertyToShader()
    {
        if (Shader == null) return;

        // Scalars
        foreach (var kv in Properties.IntProperties)
        {
            Shader.SetInt(kv.Key, kv.Value);
        }

        foreach (var kv in Properties.FloatProperties)
        {
            Shader.SetFloat(kv.Key, kv.Value);
        }

        foreach (var kv in Properties.BoolProperties)
        {
            Shader.SetBool(kv.Key, kv.Value);
        }

        // Vectors
        foreach (var kv in Properties.Vector2Properties)
        {
            Shader.SetVector2(kv.Key, kv.Value);
        }

        foreach (var kv in Properties.Vector3Properties)
        {
            Shader.SetVector3(kv.Key, kv.Value);
        }

        foreach (var kv in Properties.Vector4Properties)
        {
            Shader.SetVector4(kv.Key, kv.Value);
        }

        // Matrices
        foreach (var kv in Properties.Matrix3Properties)
        {
            Shader.SetMatrix3(kv.Key, kv.Value);
        }

        foreach (var kv in Properties.Matrix4Properties)
        {
            Shader.SetMatrix4(kv.Key, kv.Value);
        }

        // Arrays
        foreach (var kv in Properties.FloatArrayProperties)
        {
            Shader.SetFloatArray(kv.Key, kv.Value);
        }

        foreach (var kv in Properties.IntArrayProperties)
        {
            Shader.SetIntArray(kv.Key, kv.Value);
        }

        // Textures: bind sequential texture units starting at 0
        int unit = 0;
        foreach (var kv in Properties.TextureProperties)
        {
            int texId = kv.Value;
            if (texId != 0)
            {
                var texUnit = TextureUnit.Texture0 + unit;
                GL.ActiveTexture(texUnit);
                GL.BindTexture(TextureTarget.Texture2D, texId);
                Shader.SetInt(kv.Key, unit);
                unit++;
            }
        }

        foreach (var kv in Properties.RenderTextureProperties)
        {
            var rt = kv.Value;
            if (rt != null && rt.GLTextureID != 0)
            {
                var texUnit = TextureUnit.Texture0 + unit;
                GL.ActiveTexture(texUnit);
                GL.BindTexture(TextureTarget.Texture2D, rt.GLTextureID);
                Shader.SetInt(kv.Key, unit);
                unit++;
            }
        }

        GL.ActiveTexture(TextureUnit.Texture0);
    }

    public void UseShader()
    {
        Shader?.Use();
        DeliverPropertyToShader();
    }
}