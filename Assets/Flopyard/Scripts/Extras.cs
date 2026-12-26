using System.Collections.Generic;
using UnityEngine;

namespace Flopyard
{
    // Gives a character a side to fight for: walking, picking up weapons, aiming and swinging.
    public class Fighter : MonoBehaviour
    {
        public static readonly string[] Names = { "None", "Red", "Blue", "Green", "Yellow" };
        public static readonly Color[] Colors = { Color.gray, new Color(0.88f, 0.35f, 0.29f), new Color(0.36f, 0.6f, 0.85f), new Color(0.55f, 0.75f, 0.31f), new Color(0.93f, 0.78f, 0.19f) };
        static readonly HashSet<string> Beasts = new HashSet<string> { "bear", "zombie", "mummy" };

        public Ragdoll Doll; public Weapon Held;
        FixedJoint2D grip; SpriteRenderer mark; Ragdoll foe; Weapon want;
        float thinkT, coolT, swingT = -1f, stuckT, lastX, range; bool struck;

        void Start() { range = Random.Range(3.2f, 6f); thinkT = Random.Range(0f, 0.3f); }

        static bool Usable(Ragdoll d) { return d != null && d.Alive && d.Team > 0; }
        bool ArmFine { get { return Doll.ForeR != null && Doll.ForeR.Attached && !Doll.ForeR.Broken && Doll.ArmR != null && !Doll.ArmR.Broken; } }

        public bool Take(Weapon w)
        {
            if (w == null || w.Owner != null || !ArmFine || Beasts.Contains(Doll.Row.id)) return false;
            Release(); Yard.I.LetGo(w.Thing.Rb);
            Transform hand = Doll.ForeR.transform; Quaternion turn = Quaternion.Euler(0, 0, hand.eulerAngles.z - 90f);
            Vector3 palm = hand.TransformPoint(new Vector3(0f, -Units.M(18f * Doll.Row.s), 0f));
            w.transform.rotation = turn; w.transform.position = palm - turn * (Vector3)w.Grip; Physics2D.SyncTransforms();
            foreach (Limb l in Doll.Limbs) if (l != null) foreach (Collider2D c in l.GetComponents<Collider2D>()) Physics2D.IgnoreCollision(w.Thing.Shape, c, true);
            grip = w.gameObject.AddComponent<FixedJoint2D>(); grip.connectedBody = Doll.ForeR.Rb; w.Owner = Doll; Held = w; w.Thing.Rb.gravityScale = 0.25f; return true; // light in the hand, full weight once dropped
        }
        public void Release()
        {
            if (Held != null)
            {
                Held.Owner = null; Held.Thing.Rb.gravityScale = 1f;
                foreach (Limb l in Doll.Limbs) if (l != null) foreach (Collider2D c in l.GetComponents<Collider2D>()) Physics2D.IgnoreCollision(Held.Thing.Shape, c, false);
            }
            if (grip != null) Destroy(grip); grip = null; Held = null;
        }
        void OnDestroy() { if (Held != null) { Held.Owner = null; Held.Thing.Rb.gravityScale = 1f; } if (grip != null) Destroy(grip); if (mark != null) Destroy(mark.gameObject); }

        void LateUpdate()
        {
            bool show = Usable(Doll) && Doll.HeadLimb != null && !Doll.HeadLimb.Off;
            if (mark == null)
            {
                GameObject g = new GameObject("team mark"); g.transform.SetParent(Yard.I.Stage, false); mark = g.AddComponent<SpriteRenderer>();
                mark.sprite = Yard.I.Art.White; mark.sortingOrder = 4900; g.transform.localScale = new Vector3(0.1f, 0.1f, 1f); g.transform.rotation = Quaternion.Euler(0, 0, 45f);
            }
            mark.enabled = show; if (!show) return;
            mark.color = Colors[Doll.Team]; mark.transform.position = Doll.HeadLimb.transform.position + Vector3.up * Units.M(24f * Doll.Row.s * Doll.Row.hs);
        }

        void FixedUpdate()
        {
            Think();
            if (Held == null || Doll.ArmPower <= 0f) return;
            // The weapon is much heavier than the forearm, so it gets its own turning force.
            Rigidbody2D rb = Held.Thing.Rb; float err = Mathf.DeltaAngle(rb.rotation, Doll.ArmAim - 90f) * Mathf.Deg2Rad;
            rb.AddTorque(rb.inertia * (320f * err - 26f * rb.angularVelocity * Mathf.Deg2Rad) * Doll.ArmPower);
        }

