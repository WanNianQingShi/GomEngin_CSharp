using System;
using System.Collections.Generic;
using GomEngin_CSharp.Libs.GomEngine;
using OpenTK.Graphics.ES11;
using OpenTK.Mathematics;

namespace GomEngin_CSharp.Libs.GomEngine.BuiltinComponent
{
    /// <summary>
    /// 变换组件：存储位置/旋转/缩放并提供常用变换方法。
    /// Transform component: stores position/rotation/scale and provides common transform operations.
    /// </summary>
    public class GE_Transform : GE_Component
    {
        /// <summary>
        /// 本地位置（相对于父物体）。
        /// Local position (relative to parent).
        /// </summary>
        public Vector3 position = Vector3.Zero;

        /// <summary>
        /// 本地旋转（四元数）。
        /// Local rotation (quaternion).
        /// </summary>
        public Quaternion rotation = Quaternion.Identity;

        /// <summary>
        /// 本地缩放。
        /// Local scale.
        /// </summary>
        public Vector3 scale = Vector3.One;

        /// <summary>
        /// 父 Transform（可为 null）。用于计算世界矩阵。
        /// 由 GE_GameObject.SetParent / AddChild 维护，外部不要直接赋值。
        /// Parent transform (nullable). Maintained by GE_GameObject.SetParent / AddChild.
        /// </summary>
        public GE_Transform? Parent { get; internal set; } = null;

        /// <summary>
        /// 变换空间枚举（本地或世界）。
        /// Transform space enum (Self or World).
        /// </summary>
        public enum Space { Self, World }

        /// <summary>
        /// 获取本地矩阵（Scale * Rotation * Translation）。
        /// Get the local matrix (Scale * Rotation * Translation).
        /// </summary>
        public Matrix4 LocalMatrix =>
            Matrix4.CreateScale(scale) * Matrix4.CreateFromQuaternion(rotation) * Matrix4.CreateTranslation(position);

        /// <summary>
        /// 计算并返回世界矩阵（考虑父级）。
        /// 行向量约定：世界 = 本地 * 父级世界（与 GetWorldPosition 的 v * Parent.WorldMatrix 一致）。
        /// Compute and return the world matrix (taking parent into account), row-vector convention.
        /// </summary>
        public Matrix4 WorldMatrix
        {
            get
            {
                if (Parent == null) return LocalMatrix;
                return LocalMatrix * Parent.WorldMatrix;
            }
        }

        /// <summary>
        /// 在指定空间中平移物体。
        /// Translate the transform in the specified space.
        /// </summary>
        /// <param name="affectChildren">true（默认）：子对象跟随（相对空间不变）；false：所有后代保持世界变换不变。</param>
        public void Translate(Vector3 delta, Space space = Space.Self, bool affectChildren = true)
        {
            ApplyOperation(() =>
            {
                if (space == Space.Self)
                {
                    // delta expressed in local space -> transform by rotation
                    Vector3 worldDelta = Vector3.Transform(delta, rotation);
                    position += worldDelta;
                }
                else
                {
                    position += delta;
                }
            }, affectChildren);
        }

        /// <summary>
        /// 以欧拉角（度）旋转物体。
        /// Rotate the transform by euler angles in degrees.
        /// </summary>
        /// <param name="affectChildren">true（默认）：子对象跟随（相对空间不变）；false：所有后代保持世界变换不变。</param>
        public void Rotate(Vector3 eulerDegrees, Space space = Space.Self, bool affectChildren = true)
        {
            ApplyOperation(() =>
            {
                // Convert degrees to radians and create quaternion
                Vector3 radians = eulerDegrees * (MathF.PI / 180f);
                Quaternion delta = Quaternion.FromEulerAngles(radians);

                if (space == Space.Self)
                {
                    rotation = rotation * delta;
                }
                else
                {
                    rotation = delta * rotation;
                }
                rotation.Normalize();
            }, affectChildren);
        }

