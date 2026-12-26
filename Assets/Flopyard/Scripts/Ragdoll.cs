using System.Collections.Generic;
using UnityEngine;

namespace Flopyard
{
    public enum LimbKind { Chest, Waist, Head, Upper, Fore, Thigh, Shin }

    // One solid piece of a character. Its origin is the joint that attaches it, and it hangs down from there.
    public class Limb : Phys
    {
        public Ragdoll Doll;
        public LimbKind Kind;
        public Limb Parent;
        public HingeJoint2D Joint;
        public SpriteRenderer Main, Tip;    // Tip is the hand or foot at the end of a forearm or shin
        public string MainName, TipName;
        public float Length, Rest;          // Rest is the standing angle in degrees
        public float Wound, Bleed, Hits;
        public bool Off, Broken, Right;
        public Harm How;
        int shown = -1; Harm shownHow; char shownMood = '?'; float cool;

        public override float Extent { get { return Length * 0.6f + 0.05f; } }
        public bool Attached { get { for (Limb l = this; l != null; l = l.Parent) if (l.Off) return false; return true; } }
        public bool Vital { get { return Kind == LimbKind.Head || Kind == LimbKind.Chest || Kind == LimbKind.Waist; } }

        void Update()
        {
            float dt = Time.deltaTime; if (dt <= 0f) return;
            cool -= dt; Burn(dt);
            if (Bleed > 0f && Doll.Bleeds)
            {
                Bleed = Mathf.Max(0f, Bleed - dt * 0.12f);
                if (Random.value < Bleed * dt * 9f) Yard.Fx.Blood(Middle, Rb.Vel() * 0.4f, Doll.Fluid, 1, 0.8f);
            }
            Redraw();
        }

        // Swaps the sprite when a wound gets worse or the face changes.
        public void Redraw()
        {
            int level = Doll.Bleeds && Yard.Fx.Gore ? Mathf.Clamp(Mathf.FloorToInt(Wound * 3.4f), 0, 3) : 0;
            char mood = Kind == LimbKind.Head ? Doll.Mood : ' ';
            if (level == shown && How == shownHow && mood == shownMood) return;
            shown = level; shownHow = How; shownMood = mood;
            string tail = level > 0 ? level + How.ToString().ToLowerInvariant() : "";
            Main.sprite = Yard.Art.Get(Doll.Row.id + "/" + (Kind == LimbKind.Head ? "head-" + mood : MainName) + "/" + tail);
            if (Tip != null) Tip.sprite = Yard.Art.Get(Doll.Row.id + "/" + TipName + "/" + tail);
        }

        public void AddWound(float amount, Harm how)
        {
            if (!Doll.Bleeds) return;
            Wound = Mathf.Min(1f, Wound + amount); if (amount > 0.12f || Wound < 0.3f) How = how;
            if (how != Harm.Burn && how != Harm.Blunt) Bleed = Mathf.Min(1.6f, Bleed + amount);
        }

        public override void Hurt(float amount, Harm how, Vector2 at, Vector2 dir)
        {
            if (amount <= 0f) return;
            float scale = Kind == LimbKind.Head ? 2.2f : Vital ? 1f : 0.7f;
            if (how == Harm.Burn) { AddWound(amount / 90f, how); if (Attached) Doll.Damage(amount * 0.35f); return; }
            AddWound(amount / 55f, how); if (Attached) Doll.Damage(amount * scale);
            if (Doll.Bleeds && how != Harm.Blunt) { Yard.Fx.Blood(at, dir * 1.4f, Doll.Fluid, Mathf.Clamp((int)(amount / 5f), 2, 14), 1.8f); Yard.Fx.Splatter(at, dir, Doll.Fluid, Mathf.Clamp((int)(amount / 6f), 2, 12)); }
            Hits += amount;
        }

        public override void Blasted(Vector2 from, float strength, float damage, bool fireball)
        {
            if (fireball && strength > 0.45f && Random.value < 0.25f) Ignite();
            if (strength > 0.3f && Random.value < 0.6f) AddWound(strength * 0.6f, Random.value < 0.4f ? Harm.Burn : Harm.Torn);
            if (damage > 0f && strength > 0.72f && Random.value < 0.45f) Shatter((Middle - from).normalized);
            else if (damage > 0f && strength > 0.5f && Random.value < strength * 0.35f) Cut();
        }

