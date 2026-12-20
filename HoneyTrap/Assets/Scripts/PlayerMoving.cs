using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Use screenMovement on the player camera for first-person controls.

[DisallowMultipleComponent]
public class PlayerMoving : MonoBehaviour
{
    [Min(0)] public float speed = 4f, verticalSpeed = 2.5f;
    [Min(0.1f)] public float acceleration = 12f, turnSpeed = 480f;
    [Range(0, 0.25f)] public float hoverHeight = 0.065f;
    [Range(0, 18)] public float wingHz = 10f;
    public bool followCamera = true;
    public Vector3 cameraOffset = new Vector3(0, 2.2f, -5f);
    public LayerMask cameraObstacles = ~0;
    [SerializeField] private QueenBeeProximity beeEffect;


    CharacterController motor;
    Transform body, cam;
    Vector3 restPosition, velocity;
    Quaternion restRotation;
    float yaw, bank, phase;
    readonly Transform[] wings = new Transform[4];
    readonly Quaternion[] rest = new Quaternion[4];
    readonly Vector3[] axes = new Vector3[4];

    void Reset()
    {
        var c = GetComponent<CharacterController>();
        if (!c) return;
        c.center = new Vector3(0, .78f, 0);
        c.radius = .66f;
        c.height = 1.4f;
        c.stepOffset = 0;
        c.skinWidth = .035f;
        c.minMoveDistance = 0;
    }

    public bool screenMovement = true;

    [Min(0)] public float hoverFrequency = 0.45f;
    [Min(0)] public float mouseSensitivity = 0.12f;
    float baseHeight, pitch, hoverTime;
    public float HoverOffset => hoverHeight * Mathf.Sin(2f * Mathf.PI * hoverTime);
    bool captured;

    void CaptureMouse(bool capture)
    {
        captured = capture;
        Cursor.lockState = capture ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !capture;
    }

    [Min(0)] public float flightHeightOffset = 1f;
    bool liftApplied;

    public void SetDuelView(Quaternion view)
    {
        Vector3 angles = view.eulerAngles;
        yaw = angles.y;
        pitch = Mathf.DeltaAngle(0f, angles.x);
        transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
    }

    void OnEnable()
    {
        if (!screenMovement) return;
        if (!liftApplied)
        {
            transform.position += Vector3.up * flightHeightOffset;
            liftApplied = true;
        }
        baseHeight = transform.position.y;
        hoverTime = 0f;
        yaw = transform.eulerAngles.y;
        pitch = Mathf.DeltaAngle(0, transform.eulerAngles.x);
        CaptureMouse(false);
    }

    void OnDisable()
    {
        if (captured) CaptureMouse(false);
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused && captured) CaptureMouse(false);
    }

    static bool IsPickup(string name, out bool royal)
    {
        royal = name.StartsWith("royal_jelly_", System.StringComparison.OrdinalIgnoreCase);
        string prefix = royal ? "royal_jelly_" : "honey_";
        return name.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase)
            && int.TryParse(name.Substring(prefix.Length), out _);
    }

    void HideHoneyAhead()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current == null || !Keyboard.current.eKey.wasPressedThisFrame) return;
#else
        if (!Input.GetKeyDown(KeyCode.E)) return;
