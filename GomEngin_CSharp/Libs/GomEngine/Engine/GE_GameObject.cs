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
        
        /// <summary>
        /// 父对象（只读）。禁止外部直接赋值，请使用 SetParent / AddChild。
        /// Parent game object (read-only). Use SetParent / AddChild instead of assigning.
        /// </summary>
        public GE_GameObject? parent { get; private set; } = null;

        private readonly List<GE_GameObject> childrenList = new List<GE_GameObject>();

        /// <summary>
        /// 子对象列表（只读视图）。禁止外部直接增删，请使用 SetParent / AddChild。
        /// Child game objects (read-only view). Use SetParent / AddChild to modify.
        /// </summary>
        public IReadOnlyList<GE_GameObject> children => this.childrenList;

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

                // 重建 GE_Transform 时重新接上父级链，避免层级关系丢失
                if (ptr is GE_Transform rebuiltTransform)
                {
                    rebuiltTransform.Parent = this.parent?.getComponent<GE_Transform>();
                }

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

        /// <summary>
        /// 设置父对象：同时维护双方的 parent / children 以及 GE_Transform.Parent。
        /// Set the parent, keeping both sides' parent / children and GE_Transform.Parent in sync.
        /// </summary>
        /// <param name="newParent">新父对象；传 null 表示解除父子关系。</param>
        /// <param name="worldPositionStays">true：保持世界变换不变（反算本地值）；false：保留原本地值。</param>
        /// <returns>成功返回 true；出现自身引用或循环引用时返回 false。</returns>
        public bool SetParent(GE_GameObject? newParent, bool worldPositionStays = true)
        {
            if (newParent == this)
            {
                Console.WriteLine($"GameObject:{this.name}  设置父对象失败：不能将自身设为父对象");
                return false;
            }

            // 循环引用检测：新父对象不能位于自身的子树中
            for (GE_GameObject? ancestor = newParent; ancestor != null; ancestor = ancestor.parent)
            {
                if (ancestor == this)
                {
                    Console.WriteLine($"GameObject:{this.name}  设置父对象失败：{ancestor.name} 位于自身的子对象中");
                    return false;
                }
            }

            if (this.parent == newParent)
            {
                // 关系未变化，仅保证 Transform 链同步
                this.syncTransformParent(worldPositionStays);
                return true;
            }

            this.parent?.childrenList.Remove(this);
            this.parent = newParent;
            newParent?.childrenList.Add(this);

            this.syncTransformParent(worldPositionStays);

            Console.WriteLine($"GameObject:{this.name}  父对象变更为:{newParent?.name ?? "无"}");
            return true;
        }

        /// <summary>
        /// 把目标对象加入为子对象：强制断开其原有父对象，再挂到当前对象下。
        /// Add the target as a child: forcibly detach it from its previous parent first.
        /// </summary>
        /// <param name="child">待加入的对象。</param>
        /// <param name="worldPositionStays">true：保持世界变换不变（反算本地值）；false：保留原本地值。</param>
        /// <returns>成功返回 true；child 为 null 或出现循环引用时返回 false。</returns>
        public bool AddChild(GE_GameObject child, bool worldPositionStays = true)
        {
            if (child == null)
            {
                Console.WriteLine($"GameObject:{this.name}  AddChild 失败：child 为 null");
                return false;
            }

            return child.SetParent(this, worldPositionStays);
        }

        /// <summary>
        /// 把 GE_Transform.Parent 同步为当前 parent 的 GE_Transform。
        /// Sync GE_Transform.Parent with the current parent game object's transform.
        /// </summary>
        private void syncTransformParent(bool worldPositionStays)
        {
            GE_Transform transform = this.getComponent<GE_Transform>();
            if (transform == null)
            {
                return;
            }

            transform.SetParentTransform(this.parent?.getComponent<GE_Transform>(), worldPositionStays);
        }
    }
}