using System;
using GomEngin_CSharp.Libs.GomEngine;

namespace GomEngin_CSharp.Libs.GomEngine.BuiltinComponent
{
    /// <summary>
    /// 游戏对象属性：保存 Tag 和 Layer 信息。
    /// Game object properties: stores Tag and Layer info.
    /// </summary>
    public class GE_GameObjectProps : GE_Component
    {
        /// <summary>
        /// Tag（标签），用于快速分组和标识游戏对象。
        /// Tag used for quick grouping and identification of game objects.
        /// </summary>
        public string Tag { get; set; } = "Untagged";

        /// <summary>
        /// Layer（层），用于碰撞/渲染过滤等。
        /// Layer used for collision/render filtering, etc.
        /// </summary>
        public int Layer { get; set; } = 0;

        /// <summary>
        /// 设置 Tag。
        /// Set the Tag.
        /// </summary>
        public void SetTag(string tag)
        {
            Tag = tag ?? "Untagged";
        }

        /// <summary>
        /// 判断是否有指定 Tag。
        /// Check whether the object has the specified tag.
        /// </summary>
        public bool IsTag(string tag)
        {
            return string.Equals(Tag, tag, StringComparison.Ordinal);
        }

        /// <summary>
        /// 设置 Layer。
        /// Set the Layer.
        /// </summary>
        public void SetLayer(int layer)
        {
            Layer = layer;
        }
    }
}


