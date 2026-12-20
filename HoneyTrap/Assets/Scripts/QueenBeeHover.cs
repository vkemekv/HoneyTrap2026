using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Read attack intensity after BeeDuel has positioned the attacker.
[DefaultExecutionOrder(200)]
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

    private readonly System.Collections.Generic.List<Material> glowMaterials = new();
    private Light aura;

    private Vignette dangerEdges;
    private EnemyBeeRoam[] guards;
    private Camera view;
    private HoneyTrap.HiveUI hud;
    private HoneyTrap.HivePickup[] pickups;
    [SerializeField, HideInInspector] private Light[] lamps = new Light[3];
    private readonly HoneyTrap.HivePickup[] nearest = new HoneyTrap.HivePickup[3];
    private readonly float[] distances = new float[3];
    private float redness, darkness, pulseTime;
    private PlayerMoving player;
    private Light attackLight;
    [SerializeField, Min(1.5f)] private float pulsePeriod = 2.6f;
    private ColorAdjustments grade;
    [SerializeField, Range(0f, 2f)] private float springExposureGain = 1.4f;
    private const float BaseExposure = 0.35f;
    private const float GuardExposure = -1.15f;

    private void SetupHiveLights(Camera camera)
    {
        view = camera;
        player = camera.GetComponent<PlayerMoving>();
        attackLight = new GameObject("Guard red pulse").AddComponent<Light>();
        attackLight.transform.SetParent(camera.transform, false);
        attackLight.transform.localPosition = Vector3.forward * 1.1f;
        attackLight.type = LightType.Point;
        attackLight.color = new Color(1f, .055f, .025f);
        attackLight.shadows = LightShadows.None;
        attackLight.range = 7f;
        attackLight.enabled = false;
        hud = FindAnyObjectByType<HoneyTrap.HiveUI>();
        guards = FindObjectsByType<EnemyBeeRoam>();
        pickups = FindObjectsByType<HoneyTrap.HivePickup>();
        for (int i = 0; i < lamps.Length; i++)
        {
            lamps[i] = CreateHoneyLight(camera, i);
        }
    }

    private static Light CreateHoneyLight(Camera camera, int i)
    {
        var lamp = new GameObject("Honey glow " + i).AddComponent<Light>();
        lamp.transform.SetParent(camera.transform, false);
        lamp.type = LightType.Point;
        lamp.color = new Color(1f, .58f, .12f);
        lamp.range = 3.7f;
        lamp.shadows = LightShadows.None;
        lamp.enabled = false;
        return lamp;
    }

    private void UpdateHiveLights()
    {
        if (!view) return;
        var eye = view.transform.position;
        for (int i = 0; i < lamps.Length; i++)
        {
            nearest[i] = null;
            distances[i] = 144f;
        }
        foreach (var item in pickups)
        {
            if (!item || !item.isActiveAndEnabled || item.IsRoyal) continue;
            float d = (item.transform.position - eye).sqrMagnitude;
            for (int i = 0; i < lamps.Length; i++)
            {
                if (d >= distances[i]) continue;
                for (int j = lamps.Length - 1; j > i; j--)
                {
                    distances[j] = distances[j-1];
                    nearest[j] = nearest[j-1];
                }
                distances[i] = d;
                nearest[i] = item;
                break;
            }
        }
        for (int i = 0; i < lamps.Length; i++)
        {
            if (!lamps[i]) lamps[i] = CreateHoneyLight(view, i);
            var lamp = lamps[i];
            var item = nearest[i];
            lamp.enabled = item != null;
            if (!item) continue;
            lamp.transform.position = item.transform.position + Vector3.up * .42f;
            lamp.intensity = 2.4f * Mathf.InverseLerp(12f, 7f, Mathf.Sqrt(distances[i]));
        }

        if (!dangerEdges || !grade || !attackLight) return;
        float threat = 0f;
        foreach (var guard in guards)
            if (guard && guard.isActiveAndEnabled) threat = Mathf.Max(threat, guard.AttackIntensity);
        bool attacking = player && player.Duel && player.Duel.Active;
        if (hud && !hud.InSession)
        {
            redness = darkness = pulseTime = 0f;
        }
        else
        {
            // Keep the light independent of the much faster wing and lunge animations.
            float target = attacking ? 1f : Mathf.Clamp01(threat * 1.3f);
            redness = Mathf.MoveTowards(redness, target, Time.deltaTime * (target > redness ? 1.8f : 1.2f));
            darkness = Mathf.MoveTowards(darkness, attacking ? 1f : Mathf.Clamp01(threat * 2.5f), Time.deltaTime * 1.5f);
            pulseTime = redness > 0f ? Mathf.Repeat(pulseTime + Time.deltaTime, pulsePeriod) : 0f;
        }
        float wave = .5f - .5f * Mathf.Cos(2f * Mathf.PI * pulseTime / pulsePeriod);
        float glow = redness * Mathf.Lerp(.22f, 1f, wave);
        attackLight.enabled = glow > .001f;
        attackLight.intensity = 8f * glow;
        // The survival clock pauses with the game and starts over on retry.
        float progress = hud ? hud.GuardProgress : 0f;
        float dawn = progress * (.35f + .65f * progress * progress);
        float exposure = BaseExposure + springExposureGain * dawn;
        grade.postExposure.Override(Mathf.Lerp(exposure, GuardExposure, darkness));
        grade.colorFilter.Override(Color.Lerp(Color.white, new Color(1f,.94f,.81f), dawn * (1f - darkness)));
        dangerEdges.color.Override(Color.Lerp(Color.black, new Color(.88f,.012f,.025f), glow));
        dangerEdges.intensity.Override(.27f + .26f * glow);
    }

    void Start()
    {
        if (gameObject.scene.name != "lay") return;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.10f, 0.06f, 0.17f);
        RenderSettings.fogDensity = 0.048f;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.27f,.29f,.46f);
        RenderSettings.ambientEquatorColor = new Color(.21f,.18f,.31f);
        RenderSettings.ambientGroundColor = new Color(.11f,.055f,.09f);
        RenderSettings.reflectionIntensity = .28f;
        foreach (var sun in FindObjectsByType<Light>())
            if (sun.type == LightType.Directional && sun.gameObject.scene == gameObject.scene)
            {
                sun.color = new Color(.68f,.74f,1f);
                sun.intensity = .46f;
            }

        var camera = Camera.main;
        if (camera) SetupHiveLights(camera);
        if (camera && camera.TryGetComponent<UniversalAdditionalCameraData>(out var data))
        {
            data.renderPostProcessing = true;
            var volume = new GameObject("Hive atmosphere").AddComponent<Volume>();
            volume.transform.SetParent(transform, false);
            volume.isGlobal = true;
            volume.priority = 20;
            var bloom = volume.profile.Add<Bloom>();
            bloom.threshold.Override(.92f);
            bloom.intensity.Override(.62f);
            bloom.scatter.Override(.72f);
            var vignette = volume.profile.Add<Vignette>();
            dangerEdges = vignette;
            vignette.intensity.Override(.27f);
            vignette.smoothness.Override(.68f);
            grade = volume.profile.Add<ColorAdjustments>();
            grade.postExposure.Override(BaseExposure);
            grade.saturation.Override(-12f);
        }

        var copies = new System.Collections.Generic.Dictionary<Material, Material>();
        foreach (var part in GetComponentsInChildren<Renderer>(true))
        {
            var slots = part.sharedMaterials;
            for (int i = 0; i < slots.Length; i++)
            {
                var source = slots[i];
                if (!source || !source.HasProperty("_EmissionColor")) continue;
                if (!copies.TryGetValue(source, out var glow))
                {
                    glow = new Material(source);
                    glow.EnableKeyword("_EMISSION");
                    Color tint = source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : Color.white;
                    glow.SetColor("_EmissionColor", new Color(2.8f,1.1f,.22f) * (.008f + Mathf.Pow(tint.grayscale, 1.4f)));
                    if (source.HasProperty("_BaseMap") && source.GetTexture("_BaseMap"))
                        glow.SetTexture("_EmissionMap", source.GetTexture("_BaseMap"));
                    copies.Add(source, glow);
                    glowMaterials.Add(glow);
                }
                slots[i] = glow;
            }
            part.sharedMaterials = slots;
        }
        aura = new GameObject("Queen amber glow").AddComponent<Light>();
        aura.transform.SetParent(transform, false);
        aura.transform.position = transform.position + Vector3.up * .6f;
        aura.type = LightType.Point;
        aura.color = new Color(1f,.48f,.11f);
        aura.range = 8f;
        aura.intensity = 7f;
    }

    void OnDestroy()
    {
        foreach (var material in glowMaterials) Destroy(material);
    }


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
        UpdateHiveLights();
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
