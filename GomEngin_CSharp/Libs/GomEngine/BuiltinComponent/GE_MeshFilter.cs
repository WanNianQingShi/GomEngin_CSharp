using System;
using System.Collections.Generic;
using OpenTK.Mathematics;
using GomEngin_CSharp.Libs.GomEngine;

namespace GomEngin_CSharp.Libs.GomEngine.BuiltinComponent
{
    public class GE_MeshFilter : GE_Component
    {
        
        public GE_Mesh Mesh;
        
        public GE_MeshFilter()
        {
            this.name = "Mesh Filter";
        }
        
    }
    
}


