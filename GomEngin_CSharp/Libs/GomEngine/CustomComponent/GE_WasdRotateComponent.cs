using GomEngin_CSharp.Libs.GomEngine.BuiltinComponent;
using GomEngin_CSharp.Libs.GomEngine.Input;
using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace GomEngin_CSharp.Libs.GomEngine.CustomComponent
{
    public class GE_WasdRotateComponent : GE_Component
    {
        public float rotateSpeed = 90f;

        private GE_Transform? transform;

        public override void Start()
        {
            base.Start();
            transform = gameObject.getComponent<GE_Transform>();
        }

        public override void Updata(GameTime gameTime)
        {
            if (transform == null)
            {
                return;
            }

            float yawAxis = 0f;
            float pitchAxis = 0f;

            if (GE_Input.IsKeyDown(Keys.A))
            {
                yawAxis -= 1f;
            }
            if (GE_Input.IsKeyDown(Keys.D))
            {
                yawAxis += 1f;
            }
            if (GE_Input.IsKeyDown(Keys.W))
            {
                pitchAxis -= 1f;
            }
            if (GE_Input.IsKeyDown(Keys.S))
            {
                pitchAxis += 1f;
            }

            GE_GamepadSnapshot gamepad = GE_Input.Gamepad.State;
            float speedScale = 1f;
            if (gamepad.connected)
            {
                yawAxis -= gamepad.leftStick.X;
                pitchAxis -= gamepad.leftStick.Y;

                if (gamepad.IsButtonDown(GE_GamepadButton.DPadLeft))
                {
                    yawAxis -= 1f;
                }
                if (gamepad.IsButtonDown(GE_GamepadButton.DPadRight))
                {
                    yawAxis += 1f;
                }
                if (gamepad.IsButtonDown(GE_GamepadButton.DPadUp))
                {
                    pitchAxis -= 1f;
                }
                if (gamepad.IsButtonDown(GE_GamepadButton.DPadDown))
                {
                    pitchAxis += 1f;
                }

                speedScale += gamepad.rightTrigger;
            }

            yawAxis = Math.Clamp(yawAxis, -1f, 1f);
            pitchAxis = Math.Clamp(pitchAxis, -1f, 1f);

            if (yawAxis == 0f && pitchAxis == 0f)
            {
                return;
            }

            float speed = rotateSpeed * speedScale * gameTime.deltaTime;
            transform.Rotate(new Vector3(pitchAxis * speed, yawAxis * speed, 0f), GE_Transform.Space.World);
        }
    }
}