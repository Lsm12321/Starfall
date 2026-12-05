using UnityEngine;
using UnityEngine.UI;

// Draw the short-lived intro in one canvas mesh, with a private seed so it cannot affect game rolls.
internal sealed class StarfallIntroGraphic : MaskableGraphic
{
    private static readonly Color Ice = new Color(.49f, .94f, 1f);
    private static readonly Color Cyan = new Color(.20f, .86f, .89f);
    private static readonly Color Amber = new Color(1f, .76f, .42f);
    private Vector3[] stars;
    private float elapsed;

    internal void Initialize(int particleQuality)
    {
        raycastTarget = false;
        var random = new System.Random(4621);
        stars = new Vector3[particleQuality == 0 ? 22 : particleQuality == 2 ? 78 : 56];
        for (int i = 0; i < stars.Length; i++)
        {
            float Next() => (float)random.NextDouble();
            stars[i] = new Vector3(Next() * 2f - 1f, Next() * 2f - 1f, Next());
        }
    }

    internal void Seek(float time)
    {
        elapsed = time;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect bounds = rectTransform.rect;
        if (bounds.width <= 0f || bounds.height <= 0f || stars == null) return;
        float scale = Mathf.Min(bounds.width / 1440f, bounds.height / 810f);
        Vector2 center = bounds.center;
        float rise = Ease(0f, .82f, elapsed);
        for (int i = 0; i < stars.Length; i++)
        {
            Vector3 star = stars[i];
            var p = center + new Vector2(star.x * bounds.width * .49f, star.y * bounds.height * .48f + elapsed * 3f * scale);
            float alpha = rise * (.14f + .30f * star.z) * (.8f + .2f * Mathf.Cos(elapsed * 1.7f + i));
            Diamond(mesh, p, (1.0f + 1.8f * star.z) * scale, WithAlpha(i % 11 == 0 ? Amber : Ice, alpha));
        }

        // Broken rings frame the title, leaving negative space along the centerline.
        float write = Ease(.10f, 1.50f, elapsed);
        float orbitDrift = Mathf.Lerp(.18f, 0f, write);
        Arc(mesh, center, scale, 535f, 222f, 10f + orbitDrift * 55f, 149f * write, 1.35f, .46f * rise, Ice);
        Arc(mesh, center, scale, 535f, 222f, 197f + orbitDrift * 55f, 139f * write, 1.35f, .46f * rise, Cyan);
        Arc(mesh, center, scale, 570f, 239f, 41f, 84f * write, .95f, .24f * rise, Cyan);
        Arc(mesh, center, scale, 570f, 239f, 221f, 81f * write, .95f, .22f * rise, Ice);
        Arc(mesh, center, scale, 506f, 198f, 52f, 42f * write, 1.9f, .66f * rise, Cyan);
        Arc(mesh, center, scale, 506f, 198f, 239f, 45f * write, 1.9f, .64f * rise, Amber);
        if (write > .5f)
        {
            float lockAlpha = Ease(1.13f, 1.60f, elapsed);
            Diamond(mesh, center + OrbitPoint(535f, 222f, 160f) * scale, 5f * scale, WithAlpha(Ice, .75f * lockAlpha));
            Diamond(mesh, center + OrbitPoint(535f, 222f, 337f) * scale, 5f * scale, WithAlpha(Amber, .82f * lockAlpha));
        }

        float trail = Ease(.23f, 1.39f, elapsed);
        float burn = Ease(.21f, .51f, elapsed) * (1f - Ease(1.12f, 1.71f, elapsed));
        if (burn <= 0f) return;
        var head = center + MeteorPoint(trail) * scale;
        var glow = WithAlpha(Cyan, burn * .18f);
        for (int i = 0; i < 21; i++)
        {
            float from = i / 21f, to = (i + 1) / 21f;
            Vector2 a = center + MeteorPoint(trail - .31f * from) * scale;
            Vector2 b = center + MeteorPoint(trail - .31f * to) * scale;
            float fade = 1f - from;
            Line(mesh, a, b, (1f + 7f * fade) * scale, WithAlpha(Cyan, burn * fade * .17f));
            Line(mesh, a, b, (1f + 2.0f * fade) * scale, WithAlpha(Ice, burn * fade * .88f));
        }
        Diamond(mesh, head, 18f * scale, glow);
        Diamond(mesh, head, 7f * scale, WithAlpha(Ice, burn));
        Diamond(mesh, head, 3f * scale, WithAlpha(Color.white, burn));
    }

