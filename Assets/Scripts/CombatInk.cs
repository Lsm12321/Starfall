using System.Collections.Generic;
using UnityEngine;

// Shared ribbon pool. The broad translucent pass and the white hot core use the same path.
public sealed class CombatInk : MonoBehaviour
{
    public static readonly Vector2[] OctagonPoints = Compass(8, 0);
    public static readonly Vector2[] OctagonNormals = Compass(8, 22.5f);
    private static readonly Stack<CombatInk> Pool = new Stack<CombatInk>(128);
    private static readonly HashSet<CombatInk> Active = new HashSet<CombatInk>();
    private static Material material, cinderMaterial;
    private static int budgetFrame = -1, transientCount;
    private LineRenderer aura, core;
    private static readonly int VisibleLengthId = Shader.PropertyToID("_VisibleLength");
    private static MaterialPropertyBlock cinderProperties;
    private float visualStartGap;
    private Vector2 area;
    private CombatVfx.Mask treatment;
    private float treatmentSpin, treatmentStrength;
    private bool lane, cinder;
    private Color tint;
    private float age, duration, width, opacity, expansion, twist;
    private bool animateScale, persistent;

    private static Vector2[] Compass(int count, float offset)
    {
        var angles = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            float radians = (360f * i / count + offset) * Mathf.Deg2Rad;
            angles[i] = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        }
        return angles;
    }

    private static CombatInk Get(Vector2 at, Color color, float seconds, float stroke, float alpha, int order, int vertices, bool loop = false)
    {
        CombatInk item = null;
        while (Pool.Count > 0 && item == null) item = Pool.Pop();
        if (item == null)
        {
            item = new GameObject("Combat light ribbon").AddComponent<CombatInk>();
            item.aura = item.MakeRibbon("Diffusion");
            item.core = item.MakeRibbon("Energy core");
        }
        item.area = Vector2.zero;
        item.treatmentSpin = 0;
        item.treatmentStrength = 0;
        item.lane = item.cinder = false;
        item.transform.SetParent(null, false);
        item.transform.SetPositionAndRotation(new Vector3(at.x, at.y, 0), Quaternion.identity);
        item.transform.localScale = Vector3.one;
        item.gameObject.SetActive(true);
        Active.Add(item);
        item.persistent = false; item.age = 0; item.duration = seconds; item.tint = color; item.width = stroke; item.opacity = alpha; item.twist = 0; item.animateScale = false;
        item.aura.sortingOrder = order; item.core.sortingOrder = order + 1;
        item.aura.positionCount = item.core.positionCount = vertices;
        item.aura.loop = item.core.loop = loop;
        item.Style(1f);
        return item;
    }

    private LineRenderer MakeRibbon(string label)
    {
        var obj = new GameObject(label);
        obj.transform.SetParent(transform, false);
        var ribbon = obj.AddComponent<LineRenderer>();
        ribbon.useWorldSpace = false;
        ribbon.alignment = LineAlignment.View;
        if (material == null)
        {
            var shader = Resources.Load<Shader>("CombatVfx/Ribbon");
            material = new Material(shader != null && shader.isSupported ? shader : Shader.Find("Sprites/Default"));
        }
        ribbon.textureMode = LineTextureMode.Stretch;
        ribbon.sharedMaterial = material;
        ribbon.numCapVertices = 2;
        ribbon.numCornerVertices = 2;
        ribbon.receiveShadows = false;
        ribbon.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return ribbon;
    }

    private void Point(int index, Vector2 p) { aura.SetPosition(index, p); core.SetPosition(index, p); }
    private void Style(float factor)
    {
        if (cinder)
        {
            Color fire = tint;
            fire.a = opacity * factor;
            core.startColor = core.endColor = fire;
            return;
        }
        Color soft = tint; soft.a = opacity * factor * .36f;
        Color bright = Color.Lerp(tint, Color.white, .55f); bright.a = opacity * factor;
        aura.startColor = aura.endColor = soft;
        core.startColor = core.endColor = bright;
        aura.widthMultiplier = width * (2.1f + .9f * factor);
        core.widthMultiplier = width * (.59f + .25f * factor);
    }

    private void Update()
    {
        age += Time.deltaTime;
        float t = duration <= 0 ? 0 : Mathf.Clamp01(age / duration);
        if (t >= 1f)
        {
            Active.Remove(this);
            Recycle();
            return;
        }
        if (twist != 0) transform.Rotate(0, 0, twist * Time.deltaTime);
        float fade = animateScale ? Mathf.Pow(1f - t, 1.4f) : duration > 1 ? Mathf.Min(1f, (1f - t) * 6f) * (.84f + Mathf.Sin(age * 8f) * .15f) : 1f - t * t;
        if (animateScale) transform.localScale = Vector3.one * Mathf.Lerp(.18f, expansion, 1f - Mathf.Pow(1f - t, 2.75f));
        Style(fade);
        if (treatmentStrength <= 0) return;
        Color glow = tint;
        glow.a = treatmentStrength * fade * (.81f + .19f * Mathf.Sin(age * 6f));
        if (lane)
        {
            Vector2 span = core.GetPosition(1);
            float angle = Mathf.Atan2(span.y, span.x);
            Vector2 center = (Vector2)transform.position + span * .5f;
            float length = span.magnitude;
            CombatVfx.Overlay(center, new Vector2(length * 1.18f + area.y, area.y), glow, treatment, angle);
            glow.a *= .42f;
            CombatVfx.Overlay(center, new Vector2(length * 1.13f + area.y, area.y * .88f), glow, treatment, angle + Mathf.PI);
        }
        else
        {
            CombatVfx.Overlay(transform.position, area, glow, treatment, age * treatmentSpin);
            glow.a *= .43f;
            CombatVfx.Overlay(transform.position, area * .8f, glow, CombatVfx.Mask.Halo, 0);
        }
    }

    internal static void ResetRun()
    {
        foreach (var ink in Active)
            if (ink != null) ink.Recycle();
        Active.Clear();
    }

    private void OnDestroy() => Active.Remove(this);

    private void Recycle()
    {
        gameObject.SetActive(false);
        transform.SetParent(null, true);
        if (persistent || Pool.Count >= 128) Destroy(gameObject);
        else Pool.Push(this);
    }

    private static bool Transient()
    {
        if (budgetFrame != Time.frameCount) { budgetFrame = Time.frameCount; transientCount = 0; }
        return transientCount++ < 90;
    }

    public static CombatInk Polygon(Vector2 center, Color color, float radius, int count, float duration, float opacity)
    {
        var shape = Get(center, color, duration, .10f, opacity, 7, count, true);
        shape.persistent = true;
        Vector2[] coords = count == 8 ? OctagonPoints : Compass(count, 0);
        for (int i = 0; i < count; i++) shape.Point(i, coords[i] * radius);
        shape.Decorate(count == 8 ? CombatVfx.Mask.Frost : count == 12 ? CombatVfx.Mask.Reticle : CombatVfx.Mask.Seal,
            radius * (count == 8 ? 2.32f : 2.45f), count == 8 ? 0 : .67f, count == 8 ? .52f : .39f);
        return shape;
    }

    internal void Decorate(CombatVfx.Mask mask, float diameter, float spin, float strength)
    {
        treatment = mask;
        area = Vector2.one * diameter;
        treatmentSpin = spin;
        treatmentStrength = strength;
    }

    public static void Bloom(Vector2 center, Color color, float diameter, float duration, int sparks, bool angular)
    {
        if (!Transient()) return;
        int corners = angular ? 8 : 24;
        Vector2[] coords = angular ? OctagonPoints : BasicRing;
        var band = Get(center, color, duration, .085f, .82f, 22, corners, true);
        for (int i = 0; i < corners; i++) band.Point(i, coords[i] * diameter * .5f);
        band.animateScale = true; band.expansion = 1f;
        var inner = Get(center, color, duration * .83f, .04f, .48f, 21, corners, true);
        for (int i = 0; i < corners; i++) inner.Point(i, coords[i] * diameter * .34f);
        inner.animateScale = true; inner.expansion = .9f; inner.twist = angular ? 62f : 0;
        CombatVfx.Bloom(center, color, diameter, duration, sparks, angular);
    }
    private static readonly Vector2[] BasicRing = Compass(24, 0);

    public static CombatInk Wall(Vector2 a, Vector2 b, Color color, float seconds)
    {
        var stroke = Get(a, color, seconds, seconds > 1 ? .115f : .073f, .75f, 18, 2);
        stroke.persistent = seconds > 1;
        stroke.Point(0, Vector2.zero); stroke.Point(1, b - a);
        stroke.lane = true;
        stroke.treatment = CombatVfx.Mask.Cinder;
        stroke.area.y = seconds > 1 ? .67f : .45f;
        stroke.treatmentStrength = seconds > 1 ? .62f : .44f;
        return stroke;
    }

    public static void Streak(Vector2 center, Vector2 direction, Color color, float length, float seconds)
    {
        if (!Transient()) return;
        var streak = Get(center, color, seconds, .10f, .68f, 18, 2);
        streak.Point(0, direction * -.22f); streak.Point(1, direction * length);
    }

    public void SetEnd(Vector2 end)
    {
        Vector2 span = end - (Vector2)transform.position;
        float distance = span.magnitude;
        float visibleLength = distance - visualStartGap;
        core.enabled = visibleLength > .0001f;
        if (!core.enabled) return;
        core.SetPosition(0, span * (visualStartGap / distance));
        core.SetPosition(1, span);
        if (cinderProperties == null) cinderProperties = new MaterialPropertyBlock();
        cinderProperties.SetFloat(VisibleLengthId, visibleLength);
        core.SetPropertyBlock(cinderProperties);
    }

    public static CombatInk Cinder(Vector2 start, Vector2 end, Color color, float radius, float seconds, float visualStartGap = 0f)
    {
        // Keep fire lanes below actors and hostile rounds.
        var lane = Get(start, color, seconds, radius * .73f, .24f, 1, 2);
        lane.visualStartGap = visualStartGap;
        lane.persistent = true;
        // One fragment combines the ribbon and textured glow, so one lane consumes
        // exactly one stencil count wherever it is visible. Persistent lanes never pool.
        if (cinderMaterial == null)
        {
            cinderMaterial = new Material(Resources.Load<Shader>("CombatVfx/CinderLane"));
            cinderMaterial.mainTexture = Resources.Load<Texture2D>("CombatVfx/EnergyMasks");
        }
        lane.cinder = true;
        lane.aura.enabled = false;
        lane.core.sharedMaterial = cinderMaterial;
        lane.core.numCapVertices = 0;
        lane.core.widthMultiplier = radius * 2.34f;
        lane.SetEnd(end);
        lane.Style(1f);
        return lane;
    }

    public static void Fan(Vector2 start, Vector2 direction, Color color, float reach, float spread, float duration)
    {
        if (!Transient()) return;
        Vector2 side = new Vector2(-direction.y, direction.x);
        var flare = Get(start, color, duration, .12f, .79f, 21, 11);
        flare.Point(0, Vector2.zero);
        for (int i = 0; i < 9; i++)
        {
            float angle = Mathf.Lerp(-spread, spread, i / 8f) * Mathf.Deg2Rad;
            flare.Point(i + 1, (direction * Mathf.Cos(angle) + side * Mathf.Sin(angle)) * reach);
        }
        flare.Point(10, Vector2.zero);
        flare.animateScale = true; flare.expansion = 1f;
    }

    public static void Bolt(Vector2 a, Vector2 b, Color color, float energy, int seed = 0)
    {
        if (!Transient()) return;
        CombatVfx.Lightning(b, color, energy);
        Vector2 segment = b - a;
        Vector2 normal = new Vector2(-segment.y, segment.x).normalized;
        int count = Mathf.Clamp(Mathf.CeilToInt(segment.magnitude * 2.2f) + 2, 4, 16);
        var line = Get(a, color, .16f + energy * .095f, .115f * energy, .88f, 22, count);
        line.Point(0, Vector2.zero); line.Point(count - 1, segment);
        for (int i = 1; i < count - 1; i++)
        {
            float t = i / (float)(count - 1);
            float zig = Mathf.Sin(i * 18.239f + a.x * 93.75f + Time.frameCount * .73f + seed * 5.3f);
            line.Point(i, segment * t + normal * (Mathf.Sin(t * Mathf.PI) * zig * .38f * energy));
        }
        if (energy >= 1.1f)
        {
            for (int fork = 0; fork < 2; fork++)
            {
                float start = .31f + fork * .26f;
                int joint = Mathf.Clamp(Mathf.RoundToInt(start * (count - 1)), 1, count - 2);
                Vector2 anchor = line.core.GetPosition(joint);
                Vector2 side = normal * (fork == 0 ? 1f : -.76f) * energy;
                var branch = Get(a + anchor, color, .12f + .02f * fork, .05f, .64f, 21, 5);
                branch.Point(0, Vector2.zero);
                branch.Point(1, segment * .035f + side * .29f);
                branch.Point(2, segment * .092f + side * .23f);
                branch.Point(3, segment * .125f + side * .48f);
                branch.Point(4, segment * .15f + side * .67f);
            }
        }
    }
}
