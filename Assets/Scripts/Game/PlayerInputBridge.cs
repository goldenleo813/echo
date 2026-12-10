using UnityEngine;
using UnityEngine.InputSystem;

namespace Echo
{
    // Project-wide Input System actions to one PlayerInput per simulation tick.
    // Presses (clap, throw) are latched until a tick consumes them. Throw aims at the mouse,
    // or with a gamepad a point out along the right stick.
    public class PlayerInputBridge : MonoBehaviour
    {
        public MissionDirector director;
        public Camera worldCamera;
        public const float StickThrowDistance = 5f;

        InputAction move, aim, point, throwAction, clap, sneak, pause;
        bool clapLatched, throwLatched;
        bool stickAiming;
        Vector2 lastStick = Vector2.right, lastPointer;

        // Test hook: automated play-throughs drive the player through this instead of devices.
        public System.Func<StealthSim, PlayerInput> Override;

        void OnEnable()
        {
            var a = InputSystem.actions;
            move = a.FindAction("Player/Move", true);
            aim = a.FindAction("Player/Aim", true);
            point = a.FindAction("Player/Point", true);
            throwAction = a.FindAction("Player/Throw", true);
            clap = a.FindAction("Player/Clap", true);
            sneak = a.FindAction("Player/Sneak", true);
            pause = a.FindAction("Player/Pause", true);
            clap.performed += OnClap;
            throwAction.performed += OnThrow;
            pause.performed += OnPause;
            a.FindActionMap("Player").Enable();
        }

        void OnDisable()
        {
            if (clap != null) clap.performed -= OnClap;
            if (throwAction != null) throwAction.performed -= OnThrow;
            if (pause != null) pause.performed -= OnPause;
        }

        void OnClap(InputAction.CallbackContext _) => clapLatched = true;
        void OnThrow(InputAction.CallbackContext _)
        {
            // Clicks on UI buttons are not throws.
            if (UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject() && !stickAiming) return;
            throwLatched = true;
        }
        void OnPause(InputAction.CallbackContext _) => director.TogglePause();

        void Update()
        {
            var stick = aim.ReadValue<Vector2>();
            if (stick.sqrMagnitude > 0.2f) { stickAiming = true; lastStick = stick; }
            var p = point.ReadValue<Vector2>();
            if ((p - lastPointer).sqrMagnitude > 4f) { stickAiming = false; lastPointer = p; }
        }

        public void ClearLatches() { clapLatched = throwLatched = false; }

        public PlayerInput ReadTick(StealthSim sim)
        {
            if (Override != null) return Override(sim);
            var self = sim.Player.Position;
            var i = new PlayerInput
            {
                Move = Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1f),
                Sneak = sneak.IsPressed(),
                Clap = clapLatched,
                Throw = throwLatched,
                ThrowTarget = Target(self),
            };
            clapLatched = throwLatched = false;
            return i;
        }

        public Vector2 Target(Vector2 self)
        {
            if (stickAiming) return self + lastStick.normalized * StickThrowDistance;
            if (worldCamera == null) return self;
            var s = point.ReadValue<Vector2>();
            return worldCamera.ScreenToWorldPoint(new Vector3(s.x, s.y, -worldCamera.transform.position.z));
        }

        public bool UsingStick => stickAiming;
    }
}