    private static void Arc(VertexHelper mesh, Vector2 center, float scale, float width, float height,
        float start, float sweep, float thickness, float alpha, Color tint)
    {
        if (sweep < .2f || alpha <= .01f) return;
        int count = Mathf.CeilToInt(sweep / 3.6f);
        float core = thickness * .43f * scale;
        float fringe = core + .9f;
        for (int i = 0; i <= count; i++)
        {
            float fraction = i / (float)count;
            float angle = start + sweep * fraction;
            Vector2 p = center + OrbitPoint(width, height, angle) * scale;
            Vector2 tangent = OrbitPoint(width, height, angle + 1f) - OrbitPoint(width, height, angle - 1f);
            Vector2 normal = new Vector2(-tangent.y, tangent.x).normalized;
            float edge = Mathf.Min(1f, .22f + 4f * Mathf.Min(fraction, 1f - fraction));
            Color32 inside = WithAlpha(tint, alpha * edge);
            Color32 outside = WithAlpha(tint, 0f);
            int index = mesh.currentVertCount;
            mesh.AddVert(p - normal * fringe, outside, Vector2.zero);
            mesh.AddVert(p - normal * core, inside, Vector2.zero);
            mesh.AddVert(p + normal * core, inside, Vector2.zero);
            mesh.AddVert(p + normal * fringe, outside, Vector2.zero);
            if (i == 0) continue;
            // Share the edge of each span and feather the outline to avoid gaps at subpixel widths.
            for (int j = index; j < index + 3; j++)
            {
                mesh.AddTriangle(j - 4, j - 3, j + 1);
                mesh.AddTriangle(j - 4, j + 1, j);
            }
        }
    }

    private static Vector2 OrbitPoint(float width, float height, float degrees)
    {
        float angle = degrees * Mathf.Deg2Rad;
        float x = Mathf.Cos(angle) * width, y = Mathf.Sin(angle) * height;
        return new Vector2(.986f * x - .165f * y, .165f * x + .986f * y);
    }

    private static Vector2 MeteorPoint(float t) => new Vector2(Mathf.LerpUnclamped(739f, -506f, t),
        Mathf.LerpUnclamped(366f, -240f, t) + 60f * t * (1f - t));

    private static float Ease(float from, float to, float time) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, time));
    private static Color WithAlpha(Color tint, float alpha) => new Color(tint.r, tint.g, tint.b, alpha);

    private static void Diamond(VertexHelper mesh, Vector2 point, float radius, Color tint) => Quad(mesh,
        point + Vector2.up * radius, point + Vector2.right * radius, point + Vector2.down * radius, point + Vector2.left * radius, tint);

    private static void Line(VertexHelper mesh, Vector2 from, Vector2 to, float width, Color tint)
    {
        Vector2 delta = to - from;
        Vector2 n = new Vector2(-delta.y, delta.x).normalized * (width * .5f);
        Quad(mesh, from + n, to + n, to - n, from - n, tint);
    }

    private static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 tint)
    {
        int index = mesh.currentVertCount;
        mesh.AddVert(a, tint, Vector2.zero);
        mesh.AddVert(b, tint, Vector2.zero);
        mesh.AddVert(c, tint, Vector2.zero);
        mesh.AddVert(d, tint, Vector2.zero);
        mesh.AddTriangle(index, index + 1, index + 2);
        mesh.AddTriangle(index, index + 2, index + 3);
    }
}
