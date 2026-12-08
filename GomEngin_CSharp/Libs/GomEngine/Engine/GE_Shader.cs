namespace GomEngin_CSharp.Libs.GomEngine;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

public class GE_Shader
{
    private int Handle;
    private bool disposed = false;
    public string VertexPath { get; private set;}
    public string FragmentPath { get; private set;}
    
    public GE_Shader(string vertexPath, string fragmentPath)
    {
        VertexPath = vertexPath;
        FragmentPath = fragmentPath;
        
        string VertexShaderSource = File.ReadAllText(vertexPath);
        string FragmentShaderSource = File.ReadAllText(fragmentPath);
        
        int VertexShader=GL.CreateShader(ShaderType.VertexShader);
        GL.ShaderSource(VertexShader, VertexShaderSource);
        
        int FragmentShader = GL.CreateShader(ShaderType.FragmentShader);
        GL.ShaderSource(FragmentShader, FragmentShaderSource);

        int success;
        
        GL.CompileShader(VertexShader);
        GL.GetShader(VertexShader, ShaderParameter.CompileStatus, out success);
        if (success == 0)
        {
            string infoLog = GL.GetShaderInfoLog(VertexShader);
            Console.WriteLine(infoLog);
        }
        
        GL.CompileShader(FragmentShader);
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
        int location = GetUniformLocationCached(name);
        if (location == -1)
        {
            return;
        }
        GL.Uniform1(location, values.Length, values);
    }

    public void SetIntArray(string name, int[] values)
    {
        int location = GetUniformLocationCached(name);
        if (location == -1)
        {
            return;
        }
        GL.Uniform1(location, values.Length, values);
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