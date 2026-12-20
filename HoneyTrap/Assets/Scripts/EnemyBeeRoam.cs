using System.Collections.Generic;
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


    public bool wholeMap = true;
    [Min(0.25f)] public float gridSpacing = 0.65f;
    readonly RaycastHit[] hits = new RaycastHit[128];
    readonly Dictionary<Vector2Int, int> index = new Dictionary<Vector2Int, int>();
    readonly List<Vector3> points = new List<Vector3>();
    readonly List<List<int>> links = new List<List<int>>();
    readonly List<int> path = new List<int>();
    readonly Dictionary<Vector2Int, int> visited = new Dictionary<Vector2Int, int>();
    Transform map;
    Vector3 origin, position;
    Quaternion initialRotation;
    Bounds limits;
    float phase, wait, step;
    int current, trip;
    int[] parent, queue;

    [Header("Pursuit")]
    [Min(1)] public float detectionRange = 10f;
    [Min(0.1f)] public float chaseSpeed = 5.2f;
    [Min(0.4f)] public float stopDistance = 1.35f;
    [Min(1f)] public float duelDistance = 4.5f;
    float StandOff => Mathf.Max(stopDistance, duelDistance);
    Renderer[] visuals;
    public Vector3 DuelFocus
    {
        get
        {
            Bounds bounds = new Bounds(transform.position, Vector3.zero);
            foreach (var r in visuals)
                if (r && r.enabled && r.gameObject.activeInHierarchy) bounds.Encapsulate(r.bounds);
            return bounds.center;
        }
    }
    [Min(0)] public float memorySeconds = 3f;
    [Header("Wings")]
    [Range(1, 18)] public float wingHz = 10f;
    [Range(0, 60)] public float flapAngle = 32f;
    readonly List<(Transform joint, Quaternion rest, Vector3 axis, float lag)> wings =
        new List<(Transform, Quaternion, Vector3, float)>();
    PlayerMoving player;
    Transform targetCamera;
    float forgetAt, nextPlan;
    Vector3 lastSeen;
    HoneyTrap.HiveUI hud;
    bool chasing;
    public bool IsChasing => chasing;
    public float AttackIntensity { get; private set; }

    void SetupFlight()
    {
        if (Camera.main)
        {
            targetCamera = Camera.main.transform;
            player = targetCamera.GetComponent<PlayerMoving>();
            if (player)
            {
                hoverHeight = player.hoverHeight;
                duel = player.GetComponent<BeeDuel>();
                if (!duel) duel = player.gameObject.AddComponent<BeeDuel>();
                player.Duel = duel;
            }
        }
        Transform head = null, chest = null;
        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Head") head = t;
            if (t.name == "Thorax") chest = t;
            bool hind = t.name.StartsWith("Hindwing");
            if (!hind && !t.name.StartsWith("Forewing")) continue;
            var mesh = t.GetComponent<MeshFilter>();
            if (!mesh || !mesh.sharedMesh) continue;
            Vector3 span = mesh.sharedMesh.bounds.center;
            Vector3 axis = Vector3.Cross(span, t.InverseTransformDirection(Vector3.up)).normalized;
            wings.Add((t, t.localRotation, axis, hind ? 0.24f : 0f));
        }
        if (head && chest)
        {
            Vector3 forward = Vector3.ProjectOnPlane(head.position - chest.position, Vector3.up);
            if (forward.sqrMagnitude > 0.00001f)
                initialRotation = Quaternion.Inverse(Quaternion.LookRotation(forward)) * transform.rotation;
        }
    }

    void Start()
    {
        hud = FindAnyObjectByType<HoneyTrap.HiveUI>();
        initialRotation = transform.rotation;
        SetupFlight();
        visuals = GetComponentsInChildren<Renderer>();
        if (player) transform.position += Vector3.up * player.flightHeightOffset;
        origin = position = transform.position;
        limits = flightArea ? flightArea.bounds : new Bounds(origin, roamSize);
        if (wholeMap)
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
                if (root.name == "Map") { map = root.transform; break; }
        }
        if (map)
        {
            bool found = false;
            foreach (var mesh in map.GetComponentsInChildren<MeshFilter>())
            {
                if (!mesh.sharedMesh || mesh.name.StartsWith("Trim_")) continue;
                if (!mesh.TryGetComponent<Collider>(out var c))
                {
                    var surface = mesh.gameObject.AddComponent<MeshCollider>();
                    surface.sharedMesh = mesh.sharedMesh;
                    c = surface;
                }
                if (!c.enabled || c.isTrigger) continue;
                if (!found) limits = c.bounds;
                else limits.Encapsulate(c.bounds);
                found = true;
            }
            Physics.SyncTransforms();
        }
        step = Mathf.Max(gridSpacing, Mathf.Max(limits.size.x, limits.size.z) / 140f);
        BuildGraph();
