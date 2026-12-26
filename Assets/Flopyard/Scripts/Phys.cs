using UnityEngine;

namespace Flopyard
{
    public enum Harm { Blunt, Cut, Hole, Torn, Burn }

    // Anything in the hall that has a body, can be hurt and can catch fire.
    public abstract class Phys : MonoBehaviour
    {
        public Rigidbody2D Rb;
        public bool Flammable;
        public float Fire;
        float spreadT, flickerT;

        protected Yard Yard { get { return Yard.I; } }
        public virtual Vector2 Middle { get { return Rb.worldCenterOfMass; } }
        public abstract float Extent { get; }
        public abstract void Hurt(float amount, Harm how, Vector2 at, Vector2 dir);
        public abstract void Blasted(Vector2 from, float strength, float damage, bool fireball);

        protected virtual void OnEnable() { if (Yard.I != null) Yard.I.All.Add(this); }
        protected virtual void OnDisable() { if (Yard.I != null) Yard.I.All.Remove(this); }

        public void Ignite() { if (Flammable) Fire = Mathf.Max(Fire, Random.Range(2.5f, 4f)); }

        protected void Burn(float dt)
        {
            if (Fire <= 0f) return;
            Fire -= dt; flickerT -= dt; spreadT -= dt;
            Vector2 p = Middle + Random.insideUnitCircle * Extent * 0.6f;
            if (flickerT <= 0f) { flickerT = 0.07f; Yard.Fx.Fire(p, Random.Range(0.18f, 0.34f)); if (Random.value < 0.15f) Yard.Fx.Smoke(p, 0.3f); }
            Hurt(9f * dt, Harm.Burn, p, Vector2.zero);
            if (spreadT > 0f || this == null) return;
            spreadT = Random.Range(0.35f, 0.7f); Yard.Sound.Play("fire", 0.35f);
            Collider2D[] near = Physics2D.OverlapCircleAll(Middle, Extent + 0.15f);
            foreach (Collider2D c in near)
            {
                Phys q = c.GetComponentInParent<Phys>();
                if (q != null && q != this && q.Flammable && q.Fire <= 0f && Random.value < 0.4f) q.Ignite();
            }
        }
    }
}
