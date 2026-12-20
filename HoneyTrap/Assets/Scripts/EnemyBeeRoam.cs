using UnityEngine;

[DisallowMultipleComponent]
public class EnemyBeeRoam : MonoBehaviour
{
    [Tooltip("Optional world-space flight volume. Use a trigger with no rotation.")]
    public BoxCollider flightArea;
    [Tooltip("Full size around the spawn point when no flight area is assigned.")]
    public Vector3 roamSize = new Vector3(12, 2, 12);
    [Min(0.1f)] public float speed = 2.2f;
    [Min(1)] public float turnSpeed = 240f;
    [Min(0.01f)] public float radius = 0.2f;
    [Min(0)] public float hoverHeight = 0.06f;
    public LayerMask obstacles = ~0;

    readonly RaycastHit[] hits = new RaycastHit[128];
    Vector3 spawn, destination, position;
    Quaternion initialRotation;
    Bounds limits;
    float wait, phase, deadline;
    bool flying;

    void Start()
    {
        spawn = position = transform.position;
        initialRotation = transform.rotation;
        phase = Random.Range(0f, 6.28f);
        wait = Random.Range(0f, 0.5f);
        limits = flightArea ? flightArea.bounds : new Bounds(spawn, roamSize);
        float margin = radius + hoverHeight;
        Vector3 size = limits.size;
        if (Mathf.Min(size.x, size.y, size.z) <= 2 * margin)
        {
            Debug.LogWarning("EnemyBeeRoam: enlarge the flight area or reduce radius.", this);
            enabled = false;
            return;
        }
        limits.Expand(-2 * margin);
        if (!limits.Contains(spawn))
        {
            Debug.LogWarning("EnemyBeeRoam: place the bee inside the flight area with clearance.", this);
            enabled = false;
        }
    }

    bool ClearPath(Vector3 offset)
    {
        float length = offset.magnitude;
        if (length < 0.001f) return true;
        int count = Physics.SphereCastNonAlloc(position, radius + hoverHeight,
            offset / length, hits, length, obstacles, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider other = hits[i].collider;
            if (other != flightArea && !other.transform.IsChildOf(transform)) return false;
        }
        return count < hits.Length;
    }

    void PickDestination()
    {
        Vector3 min = limits.min, max = limits.max;
        for (int i = 0; i < 12; i++)
        {
            Vector3 target = new Vector3(Random.Range(min.x, max.x),
                Random.Range(min.y, max.y), Random.Range(min.z, max.z));
            // Try shorter hops if the surrounding space is crowded.
            if (i >= 6) target = Vector3.MoveTowards(position, target, Random.Range(0.6f, 2f));
            Vector3 delta = target - position;
            if (delta.sqrMagnitude < 0.16f || !ClearPath(delta)) continue;
            destination = target;
            deadline = Time.time + delta.magnitude / speed + 2f;
            flying = true;
            return;
        }
        wait = Random.Range(0.2f, 0.5f);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        wait -= dt;
        if (!flying && wait <= 0) PickDestination();
        if (flying)
        {
            Vector3 delta = destination - position;
            Vector3 flat = Vector3.ProjectOnPlane(delta, Vector3.up);
            if (flat.sqrMagnitude > 0.0001f)
            {
                Quaternion facing = Quaternion.LookRotation(flat) * initialRotation;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, turnSpeed * dt);
            }
            Vector3 next = Vector3.MoveTowards(position, destination, speed * dt);
            if (Time.time > deadline || !ClearPath(next - position))
            {
                flying = false;
                wait = 0.1f;
            }
            else
            {
                position = next;
                if (position == destination)
                {
                    flying = false;
                    wait = Random.Range(0.3f, 1.2f);
                }
            }
        }
        transform.position = position + Vector3.up * (hoverHeight * Mathf.Sin(Time.time * 3f + phase));
    }

    void OnDrawGizmosSelected()
    {
        Bounds area = flightArea ? flightArea.bounds :
            new Bounds(Application.isPlaying ? spawn : transform.position, roamSize);
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(area.center, area.size);
        if (flying) Gizmos.DrawLine(transform.position, destination);
    }
}
