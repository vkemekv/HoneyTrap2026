using UnityEngine;

[DefaultExecutionOrder(100)]
[DisallowMultipleComponent]
public class QueenBeeProximity : MonoBehaviour
{
    [SerializeField] private Transform queenBee;
    [SerializeField] private Camera shakeCamera;
    [SerializeField] private Transform adjacentCellCenter;
    [SerializeField, Range(0f, 1f)] private float minimumSpeedMultiplier = 0.45f;
    [SerializeField, Min(0f)] private float maximumShake = 0.12f;
    [SerializeField, Min(0f)] private float shakeFrequency = 22f;

    private bool shakeApplied;

    public float SpeedMultiplier =>
        Mathf.Lerp(1f, minimumSpeedMultiplier, GetIntensity());

    private void Awake()
    {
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
        float amplitude = maximumShake * GetIntensity();
        if (shakeCamera == null || amplitude <= 0f || shakeFrequency <= 0f)
            return;

        float phase = Time.time * shakeFrequency;
        float x = (Mathf.PerlinNoise(phase, 0f) - 0.5f) * 2f;
        float y = (Mathf.PerlinNoise(17f, phase) - 0.5f) * 2f;
        Vector3 offset = new Vector3(x, y, 0f) * amplitude;

        Matrix4x4 view = shakeCamera.worldToCameraMatrix;
        shakeCamera.worldToCameraMatrix = Matrix4x4.Translate(-offset) * view;
        shakeApplied = true;
    }

    private void OnDisable()
    {
        ClearShake();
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

