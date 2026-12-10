using System.Collections.Generic;
using UnityEngine;

namespace MW
{
    public class Surface
    {
        public Surf kind; public bool slippery; public float bounce;
    }

    /// One piece of junk in the spire. Holds what it's made of, and runs its mechanic (bobbing, spinning, crumbling...).
    public class Piece : MonoBehaviour
    {
        public PieceDef def; public Zone zone; public int node = -1;
        public int id = -1;                 // index in Course.pieces, set by Course.Register; saves name pieces by it
        public Surface surface = new Surface();
        public Transform model, mover;      // model: the imported mesh; mover: the transform the mechanic moves
        public bool moving;                 // Wick should ride it
        public Mech mech;
        public float phase, speed = 1, amp = 1;
        public Vector3 axis = Vector3.up, basePos; public Quaternion baseRot;
        public Bounds bounds;
        public List<Collider> colliders = new List<Collider>();
        public List<Renderer> renderers = new List<Renderer>();
        // per-mechanic state
        float stood, standTime, gone, sink, lastLand = -9, charge, fallVel; bool falling;
        Vector3 iciclePos; AudioSource loop;
        static readonly Dictionary<int, Piece> byCollider = new Dictionary<int, Piece>();
        public static readonly List<Piece> Active = new List<Piece>();
        public static readonly List<Piece> Volumes = new List<Piece>();   // updrafts, horns, lightning, icicles

        public static Piece Of(Collider c)
        {
            if (!c) return null;
            int id = c.GetInstanceID();
            if (byCollider.TryGetValue(id, out var p)) return p;
            p = c.GetComponentInParent<Piece>(); byCollider[id] = p; return p;
        }

        public void Begin()
        {
            mover ??= model;
            basePos = mover.localPosition; baseRot = mover.localRotation;
            surface.kind = def.surf;
            switch (mech)
            {
                case Mech.Bob: moving = true; amp = .35f; speed = (Mathf.PI * 2) / 4.2f; break;
                case Mech.Sway: moving = true; amp = 1; speed = (Mathf.PI * 2) / 5.5f; break;
                case Mech.Spin: moving = true; break;
                case Mech.Swing: moving = true; speed = (Mathf.PI * 2) / 4.6f; break;
                case Mech.Drift: moving = true; speed = (Mathf.PI * 2) / 11f; break;
                case Mech.Bounce: surface.bounce = def.model.Contains("small") || def.model == "toadstool" ? 15.5f : def.model == "bedsheet" ? 16 : 17.5f; break;
                case Mech.Bell: surface.bounce = 13f; moving = true; break;
                case Mech.Sink: moving = true; break;
                case Mech.Flap: moving = true; break;
                case Mech.Slippery: surface.slippery = true; break;
                case Mech.Crumble: break;
            }
            if (def.surf == Surf.Ice) surface.slippery = true;
            if (mech is Mech.Updraft or Mech.Horn or Mech.Lightning or Mech.Icicle or Mech.MothGlass) Volumes.Add(this);
            if (moving) foreach (var c in colliders) { var rb = c.gameObject.Get<Rigidbody>(); rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.None; }
            Active.Add(this);
            if (mech == Mech.Icicle) iciclePos = mover.localPosition;
        }

        void OnDestroy() { Active.Remove(this); Volumes.Remove(this); }

