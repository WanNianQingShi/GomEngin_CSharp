using System.Drawing;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;
using GomEngin_CSharp.Libs.GomEngine;
using GomEngin_CSharp.Libs.GomEngine.BuiltinComponent;
using GomEngin_CSharp.Program;
using StbImageSharp;



class Program
{
    static void Main(string[] args)
    {

        GE_GameProgramProfile profile = new GE_GameProgramProfile();
  
        using (GE_SimpleMeshRendProgram game = new GE_SimpleMeshRendProgram(profile))
        {
            game.Run();
        }
        
    }
}