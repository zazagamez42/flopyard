using UnityEngine;

namespace Flopyard
{
    // Blood, fire, smoke, sparks and tracers, all from one fixed pool so big explosions cannot flood the phone.
    public class Fx : MonoBehaviour
    {
        const int Max = 460, MaxStains = 260;
        enum Kind { Blood, Fade, Shrink }
        struct Bit { public Kind kind; public Vector2 pos, vel; public float life, max, size, gravity, spin; public Color color; public bool stains; }

        readonly Bit[] bits = new Bit[Max];
        readonly SpriteRenderer[] views = new SpriteRenderer[Max];
        readonly SpriteRenderer[] stains = new SpriteRenderer[MaxStains];
        int cursor, stainCursor;
        Art art;
        public bool Gore = true;
        public float Shake;

        public void Init(Art a)
        {
            art = a;
            for (int i = 0; i < Max; i++) { views[i] = View("bit", 5000); views[i].enabled = false; }
            for (int i = 0; i < MaxStains; i++) { stains[i] = View("stain", -900); stains[i].enabled = false; }
        }

        SpriteRenderer View(string n, int order)
        {
            GameObject g = new GameObject(n); g.transform.SetParent(transform, false);
            SpriteRenderer r = g.AddComponent<SpriteRenderer>(); r.sprite = art.White; r.sortingOrder = order; return r;
        }

        void Add(Bit b, Sprite sprite, Vector2 scale, float angle)
        {
            int i = cursor; cursor = (cursor + 1) % Max;
            b.max = b.life; bits[i] = b;
            SpriteRenderer v = views[i]; v.enabled = true; v.sprite = sprite; v.color = b.color;
            v.transform.position = b.pos; v.transform.localScale = new Vector3(scale.x, scale.y, 1f); v.transform.rotation = Quaternion.Euler(0, 0, angle);
        }

        void Dot(Kind kind, Vector2 at, Vector2 vel, float life, float size, float gravity, Color c, bool glow, bool stainsFloor)
        {
            Bit b = new Bit { kind = kind, pos = at, vel = vel, life = life, size = size, gravity = gravity, color = c, stains = stainsFloor };
            Add(b, glow ? art.Glow : art.White, new Vector2(size, size), 0f);
        }

        public void Blood(Vector2 at, Vector2 push, Color c, int n, float speed)
        {
            if (!Gore) return;
            for (int i = 0; i < n; i++)
            {
                Vector2 v = Random.insideUnitCircle * speed + push + Vector2.up * 0.8f;
                Dot(Kind.Blood, at, v, 1.6f, Random.Range(0.025f, 0.065f), 16f, Color.Lerp(c, Color.black, Random.value * 0.3f), false, true);
            }
        }
        public void Fire(Vector2 at, float size) { Dot(Kind.Shrink, at + Random.insideUnitCircle * 0.08f, new Vector2(Random.Range(-0.25f, 0.25f), Random.Range(0.8f, 1.8f)), Random.Range(0.3f, 0.6f), size, 0f, Random.value < 0.5f ? new Color(0.96f, 0.55f, 0.2f, 0.85f) : new Color(1f, 0.85f, 0.4f, 0.85f), true, false); }
        public void FireAlong(Vector2 at, Vector2 vel) { Dot(Kind.Shrink, at, vel, Random.Range(0.3f, 0.5f), Random.Range(0.2f, 0.38f), -2f, Random.value < 0.5f ? new Color(0.96f, 0.5f, 0.18f, 0.85f) : new Color(1f, 0.85f, 0.4f, 0.85f), true, false); }
        public void Smoke(Vector2 at, float size) { Dot(Kind.Fade, at, new Vector2(Random.Range(-0.4f, 0.4f), Random.Range(0.4f, 1f)), Random.Range(0.8f, 1.6f), size, 0f, new Color(0.16f, 0.17f, 0.18f, 0.6f), true, false); }
        public void Dust(Vector2 at, float size) { Dot(Kind.Fade, at, new Vector2(Random.Range(-1f, 1f), Random.Range(0.1f, 0.8f)), Random.Range(0.3f, 0.7f), size, 0f, new Color(0.6f, 0.59f, 0.55f, 0.45f), true, false); }
        public void Spark(Vector2 at, float speed) { Dot(Kind.Shrink, at, Random.insideUnitCircle * speed, Random.Range(0.2f, 0.5f), 0.045f, 10f, new Color(1f, 0.9f, 0.5f), false, false); }