        /// Mechanics run before Wick moves (see World.Tick), so he rides the new positions.
        public void Tick(float t, float dt)
        {
            switch (mech)
            {
                case Mech.Bob:
                    mover.localPosition = basePos + Vector3.up * Mathf.Sin(t * speed + phase) * amp;
                    mover.localRotation = baseRot * Quaternion.Euler(Mathf.Sin(t * speed * .8f + phase) * 4, 0, Mathf.Cos(t * speed * .7f + phase) * 5);
                    break;
                case Mech.Sway:
                    mover.localPosition = basePos + new Vector3(Mathf.Sin(t * speed + phase) * .9f, Mathf.Sin(t * speed * 1.7f + phase) * .35f, 0) * amp;
                    mover.localRotation = baseRot * Quaternion.Euler(Mathf.Sin(t * speed * 1.3f + phase) * 7 * amp, 0, Mathf.Sin(t * speed + phase + 1) * 9 * amp);
                    break;
                case Mech.Spin:
                    mover.localRotation = Quaternion.AngleAxis(t * speed + phase, axis) * baseRot;
                    break;
                case Mech.Swing:
                    mover.localRotation = Quaternion.AngleAxis(Mathf.Sin(t * speed + phase) * amp, axis) * baseRot;
                    break;
                case Mech.Drift:
                    mover.localPosition = basePos + new Vector3(Mathf.Sin(t * speed + phase) * 2.6f * amp, Mathf.Sin(t * speed * 2 + phase) * .6f, Mathf.Sin(t * speed * .5f + phase) * 1.4f * amp);
                    break;
                case Mech.Flap:
                {
                    // open 3.4 s, close 0.9 s, shut 1.6 s, open 0.9 s
                    float c = Mathf.Repeat(t + phase, 6.8f), k;
                    if (c < 3.4f) k = 0; else if (c < 4.3f) k = Smooth((c - 3.4f) / .9f); else if (c < 5.9f) k = 1; else k = 1 - Smooth((c - 5.9f) / .9f);
                    if (flaps != null)
                        for (int i = 0; i < flaps.Length; i++) flaps[i].localRotation = Quaternion.AngleAxis(k * 82, flapAxes[i]) * flapRest[i];
                    if (c >= 3.4f && c - dt < 3.4f) Sfx.At("book_flap", transform.position, .8f);
                    break;
                }
                case Mech.Sink:
                {
                    float max = def.model.StartsWith("piano") ? .32f : 2.6f, rate = def.model.StartsWith("piano") ? 2.5f : .55f;
                    sink = stood > 0 ? Mathf.Min(max, sink + rate * dt) : Mathf.Max(0, sink - (rate * 1.4f) * dt);
                    mover.localPosition = basePos + Vector3.down * sink + (def.model == "lily_pad" ? Vector3.up * Mathf.Sin(t * 1.1f + phase) * .12f : Vector3.zero);
                    break;
                }
                case Mech.Bell:
                    mover.localRotation = baseRot * Quaternion.Euler(Mathf.Sin(t * 3) * Mathf.Exp(-(t - lastLand) * 1.5f) * 6, 0, 0);
                    break;
                case Mech.Crumble:
                    if (gone > 0)
                    {
                        gone -= dt;
                        if (gone <= 0) Show(true);
                    }
                    else if (stood > 0)
                    {
                        standTime += dt;
                        mover.localPosition = basePos + Random.insideUnitSphere * .04f * standTime;
                        if (standTime > .75f) { Show(false); gone = 3.6f; standTime = 0; Sfx.At("crumble", transform.position); Fx.Burst(transform.position + Vector3.up, new Color(1, .97f, .9f), 30); }
                    }
                    else { standTime = Mathf.Max(0, standTime - dt); mover.localPosition = basePos; }
                    break;
                case Mech.Lightning: Lightning(t, dt); break;
                case Mech.Icicle: Icicle(dt); break;
                case Mech.MothGlass:
                {
                    var w = Wick.I; if (!w) break;
                    bool on = bounds.SqrDistance(w.transform.position + Vector3.up * .6f) < w.lanternRadius * w.lanternRadius * .8f;
                    if (on != colliders[0].enabled) { foreach (var c in colliders) c.enabled = on; if (on) Sfx.At("glass_shimmer", transform.position, .35f); }
                    break;
                }
            }
            stood = Mathf.Max(0, stood - dt);
            Volume(dt);
        }

        /// Puts a moving piece where its mechanic has it at time t, so a resumed save stands on the piece where it is now
        /// rather than where it rested while the course was built.
        public void Pose(float t) { if (moving && mover) Tick(t, 0); }

        static float Smooth(float x) => x * x * (3 - 2 * x);
        public Transform[] flaps; public Vector3[] flapAxes; public Quaternion[] flapRest;

        void Show(bool on)
        {
            foreach (var r in renderers) r.enabled = on;
            foreach (var c in colliders) c.enabled = on;
            mover.localPosition = basePos;
        }

        public void Stand(Wick w, float dt) { stood = .12f; }
        public void Land(Wick w, float speed)
        {
            stood = .12f;
            if (mech == Mech.Sink && def.model.StartsWith("piano")) Sfx.At(new[] { "piano_c", "piano_e", "piano_g" }[Mathf.Abs(node) % 3], transform.position, .9f);
        }
        public void Bounced(Wick w)
        {
            lastLand = Time.time;
            if (mech == Mech.Bell) Sfx.At("bell_ring", transform.position, 1);
            else Sfx.At(def.surf == Surf.Soft && !def.model.StartsWith("drum") ? "bounce_soft" : "bounce_drum", transform.position, 1);
            if (mover && def.part != null) StartCoroutine(Squash());
            In.Rumble(.2f, .3f, .12f);
        }
        System.Collections.IEnumerator Squash()
        {
            for (float t = 0; t < .5f; t += Time.deltaTime)
            {
                float k = Mathf.Sin(t * 26) * Mathf.Exp(-t * 7) * .25f;
                mover.localScale = new Vector3(1 + k * .3f, 1 + k * .3f, 1 - k);
                yield return null;
            }
            mover.localScale = Vector3.one;
        }

