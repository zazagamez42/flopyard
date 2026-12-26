using UnityEngine;

namespace Flopyard
{
    // Blades, clubs and guns. A weapon lies along its own +x axis with the tip or muzzle on the right.
    public class Weapon : MonoBehaviour
    {
        public Thing Thing;
        public float HoldAngle;
        public Ragdoll Owner; // the fighter carrying it, if any
        FixedJoint2D stab; Ragdoll stabbed; float coolT, hitT;

        ItemRow Row { get { return Thing.Row; } }
        Yard Yard { get { return Yard.I; } }
        public Vector2 Grip { get { return new Vector2(Units.M(Row.gripX), 0f); } }
        public Vector2 Muzzle { get { return transform.TransformPoint(new Vector3(Units.M(Row.w * 0.5f + 3f), 0f, 0f)); } }

        void Update()
        {
            coolT -= Time.deltaTime; hitT -= Time.deltaTime;
            Thing.View.flipY = transform.right.x < -0.05f;
            if (stab == null && stabbed != null) Free();
        }

        void FixedUpdate()
        {
            if (!Yard.IsHeld(Thing.Rb)) return;
            Rigidbody2D rb = Thing.Rb; float err = Mathf.DeltaAngle(rb.rotation, HoldAngle) * Mathf.Deg2Rad;
            rb.AddTorque(rb.inertia * (420f * err - 34f * rb.angularVelocity * Mathf.Deg2Rad));
        }

        // ---- melee ----
        void OnCollisionEnter2D(Collision2D c) { Touch(c); }
        void OnCollisionStay2D(Collision2D c) { Touch(c); }
        void Touch(Collision2D c)
        {
            if (!Row.blade || hitT > 0f || c.contactCount == 0 || c.rigidbody == null) return;
            Limb l = c.rigidbody.GetComponent<Limb>(); if (l == null || stabbed == l.Doll || Spares(l.Doll)) return;
            float speed = c.relativeVelocity.magnitude; Vector2 at = c.GetContact(0).point, dir = Thing.Rb.GetPointVelocity(at).normalized;
            if (Row.blunt)
            {
                if (speed < 6f) return;
                hitT = 0.12f; float power = speed * Mathf.Clamp(Mathf.Sqrt(Row.mass / 2.4f), 0.8f, 1.8f);
                l.Hurt(power * 1.6f, Harm.Blunt, at, dir); l.Rb.AddVel(dir * Mathf.Min(6f, power * 0.25f)); if (l.Attached) l.Doll.Stun(Mathf.Min(2f, power * 0.06f));
                Yard.Sound.Play("thud"); if (Random.value < power / 26f) l.Snap();
                if (power > 17f && l.Kind == LimbKind.Head) l.Shatter(dir); else if (power > 24f && Random.value < 0.5f) l.Cut();
                return;
            }
            if (speed < 4.6f) return;
            hitT = 0.12f; l.Hurt(Mathf.Min(70f, speed * 1.9f * Row.sharp), Harm.Cut, at, dir); Yard.Sound.Play("slice", 0.8f);
            Vector2 axis = transform.right; bool tip = transform.InverseTransformPoint(at).x > Units.M(Row.w * 0.5f - 7f);
            if (Row.stick && tip && Owner == null && Vector2.Dot(dir, axis) > 0.65f && stab == null) { Stab(l); return; }
            if (speed * Row.sharp > 11f && Random.value < 0.55f) l.Cut();
        }

        // Nobody hurts themselves or their own side.
        bool Spares(Ragdoll d) { return Owner != null && (d == Owner || (Owner.Team > 0 && d.Team == Owner.Team)); }

        void Stab(Limb l)
        {
            stabbed = l.Doll; Collide(false); Thing.Rb.position += (Vector2)transform.right * 0.22f;
            stab = gameObject.AddComponent<FixedJoint2D>(); stab.connectedBody = l.Rb; stab.breakForce = 260f;
            l.Bleed = Mathf.Max(l.Bleed, 1f); Yard.Sound.Play("squish");
        }
        void Free() { Collide(true); stabbed = null; hitT = 0.25f; }
        void Collide(bool on)
        {
            if (stabbed == null) return;
            foreach (Limb l in stabbed.Limbs) if (l != null) foreach (Collider2D c in l.GetComponents<Collider2D>()) Physics2D.IgnoreCollision(Thing.Shape, c, !on);
        }