        // A thin streak for bullets, beams and lightning.
        public void Line(Vector2 a, Vector2 b, float width, Color c, float life)
        {
            Vector2 d = b - a;
            Bit q = new Bit { kind = Kind.Fade, pos = (a + b) / 2f, life = life, color = c };
            Add(q, art.White, new Vector2(d.magnitude, width), Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }

        public void Blast(Vector2 at, float radius)
        {
            float k = radius / 3.4f;
            Dot(Kind.Shrink, at, Vector2.zero, 0.14f, radius * 1.3f, 0f, new Color(1f, 0.95f, 0.8f, 0.9f), true, false);
            for (int i = 0; i < 16; i++) Dot(Kind.Shrink, at, Random.insideUnitCircle * 4.5f * k, Random.Range(0.25f, 0.55f), Random.Range(0.6f, 1.2f) * k, 0f, i % 3 == 0 ? new Color(1f, 0.9f, 0.55f, 0.95f) : new Color(0.95f, 0.45f, 0.15f, 0.9f), true, false);
            for (int i = 0; i < 12; i++) Spark(at, 10f);
            for (int i = 0; i < 9; i++) Smoke(at + Random.insideUnitCircle * 0.6f * k, Random.Range(0.6f, 1.1f) * k);
            Shake = Mathf.Min(1.2f, Shake + radius / 5.2f);
        }

        public void Stain(Vector2 at, Color c, float w, float h)
        {
            if (!Gore) return;
            SpriteRenderer s = stains[stainCursor]; stainCursor = (stainCursor + 1) % MaxStains;
            c.a = 0.75f; s.enabled = true; s.color = c; s.transform.position = at; s.transform.localScale = new Vector3(w, h, 1f);
        }
        public void Splatter(Vector2 at, Vector2 dir, Color c, int n)
        {
            for (int i = 0; i < n; i++) { Vector2 p = at + dir * Random.Range(0f, 0.9f) + Random.insideUnitCircle * 0.22f; if (p.y > 0.02f) { float s = Random.Range(0.02f, 0.08f); Stain(p, Color.Lerp(c, Color.black, 0.35f), s, s * Random.Range(1f, 2.6f)); } }
        }
        public void Wipe()
        {
            for (int i = 0; i < MaxStains; i++) stains[i].enabled = false;
            for (int i = 0; i < Max; i++) { views[i].enabled = false; bits[i].life = 0f; }
        }

        void Update()
        {
            float dt = Time.deltaTime; if (dt <= 0f) return;
            Shake = Mathf.Max(0f, Shake - dt * 2.2f);
            for (int i = 0; i < Max; i++)
            {
                if (!views[i].enabled) continue;
                Bit b = bits[i]; b.life -= dt;
                if (b.life <= 0f) { views[i].enabled = false; continue; }
                b.vel.y -= b.gravity * dt; b.pos += b.vel * dt;
                if (b.gravity > 0f && b.pos.y < 0.02f)
                {
                    if (b.stains) Stain(new Vector2(b.pos.x, Random.Range(-0.05f, 0.01f)), b.color, b.size * Random.Range(1.5f, 4f), 0.03f);
                    views[i].enabled = false; continue;
                }
                bits[i] = b;
                float u = b.life / b.max; Transform t = views[i].transform; t.position = b.pos;
                if (b.kind == Kind.Shrink) t.localScale = Vector3.one * (b.size * (0.35f + u * 0.65f));
                Color c = b.color; if (b.kind != Kind.Blood) c.a *= u; views[i].color = c;
            }
        }
    }
}