#endif
        // HiveUI owns pickup scoring and range when installed.
        var ui = FindAnyObjectByType<HoneyTrap.HiveUI>();
        if (ui && ui.isActiveAndEnabled) return;
        var view = GetComponent<Camera>();
        if (!view) return;
        Ray ray = view.ViewportPointToRay(new Vector3(.5f, .5f, 0f));
        if (Physics.Raycast(ray, out var hit, view.farClipPlane, view.cullingMask,
                            QueryTriggerInteraction.Collide) && IsPickup(hit.collider.name, out _))
            hit.collider.gameObject.SetActive(false);
    }

    void UpdateView()
    {
#if ENABLE_INPUT_SYSTEM
        var mouse = Mouse.current;
        bool release = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
        bool held = mouse != null && mouse.rightButton.isPressed;
        Vector2 delta = mouse == null ? Vector2.zero : mouse.delta.ReadValue();
#else
        bool release = Input.GetKeyDown(KeyCode.Escape);
        bool held = Input.GetMouseButton(1);
        Vector2 delta = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 10f;
#endif
        if (!Application.isFocused || release || Time.timeScale == 0f)
        {
            if (captured) CaptureMouse(false);
            return;
        }
        HideHoneyAhead();
        if (!held)
        {
            if (captured || Cursor.lockState == CursorLockMode.Locked) CaptureMouse(false);
            return;
        }
        if (!captured || Cursor.lockState != CursorLockMode.Locked)
        {
            CaptureMouse(true);
            return; // Ignore cursor recentering on the first frame.
        }
        yaw = Mathf.Repeat(yaw + delta.x * mouseSensitivity, 360f);
        pitch = Mathf.Clamp(pitch - delta.y * mouseSensitivity, -85f, 85f);
        transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
    }

    [Min(0.04f)] public float collisionRadius = 0.09f;
    public Transform collisionMap;

    void SetupCameraCollision()
    {
        // The imported Map in lay has visible meshes but no collision geometry.
        if (!collisionMap)
        {
            foreach (GameObject root in gameObject.scene.GetRootGameObjects())
                if (root.name == "Map") { collisionMap = root.transform; break; }
        }
        if (collisionMap)
        {
            foreach (var filter in collisionMap.GetComponentsInChildren<MeshFilter>(true))
            {
                if (IsPickup(filter.name, out _) || !filter.sharedMesh || filter.GetComponentInParent<Rigidbody>()) continue;
                // Background.fbx splits decorative doorway trim into separate meshes.
                if (filter.name.StartsWith("Trim_", System.StringComparison.OrdinalIgnoreCase)
                    || filter.sharedMesh.name.StartsWith("Trim_", System.StringComparison.OrdinalIgnoreCase))
                    continue;
                var existing = filter.GetComponents<Collider>();
                if (System.Array.Exists(existing, c => c.enabled && !c.isTrigger)) continue;
                var surface = filter.gameObject.AddComponent<MeshCollider>();
                surface.convex = false;
                surface.sharedMesh = filter.sharedMesh;
            }
        }

        // The imported harvest map already has triggers on its pickup nodes.
        foreach (var root in gameObject.scene.GetRootGameObjects())
        {
            foreach (var node in root.GetComponentsInChildren<Transform>(true))
            {
                if (!IsPickup(node.name, out bool royal)) continue;
                if (!node.TryGetComponent<HoneyTrap.HivePickup>(out var pickup))
                    pickup = node.gameObject.AddComponent<HoneyTrap.HivePickup>();
                pickup.IsRoyal = royal;
                if (node.GetComponent<Collider>() || !node.TryGetComponent<MeshFilter>(out var filter)
                    || !filter.sharedMesh) continue;
                var target = node.gameObject.AddComponent<MeshCollider>();
                target.sharedMesh = filter.sharedMesh;
                target.convex = true;
                target.isTrigger = true;
            }
        }

        if (!motor) motor = gameObject.AddComponent<CharacterController>();
        motor.enableOverlapRecovery = false;
        motor.stepOffset = 0f;
        motor.center = Vector3.zero;
        motor.radius = Mathf.Max(0.04f, collisionRadius);
        motor.height = 2f * motor.radius;
        motor.skinWidth = motor.radius * 0.1f;
        motor.minMoveDistance = 0f;
        motor.detectCollisions = true;
        motor.enabled = true;

        // Keep near-plane corners inside the collision sphere when looking along walls.
        var view = GetComponent<Camera>();
        if (view) view.nearClipPlane = Mathf.Min(view.nearClipPlane, motor.radius * 0.25f);
    }

    void Awake()
    {
        if (!beeEffect) beeEffect = GetComponent<QueenBeeProximity>();
        motor = GetComponent<CharacterController>();
        if (screenMovement)
        {
            SetupCameraCollision();
            return;
        }
        if (!motor) { motor = gameObject.AddComponent<CharacterController>(); Reset(); }
        Transform head = null, chest = null;
        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Head") head = t;
            if (t.name == "Thorax") chest = t;
            if (t.name.StartsWith("Forewing") || t.name.StartsWith("Hindwing"))
            {
                int i = (t.name.StartsWith("Hind") ? 2 : 0) + (t.name.EndsWith("R") ? 1 : 0);
                wings[i] = t;
                rest[i] = t.localRotation;
                var mesh = t.GetComponent<MeshFilter>();
                if (mesh && mesh.sharedMesh)
                    axes[i] = Vector3.Cross(mesh.sharedMesh.bounds.center, t.InverseTransformDirection(Vector3.up)).normalized;
            }
        }
        if (!head || !chest || !head.parent)
        {
            Debug.LogError("Attach BeeMoving to the top-level Apis_Split object, above Honeybee.", this);
            enabled = false;
            return;
        }
        body = head.parent;
        if (body == transform)
        {
            body = new GameObject("FlightVisual").transform;
            body.SetParent(transform, false);
            for (int i = transform.childCount - 1; i >= 0; --i)
            {
                var child = transform.GetChild(i);
                if (child != body && child.GetComponent<MeshFilter>())
                    child.SetParent(body, false);
            }
        }
        restPosition = body.localPosition;
        restRotation = body.localRotation;
        Vector3 forward = Vector3.ProjectOnPlane(head.position - chest.position, Vector3.up);
        yaw = transform.eulerAngles.y;
        restRotation = Quaternion.Inverse(body.parent.rotation) *
            Quaternion.AngleAxis(Vector3.SignedAngle(forward, transform.forward, Vector3.up), Vector3.up) * body.rotation;
        body.localRotation = restRotation;
        if (Camera.main) cam = Camera.main.transform;
    }

    static Vector3 ReadKeys()
    {
        Vector3 v = Vector3.zero;
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k == null) return v;
        if (k.wKey.isPressed || k.upArrowKey.isPressed) v.z++;
        if (k.sKey.isPressed || k.downArrowKey.isPressed) v.z--;
        if (k.aKey.isPressed || k.leftArrowKey.isPressed) v.x--;
        if (k.dKey.isPressed || k.rightArrowKey.isPressed) v.x++;
        if (k.spaceKey.isPressed) v.y++;
        if (k.leftShiftKey.isPressed || k.rightShiftKey.isPressed) v.y--;
