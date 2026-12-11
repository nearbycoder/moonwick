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
        // what casts its shadow, and how when it does: its own renderers, or their shadows-only twins (Kit.ShadowProxies)
        public List<Renderer> casters = new List<Renderer>(); public List<UnityEngine.Rendering.ShadowCastingMode> casterModes = new List<UnityEngine.Rendering.ShadowCastingMode>();
        public bool casting = true;         // phones turn this off for junk far from Wick (World.NearShadows)
        // per-mechanic state
        float stood, standTime, gone, sink, lastLand = -9, charge, fallVel, struck = -9, regrow = 1; bool falling, touched;
        Vector3 iciclePos, baseScale = Vector3.one; AudioSource loop; float emit;
        public Renderer reach;              // a lightning rod's knock tube
        static MaterialPropertyBlock mpb;
        public static int IcicleKnocks, IcicleDrops, HornBlasts;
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
            Course.LogBegin(this);
            mover ??= model;
            basePos = mover.localPosition; baseRot = mover.localRotation; baseScale = mover.localScale;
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
                case Mech.Horn: moving = true; break;   // it swells as it breathes in, so it carries whoever stands on it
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
                {
                    mover.localPosition = basePos + new Vector3(Mathf.Sin(t * speed + phase) * .9f, Mathf.Sin(t * speed * 1.7f + phase) * .35f, 0) * amp;
                    var rot = baseRot * Quaternion.Euler(Mathf.Sin(t * speed * 1.3f + phase) * 7 * amp, 0, Mathf.Sin(t * speed + phase + 1) * 9 * amp);
                    // in a gust the kites lean away from the wind, a beat before it reaches you
                    if (Gust.Strength > 0 && zone != null && zone.wind > 0 && mover.parent)
                    {
                        Vector3 ax = mover.parent.InverseTransformDirection(Vector3.Cross(Vector3.up, Gust.Dir));
                        rot = Quaternion.AngleAxis(Gust.Strength * 14 * (1 + .15f * Mathf.Sin(t * 9 + phase)), ax) * rot;
                    }
                    mover.localRotation = rot;
                    Creak(t, dt, speed, .3f);
                    break;
                }
                case Mech.Spin:
                    mover.localRotation = Quaternion.AngleAxis(t * speed + phase, axis) * baseRot;
                    break;
                case Mech.Swing:
                    mover.localRotation = Quaternion.AngleAxis(Mathf.Sin(t * speed + phase) * amp, axis) * baseRot;
                    Creak(t, dt, speed, .45f);
                    break;
                case Mech.Drift:
                    mover.localPosition = basePos + new Vector3(Mathf.Sin(t * speed + phase) * 2.6f * amp, Mathf.Sin(t * speed * 2 + phase) * .6f, Mathf.Sin(t * speed * .5f + phase) * 1.4f * amp);
                    break;
                case Mech.Flap:
                {
                    // open 3.4 s, close 0.9 s, shut 1.6 s, open 0.9 s
                    float c = Mathf.Repeat(t + phase, 6.8f), k;
                    if (c < 3.4f) k = 0; else if (c < 4.3f) k = Smooth((c - 3.4f) / .9f); else if (c < 5.9f) k = 1; else k = 1 - Smooth((c - 5.9f) / .9f);
                    // half a second of shuddering, with a creak, before the covers slam
                    float shudder = c > 2.9f && c < 3.4f ? Mathf.Sin((c - 2.9f) * 70) * 3 * Mathf.Sin((c - 2.9f) / .5f * Mathf.PI) : 0;
                    if (flaps != null)
                        for (int i = 0; i < flaps.Length; i++) flaps[i].localRotation = Quaternion.AngleAxis(k * 82 + shudder, flapAxes[i]) * flapRest[i];
                    if (c >= 2.9f && c - dt < 2.9f && Near(40)) Sfx.Play("creak_wood", transform.position, .75f, .08f, 1.15f);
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
                        Vector3 top = bounds.center.WithY(bounds.max.y);
                        if (!touched) { touched = true; Sfx.Play("crumble", top, .4f, .05f, 1.6f); Fx.Dust(top, new Color(1, .97f, .92f, .9f), 12, 1.2f); }
                        standTime += dt;
                        // it shakes harder and sinks a little, shedding sugar, then goes
                        float k = Mathf.Clamp01(standTime / .9f), s = transform.lossyScale.y;
                        mover.localPosition = basePos + (Random.insideUnitSphere * Mathf.Lerp(.04f, .12f, k) + Vector3.down * .05f * k) / Mathf.Max(s, .01f);
                        if (Random.value < dt * 14) Fx.Dust(top + Random.onUnitSphere.Flat() * bounds.extents.x * .8f, new Color(1, .97f, .92f, .8f), 2, .5f);
                        if (standTime > .9f) { Show(false); gone = 3.6f; standTime = 0; touched = false; Sfx.At("crumble", transform.position); Fx.Burst(transform.position + Vector3.up, new Color(1, .97f, .9f), 30); Fx.Dust(top, new Color(1, .97f, .92f), 24, 2.5f); }
                    }
                    else { standTime = Mathf.Max(0, standTime - dt); if (standTime <= 0) touched = false; mover.localPosition = basePos; }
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
            foreach (var r in casters) r.enabled = on;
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
            if (mover && !squashing) StartCoroutine(Squash(def.part == null));
            Fx.Shock(w.transform.position, mech == Mech.Bell ? 3f : 3.6f, mech == Mech.Bell ? new Color(1, .8f, .45f) : new Color(1, .9f, .75f) * .8f);
            In.Rumble(.2f, .3f, .12f);
        }
        bool squashing;
        System.Collections.IEnumerator Squash(bool whole)
        {
            // a part (a bedsheet) squashes along its own z; a whole drum or toadstool squashes down its height
            squashing = true;
            for (float t = 0; t < .5f; t += Time.deltaTime)
            {
                float k = Mathf.Sin(t * 26) * Mathf.Exp(-t * 7) * (whole ? .16f : .25f);
                mover.localScale = Vector3.Scale(baseScale, whole ? new Vector3(1 + k * .35f, 1 - k, 1 + k * .35f) : new Vector3(1 + k * .3f, 1 + k * .3f, 1 - k));
                yield return null;
            }
            mover.localScale = baseScale; squashing = false;
        }

        bool Near(float m) { var c = Camera.main; return c && (c.transform.position - transform.position).sqrMagnitude < m * m; }
        /// Swaying and swinging junk creaks at each end of its swing.
        void Creak(float t, float dt, float spd, float vol)
        {
            float a = Mathf.Cos((t - dt) * spd + phase), b = Mathf.Cos(t * spd + phase);
            if ((a > 0) != (b > 0) && Near(28)) Sfx.Play("creak_wood", mover.position, vol, .12f, mech == Mech.Swing ? .8f : 1.1f);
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
            else if (mech == Mech.Horn) Horn(w, p, dt);
        }

        /// Every 5.5 s: a 1 s breath in (it swells, dust is drawn into the mouth, a low intake), then a 1.5 s blast that
        /// shoves anything in the 14 m x 3 m tube in front of it. The streaks fill exactly that tube.
        void Horn(Wick w, Vector3 p, float dt)
        {
            float c = Mathf.Repeat(World.T + phase, 5.5f);
            bool seen = Near(70);
            if (c > 3f && c <= 4f)
            {
                if (c - dt <= 3f && seen) Sfx.Play("horn_blast", volBase, .3f, 0, .5f);
                float k = Smooth(c - 3f);
                mover.localScale = baseScale * (1 + .08f * k);
                if (seen)
                {
                    emit += 45 * Fx.Budget * dt;
                    while (emit >= 1)
                    {
                        emit -= 1;
                        Vector3 from = volBase + volDir * Random.Range(1.5f, 6f) + Random.insideUnitSphere * Random.Range(1f, 3.2f);
                        float life = Random.Range(.45f, .75f);
                        if (Random.value < .6f) Fx.Mote(Fx.Smoke, false, from, (volBase - from) / life, new Color(1, .93f, .85f, .6f), Random.Range(.3f, .65f), life);
                        else Fx.Mote(Fx.Streak, false, from, (volBase - from) / life, new Color(1, .95f, .88f, .7f), Random.Range(.1f, .18f), life);
                    }
                }
            }
            else if (c > 4f)
            {
                if (c - dt <= 4f) { Sfx.At("horn_blast", volBase, 1); HornBlasts++; if (seen) Fx.Shock(volBase + volDir * .5f, 2.2f, new Color(1, .85f, .6f) * .6f, .35f); }
                mover.localScale = baseScale * (1 + .08f * Mathf.Exp(-(c - 4f) * 9));
                if (seen)
                {
                    // streaks fill the push tube: from the mouth, out to 14 m, within 3 m of its axis
                    Vector3 side = Vector3.Cross(Vector3.up, volDir).normalized, up = Vector3.Cross(volDir, side);
                    float fade = Mathf.Clamp01((5.5f - c) / .3f);
                    emit += 130 * Fx.Budget * dt * fade;
                    while (emit >= 1)
                    {
                        emit -= 1;
                        Vector2 disc = Random.insideUnitCircle * 2.7f; float speed = Random.Range(19f, 25f), start = Random.Range(0f, 1.5f);
                        Vector3 from = volBase + volDir * start + side * disc.x + up * disc.y;
                        if (Random.value < .8f) Fx.Mote(Fx.Streak, false, from, volDir * speed, new Color(1, .97f, .9f, .85f), Random.Range(.16f, .3f), (13.5f - start) / speed);
                        else Fx.Mote(Fx.Smoke, false, from, volDir * speed * .7f, new Color(1, .95f, .88f, .28f), Random.Range(1f, 2f), (13.5f - start) / (speed * .7f));
                    }
                }
                Vector3 d = p - volBase; float along = Vector3.Dot(d, volDir);
                if (along > 0 && along < 14 && (d - volDir * along).sqrMagnitude < 9 && dt > 0 && !w.clambering) w.extForce += volDir * 26f;
            }
            else { mover.localScale = baseScale; emit = 0; }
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
                Sfx.At("thunder_strike", top, 1); Sky.Flash(1); Fx.Bolt(top + Vector3.up * 40, top); struck = World.T;
                Vector3 d = (w.transform.position - top); d.y = 0;
                if (d.magnitude < 4.2f && w.transform.position.y > top.y - 7 && w.transform.position.y < top.y + 4)
                    w.Knock((d.sqrMagnitude > .01f ? d.normalized : Random.onUnitSphere.Flat().normalized) * 11 + Vector3.up * 9, .45f);
            }
            if (rodGlow) rodGlow.SetColor("_Emission", Color.Lerp(Color.black, new Color(.6f, .8f, 2.5f), charge * charge));
            if (reach)
            {
                // the knock tube: a faint shell when you're near, filling as the rod charges, flashing on the strike
                float near = Mathf.Clamp01(1.4f - (w.transform.position - top).magnitude / 30f), after = Mathf.Exp(-(World.T - struck) * 5);
                bool show = near > 0 || charge > 0 || after > .02f;
                if (reach.enabled != show) reach.enabled = show;
                if (show)
                {
                    mpb ??= new MaterialPropertyBlock(); reach.GetPropertyBlock(mpb);
                    mpb.SetFloat("_Charge", Mathf.Max(charge, after)); mpb.SetFloat("_Alpha", Mathf.Max(near * .2f, after));
                    reach.SetPropertyBlock(mpb);
                }
            }
        }
        public Material rodGlow;

        void Icicle(float dt)
        {
            var w = Wick.I; if (!w) return;
            if (gone > 0)
            {
                gone -= dt;
                if (gone <= 0) { mover.localPosition = iciclePos; Show(true); falling = false; standTime = 0; touched = false; regrow = 0; }
                return;
            }
            if (regrow < 1) { regrow = Mathf.Min(1, regrow + dt / .8f); mover.localScale = baseScale * Smooth(regrow); }
            Vector3 tip = mover.position; Vector3 d = w.transform.position - tip;
            if (!falling)
            {
                // stand under it and it cracks, sheds snow and shakes harder for a moment, then lets go
                bool under = d.Flat().magnitude < 2.0f && d.y < 0 && d.y > -12 && regrow >= 1;
                if (under) standTime += dt; else standTime = Mathf.Max(0, standTime - dt * .5f);
                if (standTime > 0 && !touched)
                {
                    touched = true; Sfx.Play("ice_crack", tip, .45f, .05f, 1.5f);
                    if (Physics.Raycast(tip + Vector3.down * 2.6f, Vector3.down, out var g, 14, Wick.Mask, QueryTriggerInteraction.Ignore)) Fx.Shock(g.point, 1.6f, new Color(.55f, .8f, 1.2f), .55f);
                }
                if (standTime <= 0) touched = false;
                mover.localPosition = iciclePos + (standTime > 0 ? Random.insideUnitSphere * Mathf.Lerp(.02f, .07f, standTime / .55f) / Mathf.Max(.01f, transform.lossyScale.y) : Vector3.zero);
                if (standTime > 0 && Random.value < dt * 9) Fx.Mote(Fx.Snow, false, tip + Random.insideUnitSphere * .7f, Vector3.down * Random.Range(1.5f, 3f) + Random.insideUnitSphere * .3f, new Color(.9f, .96f, 1f, .9f), Random.Range(.08f, .16f), 1.4f);
                if (standTime > .55f) { falling = true; fallVel = 0; IcicleDrops++; Sfx.At("ice_crack", tip, 1); }
            }
            else
            {
                fallVel += 30 * dt; Vector3 step = Vector3.down * fallVel * dt;
                mover.position += step;
                Vector3 low = mover.position + Vector3.down * 1.2f;
                if ((w.transform.position + Vector3.up * .6f - low).sqrMagnitude < 1.1f)
                {
                    // it clips you sideways, off your perch, rather than hammering you down
                    Vector3 side = d.Flat(); side = side.sqrMagnitude > .01f ? side.normalized : Random.onUnitSphere.Flat().normalized;
                    w.Knock(side * 6.5f + Vector3.up * 2f, .35f); IcicleKnocks++;
                    Smash(); return;
                }
                if (Physics.Raycast(low, Vector3.down, fallVel * dt + .1f, Wick.Mask, QueryTriggerInteraction.Ignore) || mover.position.y < iciclePos.y + transform.position.y - 40) Smash();
            }
        }
        void Smash()
        {
            Sfx.At("icicle_fall", mover.position, 1); Fx.Burst(mover.position + Vector3.down, new Color(.8f, .95f, 1f), 26);
            for (int i = 0; i < 10; i++) Fx.Mote(Fx.Snow, false, mover.position + Vector3.down * 1.5f, Random.insideUnitSphere * 3 + Vector3.up * 2, new Color(.9f, .96f, 1f), Random.Range(.1f, .2f), Random.Range(.6f, 1.1f));
            Show(false); gone = 5f; falling = false;
        }
    }
}
