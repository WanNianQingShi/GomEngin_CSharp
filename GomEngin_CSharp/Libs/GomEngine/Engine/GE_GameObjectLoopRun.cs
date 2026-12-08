namespace GomEngin_CSharp.Libs.GomEngine;

public class GE_GameObjectLoopRun
{
    public List<GE_GameObject> GameObjectList;

    public GE_GameObjectLoopRun(List<GE_GameObject> gameObjectList)
    {
        GameObjectList=gameObjectList;
    }

    public void EveryStart()
    {
        
    }
    public void EveryUpdate(GE_Component.GameTime gameTime=new GE_Component.GameTime())
    {
        foreach (GE_GameObject gameObject in GameObjectList)
        {
            if (!gameObject.active)
            {
                continue;
            }
            foreach (var componentPair in gameObject.componentMap)
            {
                var component = (GE_Component)componentPair.Value;
                var type = component.GetType();
                
                if (component.firstTimeRun)
                {
                    var startMethod = type.GetMethod("Start");
                    if (startMethod != null)
                    {
                        startMethod.Invoke(component, null);
                    }
                }
                
                var updateMethod = type.GetMethod("Updata");
                if (updateMethod != null)
                {
                    updateMethod.Invoke(component, new object[] { gameTime });
                }
            }
        }
    }
}