#else
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) v.z++;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) v.z--;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) v.x--;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) v.x++;
        if (Input.GetKey(KeyCode.Space)) v.y++;
        if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) v.y--;
#endif
        return v;
    }

    public BeeDuel Duel { get; set; }

    void Update()
    {
        float dt = Time.deltaTime;
        bool locked = Duel && Duel.Active;
        Vector3 keys = locked ? Vector3.zero : ReadKeys();
        float effectiveSpeed = speed * (beeEffect != null ? beeEffect.SpeedMultiplier : 1f);
        if (screenMovement)
        {
            Vector3 direction = new Vector3(keys.x, 0f, keys.z);
            if (!locked) UpdateView();
            else if (captured) CaptureMouse(false);
            Vector3 horizontal = Quaternion.Euler(0f, yaw, 0f) * Vector3.ClampMagnitude(direction, 1f);
            Vector3 displacement = horizontal * (effectiveSpeed * dt);
            hoverTime = Mathf.Repeat(hoverTime + dt * hoverFrequency, 1f);
            displacement.y = baseHeight + HoverOffset - transform.position.y;
            // Limit travel even after a frame stall. Reject unexpected depenetration.
            float limit = motor.radius * .5f;
            displacement = Vector3.ClampMagnitude(displacement, 32f * limit);
            int steps = Mathf.Max(1, Mathf.CeilToInt(displacement.magnitude / limit));
            Vector3 step = displacement / steps;
            for (int i = 0; i < steps; ++i)
            {
                Vector3 before = transform.position;
                motor.Move(step);
                if (Vector3.Distance(before, transform.position) <= step.magnitude + motor.skinWidth)
                    continue;
                motor.enabled = false;
                transform.position = before;
                motor.enabled = true;
                break;
            }
            return;
        }
        Vector3 flat = Vector3.ClampMagnitude(new Vector3(keys.x, 0, keys.z), 1);
        velocity = Vector3.MoveTowards(velocity, flat * effectiveSpeed + Vector3.up * (keys.y * verticalSpeed), acceleration * dt);
        motor.Move(velocity * dt);
        float turn = 0;
        if (flat.sqrMagnitude > .01f)
        {
            float target = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
            turn = Mathf.Clamp(Mathf.DeltaAngle(yaw, target), -28, 28);
            yaw = Mathf.MoveTowardsAngle(yaw, target, turnSpeed * dt);
        }
        bank = Mathf.Lerp(bank, -turn, 1 - Mathf.Exp(-9 * dt));
        float movement = Mathf.Clamp01(new Vector2(velocity.x, velocity.z).magnitude / Mathf.Max(.01f, speed));
        transform.rotation = Quaternion.Euler(0, yaw, 0);
        body.localRotation = Quaternion.Euler(12 * movement, 0, bank) * restRotation;
        body.localPosition = restPosition + Vector3.up * (hoverHeight * Mathf.Sin(Time.time * 4.6f));
        phase = Mathf.Repeat(phase + dt * wingHz * 2 * Mathf.PI, 2 * Mathf.PI);
        for (int i = 0; i < 4; i++)
            if (wings[i])
                wings[i].localRotation = rest[i] * Quaternion.AngleAxis(32 * Mathf.Sin(phase - (i >= 2 ? .24f : 0)), axes[i]);
    }

    void LateUpdate()
    {
        if (!followCamera || !cam || cameraOffset.sqrMagnitude < .01f) return;
        Vector3 focus = transform.TransformPoint(motor.center);
        Vector3 dir = cameraOffset.normalized;
        float distance = cameraOffset.magnitude;
        RaycastHit hit;
        if (Physics.SphereCast(focus, .14f, dir, out hit, distance, cameraObstacles, QueryTriggerInteraction.Ignore)
            && hit.collider != motor)
            distance = Mathf.Max(.1f, hit.distance - .05f);
        cam.SetPositionAndRotation(focus + dir * distance, Quaternion.LookRotation(-dir));
    }
}

