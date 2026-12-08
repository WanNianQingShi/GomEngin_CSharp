using OpenTK.Windowing.GraphicsLibraryFramework;

namespace GomEngin_CSharp.Libs.GomEngine.Input
{
    /// <summary>
    /// 统一输入门面：由游戏程序在每帧组件更新前注入输入快照，组件通过静态成员读取。
    /// Unified input facade: the game program injects input snapshots each frame before component updates.
    /// </summary>
    public static class GE_Input
    {
        private static KeyboardState? keyboardState;

        /// <summary>
        /// 手柄状态（未连接时为零值快照）。
        /// Gamepad state (zeroed snapshot when disconnected).
        /// </summary>
        public static GE_Gamepad Gamepad { get; } = new GE_Gamepad();

        /// <summary>
        /// 每帧注入一次输入快照，必须在组件更新之前调用。
        /// Inject input snapshots once per frame; must be called before component updates.
        /// </summary>
        public static void Update(IReadOnlyList<JoystickState>? joysticks, KeyboardState? keyboard)
        {
            keyboardState = keyboard;
            Gamepad.Update(joysticks);
        }

        /// <summary>
        /// 按键是否按住。
        /// Whether the key is currently held down.
        /// </summary>
        public static bool IsKeyDown(Keys key)
        {
            return keyboardState != null && keyboardState.IsKeyDown(key);
        }

        /// <summary>
        /// 按键是否在本帧被按下。
        /// Whether the key was pressed this frame.
        /// </summary>
        public static bool IsKeyPressed(Keys key)
        {
            return keyboardState != null && keyboardState.IsKeyPressed(key);
        }

        /// <summary>
        /// 按键是否在本帧被松开。
        /// Whether the key was released this frame.
        /// </summary>
        public static bool IsKeyReleased(Keys key)
        {
            return keyboardState != null && keyboardState.IsKeyReleased(key);
        }
    }
}