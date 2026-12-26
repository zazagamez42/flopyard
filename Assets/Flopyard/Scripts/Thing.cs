using System.Collections.Generic;
using UnityEngine;

namespace Flopyard
{
    // Objects, explosives, weapons and building blocks.
    public class Thing : Phys
    {
        public ItemRow Row;
        public SpriteRenderer View;
        public Collider2D Shape;
        public Weapon Weapon;
        public float Hp, MaxHp;
        public float Fuse = -1f;
        public bool Touchy;       // goes off on the first hard touch, like a rocket
        public bool Standing;     // a building block that has not come loose yet
        public bool Pinned;
        bool dead; float armT, beepT;

        public bool Explodes { get { return Row.R > 0f; } }
        public override float Extent { get { return Units.M(Mathf.Max(Row.w, Row.h)) * 0.5f; } }
        public Rect Box { get { Vector2 p = transform.position; float w = Units.M(Row.w), h = Units.M(Row.h); return new Rect(p.x - w / 2f, p.y - h / 2f, w, h); } }

        public void Init(ItemRow row)
        {
            Row = row; Flammable = row.flam || row.R > 0f;
            MaxHp = Hp = row.IsBlock ? row.hp : row.R > 0f ? 25f : row.fragile ? 6f : row.id == "crate" || row.id == "box" || row.id == "plank" ? 60f : 0f;
            armT = 1f;
        }

        void Update()
        {
            float dt = Time.deltaTime; if (dt <= 0f || dead) return;
            if (armT > 0f) armT -= dt;
            Burn(dt); if (dead) return;
            if (Fuse >= 0f)
            {
                Fuse -= dt; beepT -= dt;
                if (Row.id == "dynamite") Yard.Fx.Spark(Middle + Vector2.up * 0.2f, 2f);
                if (!Touchy && beepT <= 0f) { beepT = Mathf.Clamp(Fuse * 0.25f, 0.08f, 0.5f); Yard.Sound.Play("beep", 0.4f); }
                if (Fuse < 0f) Detonate();
            }
            if (Row.id == "missile" && Rb.Vel().sqrMagnitude > 4f) Yard.Fx.Smoke((Vector2)transform.position - (Vector2)transform.right * 0.4f, 0.25f);
            if (transform.position.y < -20f || Mathf.Abs(transform.position.x) > 80f) Yard.Remove(this);
        }

        // The red button for explosives.
        public void SetOff()
        {
            if (Row.fuse > 0f) { if (Fuse < 0f) Fuse = Row.fuse; } else Fuse = 0.02f;
        }

        public void Detonate()
        {
            if (dead) return;
            dead = true; Vector2 at = Middle;
            if (Row.id == "molotov") { Yard.Sound.Play("glass"); Yard.FireBurst(at, 1.3f); }
            else Yard.Explode(at, Units.M(Row.R), Row.V, Row.D);
            Yard.Remove(this);
        }

        public override void Hurt(float amount, Harm how, Vector2 at, Vector2 dir)
        {
            if (dead || MaxHp <= 0f || amount <= 0f) return;
            Hp -= amount;
            if (Row.IsBlock && how != Harm.Burn && amount > 5f) Yard.Fx.Dust(at, 0.25f);
            if (Hp > 0f) { if (Flammable && how == Harm.Burn) View.color = Color.Lerp(new Color(0.35f, 0.3f, 0.28f), Color.white, Hp / MaxHp); return; }
            if (Explodes) { if (Fuse < 0f || Fuse > 0.15f) Fuse = Random.Range(0.04f, 0.15f); }
            else Break(dir);
        }

        public override void Blasted(Vector2 from, float strength, float damage, bool fireball)
        {
            if (Explodes) { if (Fuse < 0f || Fuse > 0.2f) Fuse = Random.Range(0.05f, 0.2f); return; }
            if (fireball && Random.value < 0.4f) Ignite();
            Hurt(damage, Harm.Torn, Middle, (Middle - from).normalized * strength * 5f);
        }

        void Break(Vector2 dir)
        {
            if (dead) return;
            dead = true;
            string name = "item/" + Row.id;
            bool glass = Row.mat == "pane" || Row.id == "glass" || Row.id == "tv" || Row.id == "bottle", wood = Row.mat == "wood" || Row.mat == "straw" || Row.id == "crate" || Row.id == "box" || Row.id == "plank";
            Yard.Sound.Play(glass ? "glass" : wood ? "crack" : Row.id == "pumpkin" ? "squish" : "crumble", 0.9f);
            int cols = Mathf.Clamp(Mathf.RoundToInt(Row.w / 20f), 1, 6), rows = Mathf.Clamp(Mathf.RoundToInt(Row.h / 20f), 1, 6);
            Vector2 v = Rb.bodyType == RigidbodyType2D.Dynamic ? Rb.Vel() : Vector2.zero; float w = Units.M(Row.w), h = Units.M(Row.h);
            for (int i = 0; i < cols; i++)
                for (int j = 0; j < rows; j++)
                {
                    Vector2 local = new Vector2((i + 0.5f) / cols * w - w / 2f, (j + 0.5f) / rows * h - h / 2f);
                    Yard.Debris(Yard.Art.Piece(name, cols, rows, i, j), transform.TransformPoint(local), transform.eulerAngles.z, new Vector2(w / cols, h / rows), Row.mass / (cols * rows), v + dir * 0.6f + Random.insideUnitCircle * 1.6f);
                }
            for (int i = 0; i < 5; i++) Yard.Fx.Dust(Middle + Random.insideUnitCircle * Extent * 0.7f, 0.4f);
            Yard.Remove(this);
        }

