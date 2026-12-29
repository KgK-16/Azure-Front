using UnityEngine;
using UnityEngine.InputSystem;

namespace AzureFront.Lab
{
    internal sealed class HudActions : MonoBehaviour
    {
        const string Key = "AzureFront.Bindings.v1";
        InputActionAsset controls;
        InputActionRebindingExtensions.RebindingOperation operation;
        internal bool Listening => operation != null;
        internal InputActionAsset Asset => controls;
        internal void Defaults()
        {
            controls.RemoveAllBindingOverrides();
            PlayerPrefs.DeleteKey(Key);
        }
        internal void Change(InputAction action, int index, System.Action refresh)
        {
            if (Listening) return;
            active.Disable();
            void Finish(bool save)
            {
                operation.Dispose();
                operation = null;
                if (save) PlayerPrefs.SetString(Key, controls.SaveBindingOverridesAsJson());
                active.Enable();
                refresh();
            }
            operation = action.PerformInteractiveRebinding(index)
                .WithControlsExcluding("Mouse").WithCancelingThrough("<Keyboard>/escape")
                .OnCancel(_ => Finish(false)).OnComplete(_ => Finish(true));
            operation.Start();
        }
        InputActionMap active;

        internal void Select(string name)
        {
            if (!controls)
            {
                controls = Instantiate(Resources.Load<InputActionAsset>("HudControls"));
                if (PlayerPrefs.HasKey(Key)) controls.LoadBindingOverridesFromJson(PlayerPrefs.GetString(Key));
            }
            active?.Disable();
            active = controls.FindActionMap(name, true);
            active.Enable();
        }

#if UNITY_EDITOR || AF_DIAGNOSTICS
        internal void UseDevice(Keyboard keyboard) => controls.devices = new InputDevice[] { keyboard };
#endif
        internal bool Pressed(string name) => active.FindAction(name)?.WasPressedThisFrame() == true;
        internal bool Held(string name) => active.FindAction(name)?.IsPressed() == true;

        void OnDestroy()
        {
            active?.Disable();
            operation?.Dispose();
            if (controls) Destroy(controls);
        }
    }
}
