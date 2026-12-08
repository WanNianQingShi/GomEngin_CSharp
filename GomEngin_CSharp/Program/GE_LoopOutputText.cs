using GomEngin_CSharp.Libs.GomEngine;

namespace GomEngin_CSharp.Program;

public class GE_LoopOutputText:GE_Component
{
    public override void Updata(GameTime gameTime)
    {
        Console.WriteLine("LoopOutputText Update "+ gameTime.summedTime);
    }
}