        // Comes off at its joint. The chest has none, so the waist goes instead.
        public void Cut()
        {
            if (!Yard.Fx.Gore) return;
            if (Kind == LimbKind.Chest) { if (Doll.WaistLimb != null && !Doll.WaistLimb.Off) Doll.WaistLimb.Cut(); return; }
            if (Off || Parent == null) return;
            bool wasAttached = Attached; Off = true;
            if (Joint != null) Destroy(Joint);
            string stump = Kind == LimbKind.Head ? "neck" : Kind == LimbKind.Waist ? "waist" : Kind == LimbKind.Thigh ? "leg" : Kind == LimbKind.Shin ? "foot" : Kind == LimbKind.Upper ? "arm" : "hand";
            Vector2 at = transform.position;
            if (Kind == LimbKind.Head) { at = Parent.transform.TransformPoint(new Vector3(0f, 0.12f * Doll.Row.s, 0f)); if (Doll.Neck != null) Doll.Neck.enabled = false; Doll.Stump(this, "head", Middle - (Vector2)transform.up * Units.M(8f * Doll.Row.hs * Doll.Row.s)); }
            else Doll.Stump(this, stump, at);
            Doll.Stump(Parent, stump, at);
            Bleed = 1.2f; Parent.Bleed = 1.6f; Yard.Sound.Play("slice"); Yard.Sound.Play("squish", 0.8f);
            if (Doll.Bleeds) { Yard.Fx.Blood(at, Vector2.up * 1.5f, Doll.Fluid, 22, 2.4f); Yard.Fx.Splatter(at, Vector2.up * 0.3f, Doll.Fluid, 12); }
            if (!wasAttached) return;
            if (Kind == LimbKind.Head || Kind == LimbKind.Waist) Doll.Kill(); else Doll.Damage(18f);
            Doll.Stun(1.2f);
        }

        // Bursts into pieces. Arms, legs and heads only.
        public void Shatter(Vector2 dir)
        {
            if (!Yard.Fx.Gore) return;
            if (Kind == LimbKind.Chest || Kind == LimbKind.Waist) { Cut(); return; }
            Vector2 at = Middle; bool first = !Off; Cut(); if (!Off) return;
            if (first) foreach (Limb l in Doll.Limbs) if (l != null && l.Parent == this && !l.Off) l.Cut();
            for (int i = 0; i < 2; i++) for (int j = 0; j < 3; j++) Yard.Debris(Yard.Art.Piece(Doll.Row.id + "/" + (Kind == LimbKind.Head ? "head-d" : MainName) + (Doll.Bleeds ? "/3torn" : "/"), 2, 3, i, j), at + Random.insideUnitCircle * 0.06f, Random.Range(0f, 360f), new Vector2(0.09f, 0.09f) * Doll.Row.s, 0.1f, dir * 2.5f + Random.insideUnitCircle * 3f);
            if (Doll.Bleeds) { Yard.Fx.Blood(at, dir * 2f, Doll.Fluid, 34, 4f); Yard.Fx.Splatter(at, dir, Doll.Fluid, 22); }
            Yard.Sound.Play("squish"); Doll.Limbs.Remove(this); Yard.LetGo(Rb); Destroy(gameObject);
        }

        public void Snap()
        {
            if (Broken || Vital) return;
            Broken = true; Yard.Sound.Play("crack"); if (Attached) Doll.Damage(6f);
        }

