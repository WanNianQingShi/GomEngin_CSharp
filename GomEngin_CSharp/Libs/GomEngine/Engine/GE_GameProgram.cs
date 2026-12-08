namespace GomEngin_CSharp.Libs.GomEngine;

using System.Drawing;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;
using GomEngin_CSharp.Libs.GomEngine;
using StbImageSharp;

public class GE_GameProgram : GameWindow
{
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