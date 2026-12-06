using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// All accents share an atlas and two dynamic meshes. Core silhouettes and exact hit-area
// edges are drawn separately so dust and glows can yield under load without losing cues.
[DefaultExecutionOrder(1000)]
internal sealed class CombatVfx : MonoBehaviour
{
    internal enum Mask { Halo, Spark, Ring, Glint, Reticle, Plasma, Flame, Crescent, Arc, Frost, Sliver, Seal, Crystal, Cinder, Prism, Ticks }
    private const int Capacity = 1152;
    private const int ReservedCues = 160;
    private static CombatVfx instance;
    private readonly List<Particle> particles = new List<Particle>(Capacity);
    private readonly List<Particle> overlays = new List<Particle>(192);
    private Material material;
    private Layer floor, foreground;
    private Camera view;
    private uint noise = 0x943afe3d;
    private int frame = -1, impactCount;
#if DEVELOPMENT_BUILD || UNITY_EDITOR
    internal static int ParticleCount => instance == null ? 0 : instance.particles.Count;
    internal static int ParticleLimit => Capacity;
#endif

    private struct Particle
    {
        internal Vector2 Position, Velocity, Size;
        internal Color Tint;
        internal float Age, Life, Rotation, Spin, EndScale;
        internal Mask Shape;
        internal bool Floor, Cue;
    }

    private sealed class Layer
    {
        private readonly Mesh mesh;
        private readonly MeshRenderer renderer;
        private readonly List<Vector3> vertices = new List<Vector3>(Capacity * 4);
        private readonly List<Vector2> uvs = new List<Vector2>(Capacity * 4);
        private readonly List<Color32> colors = new List<Color32>(Capacity * 4);
        private readonly List<int> indices = new List<int>(Capacity * 6);

        internal Layer(Transform parent, Material material, string name, int sortingOrder)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = sortingOrder;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        internal void Add(Vector2 center, Vector2 size, float radians, Mask mask, Color color)
        {
            float sin = Mathf.Sin(radians), cos = Mathf.Cos(radians);
            Vector2 x = new Vector2(cos, sin) * (size.x * .5f);
            Vector2 y = new Vector2(-sin, cos) * (size.y * .5f);
            int first = vertices.Count;
            vertices.Add(center - x - y);
            vertices.Add(center + x - y);
            vertices.Add(center + x + y);
            vertices.Add(center - x + y);
            Color32 packed = color;
            for (int i = 0; i < 4; i++) colors.Add(packed);
            const float cell = .25f, inset = .0015f;
            float u = ((int)mask % 4) * cell + inset;
            float v = (3 - (int)mask / 4) * cell + inset;
            float span = cell - inset * 2;
            uvs.Add(new Vector2(u, v));
            uvs.Add(new Vector2(u + span, v));
            uvs.Add(new Vector2(u + span, v + span));
            uvs.Add(new Vector2(u, v + span));
            indices.Add(first);
            indices.Add(first + 1);
            indices.Add(first + 2);
            indices.Add(first);
            indices.Add(first + 2);
            indices.Add(first + 3);
        }

