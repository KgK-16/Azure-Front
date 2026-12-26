using UnityEngine.InputSystem;
using AzureFront.Flight;

namespace AzureFront.Lab
{
    public static class PilotKeys
    {
        static int Axis(bool positive, bool negative) => (positive ? 1 : 0) - (negative ? 1 : 0);

        public static void Read(ref PilotCommand input, Keyboard keyboard = null, Mouse mouse = null)
        {
            var m = mouse ?? Mouse.current;
            input.freeLook = m?.rightButton.isPressed == true;
            input.firing = m?.leftButton.isPressed == true;
            if (m?.leftButton.wasPressedThisFrame == true) input.trigger++;
            var k = keyboard ?? Keyboard.current;
            if (k == null) { input.ReleaseAxes(); return; }
            input.throttle = Axis(k.shiftKey.isPressed, k.ctrlKey.isPressed);
            input.yaw = Axis(k.dKey.isPressed, k.aKey.isPressed);
            input.climb = Axis(k.wKey.isPressed, k.sKey.isPressed);
            if (k.fKey.wasPressedThisFrame) input.gatling = !input.gatling;
            if (k.bKey.wasPressedThisFrame) { input.highExplosive = !input.highExplosive; input.gatling = false; }
            input.roll = Axis(k.eKey.isPressed, k.qKey.isPressed);
            input.tilt = Axis(k.downArrowKey.isPressed, k.upArrowKey.isPressed);
            input.swivel = Axis(k.rightArrowKey.isPressed, k.leftArrowKey.isPressed);
            if (k.digit1Key.wasPressedThisFrame) input.failures |= 1;
            if (k.digit2Key.wasPressedThisFrame) input.failures |= 2;
            if (k.digit3Key.wasPressedThisFrame) input.failures |= 4;
            if (k.digit4Key.wasPressedThisFrame) input.failures |= 8;
            if (k.iKey.wasPressedThisFrame) input.instructor++;
            if (k.rKey.wasPressedThisFrame) { input.reset++; input.failures = 0; }
        }
    }
}
