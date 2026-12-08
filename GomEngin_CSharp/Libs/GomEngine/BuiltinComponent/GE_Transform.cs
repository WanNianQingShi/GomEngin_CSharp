using System;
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
        /// Parent transform (nullable). Used when computing world matrix.
        /// </summary>
        public GE_Transform? Parent { get; set; } = null;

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
        /// Compute and return the world matrix (taking parent into account).
        /// </summary>
        public Matrix4 WorldMatrix
        {
            get
            {
                if (Parent == null) return LocalMatrix;
                return Parent.WorldMatrix * LocalMatrix;
            }
        }

        /// <summary>
        /// 在指定空间中平移物体。
        /// Translate the transform in the specified space.
        /// </summary>
        public void Translate(Vector3 delta, Space space = Space.Self)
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
        }

        /// <summary>
        /// 以欧拉角（度）旋转物体。
        /// Rotate the transform by euler angles in degrees.
        /// </summary>
        public void Rotate(Vector3 eulerDegrees, Space space = Space.Self)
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
        }

        /// <summary>
        /// 将物体朝向目标点，使其 forward 朝向 target。
        /// Rotate the transform so its forward faces the target point.
        /// </summary>
        public void LookAt(Vector3 target, Vector3 up)
        {
            Vector3 worldPos = GetWorldPosition();
            Vector3 dir = (target - worldPos).Normalized();
            if (dir.LengthSquared <= 1e-6f) return;
            
            Matrix4 view=Matrix4.LookAt(worldPos, target, up);
            rotation=view.ExtractRotation();
            rotation.Normalize();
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