        void OnCollisionEnter2D(Collision2D c)
        {
            if (c.contactCount == 0 || cool > 0f) return;
            Rigidbody2D o = c.rigidbody;
            if (o != null) { Limb mate = o.GetComponent<Limb>(); if (mate != null && mate.Doll == Doll) return; if (o.GetComponent<Weapon>() != null) return; }
            ContactPoint2D q = c.GetContact(0); float speed = Mathf.Abs(Vector2.Dot(c.relativeVelocity, q.normal));
            if (speed > 3f) Yard.Sound.Play("thud", Mathf.Clamp01(speed / 12f));
            if (speed < 7f) return;
            cool = 0.12f; float mass = o != null && o.bodyType == RigidbodyType2D.Dynamic ? Mathf.Clamp(Mathf.Sqrt(o.mass / 3f), 0.25f, 1.8f) : 1f, hit = (speed - 6f) * mass;
            Hurt(hit * 2.2f, Harm.Blunt, q.point, Vector2.zero); if (Attached) Doll.Stun(Mathf.Min(2.5f, hit * 0.12f));
            if (hit > 5f && Random.value < hit / 22f) Snap();
            if (hit > 16f && Kind == LimbKind.Head) Shatter(c.relativeVelocity.normalized); else if (hit > 22f && Random.value < 0.5f) Cut();
        }
    }

    // A whole character: twelve joints in the web version, ten hinged pieces here, plus the part that keeps it on its feet.
    public class Ragdoll : MonoBehaviour
    {
        // Standing strength. These are first guesses and have not been tuned in the editor yet.
        const float Stiff = 170f, Damping = 20f, LiftGain = 55f, LiftMax = 1.7f;

        public CharacterRow Row;
        public Color Fluid;
        public bool Bleeds;
        public readonly List<Limb> Limbs = new List<Limb>();
        public Limb ChestLimb, WaistLimb, HeadLimb, ArmR, ForeR;
        public int Team; public float Walk, ArmAim, ArmPower, Air = 10f; public bool Drowned;
        public SpriteRenderer Neck;
        public float Hp, Blood = 100f;
        public bool Alive = true;
        public int Facing = 1;
        float stun = 0.4f, strength, hurtT, groundT, groundDist = 99f, gait; int tick;
        static readonly RaycastHit2D[] hits = new RaycastHit2D[24];

        public bool Carrying { get { Fighter f = GetComponent<Fighter>(); return f != null && f.Held != null; } }
        public bool Conscious { get { return Alive && stun <= 0f && Blood >= 40f; } }
        public char Mood { get { return !Alive ? 'd' : hurtT > 0f || stun > 0.4f || Blood < 40f || (Time.time + Row.hp) % 3.7f < 0.11f ? 'b' : 'a'; } }

        public static Ragdoll Make(Yard yard, CharacterRow row, Vector2 feet, int order)
        {
            GameObject g = new GameObject(row.name); g.transform.SetParent(yard.Stage, false);
            Ragdoll d = g.AddComponent<Ragdoll>(); d.Row = row; d.Hp = row.hp; d.Bleeds = !string.IsNullOrEmpty(row.fluid);
            d.Fluid = Art.Hex(row.fluid, new Color(0.56f, 0.07f, 0.09f)); d.Facing = Random.value < 0.5f ? -1 : 1;
            d.Build(yard, feet, order); g.AddComponent<Fighter>().Doll = d; return d;
        }

