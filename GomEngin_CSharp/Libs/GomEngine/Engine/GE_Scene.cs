using System;

namespace GomEngin_CSharp.Libs.GomEngine
{
    public class GE_Scene
    {
        public string name;
        public static uint idCount = 0;
        public uint id;
        public GE_SceneAssets sceneAssets;

        public GE_Scene(string sceneName)
        {
            this.name = sceneName;
            this.id = idCount;
            idCount++;

            Console.WriteLine($"创建Scene:{sceneName}  id:{this.id}");

            this.sceneAssets = new GE_SceneAssets();
            this.sceneAssets.linkScene = this;
        }
    }
}


