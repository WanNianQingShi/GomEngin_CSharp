using GomEngin_CSharp.Libs.GomEngine.BuiltinComponent;
using GomEngin_CSharp.Libs.GomEngine.Input;
using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace GomEngin_CSharp.Libs.GomEngine.CustomComponent
{
    /// <summary>
    /// 第一人称控制器：WASD 平移，鼠标移动控制视角（偏航 / 俯仰）。
    /// 建议挂在没有父级 Transform 的相机上：方向向量只取自身 rotation，不含父级变换。
    /// </summary>
    public class GE_FirstPersonController : GE_Component
    {
        /// <summary>
        /// 移动速度（单位/秒）。
        /// </summary>
        public float moveSpeed = 3f;

        /// <summary>
        /// 按住 LeftShift 时的加速倍率。
        /// </summary>
        public float sprintMultiplier = 3f;

        /// <summary>
        /// 鼠标灵敏度（度/像素）。
        /// </summary>
        public float mouseSensitivity = 0.12f;

        /// <summary>
        /// 是否启用鼠标视角。
        /// </summary>
        public bool enableMouseLook = true;

        /// <summary>
        /// 为 true 时只有按住鼠标右键才转动视角（未锁定光标时更实用）。
        /// </summary>
        public bool requireRightMouseButton = false;

        /// <summary>
        /// 为 true 时只做水平移动（视线俯仰不影响移动方向）；默认 false：移动方向完全取相机空间。
        /// </summary>
        public bool horizontalMovementOnly = false;

        /// <summary>
        /// 启动时是否锁定并隐藏鼠标指针（鼠标获得窗口完全控制权）。
        /// </summary>
        public bool captureCursorOnStart = true;

        /// <summary>
        /// 指针显示时是否暂停鼠标视角（方便操作 UI 时不带动视角）。
        /// </summary>
        public bool disableLookWhenCursorVisible = true;

        /// <summary>
        /// 单帧鼠标位移上限（像素），用于抑制光标离开窗口再回来时的跳变。
        /// </summary>
        public float maxMouseDelta = 200f;

        public float minPitch = -89f;
        public float maxPitch = 89f;

        private GE_Transform? transform;
        private GE_Camera? camera;

        private float yaw;    // 度
        private float pitch;  // 度

        public GE_FirstPersonController()
        {
            this.name = "First Person Controller";
        }

        public override void Start()
        {
            base.Start();

            transform = gameObject.getComponent<GE_Transform>();
            camera = gameObject.getComponent<GE_Camera>();

            if (transform == null)
            {
                Console.WriteLine("GE_FirstPersonController: 缺少 GE_Transform，控制器不生效");
                return;
            }

            // 从当前朝向反推偏航 / 俯仰，避免首帧视角突变
            Vector3 forward = transform.Forward.Normalized();
            yaw = MathHelper.RadiansToDegrees(MathF.Atan2(-forward.X, -forward.Z));
            pitch = MathHelper.RadiansToDegrees(MathF.Asin(Math.Clamp(forward.Y, -1f, 1f)));

            if (captureCursorOnStart)
            {
                GE_Input.RequestCursorVisible(false);
            }
        }

        public override void Updata(GameTime gameTime)
        {
            if (transform == null)
            {
                return;
            }

            GE_Transform target = transform;

            ToggleCursor();

            bool rotated = UpdateRotation(target);
            bool moved = UpdatePosition(target, gameTime.deltaTime);

            // componentMap 是 Dictionary，遍历顺序不保证：这里主动刷新矩阵，避免渲染滞后一帧
            if (rotated || moved)
            {
                camera?.UpdateMatrices();
            }
        }

        private bool UpdateRotation(GE_Transform target)
        {
            if (!enableMouseLook)
            {
                return false;
            }

            if (disableLookWhenCursorVisible && GE_Input.CursorVisible)
            {
                return false;
            }

            if (requireRightMouseButton && !GE_Input.IsMouseDown(MouseButton.Right))
            {
                return false;
            }

            Vector2 delta = GE_Input.MouseDelta;
            if (delta == Vector2.Zero)
            {
                return false;
            }

            float length = delta.Length;
            if (length > maxMouseDelta)
            {
                delta *= maxMouseDelta / length;
            }

            // 鼠标向右 → 绕 Y 轴负向旋转（引擎约定 Forward = -Z）；鼠标向上（delta.Y < 0）→ 抬头
            yaw -= delta.X * mouseSensitivity;
            pitch -= delta.Y * mouseSensitivity;
            pitch = Math.Clamp(pitch, minPitch, maxPitch);

            Quaternion rotation =
                Quaternion.FromAxisAngle(Vector3.UnitY, MathHelper.DegreesToRadians(yaw)) *
                Quaternion.FromAxisAngle(Vector3.UnitX, MathHelper.DegreesToRadians(pitch));

            target.rotation = rotation.Normalized();
            return true;
        }

        private bool UpdatePosition(GE_Transform target, float deltaTime)
        {
            float forwardAxis = 0f;
            float rightAxis = 0f;
            float upAxis = 0f;

            if (GE_Input.IsKeyDown(Keys.W)) forwardAxis += 1f;
            if (GE_Input.IsKeyDown(Keys.S)) forwardAxis -= 1f;
            if (GE_Input.IsKeyDown(Keys.D)) rightAxis += 1f;
            if (GE_Input.IsKeyDown(Keys.A)) rightAxis -= 1f;
            if (GE_Input.IsKeyDown(Keys.E)) upAxis += 1f;
            if (GE_Input.IsKeyDown(Keys.Q)) upAxis -= 1f;

            if (forwardAxis == 0f && rightAxis == 0f && upAxis == 0f)
            {
                return false;
            }

            // 移动方向完全取相机空间的 forward / right / up
            Vector3 forward = target.Forward;
            Vector3 right = target.Right;
            Vector3 up = target.Up;

            if (horizontalMovementOnly)
            {
                forward.Y = 0f;
                right.Y = 0f;

                if (forward.LengthSquared <= 1e-8f || right.LengthSquared <= 1e-8f)
                {
                    return false;
                }

                forward = forward.Normalized();
                right = right.Normalized();
                up = Vector3.UnitY;
            }

            Vector3 move = forward * forwardAxis + right * rightAxis + up * upAxis;
            if (move.LengthSquared > 1f)
            {
                move = move.Normalized();   // 斜向移动不叠加速度
            }

            float speed = moveSpeed;
            if (GE_Input.IsKeyDown(Keys.LeftShift))
            {
                speed *= sprintMultiplier;
            }

            target.Translate(move * speed * deltaTime, GE_Transform.Space.World);
            return true;
        }

        /// <summary>
        /// 按 ~ 键切换鼠标指针显示 / 隐藏（隐藏时锁定光标，鼠标完全受窗口控制）。
        /// </summary>
        private void ToggleCursor()
        {
            if (GE_Input.IsKeyPressed(Keys.GraveAccent))
            {
                GE_Input.RequestCursorVisible(!GE_Input.CursorVisible);
            }
        }
    }
}
