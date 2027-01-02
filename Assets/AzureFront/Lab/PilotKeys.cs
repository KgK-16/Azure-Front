using UnityEngine.InputSystem;
using AzureFront.Flight;

namespace AzureFront.Lab
{
    public static class PilotKeys
    {
        static int Axis(bool positive, bool negative) => (positive ? 1 : 0) - (negative ? 1 : 0);

        internal static void Read(ref PilotCommand input, HudActions k, Mouse mouse = null, bool missiles = false)
        {
            var m = mouse ?? Mouse.current;
            input.freeLook = m?.rightButton.isPressed == true;
            input.firing = !missiles && (m?.leftButton.isPressed == true || k.Held("Fire"));
            if (!missiles && (m?.leftButton.wasPressedThisFrame == true || k.Pressed("Fire"))) input.trigger++;
            input.throttle = Axis(k.Held("ThrottleUp"), k.Held("ThrottleDown"));
            input.yaw = Axis(k.Held("YawRight"), k.Held("YawLeft"));
            input.climb = Axis(k.Held("Climb"), k.Held("Descend"));
            if (missiles) input.gatling = false;
            else if (k.Pressed("Mount")) input.gatling = !input.gatling;
            if (k.Pressed("Ammunition")) { input.highExplosive = !input.highExplosive; input.gatling = false; }
            input.roll = Axis(k.Held("RollRight"), k.Held("RollLeft"));
            input.tilt = Axis(k.Held("TiltBack"), k.Held("TiltForward"));
            input.swivel = Axis(k.Held("SwivelRight"), k.Held("SwivelLeft"));
            if (k.Pressed("Slot1")) input.failures |= 1;
            if (k.Pressed("Slot2")) input.failures |= 2;
            if (k.Pressed("Slot3")) input.failures |= 4;
            if (k.Pressed("Slot4")) input.failures |= 8;
            if (k.Pressed("Assist")) input.instructor++;
            if (k.Pressed("Restart")) { input.reset++; input.failures = 0; }
        }
    }
}