        /// <summary>
        /// 将物体朝向目标点，使其 forward 朝向 target。
        /// Rotate the transform so its forward faces the target point.
        /// </summary>
        /// <param name="affectChildren">true（默认）：子对象跟随（相对空间不变）；false：所有后代保持世界变换不变。</param>
        public void LookAt(Vector3 target, Vector3 up, bool affectChildren = true)
        {
            Vector3 worldPos = GetWorldPosition();
            Vector3 dir = (target - worldPos).Normalized();
            if (dir.LengthSquared <= 1e-6f) return;

            ApplyOperation(() =>
            {
                Matrix4 view = Matrix4.LookAt(worldPos, target, up);
                rotation = view.ExtractRotation();
                rotation.Normalize();
            }, affectChildren);
        }

        /// <summary>
        /// 获取世界位置（考虑父级）。
        /// Get world position (taking parent into account).
        /// </summary>
        public Vector3 GetWorldPosition()
        {
            if (Parent == null) return position;
            // transform local position by parent's world matrix (ignore scale/rotation complexity for simplicity)
            var v = new Vector4(position, 1.0f);
            Vector4 transformed = v * Parent.WorldMatrix;
            return new Vector3(transformed.X, transformed.Y, transformed.Z);
        }

        /// <summary>
        /// 以指定 GameObject 的 transform 为参考系设置位置，并换算为世界位置。
        /// Set the position relative to the given GameObject's transform, converted to world space.
        /// </summary>
        /// <param name="relativeTo">参考 GameObject；为 null 或缺少 GE_Transform 时按世界空间处理。</param>
        /// <param name="relativePosition">相对于参考 transform 的本地位置。</param>
        /// <param name="affectChildren">true（默认）：子对象跟随（相对空间不变）；false：所有后代保持世界变换不变。</param>
        public void SetPositionRelativeTo(GE_GameObject? relativeTo, Vector3 relativePosition, bool affectChildren = true)
        {
            GE_Transform? reference = relativeTo?.getComponent<GE_Transform>();

            // 相对位置 -> 世界位置（参考 transform 的完整世界矩阵，含缩放/旋转/平移）
            Vector3 worldPosition = reference == null
                ? relativePosition
                : TransformPoint(relativePosition, reference.WorldMatrix);

            ApplyOperation(() =>
            {
                // 世界位置 -> 本组件的本地位置（存在父级时需再换算回父级空间）
                position = WorldToParentLocalPosition(worldPosition);
            }, affectChildren);
        }

        /// <summary>
        /// 以指定 GameObject 的 transform 为参考系设置旋转，并换算为世界旋转。
        /// Set the rotation relative to the given GameObject's transform, converted to world space.
        /// </summary>
        /// <param name="relativeTo">参考 GameObject；为 null 或缺少 GE_Transform 时按世界空间处理。</param>
        /// <param name="relativeRotation">相对于参考 transform 的本地旋转（四元数）。</param>
        /// <param name="affectChildren">true（默认）：子对象跟随（相对空间不变）；false：所有后代保持世界变换不变。</param>
        public void SetRotationRelativeTo(GE_GameObject? relativeTo, Quaternion relativeRotation, bool affectChildren = true)
        {
            GE_Transform? reference = relativeTo?.getComponent<GE_Transform>();

            // 相对旋转 -> 世界旋转
            Quaternion worldRotation = reference == null
                ? relativeRotation
                : reference.GetWorldRotation() * relativeRotation;

            ApplyOperation(() =>
            {
                // 世界旋转 -> 本组件的本地旋转
                rotation = Parent == null
                    ? worldRotation
                    : Parent.GetWorldRotation().Inverted() * worldRotation;
                rotation.Normalize();
            }, affectChildren);
        }

