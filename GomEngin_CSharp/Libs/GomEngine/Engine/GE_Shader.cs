namespace GomEngin_CSharp.Libs.GomEngine;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

public class GE_Shader
{
    private int Handle;
    private bool disposed = false;
    public string VertexPath { get; private set;}
    public string FragmentPath { get; private set;}
    
    private string AutoInsertShaderTextHeader="#version 330 core\n" +
                                              "#extension GL_ARB_shading_language_include : require\n"
                                              ;
    
    public GE_Shader(string vertexPath, string fragmentPath)
    {
        VertexPath = vertexPath;
        FragmentPath = fragmentPath;
        GenerateShader();
    }
    
    public GE_Shader(string shaderPathHead)
    {
        VertexPath = shaderPathHead + ".vert";
        FragmentPath = shaderPathHead + ".frag";
        GenerateShader();
    }

    private void GenerateShader()
    {
        string VertexShaderSource = AutoInsertShaderTextHeader + File.ReadAllText(VertexPath);
        string FragmentShaderSource = AutoInsertShaderTextHeader + File.ReadAllText(FragmentPath);
        
        int VertexShader=GL.CreateShader(ShaderType.VertexShader);
        GL.ShaderSource(VertexShader, VertexShaderSource);
        
        int FragmentShader = GL.CreateShader(ShaderType.FragmentShader);
        GL.ShaderSource(FragmentShader, FragmentShaderSource);

        int success;
        
        CompileShaderInclude(VertexShader);
        GL.GetShader(VertexShader, ShaderParameter.CompileStatus, out success);
        if (success == 0)
        {
            string infoLog = GL.GetShaderInfoLog(VertexShader);
            Console.WriteLine(infoLog);
        }
        
        CompileShaderInclude(FragmentShader);
        GL.GetShader(FragmentShader, ShaderParameter.CompileStatus, out success);
        if (success == 0)
        {
            string infoLog = GL.GetShaderInfoLog(FragmentShader);
            Console.WriteLine(infoLog);
        }

        Handle = GL.CreateProgram();     //返回Program ID
        
        GL.AttachShader(Handle, VertexShader);
        GL.AttachShader(Handle, FragmentShader);
        
        GL.LinkProgram(Handle);
        
        GL.GetProgram(Handle, GetProgramParameterName.LinkStatus, out success);
        if (success == 0)
        {
            string infoLog = GL.GetProgramInfoLog(Handle);
            Console.WriteLine(infoLog);
        }
        
        GL.DetachShader(Handle, VertexShader);
        GL.DetachShader(Handle, FragmentShader);
        GL.DeleteShader(VertexShader);
        GL.DeleteShader(FragmentShader);
    }

    public void Use()
    {
        GL.UseProgram(Handle);
    }


    private static readonly string[] ShaderIncludeSearchPaths = { "/" };
    private static readonly int[] ShaderIncludePathLengths = { -1 };

    // 优先使用 glCompileShaderIncludeARB 编译，使 #include 能从虚拟文件系统解析
    private void CompileShaderInclude(int shader)
    {
        if (GE_GameProgram.ShaderIncludeAvailable)
        {
            // OpenTK 4.9.4 将 ARB 扩展函数绑定在嵌套类 GL.Arb 中（长度 -1 表示路径为 null 终止）
            GL.Arb.CompileShaderInclude(shader, ShaderIncludeSearchPaths.Length, ShaderIncludeSearchPaths, ShaderIncludePathLengths);
        }
        else
        {
            GL.CompileShader(shader);
        }
    }

    private readonly Dictionary<string, int> uniformLocations = new Dictionary<string, int>();
    private readonly HashSet<string> missingUniforms = new HashSet<string>();

    private int GetUniformLocationCached(string name)
    {
        if (uniformLocations.TryGetValue(name, out int cached))
        {
            return cached;
        }

        int location = GL.GetUniformLocation(Handle, name);
        if (location == -1)
        {
            if (missingUniforms.Add(name))
            {
                Console.WriteLine($"Uniform '{name}' not found.");
            }
            return -1;
        }

        uniformLocations[name] = location;
        return location;
    }
    
    protected virtual void Dispose(bool disposing)
    {
        if (!disposed)
        {
            GL.DeleteProgram(Handle);

            disposed = true;
        }
    }

    public int GetAttribLocation(string attrib)
    {
        return GL.GetAttribLocation(Handle, attrib);
    }

    public void QiuckSetVertexAttribPointer(List<GE_VertexAttribProfile> profiles)
    {
        int stride = 0;
        int offsetCount = 0;
        foreach (var profile in profiles)
        {
            stride += profile.Size * sizeof(float);
        }

        foreach (var profile in profiles)
        {
            int loc = GetAttribLocation(profile.AttributeName);
            if (loc != -1)
            {
                GL.EnableVertexAttribArray(loc);
                GL.VertexAttribPointer(loc, profile.Size, VertexAttribPointerType.Float, false, stride, offsetCount);
            }
            
            offsetCount+=profile.Size * sizeof(float);
        }
    }

    public void SetInt(string name, int value)
    {
        int location = GetUniformLocationCached(name);
        if (location == -1)
        {
            return;
        }
        GL.Uniform1(location, value);
    }

