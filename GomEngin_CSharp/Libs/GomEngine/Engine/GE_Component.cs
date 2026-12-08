using System;

namespace GomEngin_CSharp.Libs.GomEngine
{
    public class GE_Component
    {
        public string name = "Empty Component";
        public bool active { get; private set; } = true;
        public bool firstTimeRun { get; private set; } = true;
        
        public GE_SceneAssets sceneAssets;
        public GE_GameObject gameObject;

        public GE_Component() { }

        public virtual void Start()
        {
            firstTimeRun = false;
        }
        public virtual void Updata( GameTime gameTime ) { }
        public virtual void Onenable() { }
        public virtual void Ondisable() { }
        public virtual void Ondestory() { }

        public void TurnActive()
        {
            active = true;
            Onenable();
        }
        public void TurnInactive()
        {
            active = false;
            firstTimeRun = true;
            Ondisable();
        }
        
        ~GE_Component()
        {
            Ondestory();
        }

        public struct GameTime
        {
            public float deltaTime;
            public float summedTime;
        }
        
    }
}