        /// <summary>
        /// 以指定 GameObject 的 transform 为参考系设置缩放，并换算为世界缩放。
        /// Set the scale relative to the given GameObject's transform, converted to world space.
        /// </summary>
        /// <param name="relativeTo">参考 GameObject；为 null 或缺少 GE_Transform 时按世界空间处理。</param>
        /// <param name="relativeScale">相对于参考 transform 的本地缩放。</param>
        /// <param name="affectChildren">true（默认）：子对象跟随（相对空间不变）；false：所有后代保持世界变换不变。</param>
        public void SetScaleRelativeTo(GE_GameObject? relativeTo, Vector3 relativeScale, bool affectChildren = true)
        {
            GE_Transform? reference = relativeTo?.getComponent<GE_Transform>();

            // 相对缩放 -> 世界缩放（逐分量相乘）
            Vector3 worldScale = reference == null
                ? relativeScale
                : reference.GetWorldScale() * relativeScale;

            ApplyOperation(() =>
            {
                // 世界缩放 -> 本组件的本地缩放
                scale = Parent == null ? worldScale : DivideScale(worldScale, Parent.GetWorldScale());
            }, affectChildren);
        }

        /// <summary>
        /// 获取世界旋转（沿父级链累乘）。
        /// Get world rotation (accumulated along the parent chain).
        /// </summary>
        private Quaternion GetWorldRotation()
        {
            if (Parent == null) return rotation;
            return (Parent.GetWorldRotation() * rotation).Normalized();
        }

        /// <summary>
        /// 获取世界缩放（沿父级链逐分量相乘）。
        /// Get world scale (component-wise product along the parent chain).
        /// </summary>
        private Vector3 GetWorldScale()
        {
            if (Parent == null) return scale;
            return Parent.GetWorldScale() * scale;
        }

        /// <summary>
        /// 将世界位置换算为相对于父级的本地位置；父级矩阵不可逆时退化为世界位置。
        /// Convert a world position into the parent-local position.
        /// </summary>
        private Vector3 WorldToParentLocalPosition(Vector3 worldPosition)
        {
            if (Parent == null) return worldPosition;

            Matrix4 parentWorld = Parent.WorldMatrix;
            if (MathF.Abs(parentWorld.Determinant) < 1e-8f) return worldPosition;

            return TransformPoint(worldPosition, Matrix4.Invert(parentWorld));
        }

        /// <summary>
        /// 按矩阵变换一个点（w=1，含平移），与 GetWorldPosition 保持一致的行向量约定。
        /// Transform a point by the matrix (w=1, translation included), row-vector convention.
        /// </summary>
        private static Vector3 TransformPoint(Vector3 point, Matrix4 matrix)
        {
            var v = new Vector4(point, 1.0f);
            Vector4 transformed = v * matrix;
            return new Vector3(transformed.X, transformed.Y, transformed.Z);
        }

        /// <summary>
        /// 逐分量相除，父级缩放分量接近 0 时保留原值避免除零。
        /// Component-wise division that keeps the original value when the divisor is near zero.
        /// </summary>
        private static Vector3 DivideScale(Vector3 value, Vector3 divisor)
        {
            return new Vector3(
                MathF.Abs(divisor.X) < 1e-6f ? value.X : value.X / divisor.X,
                MathF.Abs(divisor.Y) < 1e-6f ? value.Y : value.Y / divisor.Y,
                MathF.Abs(divisor.Z) < 1e-6f ? value.Z : value.Z / divisor.Z);
        }

        /// <summary>
        /// 切换父 Transform（由 GE_GameObject.SetParent / AddChild 调用，外部不要直接用）。
        /// Switch the parent transform (called by GE_GameObject.SetParent / AddChild).
        /// </summary>
        /// <param name="newParent">新父 Transform；null 表示解除父子关系。</param>
        /// <param name="worldPositionStays">true：保持世界变换不变（反算本地值）；false：保留原本地值。</param>
        internal void SetParentTransform(GE_Transform? newParent, bool worldPositionStays)
        {
            if (Parent == newParent) return;

            Matrix4 oldWorld = worldPositionStays ? WorldMatrix : Matrix4.Identity;
            Parent = newParent;

            if (worldPositionStays)
            {
                SetWorldMatrix(oldWorld);
            }
        }

