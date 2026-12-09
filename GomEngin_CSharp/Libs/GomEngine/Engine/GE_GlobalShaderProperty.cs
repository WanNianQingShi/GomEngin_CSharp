using OpenTK.Mathematics;

namespace GomEngin_CSharp.Libs.GomEngine;

public class GE_GlobalShaderProperty
{
    public static GE_Material.MaterialProperty SharedProperty=new GE_Material.MaterialProperty();
    public static bool EnableEnhanceGlobalShader = true;

    public static void SetGlobalInt(string name, int value)
    {
        SharedProperty.IntProperties[name]=value;
    }

    public static void SetGlobalFloat(string name, float value)
    {
        SharedProperty.FloatProperties[name]=value;
    }

    public static void SetGlobalBool(string name, bool value)
    {
        SharedProperty.BoolProperties[name]=value;
    }

    public static void SetGlobalVector2(string name, Vector2 value)
    {
        SharedProperty.Vector2Properties[name]=value;
    }

    public static void SetGlobalVector3(string name, Vector3 value)
    {
        SharedProperty.Vector3Properties[name]=value;
    }

    public static void SetGlobalVector4(string name, Vector4 value)
    {
        SharedProperty.Vector4Properties[name]=value;
    }

    public static void SetGlobalVector2Array(string name, Vector2[] value)
    {
        SharedProperty.Vector2ArrayProperties[name]=value;
    }

    public static void SetGlobalVector3Array(string name, Vector3[] value)
    {
        SharedProperty.Vector3ArrayProperties[name]=value;
    }

    public static void SetGlobalVector4Array(string name, Vector4[] value)
    {
        SharedProperty.Vector4ArrayProperties[name]=value;
    }

    public static void SetGlobalMatrix3(string name, Matrix3 value)
    {
        SharedProperty.Matrix3Properties[name]=value;
    }

    public static void SetGlobalMatrix4(string name, Matrix4 value)
    {
        SharedProperty.Matrix4Properties[name]=value;
    }

    public static void SetGlobalFloatArray(string name, float[] value)
    {
        SharedProperty.FloatArrayProperties[name]=value;
    }

    public static void SetGlobalIntArray(string name, int[] value)
    {
        SharedProperty.IntArrayProperties[name]=value;
    }

    public static void SetGlobalTexture(string name, int value)
    {
        SharedProperty.TextureProperties[name]=value;
    }

    public static void SetGlobalTextureArray(string name, int[] value)
    {
        SharedProperty.TextureArrayProperties[name]=value;
    }

    public static void SetGlobalRenderTexture(string name, GE_2DRenderTexture value)
    {
        SharedProperty.RenderTextureProperties[name]=value;
    }

    public static void SetGlobalRenderTextureArray(string name, GE_2DRenderTexture[] value)
    {
        SharedProperty.RenderTextureArrayProperties[name]=value;
    }
}