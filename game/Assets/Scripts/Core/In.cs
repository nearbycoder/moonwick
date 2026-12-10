using UnityEngine;
using UnityEngine.InputSystem;

namespace MW
{
    public enum Device { Keyboard, Pad, Touch }

    /// Every input the game reads, gathered once a frame from keyboard and mouse, gamepads and the touch overlay.
    /// The test bot can take over by setting Bot and writing the fields itself.
    public static class In
    {
        public static Vector2 Move, Look;          // move: -1..1, look: degrees this frame
        public static bool Jump, JumpDown, Pause, Recenter, Confirm, Back;
        public static float Zoom;
        public static bool Bot;
        public static Device Last = Device.Keyboard;
        public static float Sensitivity = 1, InvertY = 1;
        // written by the touch overlay
        public static Vector2 TouchMove, TouchLook; public static bool TouchJump, TouchJumpDown, TouchPause;
        static int frame = -1;

        public static void Poll()
        {
            if (frame == Time.frameCount) return;
            frame = Time.frameCount;
            if (Bot) { Look = Vector2.zero; Pause = Recenter = Confirm = Back = false; return; }
            Vector2 move = Vector2.zero, look = Vector2.zero; bool jump = false, jumpDown = false, pause = false; float zoom = 0;
            bool recenter = false, confirm = false, back = false;

            var k = Keyboard.current;
            if (k != null)
            {
                if (k.wKey.isPressed || k.upArrowKey.isPressed) move.y += 1;
                if (k.sKey.isPressed || k.downArrowKey.isPressed) move.y -= 1;
                if (k.dKey.isPressed || k.rightArrowKey.isPressed) move.x += 1;
                if (k.aKey.isPressed || k.leftArrowKey.isPressed) move.x -= 1;
                jump |= k.spaceKey.isPressed; jumpDown |= k.spaceKey.wasPressedThisFrame;
                pause |= k.escapeKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame;
                confirm |= k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame;
                back |= k.escapeKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame;
                if (k.anyKey.wasPressedThisFrame) Last = Device.Keyboard;
            }
            var m = Mouse.current;
            if (m != null)
            {
                bool captured = Cursor.lockState == CursorLockMode.Locked;
                if (captured) look += m.delta.ReadValue() * .085f;
                zoom -= m.scroll.ReadValue().y * .004f;
                recenter |= m.middleButton.wasPressedThisFrame;
                if (m.delta.ReadValue().sqrMagnitude > 4 || m.leftButton.wasPressedThisFrame) Last = Device.Keyboard;
            }
            var p = Gamepad.current;
            if (p != null)
            {
                Vector2 ls = p.leftStick.ReadValue(), rs = p.rightStick.ReadValue();
                ls = Dead(ls, .18f); rs = Dead(rs, .15f);
                move += ls + p.dpad.ReadValue();
                look += new Vector2(rs.x * Mathf.Abs(rs.x) * 220, rs.y * Mathf.Abs(rs.y) * 150) * Time.unscaledDeltaTime;
                jump |= p.buttonSouth.isPressed; jumpDown |= p.buttonSouth.wasPressedThisFrame;
                pause |= p.startButton.wasPressedThisFrame;
                recenter |= p.rightStickButton.wasPressedThisFrame;
                confirm |= p.buttonSouth.wasPressedThisFrame;
                back |= p.buttonEast.wasPressedThisFrame;
                zoom += (p.rightShoulder.isPressed ? 1 : 0) * Time.unscaledDeltaTime * 2 - (p.leftShoulder.isPressed ? 1 : 0) * Time.unscaledDeltaTime * 2;
                if (ls.sqrMagnitude > .1f || rs.sqrMagnitude > .1f || p.buttonSouth.wasPressedThisFrame || p.startButton.wasPressedThisFrame) Last = Device.Pad;
            }
            if (TouchMove.sqrMagnitude > 0 || TouchJump || TouchLook.sqrMagnitude > 0) Last = Device.Touch;
            move += TouchMove; look += TouchLook; jump |= TouchJump; jumpDown |= TouchJumpDown; pause |= TouchPause;
            TouchLook = Vector2.zero; TouchJumpDown = false; TouchPause = false;

            Move = Vector2.ClampMagnitude(move, 1);
            look.x *= Sensitivity; look.y *= Sensitivity * InvertY;
            Look = look; Jump = jump; JumpDown = jumpDown; Pause = pause; Zoom = zoom; Recenter = recenter; Confirm = confirm; Back = back;
        }

        static Vector2 Dead(Vector2 v, float d)
        {
            float mag = v.magnitude;
            return mag < d ? Vector2.zero : v.normalized * Mathf.InverseLerp(d, 1, Mathf.Min(1, mag));
        }

        /// Motors run until RumbleUntil (unscaled time, so a pause can't leave them buzzing); Game.Update stops them.
        public static float RumbleUntil; public static bool MotorsOn;
        public static void Rumble(float low, float high, float secs)
        {
            var p = Gamepad.current;
            if (p == null || Bot || Save.Data.settings.rumble == 0 || Game.I && Game.I.state == Game.State.Paused) return;
            if (rumbled != null && rumbled != p && rumbled.added) rumbled.SetMotorSpeeds(0, 0);
            p.SetMotorSpeeds(low, high); MotorsOn = true; rumbled = p;
            RumbleUntil = Mathf.Max(RumbleUntil, Time.unscaledTime + secs);
        }
        static Gamepad rumbled;   // the pad that was told to rumble: another can become Gamepad.current meanwhile
        public static void StopRumble()
        {
            if (rumbled != null && rumbled.added) rumbled.SetMotorSpeeds(0, 0);   // a pad just pulled out is no longer added
            if (Gamepad.current != rumbled) Gamepad.current?.SetMotorSpeeds(0, 0);
            rumbled = null; MotorsOn = false; RumbleUntil = 0;
        }
    }
}