        void Build(Yard yard, Vector2 feet, int order)
        {
            float s = Row.s, hr = 10f * Row.hs; int o = order * 20;
            // name, joint height above the floor, sideways shift, length, half width, mass: all in web units
            Limb chest = Part(yard, LimbKind.Chest, null, "chest", null, feet, 0, 65, 12, 6.5f, 2.4f, 0, o + 12);
            Limb waist = Part(yard, LimbKind.Waist, chest, "waist", null, feet, 0, 55, 13, 6f, 2.2f, 0, o + 10);
            Limb head = Part(yard, LimbKind.Head, chest, "head-a", null, feet, 0, 72 + hr, 0, hr, 1.2f, 0, o + 14);
            Limb armL = Part(yard, LimbKind.Upper, chest, "upper", null, feet, 0, 65, 17, 3.5f, 0.6f, -10, o + 0);
            Part(yard, LimbKind.Fore, armL, "fore", "hand", feet, 0, 48, 19, 3.2f, 0.5f, 4, o + 1);
            Limb legL = Part(yard, LimbKind.Thigh, waist, "thigh", null, feet, 0, 45, 20.4f, 4.4f, 1f, -7, o + 3);
            Part(yard, LimbKind.Shin, legL, "shin", "foot", feet, 0, 24.8f, 23, 4f, 0.9f, -5, o + 4);
            Limb legR = Part(yard, LimbKind.Thigh, waist, "thigh", null, feet, 0, 45, 20.4f, 4.4f, 1f, 7, o + 6);
            Part(yard, LimbKind.Shin, legR, "shin", "foot", feet, 0, 24.8f, 23, 4f, 0.9f, 5, o + 7);
            Limb armR = Part(yard, LimbKind.Upper, chest, "upper", null, feet, 0, 65, 17, 3.5f, 0.6f, 10, o + 15);
            ForeR = Part(yard, LimbKind.Fore, armR, "fore", "hand", feet, 0, 48, 19, 3.2f, 0.5f, -4, o + 16);
            ArmR = armR; ChestLimb = chest; WaistLimb = waist; HeadLimb = head;

            Neck = Picture(yard, chest.transform, Row.id + "/neck/", o + 11, Color.white);
            Neck.transform.localPosition = new Vector3(0f, Units.M((7f + hr) * 0.8f * s), 0f);

            // Pieces of one body pass through each other.
            for (int i = 0; i < Limbs.Count; i++)
                for (int j = i + 1; j < Limbs.Count; j++)
                    foreach (Collider2D a in Limbs[i].GetComponents<Collider2D>())
                        foreach (Collider2D b in Limbs[j].GetComponents<Collider2D>()) Physics2D.IgnoreCollision(a, b);
            foreach (Limb l in Limbs) l.Redraw();
        }

        SpriteRenderer Picture(Yard yard, Transform parent, string sprite, int order, Color tint)
        {
            GameObject g = new GameObject("picture"); g.transform.SetParent(parent, false);
            SpriteRenderer r = g.AddComponent<SpriteRenderer>(); r.sprite = yard.Art.Get(sprite); r.sortingOrder = order; r.color = tint; r.flipX = Facing < 0; return r;
        }

        Limb Part(Yard yard, LimbKind kind, Limb parent, string sprite, string tip, Vector2 feet, float x, float height, float length, float half, float mass, float rest, int order)
        {
            float s = Row.s; GameObject g = new GameObject(kind.ToString()); g.transform.SetParent(transform, false);
            g.transform.position = feet + new Vector2(Units.M(x * s), Units.M(height * s));
            Rigidbody2D rb = g.AddComponent<Rigidbody2D>(); rb.interpolation = RigidbodyInterpolation2D.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous; rb.SetDrag(0.05f, 0.6f);
            Color tint = kind != LimbKind.Chest && order % 20 < 5 ? new Color(0.78f, 0.79f, 0.82f) : Color.white; // far side a little darker

            if (kind == LimbKind.Head) { CircleCollider2D c = g.AddComponent<CircleCollider2D>(); c.radius = Units.M(half * s); c.sharedMaterial = yard.Skin; }
            else
            {
                float top = kind == LimbKind.Chest ? 6f : kind == LimbKind.Waist ? 2f : 0f;
                CapsuleCollider2D c = g.AddComponent<CapsuleCollider2D>(); c.direction = CapsuleDirection2D.Vertical; c.sharedMaterial = yard.Skin;
                c.size = new Vector2(Units.M(half * 2f * s), Units.M((length + top) * s)); c.offset = new Vector2(0f, Units.M((top - length) * 0.5f * s));
                if (kind == LimbKind.Shin)
                {
                    BoxCollider2D foot = g.AddComponent<BoxCollider2D>(); foot.sharedMaterial = yard.Skin;
                    foot.size = new Vector2(Units.M(13f * s), Units.M(5f * s)); foot.offset = new Vector2(Units.M(3f * s * Facing), Units.M(-22f * s));
                }
            }
            rb.mass = mass * s * s;

            Limb l = g.AddComponent<Limb>(); l.Doll = this; l.Kind = kind; l.Rb = rb; l.Parent = parent; l.Right = order % 20 >= 6; l.MainName = sprite; l.TipName = tip; l.Flammable = Row.flam;
            l.Length = Units.M(Mathf.Max(length, half) * s); l.Rest = rest * Facing;
            l.Main = Picture(yard, g.transform, Row.id + "/" + sprite + "/", order, tint);
            if (tip != null)
            {
                l.Tip = Picture(yard, g.transform, Row.id + "/" + tip + "/", order, tint);
                l.Tip.transform.localPosition = new Vector3(0f, -Units.M((kind == LimbKind.Fore ? 17.3f : 20.1f) * s), 0f);
            }
            if (parent != null)
            {
                Vector2 at = kind == LimbKind.Head ? feet + new Vector2(0f, Units.M(71f * s)) : (Vector2)g.transform.position;
                HingeJoint2D j = g.AddComponent<HingeJoint2D>(); j.connectedBody = parent.Rb; j.autoConfigureConnectedAnchor = false;
                j.anchor = g.transform.InverseTransformPoint(at); j.connectedAnchor = parent.transform.InverseTransformPoint(at); j.enableCollision = false;
                float r = kind == LimbKind.Head ? 45f : kind == LimbKind.Waist ? 40f : kind == LimbKind.Thigh ? 110f : kind == LimbKind.Shin ? 125f : kind == LimbKind.Fore ? 140f : 175f;
                j.limits = new JointAngleLimits2D { min = -r, max = r }; j.useLimits = true; l.Joint = j;
            }
            Limbs.Add(l); return l;
        }

