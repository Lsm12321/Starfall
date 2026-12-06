using System.Collections.Generic;
using UnityEngine;

public partial class GameBootstrap
{
    private readonly Dictionary<int, Sprite> affixInsignias = new Dictionary<int, Sprite>();

    private Sprite SignatureInsignia(int id)
    {
        if (affixInsignias.TryGetValue(id, out Sprite sprite)) return sprite;
        const int size = 80;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Affix " + id, filterMode = FilterMode.Bilinear };
        Vector2[] symbol = AffixSymbol(id);
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            Vector2 at = new Vector2((x + .5f) / size * 2 - 1, (y + .5f) / size * 2 - 1);
            float distance = 3;
            for (int i = 0; i < symbol.Length; i += 2)
                distance = Mathf.Min(distance, Projectile.SegmentDistance(at, symbol[i], symbol[i+1]));
            float stroke = 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.033f, .072f, distance));
            float glow = Mathf.Clamp01(1 - distance * 4.6f) * .26f;
            float rim = Mathf.Max(Mathf.Abs(at.y), Mathf.Abs(at.x) * .866f + Mathf.Abs(at.y) * .5f);
            float border = (1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.008f, .04f, Mathf.Abs(rim - .87f)))) * .48f;
            pixels[y * size + x] = (Color32)new Color(1f, 1f, 1f, Mathf.Clamp01(stroke + glow + border));
        }
        texture.SetPixels32(pixels); texture.Apply(false, true);
        sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), size);
        affixInsignias.Add(id, sprite);
        return sprite;
    }

    private static Vector2[] AffixSymbol(int id)
    {
        var lines = new List<Vector2>();
        void Stroke(params float[] path)
        {
            for (int i = 0; i + 3 < path.Length; i += 2)
            { lines.Add(new Vector2(path[i], path[i+1])); lines.Add(new Vector2(path[i+2], path[i+3])); }
        }
        float z = .53f;
        switch (id)
        {
            case 1: case 5: case 12:
                Stroke(-z,0,z,0); Stroke(0,-z,0,z);
                if (id == 1 || id == 12) Stroke(-.39f,-.39f,0,-.59f,.39f,-.39f);
                if (id == 12) Stroke(-.59f,.33f,-.46f,.54f,.46f,.54f,.59f,.33f);
                break;
            case 2: Stroke(-.48f,.47f,.48f,.47f,-.25f,-.45f,.35f,-.45f,-.48f,.47f); break;
            case 3: case 16:
                Stroke(0,.60f,.53f,.35f,.41f,-.24f,0,-.59f,-.41f,-.24f,-.53f,.35f,0,.60f);
                if (id == 16) Stroke(-.37f,.15f,.37f,.15f);
                break;
            case 6:
                Stroke(-.62f,.40f,.10f,-.32f,.61f,.20f,.61f,-.15f);
                Stroke(.61f,.20f,.29f,.20f);
                break;
            case 7:
                Stroke(-z,0,z,0); Stroke(0,-z,0,z); Stroke(-.42f,-.42f,.42f,.42f); Stroke(-.42f,.42f,.42f,-.42f);
                break;
            case 8: case 19:
                Stroke(-.60f,-.26f,-.09f,.50f,.37f,-.38f,-.60f,-.26f); Stroke(.18f,.53f,.60f,-.23f);
                break;
            case 9: case 10: case 15:
                Stroke(0,.61f,.61f,0,0,-.61f,-.61f,0,0,.61f); Stroke(-.22f,0,0,.22f,.22f,0,0,-.22f,-.22f,0);
                if (id == 15) Stroke(-.67f,-.53f,-.48f,-.35f);
                break;
            case 11: case 17:
                Stroke(-.54f,.45f,-.10f,0,-.54f,-.45f); Stroke(-.03f,.45f,.41f,0,-.03f,-.45f);
                if (id == 17) Stroke(.29f,.45f,.67f,0,.29f,-.45f);
                break;
            case 18:
                Stroke(-.54f,-.37f,.53f,.37f,.25f,.40f); Stroke(.53f,.37f,.44f,.09f);
                Stroke(-.32f,-.54f,.39f,-.05f); Stroke(-.48f,-.08f,.22f,.41f);
                break;
            default:
                Stroke(-.19f,.60f,-.44f,-.01f,.10f,.07f,-.09f,-.58f,.51f,.23f,.00f,.12f,.24f,.60f);
                break;
        }
        return lines.ToArray();
    }
}