        void Think()
        {
            float dt = Time.fixedDeltaTime; Doll.Walk = 0f; Doll.ArmPower = 0f; coolT -= dt; thinkT -= dt;
            if (Held != null && (!Doll.Alive || !ArmFine || grip == null || Yard.I.IsHeld(Held.Thing.Rb))) Release();
            if (!Doll.Conscious || Doll.Team == 0 || !Yard.I.Fighting || Doll.ChestLimb == null || Yard.I.Holding(Doll)) { swingT = -1f; return; }

            Vector2 me = Doll.ChestLimb.Middle;
            if (thinkT <= 0f)
            {
                thinkT = 0.3f; foe = null; float best = float.MaxValue;
                foreach (Ragdoll d in Yard.I.Dolls)
                {
                    if (!Usable(d) || d.Team == Doll.Team || d.ChestLimb == null) continue;
                    float q = Vector2.Distance(me, d.ChestLimb.Middle); if (q < best) { best = q; foe = d; }
                }
                want = null;
                if (foe != null && Held == null && ArmFine && !Beasts.Contains(Doll.Row.id))
                {
                    float near = Mathf.Min(7f, best * 0.9f);
                    foreach (Thing t in Yard.I.Things)
                    {
                        if (t == null || t.Weapon == null || t.Weapon.Owner != null || t.Row.tab != "weapons" || Yard.I.IsHeld(t.Rb)) continue;
                        float q = Mathf.Abs(t.transform.position.x - me.x); if (q < near && Mathf.Abs(t.transform.position.y - me.y) < 1.9f) { near = q; want = t.Weapon; }
                    }
                }
            }
            if (!Usable(foe) || foe.ChestLimb == null) return;

            float s = Doll.Row.s, pace = 1.9f * Mathf.Sqrt(s) * (Doll.Row.id == "zombie" || Doll.Row.id == "mummy" ? 0.6f : 1f);
            if (want != null && want.Owner == null)
            {
                float gap = want.transform.position.x - me.x; if (Mathf.Abs(gap) < 0.6f * s) { Take(want); want = null; } else { Doll.Face(gap); Doll.Walk = Mathf.Sign(gap) * pace; Unstick(dt); }
                return;
            }

            Vector2 to = foe.ChestLimb.Middle - me; float away = Mathf.Abs(to.x), side = Mathf.Sign(to.x); if (away > 0.15f) Doll.Face(to.x);
            float aim = Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg; bool gun = Held != null && Held.Thing.Row.gun;
            float reach = gun ? (Held.Thing.Row.flame ? 2.6f : Held.Thing.Row.n > 1 ? 2.8f : Held.Thing.Row.shell != "" ? 7f : range) : (0.75f * s + (Held != null ? Units.M(Held.Thing.Row.w * 0.5f - Held.Thing.Row.gripX) * 0.8f : 0f));
            if (away > reach) { Doll.Walk = side * pace; Unstick(dt); } else if (gun && away < reach * 0.4f) Doll.Walk = -side * pace * 0.6f; else stuckT = 0f;

            if (gun)
            {
                Doll.ArmPower = 1f; Doll.ArmAim = aim + 90f; // the arm hangs down at zero degrees
                if (coolT <= 0f && Mathf.Abs(Mathf.DeltaAngle(Held.Thing.Rb.rotation, aim)) < 9f && away < 18f && Clear(Held.Muzzle, to.normalized))
                { Held.Fire(); coolT = Held.Thing.Row.auto && Random.value < 0.88f ? Held.Thing.Row.rate : Random.Range(0.5f, 1.1f); }
                return;
            }
            if (swingT < 0f && coolT <= 0f && away < reach + 0.25f && Mathf.Abs(to.y) < 1.8f * s) { swingT = 0f; struck = false; }
            if (swingT < 0f) { if (Held != null) { Doll.ArmPower = 0.5f; Doll.ArmAim = 90f * side + 40f * side; } return; }
            swingT += dt; Doll.ArmPower = 1f; Doll.ArmAim = aim + 90f + side * (swingT < 0.2f ? 85f : -45f); // wind up, then through the target
            if (Held == null && !struck && swingT > 0.28f)
            {
                struck = true;
                if (away < reach + 0.3f)
                {
                    float power = Doll.Row.id == "bear" ? 26f : Doll.Row.id == "bob" ? 18f : 10f; Limb l = Random.value < 0.4f && foe.HeadLimb != null && !foe.HeadLimb.Off ? foe.HeadLimb : foe.ChestLimb;
                    l.Hurt(power * Random.Range(0.7f, 1.3f), Beasts.Contains(Doll.Row.id) ? Harm.Torn : Harm.Blunt, l.Middle, Vector2.right * side); foe.Push(new Vector2(side * Random.Range(1.2f, 2.6f), 0.8f)); Yard.I.Sound.Play("thud", 0.7f);
                }
            }
            if (swingT > 0.5f) { swingT = -1f; coolT = Random.Range(0.4f, 0.9f); }
        }

