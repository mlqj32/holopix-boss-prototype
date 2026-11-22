using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;

namespace FrostForge
{
    public static class CombatInput
    {
        public static bool simulated;
        public static float move;
        public static bool jump, melee, shoot, dash, ultimate, chargeShot;
        static int suppressedFrame=-1;
        public static bool UsingGamepad {get;private set;}
        public static bool PlayStation=>Gamepad.current is DualShockGamepad;
        public static string PadSouth=>PlayStation?"×":"A";
        public static string PadWest=>PlayStation?"□":"X";
        public static string PadEast=>PlayStation?"○":"B";
        public static string PadNorth=>PlayStation?"△":"Y";
        public static string PadShoulder=>PlayStation?"R1":"RB";
        public static string PadTrigger=>PlayStation?"L2":"LT";
        public static string PadStart=>PlayStation?"Options":"Start";
        public static string PauseHint=>UsingGamepad?PadStart:"Esc";
        public static string UltimateHint=>UsingGamepad?PadNorth:"D";
        static bool Suppressed=>suppressedFrame==Time.frameCount;
        public static void ConsumeGameplayForFrame()=>suppressedFrame=Time.frameCount;
        public static void RefreshDeviceHints()
        {
            if(simulated)return;
            var g=Gamepad.current;
            if(g!=null && (g.leftStick.ReadValue().sqrMagnitude>.04f || g.dpad.ReadValue().sqrMagnitude>.04f ||
                g.buttonSouth.wasPressedThisFrame || g.buttonWest.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame ||
                g.buttonNorth.wasPressedThisFrame || g.startButton.wasPressedThisFrame || g.rightShoulder.wasPressedThisFrame || g.leftTrigger.wasPressedThisFrame))UsingGamepad=true;
            if((Keyboard.current?.anyKey.wasPressedThisFrame??false) || (Mouse.current?.leftButton.wasPressedThisFrame??false) || (Mouse.current?.rightButton.wasPressedThisFrame??false))UsingGamepad=false;
        }
        // A consumed menu-confirm must not look like releasing a held charge.
        public static bool ChargeShot => simulated ? chargeShot : (Keyboard.current?.sKey.isPressed ?? false) || (Gamepad.current?.leftTrigger.isPressed ?? false);
        public static float Move
        {
            get
            {
                if(Suppressed)return 0;
                if (simulated) return move;
                var k = Keyboard.current; var g = Gamepad.current;
                float x = k == null ? 0 : (k.rightArrowKey.isPressed || k.numpad6Key.isPressed ? 1 : 0) - (k.leftArrowKey.isPressed || k.numpad4Key.isPressed ? 1 : 0);
                if(g!=null)
                {
                    if(Mathf.Abs(g.leftStick.x.ReadValue())>.15f)x=g.leftStick.x.ReadValue();
                    else if(Mathf.Abs(g.dpad.x.ReadValue())>.15f)x=g.dpad.x.ReadValue();
                }
                return x;
            }
        }
        public static bool Jump => !Suppressed && (simulated ? jump : (Keyboard.current?.zKey.wasPressedThisFrame ?? false) || (Keyboard.current?.spaceKey.wasPressedThisFrame ?? false) || (Gamepad.current?.buttonSouth.wasPressedThisFrame ?? false));
        public static bool Melee => !Suppressed && (simulated ? melee : (Keyboard.current?.xKey.wasPressedThisFrame ?? false) || (Mouse.current?.leftButton.wasPressedThisFrame ?? false) || (Gamepad.current?.buttonWest.wasPressedThisFrame ?? false));
        public static bool Shoot => !Suppressed && (simulated ? shoot : (Keyboard.current?.aKey.isPressed ?? false) || (Mouse.current?.rightButton.isPressed ?? false) || (Gamepad.current?.rightShoulder.isPressed ?? false));
        public static bool Dash => !Suppressed && (simulated ? dash : (Keyboard.current?.cKey.wasPressedThisFrame ?? false) || (Keyboard.current?.leftCtrlKey.wasPressedThisFrame ?? false) || (Keyboard.current?.rightCtrlKey.wasPressedThisFrame ?? false) || (Gamepad.current?.buttonEast.wasPressedThisFrame ?? false));
        public static bool Ultimate => !Suppressed && (simulated ? ultimate : (Keyboard.current?.dKey.wasPressedThisFrame ?? false) || (Gamepad.current?.buttonNorth.wasPressedThisFrame ?? false));
        public static bool Confirm
        {
            get
            {
                var k=Keyboard.current;
                bool alt=k!=null && (k.leftAltKey.isPressed || k.rightAltKey.isPressed);
                return !alt && ((k?.zKey.wasPressedThisFrame ?? false) || (k?.enterKey.wasPressedThisFrame ?? false) || (k?.numpadEnterKey.wasPressedThisFrame ?? false))
                    || (k?.spaceKey.wasPressedThisFrame ?? false) || (Gamepad.current?.buttonSouth.wasPressedThisFrame ?? false);
            }
        }
        public static bool Pause => (Keyboard.current?.escapeKey.wasPressedThisFrame ?? false) || (Gamepad.current?.startButton.wasPressedThisFrame ?? false);
    }
}