        /// <summary>
        /// 执行一次变换操作；affectChildren 为 false 时，所有后代保持世界变换不变。
        /// Run a transform operation; when affectChildren is false all descendants keep their world transform.
        /// </summary>
        private void ApplyOperation(Action operation, bool affectChildren)
        {
            if (affectChildren)
            {
                operation();
                return;
            }

            List<GE_Transform> descendants = new List<GE_Transform>();
            CollectDescendants(descendants);

            if (descendants.Count == 0)
            {
                operation();
                return;
            }

            // 操作前记录所有后代的世界矩阵
            Matrix4[] worldMatrices = new Matrix4[descendants.Count];
            for (int i = 0; i < descendants.Count; i++)
            {
                worldMatrices[i] = descendants[i].WorldMatrix;
            }

            operation();

            // 先父后子还原：还原子级时，其父级的世界值已是最终值
            for (int i = 0; i < descendants.Count; i++)
            {
                descendants[i].SetWorldMatrix(worldMatrices[i]);
            }
        }

        /// <summary>
        /// 收集所有后代 Transform（先父后子）。依赖 GE_GameObject 的 children 层级。
        /// Collect all descendant transforms (parents before children), based on GE_GameObject.children.
        /// </summary>
        private void CollectDescendants(List<GE_Transform> result)
        {
            if (gameObject == null) return;

            foreach (GE_GameObject child in gameObject.children)
            {
                if (child == null) continue;

                GE_Transform? childTransform = child.getComponent<GE_Transform>();
                if (childTransform == null) continue;

                result.Add(childTransform);
                childTransform.CollectDescendants(result);
            }
        }

        /// <summary>
        /// 把世界矩阵反算为本地 position / rotation / scale；矩阵退化（不可逆或出现非有限值）时保持原值。
        /// Convert a world matrix back into local position / rotation / scale; keeps current values if degenerate.
        /// </summary>
        private void SetWorldMatrix(Matrix4 worldMatrix)
        {
            Matrix4 local = worldMatrix;
            if (Parent != null)
            {
                Matrix4 parentWorld = Parent.WorldMatrix;
                if (MathF.Abs(parentWorld.Determinant) < 1e-8f) return;

                // 行向量约定：world = local * parentWorld  =>  local = world * parentWorld⁻¹
                local = worldMatrix * Matrix4.Invert(parentWorld);
            }

            Vector3 newScale = local.ExtractScale();
            Quaternion newRotation = local.ExtractRotation();
            Vector3 newPosition = local.ExtractTranslation();

            if (!IsFinite(newScale) || !IsFinite(newRotation) || !IsFinite(newPosition)) return;

            scale = newScale;
            rotation = newRotation.Normalized();
            position = newPosition;
        }

        /// <summary>
        /// 判断向量各分量是否为有限值。
        /// Check whether all vector components are finite.
        /// </summary>
        private static bool IsFinite(Vector3 value)
        {
            return float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
        }

        /// <summary>
        /// 判断四元数各分量是否为有限值。
        /// Check whether all quaternion components are finite.
        /// </summary>
        private static bool IsFinite(Quaternion value)
        {
            return float.IsFinite(value.X) && float.IsFinite(value.Y) &&
                   float.IsFinite(value.Z) && float.IsFinite(value.W);
        }

        /// <summary>
        /// 前向向量（World space）。
        /// Forward vector (world space).
        /// </summary>
        public Vector3 Forward => Vector3.Transform(-Vector3.UnitZ, rotation);

        /// <summary>
        /// 上向量（World space）。
        /// Up vector (world space).
        /// </summary>
        public Vector3 Up => Vector3.Transform(Vector3.UnitY, rotation);

        /// <summary>
        /// 右向量（World space）。
        /// Right vector (world space).
        /// </summary>
        public Vector3 Right => Vector3.Transform(Vector3.UnitX, rotation);
    }
}