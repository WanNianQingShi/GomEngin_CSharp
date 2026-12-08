using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace GomEngin_CSharp.Libs.GomEngine.Input
{
    /// <summary>
    /// 手柄设备轮询器：优先使用 GLFW 标准手柄映射的轴序，缺失映射时回退到可配置的原始轴序。
    /// Gamepad poller: prefers the GLFW standard gamepad axis layout, falls back to configurable raw axes.
    /// </summary>
    public class GE_Gamepad
    {
        private const int ButtonCount = 15;

        private const int StandardLeftStickXAxis = 0;
        private const int StandardLeftStickYAxis = 1;
        private const int StandardRightStickXAxis = 2;
        private const int StandardRightStickYAxis = 3;
        private const int StandardLeftTriggerAxis = 4;
        private const int StandardRightTriggerAxis = 5;

        /// <summary>
        /// 当前帧的手柄状态快照（未连接时为零值快照，不会为 null）。
        /// Current frame snapshot (zeroed snapshot when disconnected, never null).
        /// </summary>
        public GE_GamepadSnapshot State { get; private set; }

        /// <summary>
        /// 要轮询的手柄索引。
        /// Index of the gamepad to poll.
        /// </summary>
        public int index = 0;

        /// <summary>
        /// 摇杆死区阈值，低于该值视为 0，用于抑制摇杆漂移。
        /// Stick dead zone threshold; values below it are treated as 0 to suppress drift.
        /// </summary>
        public float deadZone = 0.15f;

        /// <summary>
        /// 是否反转摇杆 Y 轴，使“向上推”为正（GLFW 的 Y 轴向上为负）。
        /// Whether to invert the stick Y axis so pushing up is positive (GLFW Y is negative upwards).
        /// </summary>
        public bool invertY = true;

        /// <summary>
        /// 是否优先使用 GLFW 标准手柄轴序。
        /// Whether to prefer the GLFW standard gamepad axis layout.
        /// </summary>
        public bool preferGamepadMapping = true;

        /// <summary>
        /// 回退路径的原始轴索引：左摇杆 X/Y、右摇杆 X/Y。不同设备轴序不一致，可按需配置。
        /// Raw axis indices for the fallback path: left stick X/Y, right stick X/Y.
        /// </summary>
        public int leftStickXAxis = 0;
        public int leftStickYAxis = 1;
        public int rightStickXAxis = 2;
        public int rightStickYAxis = 3;

        public void Configure(int index, float deadZone, bool invertY)
        {
            this.index = index;
            this.deadZone = deadZone;
            this.invertY = invertY;
        }

        /// <summary>
        /// 每帧更新一次手柄状态。传入窗口的 JoystickStates 快照。
        /// Update the gamepad state once per frame, using the window's JoystickStates snapshot.
        /// </summary>
        public void Update(IReadOnlyList<JoystickState>? joysticks)
        {
            GE_GamepadSnapshot snapshot = new GE_GamepadSnapshot();

            if (!GLFW.JoystickPresent(index) ||
                joysticks == null ||
                index < 0 ||
                index >= joysticks.Count ||
                joysticks[index] is null)
            {
                State = snapshot;
                return;
            }

            JoystickState joystick = joysticks[index];
            snapshot.connected = true;
            snapshot.name = joystick.Name;

            bool mapped = preferGamepadMapping && GLFW.JoystickIsGamepad(index);

            int leftXAxis = mapped ? StandardLeftStickXAxis : leftStickXAxis;
            int leftYAxis = mapped ? StandardLeftStickYAxis : leftStickYAxis;
            int rightXAxis = mapped ? StandardRightStickXAxis : rightStickXAxis;
            int rightYAxis = mapped ? StandardRightStickYAxis : rightStickYAxis;

            snapshot.leftStick = new Vector2(
                ReadAxis(joystick, leftXAxis),
                ReadAxis(joystick, leftYAxis) * (invertY ? -1f : 1f));
            snapshot.rightStick = new Vector2(
                ReadAxis(joystick, rightXAxis),
                ReadAxis(joystick, rightYAxis) * (invertY ? -1f : 1f));

            if (mapped && joystick.AxisCount > StandardRightTriggerAxis)
            {
                snapshot.leftTrigger = NormalizeTrigger(ReadAxis(joystick, StandardLeftTriggerAxis));
                snapshot.rightTrigger = NormalizeTrigger(ReadAxis(joystick, StandardRightTriggerAxis));
            }

            int buttonCount = Math.Min(ButtonCount, joystick.ButtonCount);
            for (int i = 0; i < buttonCount; i++)
            {
                snapshot.SetButton((GE_GamepadButton)i, joystick.IsButtonDown(i));
            }

            snapshot.leftStick = ApplyDeadZone(snapshot.leftStick);
            snapshot.rightStick = ApplyDeadZone(snapshot.rightStick);
            snapshot.SetPreviousButtons(State.GetButtonsMask());

            State = snapshot;
        }

        private static float ReadAxis(JoystickState joystick, int axis)
        {
            if (axis < 0 || axis >= joystick.AxisCount)
            {
                return 0f;
            }
            return joystick.GetAxis(axis);
        }

        private Vector2 ApplyDeadZone(Vector2 value)
        {
            float magnitude = value.Length;
            if (magnitude <= deadZone)
            {
                return Vector2.Zero;
            }

            float scaled = Math.Min((magnitude - deadZone) / (1f - deadZone), 1f);
            return value * (scaled / magnitude);
        }

        private static float NormalizeTrigger(float rawValue)
        {
            return Math.Clamp((rawValue + 1f) * 0.5f, 0f, 1f);
        }
    }
}