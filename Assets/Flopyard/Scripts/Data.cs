using System;
using System.Collections.Generic;
using UnityEngine;

namespace Flopyard
{
    // The web version measures in units with y pointing down: 50 units are 1 metre.
    public static class Units
    {
        public const float PerMetre = 50f;
        public static float M(float units) { return units / PerMetre; }
    }

    [Serializable] public class SpriteRow { public string n; public int x, y, w, h; public float px, py; }
    [Serializable] public class CharacterRow { public string id, name, fluid; public float s, hs, hp, armor; public bool flam; }
    [Serializable]
    public class ItemRow
    {
        public string id, tab, name, mat, shell, beam;
        public bool round, flam, fragile, weapon, blade, blunt, stick, gun, auto, big, flame;
        public float w, h, mass, bounce, hp, hang, gripX, gripY, sharp, spread, push, dmg, kick, rate, speed, R, V, D, fuse;
        public int n, pierce;
        public bool IsBlock { get { return !string.IsNullOrEmpty(mat); } }
    }
    [Serializable] public class PlacedRow { public string id; public float x, y; }
    [Serializable] public class MapRow { public string id, name; public PlacedRow[] items; }
    [Serializable] public class DataFile { public SpriteRow[] sprites; public CharacterRow[] characters; public ItemRow[] items; public MapRow[] maps; }

    // Loads the pixel atlas and the numbers exported from the web version.
    public class Art
    {
        public readonly DataFile Data;
        public readonly Texture2D Atlas, Hall;
        public readonly Sprite White, Glow;
        public readonly Dictionary<string, CharacterRow> Characters = new Dictionary<string, CharacterRow>();
        public readonly Dictionary<string, ItemRow> Items = new Dictionary<string, ItemRow>();
        readonly Dictionary<string, SpriteRow> rows = new Dictionary<string, SpriteRow>();
        readonly Dictionary<string, Sprite> made = new Dictionary<string, Sprite>();

        public Art()
        {
            TextAsset json = Resources.Load<TextAsset>("Flopyard/data");
            if (json == null) throw new InvalidOperationException("Assets/Flopyard/Resources/Flopyard/data.json is missing.");
            Data = JsonUtility.FromJson<DataFile>(json.text);
            Atlas = Picture("Flopyard/atlas");
            Hall = Picture("Flopyard/hall");
            foreach (SpriteRow r in Data.sprites) rows[r.n] = r;
            foreach (CharacterRow c in Data.characters) Characters[c.id] = c;
            foreach (ItemRow i in Data.items) Items[i.id] = i;

            Texture2D white = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            Color32[] px = new Color32[16];
            for (int i = 0; i < 16; i++) px[i] = new Color32(255, 255, 255, 255);
            white.SetPixels32(px); white.Apply();
            White = Sprite.Create(white, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);

            // A chunky round blob for fire, smoke and dust.
            const int G = 16;
            Texture2D glow = new Texture2D(G, G, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            Color32[] gp = new Color32[G * G];
            for (int y = 0; y < G; y++)
                for (int x = 0; x < G; x++)
                {
                    float d = Mathf.Sqrt((x - 7.5f) * (x - 7.5f) + (y - 7.5f) * (y - 7.5f)) / 7.5f;
                    float a = d > 1f ? 0f : d > 0.75f ? 0.35f : d > 0.45f ? 0.7f : 1f;
                    gp[y * G + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            glow.SetPixels32(gp); glow.Apply();
            Glow = Sprite.Create(glow, new Rect(0, 0, G, G), new Vector2(0.5f, 0.5f), G);
        }

        static Texture2D Picture(string path)
        {
            TextAsset raw = Resources.Load<TextAsset>(path);
            if (raw == null) throw new InvalidOperationException("Missing picture: Assets/Flopyard/Resources/" + path + ".bytes");
            Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(t, raw.bytes)) throw new InvalidOperationException("Could not read picture: " + path);
            t.filterMode = FilterMode.Point; t.wrapMode = TextureWrapMode.Clamp;
            return t;
        }

        public bool Has(string name) { return rows.ContainsKey(name); }

        public Sprite Get(string name)
        {
            Sprite s;
            if (made.TryGetValue(name, out s)) return s;
            SpriteRow r;
            if (!rows.TryGetValue(name, out r)) { Debug.LogWarning("Flopyard: no sprite called " + name); return White; }
            s = Sprite.Create(Atlas, new Rect(r.x, r.y, r.w, r.h), new Vector2(r.px / r.w, r.py / r.h), Units.PerMetre, 0, SpriteMeshType.FullRect);
            made[name] = s;
            return s;
        }

        // One tile of a picture, used as a broken-off piece.
        public Sprite Piece(string name, int cols, int rowsN, int i, int j)
        {
            string key = name + "#" + cols + "x" + rowsN + ":" + i + "," + j;
            Sprite s;
            if (made.TryGetValue(key, out s)) return s;
            SpriteRow r;
            if (!rows.TryGetValue(name, out r)) return White;
            float w = (float)r.w / cols, h = (float)r.h / rowsN;
            s = Sprite.Create(Atlas, new Rect(r.x + i * w, r.y + j * h, w, h), new Vector2(0.5f, 0.5f), Units.PerMetre, 0, SpriteMeshType.FullRect);
            made[key] = s;
            return s;
        }

        // Draws a sprite inside a box in the user interface.
        public void DrawIcon(Rect box, string name)
        {
            SpriteRow r;
            if (!rows.TryGetValue(name, out r)) return;
            float k = Mathf.Min(box.width / r.w, box.height / r.h, 2f), w = r.w * k, h = r.h * k;
            Rect uv = new Rect((float)r.x / Atlas.width, (float)r.y / Atlas.height, (float)r.w / Atlas.width, (float)r.h / Atlas.height);
            GUI.DrawTextureWithTexCoords(new Rect(box.center.x - w / 2f, box.center.y - h / 2f, w, h), Atlas, uv);
        }

        public static Color Hex(string hex, Color fallback)
        {
            Color c;
            return !string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out c) ? c : fallback;
        }
    }

    // Rigidbody2D.velocity was renamed in Unity 6.
    public static class Compat
    {
        public static Vector2 Vel(this Rigidbody2D rb)
        {
#if UNITY_6000_0_OR_NEWER
            return rb.linearVelocity;
#else
            return rb.velocity;
#endif
        }
        public static void SetVel(this Rigidbody2D rb, Vector2 v)
        {
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = v;
#else
            rb.velocity = v;
#endif
        }
        public static void SetDrag(this Rigidbody2D rb, float linear, float angular)
        {
#if UNITY_6000_0_OR_NEWER
            rb.linearDamping = linear; rb.angularDamping = angular;
#else
            rb.drag = linear; rb.angularDrag = angular;
#endif
        }
        public static void AddVel(this Rigidbody2D rb, Vector2 dv)
        {
            if (rb.bodyType == RigidbodyType2D.Dynamic) rb.AddForce(dv * rb.mass, ForceMode2D.Impulse);
        }
    }
}