        // Hops when something is in the way.
        void Unstick(float dt)
        {
            float x = Doll.ChestLimb.transform.position.x; stuckT = Mathf.Abs(x - lastX) < Mathf.Abs(Doll.Walk) * dt * 0.25f ? stuckT + dt : Mathf.Max(0f, stuckT - dt * 2f); lastX = x;
            if (stuckT > 0.6f) { stuckT = -0.6f; Doll.Push(new Vector2(Mathf.Sign(Doll.Walk) * 2f, 6f)); }
        }
        // Holds fire when a team-mate is in front.
        bool Clear(Vector2 from, Vector2 dir)
        {
            foreach (RaycastHit2D h in Physics2D.RaycastAll(from, dir, 18f))
            {
                Limb l = h.rigidbody != null ? h.rigidbody.GetComponent<Limb>() : null; if (l == null || l.Doll == Doll || !l.Doll.Alive) continue;
                return l.Doll.Team != Doll.Team;
            }
            return true;
        }
    }

    // Lets the player drive.
    public class Car : MonoBehaviour
    {
        public Thing Thing; float jumpT; readonly ContactPoint2D[] touch = new ContactPoint2D[8];
        void FixedUpdate()
        {
            Rigidbody2D rb = Thing.Rb; Vector2 v = rb.Vel(); float dt = Time.fixedDeltaTime; jumpT -= dt; if (rb.bodyType != RigidbodyType2D.Dynamic) return;
            bool grounded = rb.GetContacts(touch) > 0 && transform.up.y > 0.6f, mine = Yard.I.Driving == Thing; float x = mine ? Yard.I.DriveX : 0f;
            if (grounded)
            {
                Vector2 ahead = transform.right; float along = Vector2.Dot(v, ahead);
                if (x != 0f) { if (along * x < 13f) rb.AddVel(ahead * x * 24f * dt); if (Random.value < dt * 14f) Yard.I.Fx.Smoke((Vector2)transform.position - ahead * x * 1.2f, 0.25f); }
                else rb.AddVel(-ahead * Mathf.Clamp(along, -14f * dt, 14f * dt)); // brakes
                if (mine && Yard.I.DriveJump && jumpT <= 0f) { jumpT = 0.9f; rb.AddVel(Vector2.up * 8.6f); Yard.I.Sound.Play("pop", 0.5f); }
            }
            else if (mine && x != 0f) rb.AddTorque(-x * rb.inertia * 7f);
            if (x != 0f) Thing.View.flipX = x < 0f;
        }
    }

    // A flat sheet of water that rises and drains. Things float or sink, fire goes out, people drown.
    public class Water : MonoBehaviour
    {
        public static readonly string[] Names = { "Off", "Ankle", "Waist", "Deep", "Flood" };
        static readonly float[] Heights = { 0f, 0.45f, 1.2f, 3f, 6.6f };
        static readonly HashSet<string> NoLungs = new HashSet<string> { "robot", "bones", "dummy", "astro" };
        public int Setting; public float Height; SpriteRenderer body, edge;