        public void Loosen()
        {
            if (!Standing) return;
            Standing = false; Rb.bodyType = RigidbodyType2D.Dynamic; Rb.AddVel(Random.insideUnitCircle * 0.05f);
        }

        void OnCollisionEnter2D(Collision2D c)
        {
            if (dead || c.contactCount == 0) return;
            ContactPoint2D q = c.GetContact(0); float speed = Mathf.Abs(Vector2.Dot(c.relativeVelocity, q.normal));
            if (Touchy && (Row.id == "missile" || speed > 1.5f)) { Detonate(); return; }
            if (Row.id == "mine" && armT <= 0f && c.rigidbody != null && c.rigidbody.bodyType == RigidbodyType2D.Dynamic) { Detonate(); return; }
            if (speed > 2.5f) Yard.Sound.Play(Row.mass > 8f ? "thud" : "clack", Mathf.Clamp01(speed / 14f));
            if (MaxHp <= 0f || speed < 5f) return;
            float other = c.rigidbody != null && c.rigidbody.bodyType == RigidbodyType2D.Dynamic ? c.rigidbody.mass : 20f;
            if (Explodes) { if (speed > 15f) Hurt(speed, Harm.Blunt, q.point, c.relativeVelocity * 0.1f); return; }
            float hammer = c.rigidbody != null && c.rigidbody.GetComponent<Weapon>() != null ? 2.4f : 1f;
            Hurt((speed - 4f) * Mathf.Sqrt(Mathf.Clamp(other, 0.4f, 60f)) * 1.1f * hammer, Harm.Blunt, q.point, c.relativeVelocity * 0.12f);
        }
    }

    // Works out which building blocks are still held up. Same rule as the web version: every piece needs a path
    // to the floor, and sideways distance along that path may not exceed what its material can hang.
    public static class Structure
    {
        class Node { public Thing T; public Rect B; public float Cost = float.MaxValue; public bool Open; }

        public static int Settle(List<Thing> blocks)
        {
            List<Node> all = new List<Node>(); float u = 1f / Units.PerMetre;
            foreach (Thing t in blocks) if (t != null && t.Standing) all.Add(new Node { T = t, B = t.Box });
            List<Node> open = new List<Node>();
            foreach (Node n in all) if (n.B.yMin < 4f * u) { n.Cost = 0f; n.Open = true; open.Add(n); }
            while (open.Count > 0)
            {
                int k = 0; for (int i = 1; i < open.Count; i++) if (open[i].Cost < open[k].Cost) k = i;
                Node n = open[k]; open.RemoveAt(k); n.Open = false;
                foreach (Node q in all)
                {
                    if (q == n || q.B.xMin > n.B.xMax + 3f * u || q.B.xMax < n.B.xMin - 3f * u || q.B.yMin > n.B.yMax + 3f * u || q.B.yMax < n.B.yMin - 3f * u) continue;
                    if (n.T.Row.mat == "pane" && q.T.Row.w > 42f) continue; // glass cannot carry a floor
                    float over = Mathf.Min(q.B.xMax, n.B.xMax) - Mathf.Max(q.B.xMin, n.B.xMin), dx = Mathf.Abs(q.B.center.x - n.B.center.x);
                    bool onTop = Mathf.Abs(q.B.yMin - n.B.yMax) < 4f * u && over > 4f * u, under = Mathf.Abs(q.B.yMax - n.B.yMin) < 4f * u && over > 4f * u;
                    float d = n.Cost + (onTop ? Mathf.Max(0f, dx - n.B.width / 2f - q.B.width / 4f) : under ? 70f * u : dx);
                    if (d > q.T.Row.hang * u || q.Cost <= d) continue;
                    q.Cost = d; if (!q.Open) { q.Open = true; open.Add(q); }
                }
            }
            int fell = 0;
            foreach (Node n in all) if (n.Cost == float.MaxValue) { fell++; n.T.Loosen(); }
            return fell;
        }
    }

    // Cosmetic rubble. Tidies itself up.
    public class Rubble : MonoBehaviour
    {
        public float Life = 22f;
        void Update() { Life -= Time.deltaTime; if (Life <= 0f) Destroy(gameObject); }
    }
}