    public void SetFloat(string name, float value)
    {
        int location = GetUniformLocationCached(name);
        if (location == -1)
        {
            return;
        }
        GL.Uniform1(location, value);
    }
    
    public void SetBool(string name, bool value)
    {
        int location = GetUniformLocationCached(name);
        if (location == -1)
        {
            return;
        }
        GL.Uniform1(location, value ? 1 : 0);
    }

    public void SetVector2(string name, Vector2 value)
    {
        int location = GetUniformLocationCached(name);
        if (location == -1)
        {
            return;
        }
        GL.Uniform2(location, value);
    }

    public void SetVector3(string name, Vector3 value)
    {
        int location = GetUniformLocationCached(name);
        if (location == -1)
        {
            return;
        }
        GL.Uniform3(location, value);
    }

    public void SetVector4(string name, Vector4 value)
    {
        int location = GetUniformLocationCached(name);
        if (location == -1)
        {
            return;
        }
        GL.Uniform4(location, value);
    }

    public void SetMatrix3(string name, Matrix3 value, bool transpose = false)
    {
        int location = GetUniformLocationCached(name);
        if (location == -1)
        {
            return;
        }
        GL.UniformMatrix3(location, transpose, ref value);
    }

    public void SetMatrix4(string name, Matrix4 value, bool transpose = false)
    {
        int location = GetUniformLocationCached(name);
        if (location == -1)
        {
            return;
        }
        GL.UniformMatrix4(location, transpose, ref value);
    }

    public void SetFloatArray(string name, float[] values)
    {
        if (values == null || values.Length == 0)
        {
            return;
        }

        int location = GetArrayUniformLocation(name);
        if (location == -1)
        {
            return;
        }
        GL.Uniform1(location, values.Length, values);
    }

    public void SetIntArray(string name, int[] values)
    {
        if (values == null || values.Length == 0)
        {
            return;
        }

        int location = GetArrayUniformLocation(name);
        if (location == -1)
        {
            return;
        }
        GL.Uniform1(location, values.Length, values);
    }

    // 数组 uniform 的位置查询：部分驱动只接受 "name[0]" 形式，先查 "name" 再回退到 "name[0]"
    private int GetArrayUniformLocation(string name)
    {
        if (uniformLocations.TryGetValue(name, out int cached))
        {
            return cached;
        }

        int location = GL.GetUniformLocation(Handle, name);
        if (location == -1)
        {
            location = GL.GetUniformLocation(Handle, name + "[0]");
        }

        if (location == -1)
        {
            if (missingUniforms.Add(name))
            {
                Console.WriteLine($"Uniform array '{name}' not found.");
            }
            return -1;
        }

        uniformLocations[name] = location;
        return location;
    }

    public void SetVector2Array(string name, Vector2[] values)
    {
        if (values == null || values.Length == 0)
        {
            return;
        }

        int location = GetArrayUniformLocation(name);
        if (location == -1)
        {
            return;
        }

        float[] data = new float[values.Length * 2];
        for (int i = 0; i < values.Length; i++)
        {
            data[i * 2] = values[i].X;
            data[i * 2 + 1] = values[i].Y;
        }

        GL.Uniform2(location, values.Length, data);
    }

    public void SetVector3Array(string name, Vector3[] values)
    {
        if (values == null || values.Length == 0)
        {
            return;
        }

        int location = GetArrayUniformLocation(name);
        if (location == -1)
        {
            return;
        }

        float[] data = new float[values.Length * 3];
        for (int i = 0; i < values.Length; i++)
        {
            data[i * 3] = values[i].X;
            data[i * 3 + 1] = values[i].Y;
            data[i * 3 + 2] = values[i].Z;
        }

        GL.Uniform3(location, values.Length, data);
    }

    public void SetVector4Array(string name, Vector4[] values)
    {
        if (values == null || values.Length == 0)
        {
            return;
        }

        int location = GetArrayUniformLocation(name);
        if (location == -1)
        {
            return;
        }

        float[] data = new float[values.Length * 4];
        for (int i = 0; i < values.Length; i++)
        {
            data[i * 4] = values[i].X;
            data[i * 4 + 1] = values[i].Y;
            data[i * 4 + 2] = values[i].Z;
            data[i * 4 + 3] = values[i].W;
        }

        GL.Uniform4(location, values.Length, data);
    }

    /// <summary>
    /// 设置 sampler2D 数组（如 uniform sampler2D uTextures[4]），逐个元素写入纹理单元。
    /// </summary>
    public void SetTextureArray(string name, int[] textureUnits)
    {
        if (textureUnits == null || textureUnits.Length == 0)
        {
            return;
        }

        int location = GetArrayUniformLocation(name);
        if (location == -1)
        {
            return;
        }

        // 数组元素的 location 连续，元素 i 的 location = location + i
        for (int i = 0; i < textureUnits.Length; i++)
        {
            GL.Uniform1(location + i, textureUnits[i]);
        }
    }
    
    ~GE_Shader()
    {
        Dispose();
        if (disposed == false)
        {
            Console.WriteLine("GPU Resource leak! Did you forget to call Dispose()?");
        }
    }
    
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }
}

    public class GE_VertexAttribProfile
    {
        public string AttributeName;
        public int Size;
        public GE_VertexAttribProfile(string attributeName, int size)
        {
            AttributeName=attributeName;
            Size=size;
        }
    }