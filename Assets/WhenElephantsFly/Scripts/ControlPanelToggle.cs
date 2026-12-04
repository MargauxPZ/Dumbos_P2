using DigiPhant;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WhenElephantsFly
{
    /// <summary>
    /// Hides the DigiPhant control panel for immersive play; Tab shows it for calibration,
    /// debugging and demonstrating the computer vision. Uses the controller's public showControls flag.
    /// </summary>
    public class ControlPanelToggle : MonoBehaviour
    {
        public DigiPhantController controller;
        public bool startHidden = true;
        public Key toggleKey = Key.Tab;

        void Start()
        {
            if (!controller) controller = FindAnyObjectByType<DigiPhantController>();
            if (controller && startHidden) controller.showControls = false;
        }

        void Update()
        {
            if (!controller || Keyboard.current == null) return;
            if (Keyboard.current[toggleKey].wasPressedThisFrame && !Keyboard.current.shiftKey.isPressed) controller.showControls = !controller.showControls;
        }
    }
}