        // ---- volumes: updrafts, horns, lightning, icicles ----
        public float volRadius = 1.7f, volHeight = 14;
        public Vector3 volBase;     // world point at the bottom centre of an updraft column, or a horn's mouth
        public Vector3 volDir;      // horn blast direction

        void Volume(float dt)
        {
            var w = Wick.I; if (!w) return;
            Vector3 p = w.transform.position + Vector3.up * .5f;
            if (mech == Mech.Updraft)
            {
                Vector3 d = p - volBase;
                // the hot air only carries you if you hold your lantern up into it (hold jump); it fills the lantern too
                if (d.y > -.5f && d.y < volHeight && d.Flat().sqrMagnitude < volRadius * volRadius)
                {
                    w.hotAirAt = Time.time;
                    w.heat = Mathf.Min(Wick.HeatMax, w.heat + dt * 1.5f);
                    if (In.Jump && w.stun <= 0) w.updraft = Mathf.Max(w.updraft, 52f * (1 - Mathf.Clamp01((d.y - volHeight * .7f) / (volHeight * .3f))));
                }
            }
            else if (mech == Mech.Horn)
            {
                float c = Mathf.Repeat(Time.time + phase, 5.5f);
                if (c > 4f)
                {
                    if (c - dt <= 4f) Sfx.At("horn_blast", volBase, 1);
                    Vector3 d = p - volBase; float along = Vector3.Dot(d, volDir);
                    if (along > 0 && along < 14 && (d - volDir * along).sqrMagnitude < 9) w.extForce += volDir * 26f;
                }
            }
        }

        void Lightning(float t, float dt)
        {
            var w = Wick.I; if (!w) return;
            float c = Mathf.Repeat(t + phase, 7.5f);
            Vector3 top = volBase;
            if (c > 5f && c < 6.4f)
            {
                if (charge == 0) { loop = Sfx.Loop3D("rod_hum_loop", top, .7f); }
                charge = (c - 5f) / 1.4f;
                Fx.Spark(top + Random.insideUnitSphere * .6f, charge);
            }
            else if (charge > 0)
            {
                charge = 0; if (loop) { loop.Stop(); Destroy(loop.gameObject, .1f); loop = null; }
                // strike
                Sfx.At("thunder_strike", top, 1); Sky.Flash(1); Fx.Bolt(top + Vector3.up * 40, top);
                Vector3 d = (w.transform.position - top); d.y = 0;
                if (d.magnitude < 4.2f && w.transform.position.y > top.y - 7 && w.transform.position.y < top.y + 4)
                    w.Knock((d.sqrMagnitude > .01f ? d.normalized : Random.onUnitSphere.Flat().normalized) * 11 + Vector3.up * 9, .45f);
            }
            if (rodGlow) rodGlow.SetColor("_Emission", Color.Lerp(Color.black, new Color(.6f, .8f, 2.5f), charge * charge));
        }
        public Material rodGlow;

        void Icicle(float dt)
        {
            var w = Wick.I; if (!w) return;
            if (gone > 0) { gone -= dt; if (gone <= 0) { mover.localPosition = iciclePos; Show(true); falling = false; standTime = 0; } return; }
            Vector3 tip = mover.position; Vector3 d = w.transform.position - tip;
            if (!falling)
            {
                if (d.Flat().magnitude < 2.4f && d.y < 0 && d.y > -12) standTime += dt; else standTime = Mathf.Max(0, standTime - dt * .5f);
                mover.localPosition = iciclePos + (standTime > 0 ? Random.insideUnitSphere * .03f : Vector3.zero);
                if (standTime > .5f) { falling = true; fallVel = 0; Sfx.At("ice_crack", tip, 1); }
            }
            else
            {
                fallVel += 30 * dt; Vector3 step = Vector3.down * fallVel * dt;
                mover.position += step;
                Vector3 low = mover.position + Vector3.down * 1.2f;
                if ((w.transform.position + Vector3.up * .6f - low).sqrMagnitude < 1.1f)
                {
                    w.Knock(d.Flat().normalized * 6 + Vector3.down * 8, .4f);
                    Smash(); return;
                }
                if (Physics.Raycast(low, Vector3.down, fallVel * dt + .1f, Wick.Mask, QueryTriggerInteraction.Ignore) || mover.position.y < iciclePos.y + transform.position.y - 40) Smash();
            }
        }
        void Smash()
        {
            Sfx.At("icicle_fall", mover.position, 1); Fx.Burst(mover.position + Vector3.down, new Color(.8f, .95f, 1f), 26);
            Show(false); gone = 5f; falling = false;
        }
    }
}
