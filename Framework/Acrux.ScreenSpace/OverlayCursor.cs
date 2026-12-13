using System.Collections.Generic;
using Sandbox.Game;
using Sandbox.ModAPI;
using VRage.Input;
using VRage.Utils;
using VRageMath;

namespace Acrux.ScreenSpace
{
    /// <summary>
    /// A mouse cursor over the HUD during gameplay, without opening a GUI screen (which would hide the HUD). While any
    /// owner holds it (<see cref="Acquire"/>), the mouse moves this cursor instead of the camera: each frame the look
    /// rotation the game read from the mouse is cancelled, locally, before the character or ship applies it, while
    /// movement keys keep working. Screen-space input (<see cref="ScreenSpaceInputSource"/>) points with it, so Acrux
    /// windows and visual trees under it get hover and clicks.
    /// </summary>
    public static class OverlayCursor
    {
        // The game's arrow cursor (a material of AcruxSpaceEngineersTheme.sbc over Textures/GUI/MouseCursor.dds: sprites
        // take materials, not paths) and how its GUI cursor moves (MyGuiConstants.MOUSE_CURSOR_SPEED_MULTIPLIER).
        const string TEXTURE = "Acrux_OverlayCursor";
        const float SPEED = 1.3f;
        // The arrow's drawn size, as the game's: 64 screen pixels at any resolution (MyDX9Gui.DrawMouseCursor's
        // MyGuiManager.GetNormalizedSize(64, 1) is 64 x 64 px on screen).
        const int SIZE_PX = 64;

        static readonly MyStringId Texture = MyStringId.GetOrCompute(TEXTURE);
        static readonly MyStringId Forward = MyStringId.GetOrCompute("FORWARD");
        static readonly MyStringId Backward = MyStringId.GetOrCompute("BACKWARD");
        static readonly MyStringId StrafeLeft = MyStringId.GetOrCompute("STRAFE_LEFT");
        static readonly MyStringId StrafeRight = MyStringId.GetOrCompute("STRAFE_RIGHT");
        static readonly MyStringId Jump = MyStringId.GetOrCompute("JUMP");
        static readonly MyStringId Crouch = MyStringId.GetOrCompute("CROUCH");
        static readonly MyStringId RollLeft = MyStringId.GetOrCompute("ROLL_LEFT");
        static readonly MyStringId RollRight = MyStringId.GetOrCompute("ROLL_RIGHT");
        static readonly MyStringId LookAround = MyStringId.GetOrCompute("LOOKAROUND");
        static readonly HashSet<object> Owners = new HashSet<object>();

        static Vector2 s_position;
        static int s_lastFrame = -1;

        /// <summary>Whether the cursor is shown and the mouse drives it.</summary>
        public static bool IsActive
        {
            get { return Owners.Count > 0; }
        }

        /// <summary>The cursor's tip in window pixels, origin at the top left.</summary>
        public static Vector2 Position
        {
            get { return s_position; }
        }

        /// <summary>
        /// Takes the mouse for <paramref name="owner"/> until it calls <see cref="Release"/>. Call from HandleInput; the
        /// first owner shows the cursor at the centre of the screen. Holding it again does nothing.
        /// </summary>
        public static void Acquire(object owner)
        {
            if (owner == null || !Owners.Add(owner) || Owners.Count > 1)
                return;
            Vector2 viewport = GetViewportSize();
            s_position = viewport * 0.5f;
            // The rotation was already read this frame: cancel it now, not from the next frame.
            s_lastFrame = -1;
            HandleInput();
        }

        /// <summary>Gives the mouse back to the camera once no owner holds it.</summary>
        public static void Release(object owner)
        {
            if (owner != null)
                Owners.Remove(owner);
        }

        /// <summary>Drops every owner (session unload).</summary>
        internal static void Reset()
        {
            Owners.Clear();
            s_lastFrame = -1;
        }

        /// <summary>
        /// Moves the cursor by the mouse and cancels the look rotation. The game handles gameplay input (setting the
        /// controlled entity's move and rotation) before the session components' HandleInput, and the entity
        /// applies it in the simulation after them, so overriding it here keeps the camera still. Once per frame.
        /// </summary>
        internal static void HandleInput()
        {
            if (Owners.Count == 0 || MyAPIGateway.Session == null || MyAPIGateway.Input == null)
                return;
            int frame = MyAPIGateway.Session.GameplayFrameCounter;
            if (frame == s_lastFrame)
                return;
            s_lastFrame = frame;

            var input = MyAPIGateway.Input;
            Vector2 viewport = GetViewportSize();
            s_position += new Vector2(input.GetMouseX(), input.GetMouseY()) * SPEED;
            s_position = Vector2.Clamp(s_position, Vector2.Zero, Vector2.Max(viewport - Vector2.One, Vector2.Zero));

            var controlled = MyAPIGateway.Session.ControlledObject;
            if (controlled == null)
                return;
            // As the game builds them (MyInput.GetPositionDelta and GetRoll), with no look rotation.
            var move = new Vector3(
                input.GetGameControlAnalogState(StrafeRight) - input.GetGameControlAnalogState(StrafeLeft),
                input.GetGameControlAnalogState(Jump) - input.GetGameControlAnalogState(Crouch),
                input.GetGameControlAnalogState(Backward) - input.GetGameControlAnalogState(Forward));
            float roll = input.GetGameControlAnalogState(RollRight) - input.GetGameControlAnalogState(RollLeft);
            controlled.MoveAndRotate(move, Vector2.Zero, roll);

            // Look-around (Alt, or an entity that always looks around) turns the head or camera on its own, after the
            // simulation (MyDX9Gui.HandleInputAfterSimulation: CameraController.Rotate(input.GetRotation(), roll)). Turning
            // it back by the same amount now leaves it where it is.
            bool lookAround = input.IsGameControlPressed(LookAround) || controlled.PrimaryLookaround;
            var camera = MyAPIGateway.Session.CameraController;
            if (lookAround && camera != null && !MyAPIGateway.Gui.IsCursorVisible)
                camera.Rotate(-input.GetRotation(), 0f);
        }

        /// <summary>Draws the arrow over the HUD and every screen-space window.</summary>
        internal static void Draw()
        {
            if (Owners.Count == 0)
                return;
            Vector2 viewport = GetViewportSize();
            if (viewport.Y <= 0f)
                return;
            int size = SIZE_PX;
            // Centred on the point, as MyDX9Gui.DrawMouseCursor draws it: the arrow's tip is the texture's centre.
            var destination = new Rectangle((int)s_position.X - size / 2, (int)s_position.Y - size / 2, size, size);
            MyScreenSpaceSprite.DrawPixels(Texture, destination, null, Color.White, 0f, MyScreenSpaceLayer.AboveHud);
        }

        static Vector2 GetViewportSize()
        {
            var camera = MyAPIGateway.Session == null ? null : MyAPIGateway.Session.Camera;
            return camera == null ? Vector2.Zero : camera.ViewportSize;
        }
    }
}
