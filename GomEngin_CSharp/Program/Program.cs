using System.Drawing;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;
using GomEngin_CSharp.AICommand;
using GomEngin_CSharp.Libs.GomEngine;
using GomEngin_CSharp.Libs.GomEngine.BuiltinComponent;
using GomEngin_CSharp.Program;
using StbImageSharp;



class Program
{
    static void Main(string[] args)
    {

        GE_GameProgramProfile profile = new GE_GameProgramProfile();
        profile.WindowTitle = "Empty Game Program";
        profile.WindowWidth = 1280;
        profile.WindowHeight = 800;

        // using (var game = new GE_SimpleMeshRendProgram(profile))
        // {
        //     game.Run();
        // }
        
        using (var game = new GE_ShaderToyGalleryProgram(profile))
        {
            game.Run();
        }

        
    }
}