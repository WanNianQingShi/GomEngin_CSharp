using System;
using System.Collections.Generic;

namespace GomEngin_CSharp.Libs.GomEngine
{
    public class GE_SceneAssets
    {
        public GE_Scene linkScene;
        public List<GE_GameObject> gameObjectList;

        public virtual void RendProcess()
        {
            
        }

        public GE_SceneAssets()
        {
            this.gameObjectList = new List<GE_GameObject>();
        }

        public GE_GameObject appendGameObject(GE_GameObject gameObject)
        {
            gameObject.linkScene = this.linkScene;
            gameObject.sceneAssets = this;

            this.gameObjectList.Add(gameObject);
            
            Console.WriteLine($"添加GameObject  id:{gameObject.id}");
            return this.gameObjectList[this.gameObjectList.Count - 1];
        }
    }

    
}