using UnityEngine;

[DefaultExecutionOrder(100)]
[DisallowMultipleComponent]
public class QueenBeeProximity : MonoBehaviour
{
    [SerializeField] private Transform queenBee;
    [SerializeField] private Camera shakeCamera;
    [SerializeField] private Transform adjacentCellCenter;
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

    private float GetIntensity()
    {
        if (!isActiveAndEnabled || queenBee == null ||
            !queenBee.gameObject.activeInHierarchy)
            return 0f;

        if (!adjacentCellCenter)
            return 0f;

        Vector3 spacing = adjacentCellCenter.position - queenBee.position;
        Vector3 delta = transform.position - queenBee.position;
        Vector2 axis = new Vector2(spacing.x, spacing.z);
        float size = axis.magnitude;
        if (size < 0.001f)
            return 0f;

        // Measure in cell spacings, with the reference neighbor on the X axis.
        Vector2 point = new Vector2(delta.x * axis.x + delta.z * axis.y,
                                    delta.z * axis.x - delta.x * axis.y) / (size * size);
        float angle = Mathf.Round(Mathf.Atan2(point.y, point.x) / Sector) * Sector;
        Vector2 neighbor = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        if (!InsideHex(point) && !InsideHex(point - neighbor))
            return 0f;

        return Mathf.Lerp(1f, 0.25f, point.magnitude / 1.5f);
    }

    private const float Sector = Mathf.PI / 3f;

    private static bool InsideHex(Vector2 point)
    {
        float x = Mathf.Abs(point.x);
        float y = Mathf.Abs(point.y);
        return x <= 0.50001f && x + Mathf.Sqrt(3f) * y <= 1.00002f;
    }

    private void LateUpdate()
    {
        ClearShake();
        if (Time.timeScale <= 0f || (hud && (!hud.InSession || hud.IsPractice)))
            return;

        float intensity = 0f;
        if (queenBee && queenBee.gameObject.activeInHierarchy)
        {
            float distance = Vector3.Distance(transform.position, queenBee.position);
            float inner = Mathf.Clamp(fullInstinctDistance, 0f, instinctRadius - 0.01f);
            intensity = Mathf.InverseLerp(instinctRadius, inner, distance);
        }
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
        if (hud && !hud.IsPractice) hud.SetInstinct(0f);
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