        public void Init(Sprite white)
        {
            body = gameObject.AddComponent<SpriteRenderer>(); body.sprite = white; body.color = new Color(0.18f, 0.44f, 0.55f, 0.42f); body.sortingOrder = 4600;
            GameObject g = new GameObject("surface"); g.transform.SetParent(transform.parent, false); edge = g.AddComponent<SpriteRenderer>(); edge.sprite = white; edge.color = new Color(0.75f, 0.91f, 0.94f, 0.85f); edge.sortingOrder = 4601; Show();
        }
        public void Empty() { Setting = 0; Height = 0f; Show(); }
        void Show()
        {
            bool on = Height > 0.02f; body.enabled = edge.enabled = on; if (!on) return;
            body.transform.position = new Vector3(0f, Height / 2f, 0f); body.transform.localScale = new Vector3(64f, Height, 1f);
            edge.transform.position = new Vector3(0f, Height + Mathf.Sin(Time.time * 2f) * 0.02f, 0f); edge.transform.localScale = new Vector3(64f, 0.05f, 1f);
        }
        void Update() { Height = Mathf.MoveTowards(Height, Heights[Setting], Time.deltaTime * 1.4f); Show(); }

        void FixedUpdate()
        {
            if (Height <= 0.02f) return;
            float dt = Time.fixedDeltaTime, g = -Physics2D.gravity.y;
            foreach (Phys p in Yard.I.All)
            {
                if (p.Rb == null || p.Rb.bodyType != RigidbodyType2D.Dynamic) continue;
                float size = Mathf.Max(0.1f, p.Extent), sunk = Mathf.Clamp01((Height - p.Middle.y + size) / (2f * size)); if (sunk <= 0f) continue;
                Thing t = p as Thing; float lift = t == null ? 0.94f : t.Row.fragile && !t.Row.IsBlock ? 1.4f : t.Row.flam ? 1.5f : t.Row.id == "ball" || t.Row.id == "tire" || t.Row.id == "cone" ? 1.6f : 0.4f;
                Vector2 v = p.Rb.Vel(); p.Rb.AddVel(Vector2.up * g * lift * sunk * dt - v * Mathf.Min(0.9f, 2.6f * sunk * dt)); p.Rb.angularVelocity *= 1f - Mathf.Min(0.9f, 2f * sunk * dt);
                if (p.Fire > 0f && sunk > 0.4f) { p.Fire = 0f; Yard.I.Fx.Smoke(p.Middle, 0.3f); }
            }
            for (int i = Yard.I.Dolls.Count - 1; i >= 0; i--)
            {
                Ragdoll d = Yard.I.Dolls[i]; if (d == null || !d.Alive || d.HeadLimb == null || NoLungs.Contains(d.Row.id)) continue;
                if (d.HeadLimb.transform.position.y > Height - 0.05f) { d.Air = Mathf.Min(10f, d.Air + dt * 8f); continue; }
                d.Air -= dt; if (d.Air < 0f) { d.Stun(0.3f); d.Damage(16f * dt / Mathf.Max(0.1f, d.Row.armor)); if (!d.Alive) d.Drowned = true; }
            }
        }
    }

    // Spirit Arts: original powers. Each one is a tool whose id starts with "p-".
    public class Powers : MonoBehaviour
    {
        class Wave { public Vector2 Pos, Dir; public float Life; public HashSet<Phys> Done = new HashSet<Phys>(); }
        readonly List<Wave> waves = new List<Wave>(); float wellT, stillT;
        static readonly Color Violet = new Color(0.68f, 0.5f, 1f, 0.9f), Ice = new Color(0.65f, 0.9f, 1f, 0.8f), Bolt = new Color(1f, 0.97f, 0.75f, 0.95f);
        Yard Yard { get { return Yard.I; } }

