using UnityEngine;

[DefaultExecutionOrder(100)]
[DisallowMultipleComponent]
public class QueenBeeProximity : MonoBehaviour
{
    [SerializeField] private Transform queenBee;
    [SerializeField] private Camera shakeCamera;
    [SerializeField, Range(0f, 1f)] private float minimumSpeedMultiplier = 0.45f;
    [SerializeField, Min(0f)] private float maximumShake = 0.2f;
    [SerializeField, Min(0f)] private float shakeFrequency = 22f;

    [SerializeField, Min(0.1f)] private float instinctRadius = 14f;
    [SerializeField, Min(0f)] private float fullInstinctDistance = 1.5f;
    [SerializeField, Range(0f, 1f)] private float duelShakeStrength = 0.65f;
    private PlayerMoving player;
    private HoneyTrap.HiveUI hud;
    private float noiseSeed;
    private bool shakeApplied;

    // lay: Floor_Ochre_0001, one row (6 * sqrt(3)) south of the map origin.
    [SerializeField] private Vector2 queenCellCenterXZ = new Vector2(36.64914f, 5.97475f);
    [SerializeField, Min(0.1f)] private float queenCellRadius = 6f;
    private Vector3 spawnPosition;
    private Quaternion spawnRotation;
    private bool lostInQueenCell;

    public float SpeedMultiplier =>
        Mathf.Lerp(1f, minimumSpeedMultiplier, GetIntensity());

    private void Awake()
    {
        player = GetComponent<PlayerMoving>();
        hud = FindAnyObjectByType<HoneyTrap.HiveUI>();
        noiseSeed = Random.Range(1f, 1000f);
        if (shakeCamera == null)
            shakeCamera = GetComponent<Camera>();
    }

    private void Start()
    {
        spawnPosition = transform.position;
        spawnRotation = transform.rotation;
        if (hud) hud.onRunStarted.AddListener(ReturnFromQueenCell);
    }

    private void OnDestroy()
    {
        if (hud) hud.onRunStarted.RemoveListener(ReturnFromQueenCell);
    }

    private void ReturnFromQueenCell()
    {
        if (!lostInQueenCell) return;
        lostInQueenCell = false;
        var motor = GetComponent<CharacterController>();
        bool restoreMotor = motor && motor.enabled;
        if (restoreMotor) motor.enabled = false;
        transform.SetPositionAndRotation(spawnPosition, spawnRotation);
        if (player) player.SetDuelView(spawnRotation);
        if (restoreMotor) motor.enabled = true;
    }

    // After player movement, before guards initiate duels in LateUpdate.
    private void Update()
    {
        if (!hud || !hud.isActiveAndEnabled || !hud.InSession ||
            !queenBee || !queenBee.gameObject.activeInHierarchy) return;
        Vector3 p = transform.position;
        float x = Mathf.Abs(p.x - queenCellCenterXZ.x);
        float z = Mathf.Abs(p.z - queenCellCenterXZ.y);
        float root3 = Mathf.Sqrt(3f);
        if (z > queenCellRadius * root3 * 0.5f || x + z / root3 > queenCellRadius)
            return;

        lostInQueenCell = true;
        hud.MeetQueen();
    }

    private float GetIntensity()
    {
        if (!isActiveAndEnabled || queenBee == null ||
            !queenBee.gameObject.activeInHierarchy)
            return 0f;

        float distance = Vector3.Distance(transform.position, queenBee.position);
        float inner = Mathf.Clamp(fullInstinctDistance, 0f, instinctRadius - 0.01f);
        return Mathf.InverseLerp(instinctRadius, inner, distance);
    }

    private void LateUpdate()
    {
        ClearShake();
        if (Time.timeScale <= 0f || (hud && !hud.InSession))
            return;

        float intensity = GetIntensity();
        if (hud) hud.SetInstinct(intensity);
        float strength = hud ? hud.Instinct : intensity;
        if (player && player.Duel && player.Duel.Active)
            strength = Mathf.Max(strength, duelShakeStrength);
        float amplitude = maximumShake * strength;
        if (shakeCamera == null || amplitude <= 0f || shakeFrequency <= 0f)
            return;

        float phase = noiseSeed + Time.time * shakeFrequency;
        float x = (Mathf.PerlinNoise(phase, 0f) - 0.5f) * 2f;
        float y = (Mathf.PerlinNoise(17f, phase) - 0.5f) * 2f;
        // Rotate only the rendered view, leaving movement and mouse aim untouched.
        Quaternion shake = Quaternion.Euler(y * amplitude * 12f, x * amplitude * 12f, 0f);

        Matrix4x4 view = shakeCamera.worldToCameraMatrix;
        shakeCamera.worldToCameraMatrix = Matrix4x4.Rotate(shake) * view;
        shakeApplied = true;
    }

    private void OnDisable()
    {
        ClearShake();
        if (hud) hud.SetInstinct(0f);
    }

    private void ClearShake()
    {
        if (!shakeApplied)
            return;

        if (shakeCamera != null)
            shakeCamera.ResetWorldToCameraMatrix();

        shakeApplied = false;
    }
}

