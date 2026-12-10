using OpenTK.Mathematics;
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
        private static MouseState? mouseState;

        /// <summary>
        /// 手柄状态（未连接时为零值快照）。
        /// Gamepad state (zeroed snapshot when disconnected).
        /// </summary>
        public static GE_Gamepad Gamepad { get; } = new GE_Gamepad();

        /// <summary>
        /// 当前帧鼠标相对上一帧的位移（像素；X 向右为正，Y 向下为正）。未注入鼠标时为零。
        /// </summary>
        public static Vector2 MouseDelta => mouseState?.Delta ?? Vector2.Zero;

        /// <summary>
        /// 当前帧鼠标位置（窗口像素坐标，左上原点）。未注入鼠标时为零。
        /// </summary>
        public static Vector2 MousePosition => mouseState?.Position ?? Vector2.Zero;

        /// <summary>
        /// 当前帧滚轮位移（未注入鼠标时为零）。
        /// </summary>
        public static Vector2 MouseScrollDelta => mouseState?.ScrollDelta ?? Vector2.Zero;

        /// <summary>
        /// 每帧注入一次输入快照，必须在组件更新之前调用。
        /// Inject input snapshots once per frame; must be called before component updates.
        /// </summary>
        public static void Update(IReadOnlyList<JoystickState>? joysticks, KeyboardState? keyboard, MouseState? mouse = null)
        {
            keyboardState = keyboard;
            mouseState = mouse;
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

        /// <summary>
        /// 鼠标按键是否按住。
        /// </summary>
        public static bool IsMouseDown(MouseButton button)
        {
            return mouseState != null && mouseState.IsButtonDown(button);
        }

        /// <summary>
        /// 鼠标按键是否在本帧被按下。
        /// </summary>
        public static bool IsMousePressed(MouseButton button)
        {
            return mouseState != null && mouseState.IsButtonPressed(button);
        }

        /// <summary>
        /// 鼠标按键是否在本帧被松开。
        /// </summary>
        public static bool IsMouseReleased(MouseButton button)
        {
            return mouseState != null && mouseState.IsButtonReleased(button);
        }

        private static bool cursorVisible = true;
        private static bool cursorRequestPending;
        private static bool requestedCursorVisible;

        /// <summary>
        /// 当前生效的指针可见性（由程序应用请求后回写）。
        /// </summary>
        public static bool CursorVisible => cursorVisible;

        /// <summary>
        /// 组件请求切换指针显示状态；由 GE_GameProgram 在下一帧应用到窗口。
        /// </summary>
        public static void RequestCursorVisible(bool visible)
        {
            requestedCursorVisible = visible;
            cursorRequestPending = true;
        }

        /// <summary>
        /// 程序侧取出待处理的指针请求；无请求时返回 false。
        /// </summary>
        public static bool TryConsumeCursorRequest(out bool visible)
        {
            if (!cursorRequestPending)
            {
                visible = cursorVisible;
                return false;
            }

            cursorRequestPending = false;
            cursorVisible = requestedCursorVisible;
            visible = requestedCursorVisible;
            return true;
        }
    }
}