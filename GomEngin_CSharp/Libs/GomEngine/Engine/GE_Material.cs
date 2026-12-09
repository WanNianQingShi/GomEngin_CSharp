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

        // Vector arrays (matches GE_Shader.SetVector*Array)
        public Dictionary<string, Vector2[]> Vector2ArrayProperties = new Dictionary<string, Vector2[]>();
        public Dictionary<string, Vector3[]> Vector3ArrayProperties = new Dictionary<string, Vector3[]>();
        public Dictionary<string, Vector4[]> Vector4ArrayProperties = new Dictionary<string, Vector4[]>();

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
        // Texture id arrays / render texture arrays (shader sampler2D arrays)
        public Dictionary<string, int[]> TextureArrayProperties = new Dictionary<string, int[]>();
        public Dictionary<string, GE_2DRenderTexture[]> RenderTextureArrayProperties = new Dictionary<string, GE_2DRenderTexture[]>();
    }

    public string Name = "New Material";
    public GE_Shader Shader;
    public MaterialProperty Properties = new MaterialProperty();

    public GE_Material(GE_Shader shader)
    {
        Shader = shader;
    }

    public void DeliverPropertyToShader(GE_Material.MaterialProperty property)
    {
        if (Shader == null) return;

        // Scalars
        foreach (var kv in property.IntProperties)
        {
            Shader.SetInt(kv.Key, kv.Value);
        }

        foreach (var kv in property.FloatProperties)
        {
            Shader.SetFloat(kv.Key, kv.Value);
        }

        foreach (var kv in property.BoolProperties)
        {
            Shader.SetBool(kv.Key, kv.Value);
        }

        // Vectors
        foreach (var kv in property.Vector2Properties)
        {
            Shader.SetVector2(kv.Key, kv.Value);
        }

        foreach (var kv in property.Vector3Properties)
        {
            Shader.SetVector3(kv.Key, kv.Value);
        }

        foreach (var kv in property.Vector4Properties)
        {
            Shader.SetVector4(kv.Key, kv.Value);
        }

        // Vector arrays
        foreach (var kv in property.Vector2ArrayProperties)
        {
            Shader.SetVector2Array(kv.Key, kv.Value);
        }

        foreach (var kv in property.Vector3ArrayProperties)
        {
            Shader.SetVector3Array(kv.Key, kv.Value);
        }

        foreach (var kv in property.Vector4ArrayProperties)
        {
            Shader.SetVector4Array(kv.Key, kv.Value);
        }

        // Matrices
        foreach (var kv in property.Matrix3Properties)
        {
            Shader.SetMatrix3(kv.Key, kv.Value);
        }

        foreach (var kv in property.Matrix4Properties)
        {
            Shader.SetMatrix4(kv.Key, kv.Value);
        }

        // Arrays
        foreach (var kv in property.FloatArrayProperties)
        {
            Shader.SetFloatArray(kv.Key, kv.Value);
        }

        foreach (var kv in property.IntArrayProperties)
        {
            Shader.SetIntArray(kv.Key, kv.Value);
        }

        // Textures: bind sequential texture units starting at 0
        int unit = 0;
        foreach (var kv in property.TextureProperties)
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

        foreach (var kv in property.TextureArrayProperties)
        {
            var texIds = kv.Value;
            if (texIds == null || texIds.Length == 0)
            {
                continue;
            }

            int[] units = new int[texIds.Length];
            for (int i = 0; i < texIds.Length; i++)
            {
                units[i] = unit;
                GL.ActiveTexture(TextureUnit.Texture0 + unit);
                GL.BindTexture(TextureTarget.Texture2D, texIds[i]);
                unit++;
            }

            Shader.SetTextureArray(kv.Key, units);
        }

        foreach (var kv in property.RenderTextureProperties)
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

        foreach (var kv in property.RenderTextureArrayProperties)
        {
            var rts = kv.Value;
            if (rts == null || rts.Length == 0)
            {
                continue;
            }

            int[] units = new int[rts.Length];
            for (int i = 0; i < rts.Length; i++)
            {
                units[i] = unit;
                var rt = rts[i];
                GL.ActiveTexture(TextureUnit.Texture0 + unit);
                GL.BindTexture(TextureTarget.Texture2D, rt != null ? rt.GLTextureID : 0);
                unit++;
            }

            Shader.SetTextureArray(kv.Key, units);
        }

        GL.ActiveTexture(TextureUnit.Texture0);
        
    }

    public void ExecuteAllDeliverPropertyToShaderActions()
    {
        if (GE_GlobalShaderProperty.EnableEnhanceGlobalShader)
        {
            DeliverPropertyToShader(Properties);
            DeliverPropertyToShader(GE_GlobalShaderProperty.SharedProperty);
        }
        else
        {
            DeliverPropertyToShader(GE_GlobalShaderProperty.SharedProperty);
            DeliverPropertyToShader(Properties);
        }
    }

    public void UseShader()
    {
        Shader?.Use();
        ExecuteAllDeliverPropertyToShaderActions();
    }
}