        // The torn end where something came off.
        public void Stump(Limb on, string which, Vector2 at)
        {
            if (on == null) return;
            SpriteRenderer r = Picture(Yard.I, on.transform, Row.id + "/stump-" + which + "/", on.Main.sortingOrder + 1, Color.white);
            r.transform.position = at;
        }

        // Turns the whole body around.
        public void Face(float dx)
        {
            int f = dx < 0f ? -1 : 1; if (f == Facing) return;
            Facing = f; foreach (SpriteRenderer r in GetComponentsInChildren<SpriteRenderer>()) r.flipX = f < 0;
            foreach (Limb l in Limbs) { if (l == null) continue; l.Rest = -l.Rest; BoxCollider2D foot = l.GetComponent<BoxCollider2D>(); if (foot != null) foot.offset = new Vector2(-foot.offset.x, foot.offset.y); }
        }
        public void Push(Vector2 v) { foreach (Limb l in Limbs) if (l != null && l.Attached) l.Rb.AddVel(v); }

        public void Stun(float t) { stun = Mathf.Max(stun, t); }
        public void Damage(float amount)
        {
            if (!Alive || amount <= 0f) return;
            Hp -= amount * Row.armor; hurtT = 0.4f; if (amount > 12f) Stun(0.35f + amount * 0.012f);
            if (Hp <= 0f) Kill();
        }
        public void Kill() { Alive = false; Hp = 0f; strength = 0f; }

        public string Status()
        {
            if (!Alive) return Drowned ? "Drowned" : "Dead";
            int off = 0, broken = 0; foreach (Limb l in Limbs) { if (!l.Attached) off++; if (l.Broken) broken++; }
            string t = Mathf.CeilToInt(Hp / Row.hp * 100f) + "% health"; if (Bleeds && Blood < 99f) t += ", blood " + Mathf.CeilToInt(Blood) + "%";
            if (Blood < 40f) t += ", out cold"; if (broken > 0) t += ", " + broken + " broken"; if (off > 0) t += ", missing limbs"; return t;
        }

        public bool Whole { get { if (Limbs.Count < 11) return false; foreach (Limb l in Limbs) if (l.Off) return false; return true; } }

