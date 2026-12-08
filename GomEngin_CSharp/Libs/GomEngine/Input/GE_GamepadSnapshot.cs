using OpenTK.Mathematics;

namespace GomEngin_CSharp.Libs.GomEngine.Input
{
    /// <summary>
    /// 手柄单帧状态快照：轴值已做死区处理，扳机已归一化到 0~1。
    /// Single-frame gamepad state snapshot: axes are dead-zone processed, triggers normalized to 0~1.
    /// </summary>
    public struct GE_GamepadSnapshot
    {
        /// <summary>
        /// 是否连接（未连接时所有轴/按钮均为零值）。
        /// Whether the device is connected (all axes/buttons are zero when disconnected).
        /// </summary>
        public bool connected;

        /// <summary>
        /// 设备名称（不可用时为 null）。
        /// Device name (null when unavailable).
        /// </summary>
        public string? name;

        /// <summary>
        /// 左摇杆，X 向右为正，Y 向上为正（已按配置统一符号）。
        /// Left stick, X positive to the right, Y positive upwards (sign normalized by config).
        /// </summary>
        public Vector2 leftStick;

        /// <summary>
        /// 右摇杆，符号约定同左摇杆。
        /// Right stick, same sign convention as the left stick.
        /// </summary>
        public Vector2 rightStick;

        /// <summary>
        /// 左扳机，0（松开）~ 1（按下到底）。
        /// Left trigger, 0 (released) ~ 1 (fully pressed).
        /// </summary>
        public float leftTrigger;

        /// <summary>
        /// 右扳机，0（松开）~ 1（按下到底）。
        /// Right trigger, 0 (released) ~ 1 (fully pressed).
        /// </summary>
        public float rightTrigger;

        private uint buttons;
        private uint previousButtons;

        /// <summary>
        /// 按钮当前是否按住。
        /// Whether the button is currently held down.
        /// </summary>
        public bool IsButtonDown(GE_GamepadButton button)
        {
            return ((buttons >> (int)button) & 1u) != 0u;
        }

        /// <summary>
        /// 按钮是否在本帧被按下（上一帧未按、本帧按下）。
        /// Whether the button was pressed this frame (released last frame, down this frame).
        /// </summary>
        public bool WasButtonPressed(GE_GamepadButton button)
        {
            return IsButtonDown(button) && ((previousButtons >> (int)button) & 1u) == 0u;
        }

        /// <summary>
        /// 按钮是否在本帧被松开（上一帧按下、本帧松开）。
        /// Whether the button was released this frame (down last frame, released this frame).
        /// </summary>
        public bool WasButtonReleased(GE_GamepadButton button)
        {
            return !IsButtonDown(button) && ((previousButtons >> (int)button) & 1u) != 0u;
        }

        internal void SetButton(GE_GamepadButton button, bool down)
        {
            uint mask = 1u << (int)button;
            if (down)
            {
                buttons |= mask;
            }
            else
            {
                buttons &= ~mask;
            }
        }

        internal void SetPreviousButtons(uint mask)
        {
            previousButtons = mask;
        }

        internal uint GetButtonsMask()
        {
            return buttons;
        }
    }
}