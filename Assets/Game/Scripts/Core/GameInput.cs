using UnityEngine;
using UnityEngine.InputSystem;

namespace DungeonShooter
{
    // Единая точка чтения ввода: клавиатура + мышь или геймпад (twin-stick).
    // Активное устройство переключается автоматически по последнему использованию. Значения считаются раз в кадр.
    public static class GameInput
    {
        const float StickDeadzone = 0.2f;
        const float AimDeadzone = 0.3f;
        const float AutoFireThreshold = 0.6f;
        const float TriggerThreshold = 0.3f;

        public static bool UsingGamepad { get; private set; }
        public static Vector2 Move { get; private set; }
        public static Vector2 AimStick { get; private set; }     // только геймпад
        public static Vector2 MouseScreen { get; private set; }
        public static bool HasMouse { get; private set; }
        public static bool FireHeld { get; private set; }
        public static bool DashPressed { get; private set; }
        public static bool PausePressed { get; private set; }
        public static bool StatsPressed { get; private set; }
        public static bool HelpPressed { get; private set; }
        public static bool RestartPressed { get; private set; }
        public static bool AnyPressed { get; private set; }
        public static bool BackPressed { get; private set; }

        static int lastFrame = -1;

        public static void Refresh()
        {
            if (ReleaseBenchmark.Active) return;
            if (lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;

            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var pad = Gamepad.current;

            // Какое устройство сейчас в руках.
            if (pad != null && (pad.leftStick.ReadValue().magnitude > 0.3f || pad.rightStick.ReadValue().magnitude > 0.3f ||
                                pad.rightTrigger.ReadValue() > TriggerThreshold || AnyPadButton(pad)))
                UsingGamepad = true;
            if ((kb != null && kb.anyKey.wasPressedThisFrame) ||
                (mouse != null && (mouse.delta.ReadValue().sqrMagnitude > 4f || mouse.leftButton.wasPressedThisFrame)))
                UsingGamepad = false;
            if (pad == null) UsingGamepad = false;

            Vector2 move = Vector2.zero;
            if (kb != null)
                move = new Vector2((kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0),
                                   (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0));
            if (pad != null)
            {
                var stick = pad.leftStick.ReadValue();
                if (stick.magnitude > StickDeadzone) move += stick;
            }
            Move = Vector2.ClampMagnitude(move, 1f);

            var aim = pad != null ? pad.rightStick.ReadValue() : Vector2.zero;
            AimStick = aim.magnitude > AimDeadzone ? aim : Vector2.zero;

            HasMouse = mouse != null;
            if (mouse != null) MouseScreen = mouse.position.ReadValue();

            FireHeld = (mouse != null && mouse.leftButton.isPressed) ||
                       (pad != null && (pad.rightTrigger.ReadValue() > TriggerThreshold || pad.rightShoulder.isPressed ||
                                        aim.magnitude > AutoFireThreshold));
            DashPressed = (kb != null && kb.leftShiftKey.wasPressedThisFrame) ||
                          (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.leftShoulder.wasPressedThisFrame ||
                                           pad.leftTrigger.wasPressedThisFrame));
            PausePressed = (kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.startButton.wasPressedThisFrame);
            StatsPressed = (kb != null && kb.f1Key.wasPressedThisFrame) || (pad != null && pad.selectButton.wasPressedThisFrame);
            HelpPressed = (kb != null && kb.hKey.wasPressedThisFrame) || (pad != null && pad.buttonNorth.wasPressedThisFrame);
            AnyPressed = (kb != null && kb.anyKey.wasPressedThisFrame) ||
                         (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)) ||
                         (pad != null && (AnyPadButton(pad) || pad.rightTrigger.wasPressedThisFrame || pad.leftTrigger.wasPressedThisFrame));
            BackPressed = pad != null && pad.buttonEast.wasPressedThisFrame;
            RestartPressed = (kb != null && kb.rKey.wasPressedThisFrame) ||
                             (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame));
        }

        static bool AnyPadButton(Gamepad pad) =>
            pad.buttonSouth.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame ||
            pad.buttonWest.wasPressedThisFrame || pad.startButton.wasPressedThisFrame || pad.selectButton.wasPressedThisFrame ||
            pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame || pad.dpad.ReadValue().sqrMagnitude > 0.5f;
    }
}