        internal void Submit()
        {
            renderer.enabled = vertices.Count != 0;
            if (!renderer.enabled) return;
            mesh.Clear(false);
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0, false);
            // Individual quads are already culled against the world camera.
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(256, 256, 2));
            vertices.Clear();
            uvs.Clear();
            colors.Clear();
            indices.Clear();
        }

        internal void Release() => Destroy(mesh);
    }

    private static CombatVfx Get()
    {
        if (instance != null) return instance;
        var shader = Resources.Load<Shader>("CombatVfx/Energy");
        var atlas = Resources.Load<Texture2D>("CombatVfx/EnergyMasks");
        if (shader == null || !shader.isSupported || atlas == null) return null;
        instance = new GameObject("Signature VFX batches").AddComponent<CombatVfx>();
        instance.material = new Material(shader) { mainTexture = atlas };
        instance.floor = new Layer(instance.transform, instance.material, "Ground glow", 3);
        instance.foreground = new Layer(instance.transform, instance.material, "Energy particles", 19);
        instance.view = Camera.main;
        return instance;
    }

    internal static void ResetRun()
    {
        if (instance == null) return;
        instance.particles.Clear();
        instance.overlays.Clear();
        instance.floor.Submit();
        instance.foreground.Submit();
    }

    private void OnDestroy()
    {
        floor?.Release();
        foreground?.Release();
        Destroy(material);
        if (instance == this) instance = null;
    }

    private float Sample()
    {
        noise ^= noise << 13;
        noise ^= noise >> 17;
        noise ^= noise << 5;
        return (noise & 0xffff) / 65535f;
    }

    private bool Visible(Vector2 position, Vector2 size)
    {
        if (view == null || !view.orthographic) return true;
        Vector2 center = view.transform.position;
        float margin = Mathf.Max(size.x, size.y) * .72f + .4f;
        return Mathf.Abs(position.x - center.x) <= view.orthographicSize * view.aspect + margin &&
               Mathf.Abs(position.y - center.y) <= view.orthographicSize + margin;
    }

    private void Spawn(Vector2 position, Vector2 size, Color tint, Mask mask, float life,
        float opacity, float endScale, float rotation = 0, float spin = 0, bool ground = false,
        bool cue = false, Vector2 velocity = default)
    {
        if (particles.Count >= Capacity || (!cue && particles.Count >= Capacity - ReservedCues) || !Visible(position, size)) return;
        tint.a = opacity;
        particles.Add(new Particle { Position = position, Velocity = velocity, Size = size, Tint = tint, Shape = mask,
            Life = life, Rotation = rotation, Spin = spin, EndScale = endScale, Floor = ground, Cue = cue });
    }

    internal static void Overlay(Vector2 position, Vector2 size, Color tint, Mask mask, float radians, bool ground = true)
    {
        var fx = Get();
        if (fx == null || fx.overlays.Count >= 192 || !fx.Visible(position, size)) return;
        fx.overlays.Add(new Particle { Position = position, Size = size, Tint = tint, Shape = mask, Rotation = radians, Floor = ground });
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        for (int i = particles.Count - 1; i >= 0; --i)
        {
            Particle p = particles[i];
            float t = Mathf.Clamp01(p.Age / p.Life);
            if (t >= 1)
            {
                int last = particles.Count - 1;
                particles[i] = particles[last];
                particles.RemoveAt(last);
                continue;
            }
            float ease = t * (2f - t);
            float fade = (1f - t) * (1f - t * .62f);
            Vector2 size = p.Size * Mathf.LerpUnclamped(1f, p.EndScale, ease);
            Vector2 position = p.Position + p.Velocity * (ease * p.Life * .6f);
            Color tint = p.Tint;
            tint.a *= fade * (p.Cue ? Mathf.Lerp(.76f, 1f, Mathf.Min(1, t * 10f)) : 1f);
            if (Visible(position, size)) (p.Floor ? floor : foreground).Add(position, size, p.Rotation + p.Spin * p.Age, p.Shape, tint);
            p.Age += dt;
            particles[i] = p;
        }
        foreach (Particle p in overlays)
            (p.Floor ? floor : foreground).Add(p.Position, p.Size, p.Rotation, p.Shape, p.Tint);
        overlays.Clear();
        floor.Submit();
        foreground.Submit();
    }

    private static float Angle(Vector2 direction) => Mathf.Atan2(direction.y, direction.x);
    private static Color Hot(Color color) => Color.Lerp(color, Color.white, .59f);

    private void Spray(Vector2 center, Vector2 direction, float spread, Color color, int count,
        float speed, float seconds, Mask shape, float scale = 1)
    {
        if (Application.isMobilePlatform) count = (count * 3 + 3) / 4;
        float bias = Angle(direction);
        for (int i = 0; i < count; i++)
        {
            float theta = bias + (Sample() * 2 - 1) * spread;
            Vector2 axis = new Vector2(Mathf.Cos(theta), Mathf.Sin(theta));
            float length = Mathf.Lerp(.22f, .74f, Sample()) * scale;
            Spawn(center + axis * .09f, new Vector2(length, length * (shape == Mask.Spark ? .32f : .71f)),
                i % 3 == 0 ? Hot(color) : color, shape, seconds * Mathf.Lerp(.65f, 1.4f, Sample()), .62f,
                shape == Mask.Spark ? .35f : .56f, theta, shape == Mask.Spark ? 0 : (Sample() - .5f) * 9,
                velocity: axis * (speed * Mathf.Lerp(.45f, 1.15f, Sample())));
        }
    }

    internal static void Cast(int weapon, Vector2 at, Vector2 direction, Color tint)
    {
        var fx = Get();
        if (fx == null) return;
        float theta = Angle(direction);
        Color hot = Hot(tint);
        switch (weapon)
        {
            case 0:
                fx.Spawn(at, Vector2.one * 2.2f, hot, Mask.Glint, .30f, .9f, 1.6f, theta, cue: true);
                fx.Spawn(at, Vector2.one * 3.7f, tint, Mask.Reticle, .64f, .78f, 1.95f, theta, -2.6f, true, true);
                fx.Spawn(at, Vector2.one * 1.75f, hot, Mask.Ring, .39f, .59f, 3.2f, theta, ground: true, cue: true);
                fx.Spawn(at, Vector2.one * 3.4f, tint, Mask.Ticks, .52f, .6f, 1.8f, -.1f, 1.8f, true, true);
                fx.Spray(at, direction, Mathf.PI, tint, 24, 9, .46f, Mask.Sliver);
                break;
            case 1:
                Color ember = Color.Lerp(tint, new Color(1f, .27f, .05f), .53f);
                fx.Spawn(at + direction * 1.55f, new Vector2(4.5f, 2.25f), ember, Mask.Flame, .39f, .79f, 1.4f, theta, cue: true);
                fx.Spawn(at + direction * .31f, new Vector2(2.45f, 1.3f), hot, Mask.Glint, .24f, .9f, 1.55f, theta, cue: true);
                fx.Spawn(at - direction * .45f, Vector2.one * 3.2f, tint, Mask.Plasma, .59f, .38f, 1.9f, theta, 2, true, true);
                fx.Spray(at, direction, .48f, tint, 30, 15, .42f, Mask.Spark, 1.5f);
                break;
            case 2:
                fx.Spawn(at, Vector2.one * 4.3f, hot, Mask.Crescent, .53f, .84f, 2.5f, theta, -6, true, true);
                fx.Spawn(at, Vector2.one * 3.8f, tint, Mask.Crescent, .69f, .64f, 2.75f, theta + .86f, 4.8f, false, true);
                fx.Spawn(at, Vector2.one * 1.4f, tint, Mask.Seal, .64f, .72f, 2.2f, theta, 4, true, true);
                fx.Spray(at, direction, Mathf.PI, tint, 22, 11, .39f, Mask.Sliver, 1.2f);
                break;
            case 3:
                fx.Spawn(at, Vector2.one * 5f, tint, Mask.Arc, .74f, .92f, 3.4f, theta, 2.4f, true, true);
                fx.Spawn(at, Vector2.one * 7f, tint, Mask.Reticle, .71f, .65f, 2.5f, theta, -.45f, true, true);
                fx.Spawn(at, Vector2.one * 3.2f, hot, Mask.Prism, .25f, .75f, 1.5f, theta, cue: true);
                fx.Spray(at, direction, Mathf.PI, tint, 30, 13, .53f, Mask.Spark);
                break;
            case 4:
                fx.Spawn(at, Vector2.one * 5.8f, tint, Mask.Frost, .78f, .86f, 1.92f, 0, ground: true, cue: true);
                fx.Spawn(at, Vector2.one * 7f, new Color(.24f, .52f, .95f), Mask.Plasma, .74f, .49f, 1.5f, 0, ground: true, cue: true);
                fx.Spawn(at, Vector2.one * 4.2f, hot, Mask.Ticks, .59f, .68f, 2.16f, .12f, -.72f, true, true);
                fx.Spawn(at, Vector2.one * 3.5f, tint, Mask.Crystal, .44f, .46f, 1.5f, Mathf.PI * .5f, cue: true);
                fx.Spray(at, direction, Mathf.PI, tint, 30, 10, .64f, Mask.Crystal, 1.2f);
                break;
        }
    }

    internal static void Bloom(Vector2 at, Color tint, float diameter, float time, int count, bool angular)
    {
        var fx = Get();
        if (fx == null) return;
        bool cue = diameter >= 4.5f;
        fx.Spawn(at, Vector2.one * (diameter * .55f), tint, angular ? Mask.Reticle : Mask.Plasma, time * 1.22f, .5f, 2.55f,
            fx.Sample() * 6.28f, angular ? 2.25f : -.75f, true, cue);
        fx.Spawn(at, Vector2.one * Mathf.Min(diameter * .72f, 3.6f), Hot(tint), Mask.Glint, time * .52f, .6f, 1.55f,
            fx.Sample() * Mathf.PI, cue: cue);
        fx.Spray(at, Vector2.right, Mathf.PI, tint, Mathf.Min(24, count + 3), diameter * 2.5f, time, angular ? Mask.Sliver : Mask.Spark);
    }

    internal static void ShotTrail(int weapon, Vector2 from, Vector2 to, Color tint, bool charged)
    {
        var fx = Get();
        if (fx == null) return;
        Vector2 travel = to - from;
        float length = travel.magnitude;
        if (length < .012f || length > 5f) return;
        Mask mask = weapon == 1 ? Mask.Flame : weapon == 4 ? Mask.Crystal : weapon == 2 ? Mask.Sliver : Mask.Spark;
        float width = weapon == 1 ? .34f : weapon == 4 ? .28f : .24f;
        if (charged) width *= 1.42f;
        bool shortTrail = weapon == 0 || weapon == 1;
        float trailLength = (length * 1.87f + .24f) * (shortTrail ? .72f : 1f);
        float duration = weapon == 4 ? .19f : shortTrail ? .088f : .13f;
        fx.Spawn((from + to) * .5f - travel * .12f, new Vector2(trailLength, width), tint,
            mask, duration, charged ? .64f : .43f, .65f, Angle(travel));
    }

    internal static void ShotHead(int weapon, Vector2 at, Vector2 direction, Color tint, float scale, bool charged)
    {
        Mask mask = weapon == 4 ? Mask.Crystal : weapon == 1 ? Mask.Flame : Mask.Spark;
        float width = (charged ? .48f : .34f) * scale;
        tint.a = charged ? .76f : .61f;
        Overlay(at, new Vector2(scale * 1.36f, width), tint, mask, Angle(direction), false);
    }

    internal static void Impact(int weapon, Vector2 at, Vector2 direction, Color tint, bool heavy)
    {
        var fx = Get();
        if (fx == null || !fx.Visible(at, Vector2.one * 2f)) return;
        if (fx.frame != Time.frameCount) { fx.frame = Time.frameCount; fx.impactCount = 0; }
        if (!heavy && fx.impactCount++ >= (Application.isMobilePlatform ? 18 : 30)) return;
        float size = heavy ? 1.35f : .84f;
        Mask mask = weapon == 4 ? Mask.Crystal : weapon == 2 ? Mask.Crescent : weapon == 1 ? Mask.Flame : Mask.Glint;
        fx.Spawn(at, Vector2.one * size, Hot(tint), mask, .18f, .74f, 1.48f, Angle(direction), weapon == 2 ? -5 : 0, cue: heavy);
        fx.Spray(at, direction, .95f, tint, heavy ? 8 : 4, heavy ? 7 : 4.6f, .24f,
            weapon == 4 ? Mask.Crystal : Mask.Spark);
    }

    internal static void Dispel(Vector2 at, Vector2 direction, Color tint)
    {
        var fx = Get();
        if (fx == null) return;
        fx.Spawn(at, Vector2.one * .84f, Hot(tint), Mask.Prism, .23f, .61f, 1.7f, Angle(direction), 5.4f);
        fx.Spray(at, direction, .75f, tint, 3, 3.8f, .23f, Mask.Sliver);
    }

    internal static void Lightning(Vector2 at, Color tint, float energy)
    {
        var fx = Get();
        if (fx == null) return;
        fx.Spawn(at, Vector2.one * (.98f * energy), Hot(tint), Mask.Arc, .22f, .78f, 1.6f,
            fx.Sample() * 6.28f, 6.1f, cue: energy > 1.45f);
        fx.Spray(at, Vector2.up, 2.65f, tint, energy > 1.45f ? 7 : 4, 5.5f * energy, .25f, Mask.Spark);
    }
}
