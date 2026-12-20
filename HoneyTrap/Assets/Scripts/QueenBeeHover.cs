using UnityEngine;

public class QueenBeeHover : MonoBehaviour
{
    [SerializeField, Min(0)] float hoverHeight = 0.4f;
    [SerializeField, Min(0)] float hoverCyclesPerSecond = 0.8f;
    [SerializeField, Min(0)] float wingHz = 10f;
    [SerializeField, Range(0, 90)] float flapAngle = 32f;
    [SerializeField] Transform[] wings;

    Vector3 origin;
    Quaternion[] rest;
    Vector3[] axes;

    void Awake()
    {
        origin = transform.localPosition;
        if (wings == null || wings.Length == 0)
            wings = System.Array.FindAll(GetComponentsInChildren<Transform>(true),
                t => t.name.StartsWith("Forewing") || t.name.StartsWith("Hindwing"));

        if (wings.Length == 0)
            Debug.LogWarning("Assign the wing pivots to QueenBeeHover > Wings.", this);

        rest = new Quaternion[wings.Length];
        axes = new Vector3[wings.Length];
        for (int i = 0; i < wings.Length; i++)
        {
            Transform wing = wings[i];
            if (!wing || wing == transform) continue;
            rest[i] = wing.localRotation;
            var mesh = wing.GetComponent<MeshFilter>();
            Vector3 tip = mesh && mesh.sharedMesh
                ? wing.TransformPoint(mesh.sharedMesh.bounds.center) : wing.position;
            Vector3 span = tip - wing.position;
            if (Vector3.Cross(span, transform.up).sqrMagnitude < 1e-10f)
                span = wing.position - transform.position;
            Vector3 axis = Vector3.Cross(span, transform.up).normalized;
            axes[i] = wing.InverseTransformDirection(axis);
        }
    }

    void LateUpdate()
    {
        float phase = Time.time * 2f * Mathf.PI;
        transform.localPosition = origin + Vector3.up * (hoverHeight * Mathf.Sin(phase * hoverCyclesPerSecond));
        float angle = flapAngle * Mathf.Sin(phase * wingHz);
        for (int i = 0; i < wings.Length; i++)
            if (wings[i] && axes[i] != Vector3.zero)
                wings[i].localRotation = rest[i] * Quaternion.AngleAxis(angle, axes[i]);
    }

    void OnDisable()
    {
        if (rest == null) return;
        transform.localPosition = origin;
        for (int i = 0; i < wings.Length; i++)
            if (wings[i] && wings[i] != transform)
                wings[i].localRotation = rest[i];
    }
}
