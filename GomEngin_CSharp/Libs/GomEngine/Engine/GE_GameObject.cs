using System;
using System.Collections.Generic;
using GomEngin_CSharp.Libs.GomEngine.BuiltinComponent;

namespace GomEngin_CSharp.Libs.GomEngine
{
    public class GE_GameObject
    {
        public bool active = true;
        public string name;
        public uint id;
        private static uint idCount = 0;

        public GE_Scene linkScene;
        
        public GE_GameObject parent;

        public GE_SceneAssets sceneAssets;

        public Dictionary<Type, object> componentMap = new Dictionary<Type, object>();

        public GE_GameObject(string name)
        {
            this.name = name;
            this.id = idCount;
            idCount++;
            this.sceneAssets = null;
            this.appendComponent<GE_GameObjectProps>();
            this.appendComponent<GE_Transform>();
        }

        public T appendComponent<T>(bool allowRebuild = false) where T : GE_Component, new()
        {
            Type ttype = typeof(T);
            if (this.componentMap.ContainsKey(ttype) && !allowRebuild)
            {
                Console.WriteLine($"GameObject:{this.name}  已存在Component:{ttype.Name}  跳过添加操作");
            }
            else
            {
                this.componentMap[ttype] = new T();
                T ptr = (T)this.componentMap[ttype];
                ptr.gameObject = this;
                ptr.sceneAssets = this.sceneAssets;

                Console.WriteLine($"GameObject:{this.name}  添加Component:{ttype.Name}");
            }

            return (T)this.componentMap[ttype];
        }

        public T getComponent<T>() where T : GE_Component
        {
            Type ttype = typeof(T);
            if (this.componentMap.TryGetValue(ttype, out var obj))
            {
                return (T)obj;
            }
            return null;
        }

        public bool deleteComponent<T>() where T : GE_Component
        {
            Type ttype = typeof(T);
            if (!this.componentMap.ContainsKey(ttype))
            {
                Console.WriteLine($"GameObject:{this.name}  不存在Component:{ttype.Name}  无法删除");
                return false;
            }
            this.componentMap.Remove(ttype);
            Console.WriteLine($"GameObject:{this.name}  删除Component:{ttype.Name}");
            return true;
        }
    }
}