#if UNITY_EDITOR
        var reachable = new Bounds(origin, Vector3.zero);
        foreach (var p in points) reachable.Encapsulate(p);
        Debug.Log($"EnemyBeeRoam: {points.Count} nodes, reachable {reachable.size}, map {limits.size}", this);
#endif
        if (points.Count < 2)
        {
            Debug.LogWarning("EnemyBeeRoam: no open route from spawn. Check bee height and wall clearance.", this);
            enabled = false;
        }
    }

    bool Clear(Vector3 a, Vector3 b, bool moving = false)
    {
        Vector3 d = b - a;
        if (d.sqrMagnitude < 0.000001f) return true;
        int count = Physics.SphereCastNonAlloc(a, radius + hoverHeight, d.normalized,
            hits, d.magnitude, obstacles, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; ++i)
        {
            Collider c = hits[i].collider;
            if (c == flightArea || c.transform.IsChildOf(transform)) continue;
            if (map && !moving && !c.transform.IsChildOf(map)) continue;
            return false;
        }
        return count < hits.Length;
    }

    void AddNode(Vector2Int cell, Vector3 p)
    {
        index.Add(cell, points.Count);
        points.Add(p);
        links.Add(new List<int>(4));
    }

    // Flood only the connected open space at doorway height.
    void BuildGraph()
    {
        var cells = new List<Vector2Int> { Vector2Int.zero };
        AddNode(Vector2Int.zero, origin);
        var dirs = new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
        for (int i = 0; i < points.Count; ++i)
        {
            foreach (var dir in dirs)
            {
                var cell = cells[i] + dir;
                bool known = index.TryGetValue(cell, out int j);
                if (known && j < i) continue;
                Vector3 p = origin + new Vector3(cell.x * step, 0, cell.y * step);
                if (p.x < limits.min.x + radius || p.x > limits.max.x - radius ||
                    p.z < limits.min.z + radius || p.z > limits.max.z - radius) continue;
                if (!Clear(points[i], p)) continue;
                if (!known)
                {
                    j = points.Count;
                    AddNode(cell, p);
                    cells.Add(cell);
                }
                links[i].Add(j);
                links[j].Add(i);
            }
        }
        parent = new int[points.Count];
        queue = new int[points.Count];
    }

    Vector2Int Region(int id)
    {
        Vector3 p = points[id] - limits.min;
        return new Vector2Int(Mathf.FloorToInt(p.x / 7f), Mathf.FloorToInt(p.z / 7f));
    }

    void Plan()
    {
        visited[Region(current)] = ++trip;
        int goal = current;
        float best = float.NegativeInfinity;
        for (int i = 0; i < points.Count; i++)
        {

            if (i == current) continue;
            visited.TryGetValue(Region(i), out int last);
            float score = -last + Random.value;
            if (score > best) { best = score; goal = i; }
        }
        Route(goal);
    }

    void Route(int goal)
    {
        for (int i = 0; i < parent.Length; i++) parent[i] = -1;
        int head = 0, tail = 0;
        parent[current] = current;
        queue[tail++] = current;
        while (head < tail && parent[goal] < 0)
        {
            int u = queue[head++];
            foreach (int v in links[u])
            {
                if (parent[v] >= 0) continue;
                parent[v] = u;
                queue[tail++] = v;
            }
        }
        path.Clear();
        for (int v = goal; v != current; v = parent[v]) path.Add(v);
        if (path.Count > 0 && !Clear(position, points[path[path.Count - 1]])) path.Add(current);
        // Skip intermediate grid corners whenever the entire shortcut is clear.
        Smooth();
    }

    void Smooth()
    {
        for (int i = 0; i < path.Count - 1; i++)
            if (Clear(position, points[path[i]]))
            {
                path.RemoveRange(i + 1, path.Count - i - 1);
                break;
            }
    }

    int Nearest(Vector3 p)
    {
        int id = -1;
        float best = float.PositiveInfinity;
        for (int i = 0; i < points.Count; i++)
        {
            float distance = (points[i] - p).sqrMagnitude;
            if (distance < best && Clear(p, points[i])) { id = i; best = distance; }
        }
        return id;
    }

    bool CanSee()
    {
        if (!targetCamera || !targetCamera.gameObject.activeInHierarchy) return false;
        Vector3 delta = targetCamera.position - transform.position;
        if (delta.sqrMagnitude > detectionRange * detectionRange) return false;
        int count = Physics.RaycastNonAlloc(transform.position, delta.normalized, hits,
            delta.magnitude, obstacles, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; ++i)
        {
            Transform hit = hits[i].collider.transform;
            if (!hit.IsChildOf(transform) && !hit.IsChildOf(targetCamera)) return false;
        }
        return count < hits.Length;
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        phase = Mathf.Repeat(phase + dt * wingHz * 2 * Mathf.PI, 2 * Mathf.PI);
        foreach (var wing in wings)
            wing.joint.localRotation = wing.rest * Quaternion.AngleAxis(
                flapAngle * Mathf.Sin(phase - wing.lag), wing.axis);
        AttackIntensity = 0f;
        Navigate(dt);
        float bob = player && player.screenMovement && player.isActiveAndEnabled
            ? player.HoverOffset : hoverHeight * Mathf.Sin(Time.time * 2f * Mathf.PI * 0.45f);
        transform.position = position + Vector3.up * bob;
    }

    [Header("Duel")]
    [Min(0f)] public float duelLunge = 1.45f;
    [Min(0f)] public float duelLift = 0.55f;
    [Min(0.5f)] public float knockbackDistance = 5f;
    [Min(1)] public float stunSeconds = 2.5f;
    BeeDuel duel;
    bool needsSeparation;
    float recoveryUntil, contactAfter, pushTime;
    Vector3 pushDirection;
    const float PushDuration = 0.42f;

    Vector3 duelStart, duelEnd;
    Quaternion duelRotation, facing;
    public void FrameDuel(float t)
    {
        AttackIntensity = Mathf.Lerp(1f, .42f, t);
        position = Vector3.Lerp(duelStart, duelEnd, t);
        transform.position = new Vector3(position.x, transform.position.y, position.z);
        transform.rotation = Quaternion.Slerp(duelRotation, facing, t);
    }

    // Applied after the normal hover pose. Navigation keeps its original anchor.
    public void AnimateDuel(float seconds)
    {
        Vector3 toward = Vector3.ProjectOnPlane(targetCamera.position - position, Vector3.up);
        float distance = toward.magnitude;
        if (distance < 0.01f) return;
        toward /= distance;
        float ramp = Mathf.SmoothStep(0f, 1f, seconds / 0.32f);
        float cycle = seconds * 2f * Mathf.PI;
        float beat = cycle * 1.85f + 0.38f * Mathf.Sin(cycle * 0.73f);
        // A short diving thrust followed by a longer recoil.
        float pulse = 0.5f + 0.5f * Mathf.Sin(beat);
        float thrust = 1.4f * pulse * pulse * pulse - 0.4f;
        AttackIntensity = .38f + .62f * pulse * pulse * pulse;
        float lift = 0.72f * Mathf.Sin(cycle * 2.15f) - 0.28f * Mathf.Sin(beat);
        Vector3 offset = toward * (Mathf.Min(duelLunge, distance * 0.33f) * thrust)
                       + Vector3.up * (Mathf.Min(duelLift, distance * 0.13f) * lift);
        offset *= ramp;
        Vector3 anchor = transform.position;
        for (int i = 0; i < 4; i++)
        {
            if (Clear(anchor, anchor + offset, true))
            {
                transform.position = anchor + offset;
                break;
            }
            offset *= 0.5f;
        }
        Vector3 right = Vector3.Cross(Vector3.up, toward);
        transform.rotation = Quaternion.AngleAxis(15f * ramp * Mathf.Sin(beat + 0.6f), right) * facing;
    }

    public void EndDuel(bool won)
    {
        transform.rotation = facing;
        chasing = false;
        path.Clear();
        wait = nextPlan = 0;
        needsSeparation = true;
        contactAfter = Time.time + (won ? stunSeconds + 1.5f : 3f);
        recoveryUntil = Time.time + (won ? stunSeconds : 1.25f);
        if (!won)
        {
            int anchor = Nearest(position);
            if (anchor >= 0) current = anchor;
            return;
        }
        pushDirection = Vector3.ProjectOnPlane(position - targetCamera.position, Vector3.up).normalized;
        if (pushDirection.sqrMagnitude < .01f) pushDirection = Vector3.back;
        pushTime = PushDuration;
    }

    void Push(float dt)
    {
        float remaining = Mathf.Max(0, pushTime - dt);
        float distance = knockbackDistance * (pushTime * pushTime - remaining * remaining)
            / (PushDuration * PushDuration);
        pushTime = remaining;
        Vector3 next = position + pushDirection * distance;
        if (!Clear(position, next, true))
        {
            float lo = 0, hi = distance;
            for (int i = 0; i < 7; ++i)
            {
                float mid = (lo + hi) * 0.5f;
                if (Clear(position, position + pushDirection * mid, true)) lo = mid;
                else hi = mid;
            }
            next = position + pushDirection * lo;
            pushTime = 0;
        }
        position = next;
        if (pushTime <= 0)
        {
            int anchor = Nearest(position);
            if (anchor >= 0) current = anchor;
        }
    }

    void Navigate(float dt)
    {
        if (pushTime > 0) { Push(dt); return; }
        if (needsSeparation && targetCamera && Vector3.ProjectOnPlane(position - targetCamera.position, Vector3.up).magnitude > StandOff + 0.3f)
            needsSeparation = false;
        if (Time.time < recoveryUntil || (duel && duel.Busy)) return;
        bool visible = CanSee();
        if (!needsSeparation && visible && duel && Time.time >= contactAfter)
        {
            Vector3 gap = Vector3.ProjectOnPlane(position - targetCamera.position, Vector3.up);
            if (gap.magnitude <= StandOff + 0.015f && Clear(position, position - gap))
            {
                Vector3 away = gap.sqrMagnitude > .0001f ? gap.normalized : Vector3.back;
                Vector3 desired = position + away * Mathf.Max(0, StandOff - gap.magnitude);
                float lo = 0, hi = 1;
                for (int i = 0; i < 9; i++)
                {
                    float t = (lo + hi) * 0.5f;
                    if (Clear(position, Vector3.Lerp(position, desired, t), true)) lo = t;
                    else hi = t;
                }
                duelStart = position;
                duelEnd = Vector3.Lerp(position, desired, lo);
                duelRotation = transform.rotation;
                facing = Quaternion.LookRotation(-away) * initialRotation;
                duel.Begin(this);
                AttackIntensity = 1f;
                return;
            }
        }
        if (visible)
        {
            if (!chasing)
            {
                path.Clear();
                wait = nextPlan = 0;
#if UNITY_EDITOR
                Debug.Log($"EnemyBeeRoam: pursuit started, {wings.Count} wings, camera hover sync: {player != null}", this);
#endif
            }
            chasing = true;
            float gapToPlayer = Vector3.Distance(position, targetCamera.position);
            float close = Mathf.InverseLerp(detectionRange, StandOff, gapToPlayer);
            AttackIntensity = close * (.74f + .12f * Mathf.Sin(Time.time * 7f));
            lastSeen = targetCamera.position;
            lastSeen.y = origin.y;
            forgetAt = Time.time + memorySeconds;
        }
        else if (chasing && (Time.time >= forgetAt || (lastSeen - position).sqrMagnitude < 0.04f))
        {
            chasing = false;
            path.Clear();
            int anchor = Nearest(position);
            if (anchor >= 0) current = anchor;
            wait = 0.25f;
        }

        wait -= dt;
        if (wait > 0) return;
        bool direct = chasing && Clear(position, lastSeen);
        Vector3 goal;
        if (direct)
        {
            path.Clear();
            goal = lastSeen;
        }
        else
        {
            if (chasing && Time.time >= nextPlan)
            {
                nextPlan = Time.time + 0.35f;
                int start = Nearest(position), end = Nearest(lastSeen);
                if (start >= 0 && end >= 0)
                {
                    current = start;
                    Route(end);
                    if (path.Count == 0 && position != points[start]) path.Add(start);
                }
            }
            if (path.Count == 0 && !chasing) Plan();
            if (path.Count == 0) return;
            goal = points[path[path.Count - 1]];
        }
        Vector3 delta = goal - position;
        if (delta.sqrMagnitude > 0.000001f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(delta) * initialRotation, turnSpeed * dt);
        float progress = hud ? hud.GuardProgress : 0f;
        float moveSpeed = chasing ? chaseSpeed * Mathf.Lerp(1f, 2f, progress)
                                   : speed * Mathf.Lerp(1f, 1.2f, progress);
        if (direct && visible)
        {
            float charge = Mathf.InverseLerp(StandOff + 4f, StandOff, delta.magnitude);
            moveSpeed *= 1f + .55f * charge;
        }
        float distance = moveSpeed * dt;
        if (direct && visible) distance = Mathf.Min(distance, Mathf.Max(0, delta.magnitude - StandOff));
        Vector3 next = Vector3.MoveTowards(position, goal, distance);
        if (!Clear(position, next, true))
        {
            int anchor = Nearest(position);
            if (anchor >= 0) current = anchor;
            path.Clear();
            wait = 0.15f;
            return;
        }
        position = next;
        if (!direct && position == goal)
        {
            current = path[path.Count - 1];
            path.RemoveAt(path.Count - 1);
            if (path.Count > 0) Smooth();
            else if (!chasing) wait = Random.Range(0.3f, 1.2f);
        }
    }
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        if (!Application.isPlaying && wholeMap) return;
        Bounds area = Application.isPlaying ? limits :
            (flightArea ? flightArea.bounds : new Bounds(transform.position, roamSize));
        Gizmos.DrawWireCube(area.center, area.size);
        Vector3 p = transform.position;
        for (int i = path.Count - 1; i >= 0; --i)
        {
            Gizmos.DrawLine(p, points[path[i]]);
            p = points[path[i]];
        }
    }
}