        // ---- guns ----
        public void Fire()
        {
            if (!Row.gun || coolT > 0f) return;
            coolT = Row.rate; Vector2 from = Muzzle, dir = transform.right;
            if (Row.flame) { Spray(from, dir); return; }
            if (!string.IsNullOrEmpty(Row.shell)) { Launch(from, dir); return; }
            Yard.Sound.Play(!string.IsNullOrEmpty(Row.beam) ? "beam" : Row.big || Row.n > 1 ? "big" : "shot");
            for (int i = 0; i < Mathf.Max(1, Row.n); i++) { float a = Random.Range(-Row.spread, Row.spread) * Mathf.Rad2Deg; Bullet(from, Quaternion.Euler(0, 0, a) * dir); }
            if (string.IsNullOrEmpty(Row.beam)) { Yard.Fx.Fire(from, 0.3f); Yard.Fx.Spark(from, 4f); }
            Thing.Rb.AddVel(-dir * Units.M(Row.kick)); if (Row.big) Yard.Fx.Shake = Mathf.Max(Yard.Fx.Shake, 0.18f);
        }

        void Bullet(Vector2 from, Vector2 dir)
        {
            RaycastHit2D[] all = Physics2D.RaycastAll(from, dir, 60f); int left = Row.pierce; Vector2 end = from + dir * 60f; Ragdoll last = null;
            foreach (RaycastHit2D h in all) // nearest first
            {
                if (h.rigidbody == Thing.Rb || h.collider.isTrigger) continue;
                Phys p = h.rigidbody != null ? h.rigidbody.GetComponent<Phys>() : null; Limb l = p as Limb;
                if (l != null && (l.Doll == last || Spares(l.Doll))) continue;
                end = h.point;
                if (h.rigidbody != null) h.rigidbody.AddVel(dir * Units.M(Row.push) * Mathf.Clamp(1f / Mathf.Sqrt(h.rigidbody.mass), 0.2f, 1.2f));
                if (p == null) { Yard.Fx.Dust(h.point, 0.15f); Yard.Fx.Spark(h.point, 2f); break; }
                p.Hurt(Row.dmg, string.IsNullOrEmpty(Row.beam) ? Harm.Hole : Harm.Torn, h.point, dir);
                if (!string.IsNullOrEmpty(Row.beam)) p.Ignite();
                if (l != null) { last = l.Doll; Limbs(l, dir); } else Yard.Fx.Spark(h.point, 2f);
                if (left-- <= 0) break;
            }
            Color c = Art.Hex(Row.beam, new Color(1f, 0.93f, 0.7f, 0.85f)); Yard.Fx.Line(from, end, string.IsNullOrEmpty(Row.beam) ? 0.025f : 0.07f, c, 0.08f);
        }

        void Limbs(Limb l, Vector2 dir)
        {
            if (Row.dmg > 24f && Random.value < Row.dmg / 130f) l.Snap();
            bool head = l.Kind == LimbKind.Head; if (l.Hits < (head ? 60f : 85f)) return;
            l.Hits = 0f; if (Row.dmg > 50f || Row.n > 1 || head) l.Shatter(dir); else l.Cut();
        }

        void Launch(Vector2 from, Vector2 dir)
        {
            Thing t = Yard.SpawnThing(Row.shell, from + dir * 0.3f); if (t == null) return;
            t.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg); Physics2D.IgnoreCollision(t.Shape, Thing.Shape);
            if (Row.shell == "missile") { t.Touchy = true; t.Rb.gravityScale = 0f; t.Fuse = 5f; } else if (Row.shell == "grenade") { t.Touchy = true; t.Fuse = 3f; }
            t.Rb.SetVel(dir * Units.M(Row.speed) + Thing.Rb.Vel()); Thing.Rb.AddVel(-dir * Units.M(Row.kick)); Yard.Sound.Play("big", 0.7f);
            for (int i = 0; i < 4; i++) Yard.Fx.Smoke(from, 0.25f);
        }

        void Spray(Vector2 from, Vector2 dir)
        {
            Yard.Sound.Play("fire", 0.6f);
            for (int i = 0; i < 2; i++) Yard.Fx.FireAlong(from, Quaternion.Euler(0, 0, Random.Range(-8f, 8f)) * dir * Random.Range(6.6f, 9.6f));
            for (int i = Yard.All.Count - 1; i >= 0; i--)
            {
                Phys p = Yard.All[i]; Limb who = p as Limb; if (p == Thing || p.Fire > 0f || (who != null && Spares(who.Doll))) continue;
                Vector2 d = p.Middle - from; float along = Vector2.Dot(d, dir), side = Mathf.Abs(d.x * dir.y - d.y * dir.x);
                if (along > 0f && along < 4f && side < 0.12f + along * 0.14f + p.Extent * 0.5f && Random.value < 0.3f) p.Ignite();
            }
        }
    }
}