        public void Mend(float dt)
        {
            Hp = Mathf.Min(Row.hp, Hp + 45f * dt); Blood = Mathf.Min(100f, Blood + 40f * dt); stun = Mathf.Max(0f, stun - dt * 2f);
            foreach (Limb l in Limbs) { l.Bleed = 0f; l.Fire = 0f; l.Wound = Mathf.Max(0f, l.Wound - dt * 0.8f); if (l.Wound <= 0f) l.Broken = false; }
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime; Limbs.RemoveAll(l => l == null);
            if (ChestLimb == null || WaistLimb == null) return;
            stun -= dt; hurtT -= dt; groundT -= dt;
            if (Alive && Bleeds)
            {
                float leak = 0f; foreach (Limb l in Limbs) if (l.Attached) leak += l.Bleed;
                Blood = leak > 0.05f ? Blood - leak * 2.4f * dt : Mathf.Min(100f, Blood + 0.8f * dt); if (Blood < 14f) Kill();
            }
            if (++tick % 4 == 0) FeelGround();

            int legs = 0; foreach (Limb l in Limbs) if (l.Kind == LimbKind.Shin && l.Attached && !l.Broken && !l.Parent.Broken) legs++;
            bool can = Conscious && !WaistLimb.Off && legs == 2 && groundT > 0f && !Yard.I.Holding(this);
            strength = can ? Mathf.MoveTowards(strength, 1f, dt * 1.4f) : Mathf.MoveTowards(strength, 0f, dt * 5f);
            if (strength <= 0.01f) return;

            gait += Mathf.Abs(Walk) * dt * 5.2f / Mathf.Sqrt(Row.s);
            foreach (Limb l in Limbs)
            {
                if (!l.Attached || l.Broken) continue;
                float rest = l.Rest; bool arm = ArmPower > 0f && (l == ArmR || l == ForeR);
                if (Walk != 0f && (l.Kind == LimbKind.Thigh || l.Kind == LimbKind.Shin))
                {
                    float ph = gait + (l.Right ? Mathf.PI : 0f), way = Mathf.Sign(Walk); rest = way * 30f * Mathf.Sin(ph);
                    if (l.Kind == LimbKind.Shin) rest -= Facing * 45f * Mathf.Max(0f, Mathf.Cos(ph)); // the knee folds back while the leg swings forward
                }
                if (arm) rest = ArmAim;
                float err = Mathf.DeltaAngle(l.Rb.rotation, rest) * Mathf.Deg2Rad, spin = l.Rb.angularVelocity * Mathf.Deg2Rad, soft = arm ? Mathf.Max(0.25f, ArmPower * 2.2f) : l.Kind == LimbKind.Upper || l.Kind == LimbKind.Fore ? 0.25f : 1f;
                l.Rb.AddTorque(l.Rb.inertia * (arm && Carrying ? 3f : 1f) * (Stiff * soft * err - Damping * Mathf.Sqrt(soft) * spin) * strength);
            }
            // Pushes the chest up while it is lower than standing height, which is what gets a fallen body back up.
            float mass = 0f; foreach (Limb l in Limbs) if (l.Attached) mass += l.Rb.mass;
            float want = Units.M(64f * Row.s), low = want - groundDist, g = -Physics2D.gravity.y; Vector2 v = ChestLimb.Rb.Vel();
            if (g > 1f && low > 0.03f)
            {
                float lift = Mathf.Clamp(low * LiftGain - v.y * 5f, 0f, LiftMax * g) * mass * strength;
                ChestLimb.Rb.AddForce(Vector2.up * lift * 0.6f); WaistLimb.Rb.AddForce(Vector2.up * lift * 0.4f);
            }
            if (Walk != 0f) { float pull = Mathf.Clamp((Walk - v.x) * 14f, -22f, 22f) * mass * strength; ChestLimb.Rb.AddForce(Vector2.right * pull * 0.5f); WaistLimb.Rb.AddForce(Vector2.right * pull * 0.5f); }
            else if (Mathf.Abs(v.x) < 3f) { ChestLimb.Rb.AddForce(Vector2.left * v.x * mass * 1.5f * strength); WaistLimb.Rb.AddForce(Vector2.left * v.x * mass * 1.5f * strength); }
        }

        void FeelGround()
        {
            ContactFilter2D f = new ContactFilter2D(); f.useTriggers = false; groundDist = 99f;
            int n = Physics2D.Raycast(ChestLimb.transform.position, Vector2.down, f, hits, Units.M(78f * Row.s));
            for (int i = 0; i < n; i++)
            {
                Rigidbody2D rb = hits[i].rigidbody; Limb l = rb != null ? rb.GetComponent<Limb>() : null;
                if (l != null && l.Doll == this) continue;
                if (hits[i].distance < groundDist) groundDist = hits[i].distance;
            }
            if (groundDist < 90f) groundT = 0.25f;
        }
    }
}