        // Taps, and swipes when the finger lifts.
        public void Cast(string id, Vector2 from, Vector2 to)
        {
            if (id == "p-crescent")
            {
                Vector2 d = to - from; if (d.magnitude < 0.3f) { Yard.Note("Swipe in the direction it should fly."); return; }
                waves.Add(new Wave { Pos = from, Dir = d.normalized, Life = 1.3f }); Yard.Sound.Play("slice");
            }
            else if (id == "p-well") { if (wellT > 0.25f) { Yard.Explode(to, Mathf.Lerp(1.6f, 4.6f, Mathf.Clamp01(wellT / 2.5f)), 1700f, 65f); } wellT = 0f; }
            else if (id == "p-bolt")
            {
                float top = 17f; Vector2 end = new Vector2(to.x, 0f); foreach (RaycastHit2D h in Physics2D.RaycastAll(new Vector2(to.x, top), Vector2.down, top + 1f)) { end = h.point; break; }
                Vector2 p = new Vector2(to.x, top); while (p.y > end.y + 0.5f) { Vector2 q = new Vector2(to.x + Random.Range(-0.45f, 0.45f), p.y - Random.Range(0.8f, 1.6f)); if (q.y < end.y + 0.5f) q = end; Yard.Fx.Line(p, q, 0.12f, Bolt, 0.22f); p = q; }
                Yard.Explode(end, 1.5f, 900f, 70f); Yard.FireBurst(end, 0.9f);
            }
            else if (id == "p-quake")
            {
                Yard.Sound.Play("crumble"); Yard.Fx.Shake = 1f;
                for (int i = 0; i < 26; i++) Yard.Fx.Dust(new Vector2(to.x + Random.Range(-5f, 5f), 0.1f), 0.6f);
                foreach (Phys p in Yard.All.ToArray())
                {
                    if (p == null) continue;
                    float dx = p.Middle.x - to.x, f = 1f - Mathf.Abs(dx) / 5.5f; if (f <= 0f || p.Middle.y > 2.6f) continue;
                    p.Rb.AddVel(new Vector2(Mathf.Sign(dx) * 2.5f, 12f) * f); Limb l = p as Limb; if (l == null) p.Hurt(46f * f, Harm.Blunt, p.Middle, Vector2.up); else { l.Doll.Stun(1.6f * f); if (l.Kind == LimbKind.Shin && Random.value < 0.45f * f) l.Snap(); }
                }
            }
            else if (id == "p-ember") for (int i = 0; i < 9; i++) { Thing t = Yard.SpawnThing("grenade", new Vector2(to.x + Random.Range(-3f, 3f), 10f + i * 0.9f)); if (t == null) break; t.View.color = new Color(1f, 0.5f, 0.2f); t.Touchy = true; t.Rb.SetVel(new Vector2(Random.Range(-1f, 1f), -7f)); t.Ignite(); }
        }

        // Powers that act while the finger is down.
        public void Hold(string id, Vector2 at, float dt)
        {
            if (id != "p-well" && id != "p-still") return;
            float r = id == "p-well" ? 5f : 2.4f; if (id == "p-well") wellT += dt; stillT -= dt;
            Yard.Fx.Line(at + Random.insideUnitCircle * r, at + Random.insideUnitCircle * (id == "p-well" ? 0.2f : r), 0.035f, id == "p-well" ? Violet : Ice, 0.12f);
            foreach (Phys p in Yard.All)
            {
                if (p.Rb == null) continue;
                Vector2 d = at - p.Middle; float f = 1f - d.magnitude / r; if (f <= 0f) continue;
                if (id == "p-well") { p.Rb.AddVel((d.normalized * 55f * (0.3f + f) + new Vector2(-d.y, d.x).normalized * 14f - p.Rb.Vel() * 2f) * dt); }
                else if (p.Rb.bodyType == RigidbodyType2D.Dynamic) { p.Rb.SetVel(p.Rb.Vel() * Mathf.Exp(-14f * dt)); p.Rb.angularVelocity *= Mathf.Exp(-14f * dt); p.Rb.AddVel(-Physics2D.gravity * dt); p.Fire = 0f; }
            }
        }
        public void Stop() { wellT = 0f; }
        public void Wipe() { waves.Clear(); wellT = 0f; }

        void Update()
        {
            float dt = Time.deltaTime; if (dt <= 0f) return;
            for (int i = waves.Count - 1; i >= 0; i--)
            {
                Wave w = waves[i]; w.Life -= dt; if (w.Life <= 0f) { waves.RemoveAt(i); continue; }
                Vector2 next = w.Pos + w.Dir * 17f * dt, n = new Vector2(-w.Dir.y, w.Dir.x);
                Yard.Fx.Line(next + n * 0.85f - w.Dir * 0.35f, next, 0.09f, Violet, 0.09f); Yard.Fx.Line(next - n * 0.85f - w.Dir * 0.35f, next, 0.09f, Violet, 0.09f);
                foreach (Collider2D c in Physics2D.OverlapAreaAll(Vector2.Min(w.Pos, next) - Vector2.one * 0.5f, Vector2.Max(w.Pos, next) + Vector2.one * 0.5f))
                {
                    Phys p = c.GetComponentInParent<Phys>(); if (p == null || !w.Done.Add(p)) continue;
                    p.Hurt(34f, Harm.Cut, p.Middle, w.Dir); p.Rb.AddVel(w.Dir * 4f); Limb l = p as Limb; if (l != null && Random.value < 0.5f) l.Cut();
                }
                w.Pos = next;
            }
        }
    }
}
