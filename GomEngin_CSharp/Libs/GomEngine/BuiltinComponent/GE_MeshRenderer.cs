using System;
using GomEngin_CSharp.Libs.GomEngine;
using OpenTK.Mathematics;

namespace GomEngin_CSharp.Libs.GomEngine.BuiltinComponent
{
    /// <summary>
    /// 网格渲染组件：保存渲染相关设置并提供渲染入口（渲染由渲染系统调用）。
    /// Mesh renderer component: stores rendering settings and provides a render entry (called by render system).
    /// </summary>
    public class GE_MeshRenderer : GE_Component
    {
        public GE_Material Material;
        
        public GE_MeshRenderer()
        {
            this.name = "Mesh Renderer";
        }
    }
}


