using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Flopyard
{
    // The hall itself: spawning, explosions, buildings, and everything a finger can do.
    public class Yard : MonoBehaviour
    {
        public static Yard I;

        public Art Art; public Fx Fx; public Synth Sound; public Ui Ui; public Transform Stage; public PhysicsMaterial2D Skin;
        public readonly List<Phys> All = new List<Phys>();
        public readonly List<Thing> Things = new List<Thing>();
        public readonly List<Ragdoll> Dolls = new List<Ragdoll>();

        public string Item = "human", Tool = "";       // Tool is empty while placing an item
        public Phys Selected; public Water Water; public Powers Powers;
        public bool Fighting = true; public Thing Driving; public float DriveX; public bool DriveJump;
        public bool Paused; public float Speed = 1f;

        const int MaxThings = 170, MaxDolls = 16, MaxDebris = 110;
        readonly Queue<GameObject> debris = new Queue<GameObject>();
        readonly Stack<GameObject> placed = new Stack<GameObject>();
        readonly List<Rope> ropes = new List<Rope>();
        readonly List<Joint2D> welds = new List<Joint2D>();
        PhysicsMaterial2D rough, bouncy, slick; Camera cam; Vector2 look; float size = 8f; int order; float settleT = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin() { new GameObject("Flopyard").AddComponent<Yard>(); }

        void Awake()
        {
            I = this; Application.targetFrameRate = 60; Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Physics2D.gravity = new Vector2(0f, -18f); Physics2D.velocityIterations = 10; Physics2D.positionIterations = 6;
            Art = new Art();
            Stage = Child("Stage").transform;
            Fx = Child("Effects").AddComponent<Fx>(); Fx.Init(Art);
            Sound = Child("Sound").AddComponent<Synth>(); Powers = Child("Powers").AddComponent<Powers>(); Water = Child("Water").AddComponent<Water>(); Water.Init(Art.White);
            Skin = new PhysicsMaterial2D("skin") { friction = 0.8f, bounciness = 0.05f }; rough = new PhysicsMaterial2D("rough") { friction = 0.6f, bounciness = 0.05f }; bouncy = new PhysicsMaterial2D("bouncy") { friction = 0.6f, bounciness = 0.7f }; slick = new PhysicsMaterial2D("slick") { friction = 0.08f, bounciness = 0.05f };
            BuildHall(); BuildCamera(); Ui = new Ui(this); SetSpeed();
            Fx.Gore = PlayerPrefs.GetInt("flopyard-gore", 1) == 1; Sound.On = PlayerPrefs.GetInt("flopyard-sound", 1) == 1;
            Spawn("human", new Vector2(-2.2f, 0f)); Spawn("robot", new Vector2(-0.9f, 0f));
            Spawn("crate", new Vector2(1.8f, 0.6f)); Spawn("crate", new Vector2(3f, 0.6f)); Spawn("crate", new Vector2(2.4f, 1.8f)); Spawn("pistol", new Vector2(0.4f, 0.3f));
        }
        void OnDestroy() { if (I == this) I = null; }

        GameObject Child(string n) { GameObject g = new GameObject(n); g.transform.SetParent(transform, false); return g; }

        void BuildHall()
        {
            GameObject hall = Child("Hall"); const float floorPixels = 60f;
            SpriteRenderer r = hall.AddComponent<SpriteRenderer>(); r.sortingOrder = -1000;
            r.sprite = Sprite.Create(Art.Hall, new Rect(0, 0, Art.Hall.width, Art.Hall.height), new Vector2(0.5f, floorPixels / Art.Hall.height), Units.PerMetre, 0, SpriteMeshType.FullRect);
            SpriteRenderer under = Child("Under").AddComponent<SpriteRenderer>(); under.sprite = Art.White; under.color = new Color(0.1f, 0.11f, 0.12f); under.sortingOrder = -1001; under.transform.position = new Vector3(0f, -21f, 0f); under.transform.localScale = new Vector3(200f, 40f, 1f);
            Wall(new Vector2(0f, -5f), new Vector2(90f, 10f)); Wall(new Vector2(-32f, 50f), new Vector2(4f, 110f)); Wall(new Vector2(32f, 50f), new Vector2(4f, 110f));
        }
        void Wall(Vector2 at, Vector2 s) { GameObject g = Child("Solid"); g.transform.position = at; BoxCollider2D b = g.AddComponent<BoxCollider2D>(); b.size = s; b.sharedMaterial = rough; }

        void BuildCamera()
        {
            cam = Camera.main;
            if (cam == null) { GameObject g = new GameObject("Main Camera"); g.tag = "MainCamera"; cam = g.AddComponent<Camera>(); }
            if (cam.GetComponent<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
            cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.4f, 0.43f, 0.42f); Home();
        }

        // ---- spawning ----
        public void Note(string text) { Ui.Note(text); }

        public GameObject Spawn(string id, Vector2 at)
        {
            CharacterRow c;
            if (Art.Characters.TryGetValue(id, out c))
            {
                if (Dolls.Count >= MaxDolls) { Note("That is enough characters. Delete one first."); return null; }
                Ragdoll d = Ragdoll.Make(this, c, new Vector2(at.x, Mathf.Max(0.02f, at.y)), Next()); Dolls.Add(d); return d.gameObject;
            }
            Thing t = SpawnThing(id, at); return t != null ? t.gameObject : null;
        }
        int Next() { order = (order + 1) % 200; return order; }

        public Thing SpawnThing(string id, Vector2 at)
        {
            ItemRow row;
            if (!Art.Items.TryGetValue(id, out row)) return null;
            if (Things.Count >= MaxThings) { Note("The hall is full. Delete something or press Clear."); return null; }
            float w = Units.M(row.w), h = Units.M(row.h);
            GameObject g = new GameObject(row.name); g.transform.SetParent(Stage, false); g.transform.position = new Vector3(at.x, Mathf.Max(at.y, h / 2f), 0f);
            Rigidbody2D rb = g.AddComponent<Rigidbody2D>(); rb.interpolation = RigidbodyInterpolation2D.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            Collider2D shape; PhysicsMaterial2D m = row.bounce > 0.3f ? bouncy : rough;
            if (row.round) { CircleCollider2D c = g.AddComponent<CircleCollider2D>(); c.radius = w / 2f; shape = c; } else { BoxCollider2D b = g.AddComponent<BoxCollider2D>(); b.size = new Vector2(w, h); shape = b; }
            shape.sharedMaterial = m; rb.mass = Mathf.Max(0.1f, row.mass);
            SpriteRenderer v = g.AddComponent<SpriteRenderer>(); v.sprite = Art.Get("item/" + id); v.sortingOrder = row.IsBlock ? -100 : row.weapon ? 4200 : Next() * 20 + 9;
            Thing t = g.AddComponent<Thing>(); t.Rb = rb; t.Shape = shape; t.View = v; t.Init(row);
            if (row.weapon) { t.Weapon = g.AddComponent<Weapon>(); t.Weapon.Thing = t; }
            if (id == "car") { g.AddComponent<Car>().Thing = t; shape.sharedMaterial = slick; t.Hp = t.MaxHp = 90f; }
            if (row.IsBlock) { rb.bodyType = RigidbodyType2D.Static; t.Standing = true; Unsettle(); }
            Things.Add(t); return t;
        }

        public void Debris(Sprite s, Vector2 at, float angle, Vector2 box, float mass, Vector2 vel)
        {
            while (debris.Count >= MaxDebris) { GameObject old = debris.Dequeue(); if (old != null) Destroy(old); }
            GameObject g = new GameObject("Rubble"); g.transform.SetParent(Stage, false); g.transform.position = at; g.transform.rotation = Quaternion.Euler(0, 0, angle);
            SpriteRenderer r = g.AddComponent<SpriteRenderer>(); r.sprite = s; r.sortingOrder = 4100;
            Rigidbody2D rb = g.AddComponent<Rigidbody2D>(); BoxCollider2D b = g.AddComponent<BoxCollider2D>(); b.size = box * 0.92f; b.sharedMaterial = rough; rb.mass = Mathf.Max(0.05f, mass);
            rb.SetVel(vel); rb.angularVelocity = Random.Range(-240f, 240f); g.AddComponent<Rubble>().Life = Random.Range(14f, 24f); debris.Enqueue(g);
        }

        public void Unsettle() { if (settleT < 0f) settleT = 0.08f; }

        public void Remove(Thing t)
        {
            if (t == null) return;
            if (t.Standing) Unsettle();
            t.Standing = false; if (Selected == t) Selected = null; if (Driving == t) Driving = null; LetGo(t.Rb); Things.Remove(t); Destroy(t.gameObject);
        }
        public void RemoveDoll(Ragdoll d)
        {
            if (d == null) return;
            foreach (Limb l in d.Limbs) { if (l == null) continue; LetGo(l.Rb); if (Selected == l) Selected = null; }
            Dolls.Remove(d); Destroy(d.gameObject);
        }
        public void Remove(Phys p) { Limb l = p as Limb; if (l != null) RemoveDoll(l.Doll); else Remove(p as Thing); }

        public void Clear()
        {
            CancelAct(); Selected = null; first = null; if (held != null) Drop();
            while (Things.Count > 0) Remove(Things[Things.Count - 1]);
            while (Dolls.Count > 0) RemoveDoll(Dolls[Dolls.Count - 1]);
            foreach (Rope r in ropes) if (r != null) Destroy(r.gameObject);
            foreach (GameObject g in debris) if (g != null) Destroy(g);
            ropes.Clear(); welds.Clear(); debris.Clear(); placed.Clear(); Fx.Wipe(); Powers.Wipe(); Water.Empty(); Driving = null; settleT = -1f;
        }

        public void LoadMap(MapRow m)
        {
            Clear(); int kept = MaxThings; float l = 999f, r = -999f, top = 0f;
            foreach (PlacedRow p in m.items)
            {
                Vector2 at = new Vector2(Units.M(p.x), Units.M(p.y));
                CharacterRow c; if (Art.Characters.TryGetValue(p.id, out c)) at.y = Mathf.Max(0.02f, at.y - Units.M(48f)) + 0.04f; // the web version places characters by their middle
                if (kept-- > 0) Spawn(p.id, at);
                l = Mathf.Min(l, at.x); r = Mathf.Max(r, at.x); top = Mathf.Max(top, at.y);
            }
            float aspect = (float)Screen.width / Screen.height; size = Mathf.Clamp(Mathf.Max((r - l + 2.5f) / 2f / aspect, (top + 5f) / 2f * 1.35f), 4f, 26f);
            look = new Vector2((l + r) / 2f, size * 0.62f); Note("Knock out what holds it up and the rest comes down.");
        }

        public void Undo()
        {
            while (placed.Count > 0)
            {
                GameObject g = placed.Pop(); if (g == null) continue;
                Ragdoll d = g.GetComponent<Ragdoll>(); if (d != null) RemoveDoll(d); else Remove(g.GetComponent<Thing>()); return;
            }
            Note("Nothing left to take back.");
        }

        // ---- teams ----
        public int Count(int team) { int n = 0; foreach (Ragdoll d in Dolls) if (d != null && d.Alive && d.Team == team) n++; return n; }
        public void SplitTeams()
        {
            List<Ragdoll> all = new List<Ragdoll>(); foreach (Ragdoll d in Dolls) if (d != null && d.Alive && d.ChestLimb != null) all.Add(d);
            if (all.Count < 2) { Note("Place at least two characters first."); return; }
            all.Sort((a, b) => a.ChestLimb.transform.position.x.CompareTo(b.ChestLimb.transform.position.x));
            for (int i = 0; i < all.Count; i++) all[i].Team = i < all.Count / 2 ? 1 : 2; Fighting = true; Note("Left side is Red, right side is Blue.");
        }
        public void ArmEveryone(bool guns)
        {
            string[] pool = guns ? new[] { "pistol", "revolver", "smg", "rifle", "shotgun" } : new[] { "sword", "axe", "bat", "machete", "mace", "cleaver", "hammer" }; int n = 0;
            foreach (Ragdoll d in Dolls.ToArray())
            {
                Fighter f = d != null ? d.GetComponent<Fighter>() : null; if (f == null || !d.Alive || f.Held != null || d.ChestLimb == null) continue;
                Thing t = SpawnThing(pool[Random.Range(0, pool.Length)], d.ChestLimb.transform.position); if (t == null) break; if (f.Take(t.Weapon)) n++; else Remove(t);
            }
            Note(n > 0 ? n + " armed." : "Nobody here can hold a weapon.");
        }

        // ---- explosions ----
        public void Explode(Vector2 at, float radius, float push, float damage)
        {
            Sound.Play("boom", Mathf.Clamp01(radius / 4f)); Fx.Blast(at, radius);
            Dictionary<Rigidbody2D, float> near = new Dictionary<Rigidbody2D, float>();
            foreach (Collider2D c in Physics2D.OverlapCircleAll(at, radius))
            {
                if (c.attachedRigidbody == null) continue;
                float f = 1f - Vector2.Distance(at, c.ClosestPoint(at)) / radius, old; if (f <= 0f) continue;
                if (!near.TryGetValue(c.attachedRigidbody, out old) || f > old) near[c.attachedRigidbody] = f;
            }
            Dictionary<Ragdoll, float> bodies = new Dictionary<Ragdoll, float>();
            foreach (KeyValuePair<Rigidbody2D, float> n in near)
            {
                Rigidbody2D rb = n.Key; if (rb == null) continue;
                float f = n.Value, k = Mathf.Clamp(1f / Mathf.Sqrt(rb.mass), 0.25f, 1.2f); Vector2 d = rb.worldCenterOfMass - at; d = d.sqrMagnitude > 0.0004f ? d.normalized : Vector2.up;
                rb.AddVel(Vector2.ClampMagnitude((d + Vector2.up * 0.3f) * Units.M(push) * f * k, 32f));
                Phys p = rb.GetComponent<Phys>(); if (p == null) continue;
                Limb l = p as Limb;
                if (l == null) { p.Blasted(at, f, damage * f, true); continue; }
                float best; if (!bodies.TryGetValue(l.Doll, out best) || f > best) bodies[l.Doll] = f;
                l.Blasted(at, f, damage > 40f ? damage : 0f, true);
            }
            foreach (KeyValuePair<Ragdoll, float> b in bodies) if (b.Key != null) { b.Key.Damage(damage * b.Value * 1.4f); b.Key.Stun(b.Value * 2.5f); }
        }
        public void FireBurst(Vector2 at, float radius)
        {
            Sound.Play("fire"); for (int i = 0; i < 14; i++) Fx.Fire(at + Random.insideUnitCircle * radius * 0.6f, 0.5f);
            for (int i = All.Count - 1; i >= 0; i--) if (Vector2.Distance(All[i].Middle, at) < radius + All[i].Extent) All[i].Ignite();
        }

        // ---- holding ----
        TargetJoint2D held; Rigidbody2D heldBody; Vector2 heldTarget;
        public bool IsHeld(Rigidbody2D rb) { return heldBody != null && heldBody == rb; }
        public bool Holding(Ragdoll d) { if (heldBody == null) return false; Limb l = heldBody.GetComponent<Limb>(); return l != null && l.Doll == d; }
        public void LetGo(Rigidbody2D rb) { if (rb != null && heldBody == rb) Drop(); }

        void Hold(Rigidbody2D rb, Vector2 at)
        {
            Drop(); if (rb == null || rb.bodyType != RigidbodyType2D.Dynamic) return;
            Weapon w = rb.GetComponent<Weapon>(); Limb l = rb.GetComponent<Limb>(); float mass = rb.mass; if (l != null) { mass = 0f; foreach (Limb q in l.Doll.Limbs) if (q != null) mass += q.Rb.mass; }
            held = rb.gameObject.AddComponent<TargetJoint2D>(); held.autoConfigureTarget = false; held.anchor = w != null ? w.Grip : (Vector2)rb.transform.InverseTransformPoint(at);
            held.target = heldTarget = at; held.frequency = 7f; held.dampingRatio = 1f; held.maxForce = 450f * mass; heldBody = rb;
            if (w != null) w.HoldAngle = rb.rotation;
        }
        void Drop() { if (held != null) Destroy(held); held = null; heldBody = null; }

        Rigidbody2D PickBody(Vector2 at, float radius)
        {
            Rigidbody2D best = null; float bd = float.MaxValue;
            foreach (Collider2D c in Physics2D.OverlapCircleAll(at, radius))
            {
                Rigidbody2D rb = c.attachedRigidbody; if (rb == null) continue;
                float d = Vector2.Distance(at, c.ClosestPoint(at)); if (rb.GetComponent<Weapon>() != null) d -= 0.05f; if (rb.GetComponent<Phys>() == null) d += 0.1f;
                if (d < bd) { bd = d; best = rb; }
            }
            return best;
        }
        Phys PickPhys(Vector2 at, float radius) { Rigidbody2D rb = PickBody(at, radius); return rb != null ? rb.GetComponent<Phys>() : null; }

        // ---- the action bar ----
        public string UseLabel()
        {
            Thing t = Selected as Thing; if (t == null) return null;
            if (t.Row.id == "car") return Driving == t ? "Leave" : "Drive";
            return t.Weapon != null && t.Row.gun ? "Fire" : t.Explodes ? (t.Fuse >= 0f ? "Lit" : "Set off") : null;
        }
        public void UseDown() { Thing t = Selected as Thing; if (t == null) return; if (t.Row.id == "car") Driving = Driving == t ? null : t; else if (t.Row.gun) t.Weapon.Fire(); else if (t.Explodes) t.SetOff(); }
        public void UseHeld() { Thing t = Selected as Thing; if (t != null && t.Row.gun && t.Row.auto) t.Weapon.Fire(); }
        public void Turn()
        {
            Thing t = Selected as Thing; if (t == null) return;
            if (t.Weapon != null && IsHeld(t.Rb)) t.Weapon.HoldAngle += 45f; else { t.transform.Rotate(0f, 0f, t.Row.weapon ? 45f : 15f); t.Rb.WakeUp(); }
        }
        public string SelectedName() { Limb l = Selected as Limb; Thing t = Selected as Thing; return l != null ? l.Doll.Row.name : t != null ? (t.Row.IsBlock ? char.ToUpper(t.Row.mat[0]) + t.Row.mat.Substring(1) : t.Row.name) : ""; }
        public string SelectedStatus() { Limb l = Selected as Limb; Thing t = Selected as Thing; return l != null ? l.Doll.Status() : t != null && t.Row.IsBlock ? Mathf.CeilToInt(Mathf.Max(0f, t.Hp / t.MaxHp) * 100f) + "% intact" : ""; }

        // ---- settings ----
        public void SetSpeed() { float s = Paused ? 0f : Speed; Time.timeScale = s; if (s > 0f) Time.fixedDeltaTime = s / 100f; }
        public void Choose(string item, string tool) { if (!string.IsNullOrEmpty(item)) Item = item; Tool = tool; first = null; }

        // ---- camera ----
        float PixelsPerMetre { get { return Screen.height / (2f * size); } }
        void Home() { float n = Mathf.Max(1f, Mathf.Round(Mathf.Min(Screen.width, Screen.height) / 390f)); size = Screen.height / (2f * Units.PerMetre * n); look = new Vector2(0f, size * 0.62f); }
        public void GoHome() { Home(); }
        Vector2 World(Vector2 screen) { return look + (screen - new Vector2(Screen.width, Screen.height) / 2f) / PixelsPerMetre; }
        void ZoomAt(Vector2 screen, float factor) { Vector2 a = World(screen); size = Mathf.Clamp(size / factor, 1.5f, 28f); look += a - World(screen); Clamp(); }
        void Clamp() { look.x = Mathf.Clamp(look.x, -30f, 30f); look.y = Mathf.Clamp(look.y, -4f, 50f); }
        void SnapZoom(Vector2 at) { float n = PixelsPerMetre / Units.PerMetre; if (n > 1f) ZoomAt(at, Mathf.Round(n) / n); } // whole pixels stay crisp
        void LateUpdate() { Vector2 j = Random.insideUnitCircle * Fx.Shake * 0.18f * (Paused ? 0f : 1f); cam.orthographicSize = size; cam.transform.position = new Vector3(look.x + j.x, look.y + j.y, -10f); }

        // ---- fingers ----
        const float HoldOff = 0.14f, PinchLimit = 0.38f; // seconds
        readonly Pointers pointers = new Pointers();
        readonly List<int> fingers = new List<int>();      // fingers on the hall, not on the menus
        int waiting = int.MinValue, acting = int.MinValue, aiming = int.MinValue; Vector2 waitAt; float downT; bool waitTap, spent, pinching, panning;
        Vector2 pinchMid, lastScreen, lastWorld, startWorld; float pinchDist; GameObject fresh; Rigidbody2D first; Vector2 firstAt; float healT;
        readonly HashSet<Limb> sliced = new HashSet<Limb>();

        static bool TapTool(string t) { return t == "punch" || t == "blast" || t == "weld" || t == "tie" || t == "pin" || t == "p-bolt" || t == "p-quake" || t == "p-ember" || t.StartsWith("team"); }
        float Reach { get { return 24f * Ui.Scale / PixelsPerMetre; } }

        void Update()
        {
            pointers.Poll();
            foreach (int id in pointers.Pressed) { if (Ui.Press(id, pointers.Now[id])) continue; fingers.Add(id); FingerDown(id, pointers.Now[id]); }
            foreach (KeyValuePair<int, Vector2> p in pointers.Now) if (!fingers.Contains(p.Key)) Ui.Drag(p.Key, p.Value);
            FingersMoved();
            foreach (int id in pointers.Released) { if (!fingers.Contains(id)) { Ui.Release(id); continue; } FingerUp(id); fingers.Remove(id); if (fingers.Count == 0) spent = false; }
            if (Mathf.Abs(pointers.Wheel) > 0.01f) ZoomAt(new Vector2(Screen.width, Screen.height) / 2f, pointers.Wheel > 0f ? 1.12f : 0.89f);
            DriveX = Driving == null ? 0f : (Ui.Held("right") ? 1f : 0f) - (Ui.Held("left") ? 1f : 0f); DriveJump = Driving != null && Ui.Held("jump");
            if (Driving != null && !Paused) { look.x = Mathf.Lerp(look.x, Driving.transform.position.x, 1f - Mathf.Exp(-4f * Time.unscaledDeltaTime)); Clamp(); }
            if (Ui.Held("use") || aiming != int.MinValue) UseHeld();
            if (settleT >= 0f && Time.deltaTime > 0f) { settleT -= Time.deltaTime; if (settleT < 0f && Structure.Settle(Things) > 2) Sound.Play("crumble", 0.8f); }
            for (int i = ropes.Count - 1; i >= 0; i--) if (ropes[i] == null) ropes.RemoveAt(i);
        }

        void OnApplicationFocus(bool focus) { if (!focus) CancelAct(); }

        void FingerDown(int id, Vector2 at)
        {
            if (fingers.Count == 1)
            {
                spent = false; downT = Time.unscaledTime;
                if (id == Pointers.Mouse) { Begin(id, at); return; }
                // Two fingers of a pinch never land together, so the first one waits a moment before it does anything.
                waiting = id; waitAt = at; waitTap = string.IsNullOrEmpty(Tool) ? false : TapTool(Tool); return;
            }
            if (spent || fingers.Count > 2) return;
            Weapon w = heldBody != null ? heldBody.GetComponent<Weapon>() : null;
            if (w != null && Time.unscaledTime - downT > PinchLimit) { aiming = id; Selected = w.Thing; AimAt(at); UseDown(); return; }
            waiting = int.MinValue; spent = true; // this whole gesture is only zoom and pan
            if (fresh != null && Time.unscaledTime - downT < PinchLimit) { Ragdoll d = fresh.GetComponent<Ragdoll>(); if (d != null) RemoveDoll(d); else Remove(fresh.GetComponent<Thing>()); }
            CancelAct(); pinching = true; Vector2 a = pointers.Now[fingers[0]], b = pointers.Now[fingers[1]]; pinchMid = (a + b) / 2f; pinchDist = Vector2.Distance(a, b);
        }

        void AimAt(Vector2 screen)
        {
            Weapon w = heldBody != null ? heldBody.GetComponent<Weapon>() : null; if (w == null) return;
            Vector2 d = World(screen) - (Vector2)w.transform.position; w.HoldAngle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
        }

        void FingersMoved()
        {
            Vector2 p;
            if (aiming != int.MinValue && pointers.Now.TryGetValue(aiming, out p)) AimAt(p);
            if (pinching && fingers.Count >= 2)
            {
                Vector2 a, b; if (!pointers.Now.TryGetValue(fingers[0], out a) || !pointers.Now.TryGetValue(fingers[1], out b)) return;
                Vector2 mid = (a + b) / 2f; float d = Vector2.Distance(a, b); look -= (mid - pinchMid) / PixelsPerMetre; ZoomAt(mid, d / Mathf.Max(1f, pinchDist)); pinchMid = mid; pinchDist = d; return;
            }
            if (spent) return;
            if (waiting != int.MinValue && pointers.Now.TryGetValue(waiting, out p))
            {
                float far = Vector2.Distance(p, waitAt) / Ui.Scale, t = Time.unscaledTime - downT;
                if (waitTap) { if (far > 24f) waiting = int.MinValue; }
                else if (t > HoldOff || (far > 14f && t > 0.07f)) { int id = waiting; waiting = int.MinValue; Begin(id, waitAt); }
            }
            if (acting != int.MinValue && pointers.Now.TryGetValue(acting, out p)) Move(p);
        }

        void FingerUp(int id)
        {
            if (id == aiming) { aiming = int.MinValue; return; }
            if (id == waiting) { waiting = int.MinValue; if (!spent) { Begin(id, waitAt); EndAct(); } return; }
            if (pinching) { pinching = false; SnapZoom(pinchMid); }
            if (id == acting) EndAct();
            aiming = int.MinValue;
        }
        void CancelAct() { if (Powers != null) Powers.Stop(); waiting = acting = aiming = int.MinValue; panning = false; fresh = null; Drop(); }
        void EndAct() { if (acting != int.MinValue && Tool.StartsWith("p-") && !TapTool(Tool)) Powers.Cast(Tool, startWorld, lastWorld); acting = int.MinValue; panning = false; fresh = null; sliced.Clear(); Drop(); }

        void Begin(int id, Vector2 screen)
        {
            Vector2 at = World(screen); acting = id; lastScreen = screen; lastWorld = startWorld = at; fresh = null; healT = 0f;
            if (string.IsNullOrEmpty(Tool))
            {
                Thing near = PickPhys(at, 6f * Ui.Scale / PixelsPerMetre) as Thing;
                if (near != null && near.Weapon != null && near.Row.id == Item) { Selected = near; Hold(near.Rb, at); return; } // pick a dropped weapon back up
                CharacterRow c; bool doll = Art.Characters.TryGetValue(Item, out c);
                GameObject g = Spawn(Item, doll ? at - new Vector2(0f, Units.M(60f * c.s)) : at); if (g == null) return;
                Sound.Play("pop", 0.6f); placed.Push(g); fresh = g; Ragdoll d = g.GetComponent<Ragdoll>();
                if (d != null) { Selected = d.ChestLimb; Hold(d.ChestLimb.Rb, d.ChestLimb.Middle); } else { Thing t = g.GetComponent<Thing>(); Selected = t; Hold(t.Rb, t.transform.position); }
                return;
            }
            Rigidbody2D rb = PickBody(at, Reach); Phys p = rb != null ? rb.GetComponent<Phys>() : null;
            if (Tool.StartsWith("p-")) { if (TapTool(Tool)) Powers.Cast(Tool, at, at); return; }
            if (Tool.StartsWith("team")) { Limb l = p as Limb; if (l == null) Note("Tap a character."); else { l.Doll.Team = Tool[4] - '0'; Note("Team: " + Fighter.Names[l.Doll.Team]); Sound.Play("pop", 0.5f); } return; }
            switch (Tool)
            {
                case "grab": if (rb != null && rb.bodyType == RigidbodyType2D.Dynamic) { Selected = p; Hold(rb, at); } else { if (p != null) Selected = p; else Selected = null; panning = true; } break;
                case "pan": panning = true; break;
                case "punch": Punch(at); break;
                case "blast": Explode(at, 3.4f, 1600f, 60f); break;
                case "erase": if (rb != null) Erase(rb); break;
                case "pin": if (p != null) TogglePin(p); break;
                case "weld": case "tie": Join(rb, at); break;
            }
        }

        void Move(Vector2 screen)
        {
            Vector2 at = World(screen);
            if (panning) { look -= (screen - lastScreen) / PixelsPerMetre; Clamp(); lastScreen = screen; return; }
            if (held != null) { heldTarget = new Vector2(at.x, Mathf.Max(0.05f, at.y)); held.target = heldTarget; }
            float dt = Time.deltaTime;
            if (Tool.StartsWith("p-")) { lastWorld = at; if (dt > 0f) Powers.Hold(Tool, at, dt); return; }
            if (Tool == "erase") { Rigidbody2D rb = PickBody(at, Reach * 0.4f); if (rb != null) Erase(rb); }
            else if (Tool == "cut" && (at - lastWorld).sqrMagnitude > 0.0025f) { Slice(lastWorld, at); lastWorld = at; }
            else if (Tool == "fire" && dt > 0f) { Fx.Fire(at, 0.3f); foreach (Collider2D c in Physics2D.OverlapCircleAll(at, 0.45f)) { Phys p = c.GetComponentInParent<Phys>(); if (p != null) p.Ignite(); } }
            else if (Tool == "heal" && dt > 0f) Heal(at, dt);
            else if ((Tool == "fan" || Tool == "magnet") && dt > 0f)
                foreach (Collider2D c in Physics2D.OverlapCircleAll(at, 5f))
                {
                    Rigidbody2D rb = c.attachedRigidbody; if (rb == null) continue;
                    Vector2 d = rb.worldCenterOfMass - at; float f = 1f - Mathf.Clamp01(d.magnitude / 5f);
                    if (Tool == "fan") rb.AddVel(d.normalized * f * 60f * dt); else rb.AddVel((-d * 45f - rb.Vel() * 6f) * f * dt - Physics2D.gravity * f * dt);
                }
        }

        // ---- tools ----
        void Punch(Vector2 at)
        {
            Sound.Play("thud"); HashSet<Rigidbody2D> done = new HashSet<Rigidbody2D>();
            foreach (Collider2D c in Physics2D.OverlapCircleAll(at, 1.1f))
            {
                Rigidbody2D rb = c.attachedRigidbody; if (rb == null || !done.Add(rb)) continue;
                Vector2 d = (rb.worldCenterOfMass - at).normalized; rb.AddVel(d * 11f + Vector2.up * 2f);
                Phys p = rb.GetComponent<Phys>(); if (p != null) p.Hurt(p is Limb ? 4f : 14f, Harm.Blunt, rb.worldCenterOfMass, d);
            }
        }
        void Erase(Rigidbody2D rb) { Fx.Dust(rb.worldCenterOfMass, 0.4f); Phys p = rb.GetComponent<Phys>(); if (p != null) Remove(p); else { LetGo(rb); Destroy(rb.gameObject); } }
        void TogglePin(Phys p)
        {
            Thing t = p as Thing; if (t != null && t.Standing) { Note("That piece is part of a building."); return; }
            bool pin = p.Rb.bodyType == RigidbodyType2D.Dynamic; p.Rb.bodyType = pin ? RigidbodyType2D.Static : RigidbodyType2D.Dynamic; Sound.Play("clack"); Note(pin ? "Pinned." : "Unpinned.");
        }
        void Join(Rigidbody2D rb, Vector2 at)
        {
            if (rb == null) { first = null; return; }
            if (first == null) { first = rb; firstAt = rb.transform.InverseTransformPoint(at); Note("Now tap the second thing."); return; }
            if (first == rb) { first = null; Note("Pick two different things."); return; }
            if (Tool == "weld") { FixedJoint2D j = first.gameObject.AddComponent<FixedJoint2D>(); j.connectedBody = rb; welds.Add(j); Note("Welded."); }
            else { Rope r = Child("Rope").AddComponent<Rope>(); r.Init(first, firstAt, rb, rb.transform.InverseTransformPoint(at), Art.White); ropes.Add(r); Note("Tied."); }
            Sound.Play("weld"); first = null;
        }
        void Slice(Vector2 a, Vector2 b)
        {
            Fx.Line(a, b, 0.05f, new Color(0.95f, 0.95f, 0.9f, 0.8f), 0.12f);
            foreach (Rope r in ropes) if (r != null && r.Crosses(a, b)) { Sound.Play("slice"); Destroy(r.gameObject); }
            foreach (RaycastHit2D h in Physics2D.LinecastAll(a, b))
            {
                Limb l = h.rigidbody != null ? h.rigidbody.GetComponent<Limb>() : null;
                for (int i = welds.Count - 1; i >= 0; i--) { Joint2D j = welds[i]; if (j == null) welds.RemoveAt(i); else if (h.rigidbody != null && (j.attachedRigidbody == h.rigidbody || j.connectedBody == h.rigidbody)) { Destroy(j); welds.RemoveAt(i); Sound.Play("clack"); } }
                if (l == null || !sliced.Add(l)) continue;
                l.Hurt(28f, Harm.Cut, h.point, (b - a).normalized); l.Cut();
            }
        }
        void Heal(Vector2 at, float dt)
        {
            Limb l = PickPhys(at, Reach) as Limb; if (l == null) { healT = 0f; return; }
            Ragdoll d = l.Doll; Selected = l; d.Mend(dt); healT += dt;
            if (healT < 0.7f || (d.Alive && d.Whole)) return;
            healT = 0f; string id = d.Row.id; Vector2 p = d.ChestLimb != null ? (Vector2)d.ChestLimb.transform.position : at; RemoveDoll(d); // too far gone: build a new body in the same place
            GameObject g = Spawn(id, new Vector2(p.x, Mathf.Max(0.05f, p.y - 1.3f))); if (g != null) { placed.Push(g); Selected = g.GetComponent<Ragdoll>().ChestLimb; } Sound.Play("weld");
        }

        void OnGUI() { if (Ui != null) Ui.Draw(); }
    }

    // A rope only pulls: it can go slack.
    public class Rope : MonoBehaviour
    {
        Rigidbody2D a, b; Vector2 la, lb; DistanceJoint2D joint; SpriteRenderer view;
        public void Init(Rigidbody2D first, Vector2 localA, Rigidbody2D second, Vector2 localB, Sprite white)
        {
            a = first; b = second; la = localA; lb = localB;
            joint = a.gameObject.AddComponent<DistanceJoint2D>(); joint.autoConfigureConnectedAnchor = false; joint.autoConfigureDistance = false; joint.connectedBody = b; joint.anchor = la; joint.connectedAnchor = lb;
            joint.distance = Vector2.Distance(A, B); joint.maxDistanceOnly = true; joint.enableCollision = true;
            view = gameObject.AddComponent<SpriteRenderer>(); view.sprite = white; view.color = new Color(0.56f, 0.5f, 0.38f); view.sortingOrder = 4300; Update();
        }
        Vector2 A { get { return a.transform.TransformPoint(la); } }
        Vector2 B { get { return b.transform.TransformPoint(lb); } }
        void Update()
        {
            if (a == null || b == null || joint == null) { Destroy(gameObject); return; }
            Vector2 p = A, q = B, d = q - p; transform.position = (p + q) / 2f; transform.localScale = new Vector3(d.magnitude, 0.05f, 1f); transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }
        void OnDestroy() { if (joint != null) Destroy(joint); }
        public bool Crosses(Vector2 p, Vector2 q)
        {
            if (a == null || b == null) return false;
            Vector2 r = A, s = B; return Side(p, q, r) * Side(p, q, s) < 0f && Side(r, s, p) * Side(r, s, q) < 0f;
        }
        static float Side(Vector2 a, Vector2 b, Vector2 c) { return (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x); }
    }
}
