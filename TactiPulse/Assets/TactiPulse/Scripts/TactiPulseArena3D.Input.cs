using TactiPulse.Core;
using TactiPulse.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TactiPulse
{
    /// <summary>
    /// Reads keyboard, mouse and game controller once per frame, so gameplay never asks which device
    /// was used. In menus the controller is translated into the same keys the keyboard uses.
    /// </summary>
    public sealed partial class TactiPulseArena3D
    {
        private const float StickDeadZone = 0.22f;
        private const float MouseAimSeconds = 2.5f;
        private const float SteerStopDistance = 0.4f;
        private const float DetourSeconds = 0.35f;
        private const string CallsignLetters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

        private static readonly string[] Callsigns =
            { "NYOTA", "SIMBA", "RIVET", "COMET", "JASIRI", "EMBER", "ORBIT", "FALCON", "KASI", "VECTOR" };

        private Vector2 moveInput;
        private Vector2 steerInput;         // Relative to the mouse pointer: y = towards it, x = around it.
        private bool mouseSteering;
        private int detourSide;             // Which way the operative is walking around an obstacle.
        private float detourTimer;
        private Vector2 aimStick;
        private bool fireHeld;
        private bool fireLocked;            // Holding the button from drawing a route must not waste ammo.
        private bool parryPressed;
        private bool reloadPressed;
        private bool dashPressed;
        private bool useHeld;
        private bool usingPad;
        private float mouseAimTimer;
        private KeyCode padKey;
        private Vector2 padHeld;
        private float padRepeat;

        private void ReadControls()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            var pad = Gamepad.current;
            moveInput = aimStick = steerInput = Vector2.zero;
            var steering = mouseSteering && mouse != null;
            fireHeld = parryPressed = reloadPressed = dashPressed = useHeld = false;
            mouseAimTimer = Mathf.Max(0f, mouseAimTimer - Time.deltaTime);

            if (keyboard != null)
            {
                var letters = new Vector2(
                    (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f),
                    (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f));
                // Arrow keys always follow the screen; WASD follows the pointer while mouse steering is on.
                if (keyboard.upArrowKey.isPressed) moveInput.y += 1f;
                if (keyboard.downArrowKey.isPressed) moveInput.y -= 1f;
                if (keyboard.leftArrowKey.isPressed) moveInput.x -= 1f;
                if (keyboard.rightArrowKey.isPressed) moveInput.x += 1f;
                if (steering) steerInput = letters;
                else moveInput += letters;
                fireHeld = keyboard.spaceKey.isPressed || keyboard.fKey.isPressed;
                parryPressed = keyboard.qKey.wasPressedThisFrame;
                reloadPressed = keyboard.rKey.wasPressedThisFrame;
                dashPressed = keyboard.leftShiftKey.wasPressedThisFrame || keyboard.rightShiftKey.wasPressedThisFrame;
                useHeld = keyboard.eKey.isPressed;
                if (keyboard.anyKey.wasPressedThisFrame) usingPad = false;
            }
            if (mouse != null)
            {
                fireHeld |= mouse.leftButton.isPressed;
                if (!steering) parryPressed |= mouse.rightButton.wasPressedThisFrame;
                else if (mouse.rightButton.isPressed)
                {
                    steerInput.y = 1f;
                    usingPad = false;
                }
                if (mouse.delta.ReadValue().sqrMagnitude > 4f || mouse.leftButton.wasPressedThisFrame)
                {
                    mouseAimTimer = MouseAimSeconds;
                    usingPad = false;
                }
            }
            if (pad != null) ReadPad(pad);
            if (moveInput.sqrMagnitude > 1f) moveInput.Normalize();
            if (!fireHeld) fireLocked = false;
        }

        private void ReadPad(Gamepad pad)
        {
            var stick = pad.leftStick.ReadValue();
            var cross = pad.dpad.ReadValue();
            if (cross.sqrMagnitude > 0.1f) stick = cross;
            if (stick.magnitude < StickDeadZone) stick = Vector2.zero;
            aimStick = pad.rightStick.ReadValue();
            if (aimStick.magnitude < 0.35f) aimStick = Vector2.zero;
            var buttons = pad.rightTrigger.isPressed || pad.buttonSouth.isPressed || pad.buttonEast.isPressed ||
                          pad.buttonWest.isPressed || pad.buttonNorth.isPressed || pad.startButton.isPressed ||
                          pad.leftShoulder.isPressed || pad.rightShoulder.isPressed;
            if (buttons || stick != Vector2.zero || aimStick != Vector2.zero) usingPad = true;
            if (!usingPad) return;

            if (stick != Vector2.zero) moveInput = stick;
            fireHeld |= pad.rightTrigger.isPressed || pad.rightShoulder.isPressed;
            parryPressed |= pad.buttonEast.wasPressedThisFrame || pad.leftShoulder.wasPressedThisFrame;
            reloadPressed |= pad.buttonWest.wasPressedThisFrame;
            dashPressed |= pad.buttonSouth.wasPressedThisFrame;
            useHeld |= pad.buttonNorth.isPressed;
            if (onWelcome) ReadPadMenu(pad, stick);
        }

        private void ReadPadMenu(Gamepad pad, Vector2 stick)
        {
            // One step per push, then a steady repeat while the stick is held.
            var direction = Mathf.Abs(stick.x) > Mathf.Abs(stick.y)
                ? new Vector2(stick.x > 0.5f ? 1f : stick.x < -0.5f ? -1f : 0f, 0f)
                : new Vector2(0f, stick.y > 0.5f ? 1f : stick.y < -0.5f ? -1f : 0f);
            padRepeat -= Time.deltaTime;
            var step = direction != Vector2.zero && (direction != padHeld || padRepeat <= 0f);
            if (step) padRepeat = direction != padHeld ? 0.4f : 0.13f;
            padHeld = direction;

            if (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame) padKey = KeyCode.Return;
            else if (pad.buttonEast.wasPressedThisFrame) padKey = KeyCode.Escape;
            else if (TypingNickname) EditCallsign(pad, step ? direction : Vector2.zero);
            else if (step)
                padKey = direction.x > 0f ? KeyCode.RightArrow : direction.x < 0f ? KeyCode.LeftArrow
                    : direction.y > 0f ? KeyCode.UpArrow : KeyCode.DownArrow;
        }

        /// <summary>Up and down change the last letter, left and right remove or add one, Y picks a name.</summary>
        private void EditCallsign(Gamepad pad, Vector2 step)
        {
            welcomeFocus = 0;
            var level = (int)profile.Level;
            if (pad.leftShoulder.wasPressedThisFrame) level--;
            if (pad.rightShoulder.wasPressedThisFrame) level++;
            level = Mathf.Clamp(level, 0, DifficultyProfile.All.Length - 1);
            var changed = level != (int)profile.Level;
            profile = DifficultyProfile.All[level];
            var name = pad.buttonNorth.wasPressedThisFrame
                ? Callsigns[Random.Range(0, Callsigns.Length)] + Random.Range(10, 100)
                : EditName(nickname, step);
            if (name == nickname && !changed) return;
            nickname = name;
            audio.Play(Sfx.Click);
        }

        internal static string EditName(string name, Vector2 step)
        {
            if (step == Vector2.zero) return name;
            if (name.Length == 0) return "A";
            if (step.x < 0f) return name.Substring(0, name.Length - 1);
            var last = name[name.Length - 1];
            if (step.x > 0f) return name.Length < NicknameMaxLength ? name + "A" : name;
            var index = CallsignLetters.IndexOf(last);
            var next = index < 0 ? 0 : (index + (step.y > 0f ? 1 : CallsignLetters.Length - 1)) % CallsignLetters.Length;
            return name.Substring(0, name.Length - 1) + CallsignLetters[next];
        }

        /// <summary>The key pressed in this GUI event, from the keyboard or the controller.</summary>
        private bool MenuKey(out KeyCode key)
        {
            var e = Event.current;
            key = e.type == EventType.KeyDown ? e.keyCode : e.type == EventType.Layout ? padKey : KeyCode.None;
            return key != KeyCode.None;
        }

        private void UseMenuKey()
        {
            if (Event.current.type == EventType.KeyDown) Event.current.Use();
            padKey = KeyCode.None;
        }

        /// <summary>Where the mouse points on the arena floor.</summary>
        private bool MouseOnFloor(out Vector3 point) => MouseAtHeight(0f, out point);

        private bool MouseAtHeight(float aboveFloor, out Vector3 point)
        {
            point = Vector3.zero;
            var mouse = Mouse.current;
            if (mouse == null) return false;
            var ray = arenaCamera.ScreenPointToRay(mouse.position.ReadValue());
            if (!new Plane(Vector3.up, Vector3.up * aboveFloor).Raycast(ray, out var distance)) return false;
            point = ray.GetPoint(distance);
            return true;
        }

        /// <summary>The direction to walk this frame, from the pointer, the keys or the controller.</summary>
        private Vector3 WalkDirection()
        {
            var move = ScreenToFloor(moveInput);
            if (usingPad || steerInput == Vector2.zero || !MouseOnFloor(out var point)) return move;
            var ahead = point - player.position;
            ahead.y = 0f;
            var arrived = ahead.magnitude < SteerStopDistance;
            ahead = arrived ? player.forward : ahead.normalized;
            // Stop at the pointer instead of shaking back and forth over it.
            var towards = arrived ? Mathf.Min(0f, steerInput.y) : steerInput.y;
            move += ahead * towards + new Vector3(ahead.z, 0f, -ahead.x) * steerInput.x;
            return move.sqrMagnitude > 1f ? move.normalized : move;
        }

        private static Vector3 ScreenToFloor(Vector2 input) =>
            Quaternion.Euler(0f, TactiPulseArenaConfig.CameraYaw, 0f) * new Vector3(input.x, 0f, input.y);

        private string KeyHint(string keyboardKey, string padButton) => usingPad ? padButton : keyboardKey;
    }
}
