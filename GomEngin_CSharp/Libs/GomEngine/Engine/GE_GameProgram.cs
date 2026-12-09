namespace GomEngin_CSharp.Libs.GomEngine;

using System.Drawing;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;
using GomEngin_CSharp.Libs.GomEngine;
using StbImageSharp;
using System.Runtime.InteropServices;

public class GE_GameProgram : GameWindow
{
    private const uint GL_SHADER_INCLUDE_ARB = 0x8DAE;

    [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Ansi)]
    private delegate void PFNGLNAMEDSTRINGARBPROC(uint type, int nameLength, string name, int stringLength, string value);

    [DllImport("opengl32.dll", EntryPoint = "wglGetProcAddress", CharSet = CharSet.Ansi)]
    private static extern IntPtr wglGetProcAddress(string procName);

    private static PFNGLNAMEDSTRINGARBPROC? namedStringARB;

    // 供 GE_Shader 判断是否可使用 glCompileShaderIncludeARB
    public static bool ShaderIncludeAvailable { get; private set; }

    private GE_GameObjectLoopRun GameObjectListLoopRunner;

    private GE_Component.GameTime GameTime = new GE_Component.GameTime();

    public GE_Scene Scene=new GE_Scene("New Scene");


    public GE_GameProgram(GE_GameProgramProfile profile) :
        base(
            new GameWindowSettings() { UpdateFrequency = profile.UpdateFrequency },
            new NativeWindowSettings()
            {
                ClientSize = (profile.WindowWidth, profile.WindowHeight),
                Title = profile.WindowTitle
            }
        )
    {
        WindowWidth = profile.WindowWidth;
        WindowHeight = profile.WindowHeight;
        GameObjectListLoopRunner = new GE_GameObjectLoopRun(Scene.sceneAssets.gameObjectList);
    }

    public int WindowWidth { get; private set; }
    public int WindowHeight { get; private set; }

    protected override void OnLoad()
    {
        base.OnLoad();

        if (FramebufferSize.X > 0 && FramebufferSize.Y > 0)
        {
            WindowWidth = FramebufferSize.X;
            WindowHeight = FramebufferSize.Y;
        }

        PrepareShaderIncludeFiles();
        InitializeGame();
        PrepareRenderQueue();
    }

    protected override void OnUpdateFrame(FrameEventArgs args)
    {
        base.OnUpdateFrame(args);

        GameTime.deltaTime = (float)args.Time;
        GameTime.summedTime = (float)args.Time + GameTime.summedTime;
        RunComponentQueue(GameTime);

        CheckKeyBoardEscape();
    }

    protected override void OnRenderFrame(FrameEventArgs args)
    {
        base.OnRenderFrame(args);

        RunRenderQueue();

        this.SwapBuffers();
    }

    protected override void OnUnload()
    {
        base.OnUnload();
    }

    virtual public void PrepareRenderQueue()
    {
    }

    virtual public void RunRenderQueue()
    {
    }

    virtual public void RunComponentQueue(GE_Component.GameTime gameTime = new GE_Component.GameTime())
    {
        GameObjectListLoopRunner.EveryUpdate(gameTime);
    }

    virtual public void InitializeGame()
    {
        
    }

    protected override void OnFramebufferResize(FramebufferResizeEventArgs e)
    {
        base.OnFramebufferResize(e);

        GL.Viewport(0, 0, e.Width, e.Height);

        WindowWidth = e.Width;
        WindowHeight = e.Height;
    }

    private void CheckKeyBoardEscape()
    {
        if (KeyboardState.IsKeyDown(Keys.Escape))
        {
            this.Close();
        }
    }

    private void PrepareShaderIncludeFiles()
    {
        string extensions = GL.GetString(StringName.Extensions);
        if (!string.IsNullOrEmpty(extensions) && !extensions.Contains("GL_ARB_shading_language_include"))
        {
            Console.WriteLine("[GomEngine] GL_ARB_shading_language_include is not supported, shader #include disabled.");
            return;
        }

        if (namedStringARB == null)
        {
            // OpenTK 4.9.4 未公开绑定 glNamedStringARB，需通过 wglGetProcAddress 自行解析
            IntPtr address = GetGLProcAddress("glNamedStringARB");
            if (address == IntPtr.Zero)
            {
                Console.WriteLine("[GomEngine] glNamedStringARB not available, shader #include disabled.");
                return;
            }
            namedStringARB = Marshal.GetDelegateForFunctionPointer<PFNGLNAMEDSTRINGARBPROC>(address);
            ShaderIncludeAvailable = true;
        }

        string shaderLibRoot = Path.GetFullPath("Assets/ShaderLib");
        if (!Directory.Exists(shaderLibRoot))
        {
            Console.WriteLine($"[GomEngine] ShaderLib directory not found: {shaderLibRoot}");
            return;
        }

        // 递归注册 ShaderLib 下全部文件，虚拟路径以 '/' 开头（相对 ShaderLib 根目录）
        int registered = 0;
        foreach (string file in Directory.GetFiles(shaderLibRoot, "*", SearchOption.AllDirectories))
        {
            string virtualPath = "/" + Path.GetRelativePath(shaderLibRoot, file).Replace('\\', '/');
            string source = File.ReadAllText(file);
            namedStringARB(GL_SHADER_INCLUDE_ARB, -1, virtualPath, -1, source);
            registered++;
        }

        Console.WriteLine($"[GomEngine] Registered {registered} shader include file(s): /...");
    }

    private static IntPtr GetGLProcAddress(string name)
    {
        IntPtr address = wglGetProcAddress(name);
        if (address == IntPtr.Zero || address == new IntPtr(1) || address == new IntPtr(2) ||
            address == new IntPtr(3) || address == new IntPtr(-1))
        {
            return IntPtr.Zero;
        }
        return address;
    }
}

public class GE_GameProgramProfile
{
    public string WindowTitle = "New Game Program";
    public int UpdateFrequency = 60;
    public int WindowWidth = 1024;
    public int WindowHeight = 768;

    public GE_GameProgramProfile()
    {
    }
}