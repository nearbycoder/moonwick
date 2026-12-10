using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace MW
{
    /// A free orbit camera behind Wick. Mouse or right stick turns it. Solid, still junk in the way pulls it in; anything
    /// moving or thin is faded out instead, so the camera doesn't pump. Recenter frames the next hop, big falls tilt the
    /// view down to show where you'll land, and tight spots lift it a little.
    [DefaultExecutionOrder(50)]
    public class CameraRig : MonoBehaviour
    {
        public static CameraRig I;
        /// The rig as it was before iteration 11 (pull in for anything, recenter to Wick's facing). Only CamProbe sets it,
        /// to measure old against new.
        public static bool Classic;
        public Camera cam; public float yaw, pitch = 14, dist = 6.2f, zoom = 6.2f, tilt;
        Vector3 focus; float shake, fovKick, pull; public bool cinematic; public Vector3 cinePos, cineLook;
        public float baseFov = 62;
        float clock, tightT, prePitch, landedAt = -1; bool framing, fallHeld, resnap;
        public static bool ShakeOn = true, FallZoomOn = true;   // comfort settings

        void Awake()
        {
            I = this;
            cam = gameObject.Get<Camera>(); cam.nearClipPlane = .08f; cam.farClipPlane = 4000; cam.fieldOfView = baseFov;
            gameObject.tag = "MainCamera";
            var data = gameObject.Get<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true; data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; data.antialiasingQuality = AntialiasingQuality.High;
            data.renderShadows = true; data.requiresDepthOption = CameraOverrideOption.On;
            gameObject.Get<AudioListener>();
        }
        void OnDisable() => ClearFades();

        public void Snap(float faceYaw)
        {
            yaw = faceYaw; pitch = 14; tilt = 0; tightT = 0; framing = fallHeld = false; var w = Wick.I; if (!w) return;
            focus = w.transform.position + Vector3.up * .9f; Place(1, true);
        }
        public void Shake(float k) { if (ShakeOn) shake = Mathf.Max(shake, k); }

        /// Frames the next hop: turns toward the next stop on the path and tilts to take in the climb (or the drop) to it.
        public void Recenter()
        {
            var w = Wick.I; if (!w) return;
            yaw = w.yaw; pitch = 14; tilt = 0; framing = false; resnap = true;
            var g = Game.I; var c = g ? g.course : null;
            if (Classic || !c || c.nodes.Count < 2) return;
            // the stop we're at: nearest to Wick around the one the game last saw him on (he may have fallen off it)
            Vector3 p = w.transform.position; int at = Mathf.Clamp(g.node, 0, c.nodes.Count - 1), best = at; float bd = float.MaxValue;
            for (int i = Mathf.Max(0, at - 40); i < Mathf.Min(c.nodes.Count, at + 41); i++) { float d = (c.nodes[i].Land - p).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
            if (best + 1 >= c.nodes.Count) return;
            Vector3 to = c.nodes[best + 1].Land - p; float flat = to.Flat().magnitude;
            if (flat > .3f) yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            pitch = Mathf.Clamp(14 - Mathf.Atan2(to.y, flat) * Mathf.Rad2Deg * .6f, -20, 35);
        }

        void LateUpdate()
        {
            // game time while playing (the same as real time at timeScale 1, and what the bot's fixed-step frames advance),
            // real time while paused so the view still settles
            float dt = Time.timeScale > 0 ? Time.deltaTime : Time.unscaledDeltaTime;
            if (cinematic)
            {
                if (fades.Count > 0) ClearFades();
                transform.position = Ext.Damp(transform.position, cinePos, 2, dt);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(cineLook - transform.position), 1 - Mathf.Exp(-3 * dt));
                return;
            }
            var w = Wick.I; if (!w) return;
            In.Poll();
            if (Time.timeScale > 0)
            {
                yaw += In.Look.x; pitch = Mathf.Clamp(pitch - In.Look.y, -55, 75);
                zoom = Mathf.Clamp(zoom + In.Zoom * 6, 2.8f, 11f);
                if (In.Recenter) Recenter();
                // gamepads and touch get a gentle nudge to sit behind you when you run
                if (In.Last != Device.Keyboard && In.Look.sqrMagnitude < .001f && w.grounded && In.Move.sqrMagnitude > .3f)
                    yaw = Mathf.MoveTowardsAngle(yaw, w.yaw, Mathf.Abs(In.Move.x) * 50 * dt);
                if (!Classic) FallFraming(w, dt);
            }
            Vector3 target = w.transform.position + Vector3.up * .9f;
            // follow tightly sideways, softly up and down so a jump doesn't jerk the view
            Vector3 f = focus;
            f.x = Ext.Damp(f.x, target.x, 18, dt); f.z = Ext.Damp(f.z, target.z, 18, dt);
            f.y = Ext.Damp(f.y, target.y, w.grounded ? 9 : (w.vel.y < -14 ? 14 : 5), dt);
            if ((f - target).sqrMagnitude > 9) f = Vector3.MoveTowards(f, target, (f - target).magnitude - 3);
            focus = f;
            float fall = Mathf.Clamp01((-w.vel.y - 14) / 25f);
            fovKick = Ext.Damp(fovKick, fall * 12, 3, dt);
            cam.fieldOfView = baseFov + (FallZoomOn ? fovKick : 0);
            Place(dt, resnap); resnap = false;
        }

        /// A long fall tilts the view down (toward 38°) so you can see where you'll land; 0.4 s after landing the angle
        /// you had before the fall comes back. Touching the camera during the fall hands it back to you.
        void FallFraming(Wick w, float dt)
        {
            if (w.grounded) fallHeld = false;
            if (In.Look.sqrMagnitude > .0001f) { framing = false; fallHeld = !w.grounded; }
            if (!w.grounded && !fallHeld && w.airTime > .8f && w.vel.y < -14)
            {
                if (!framing) { framing = true; prePitch = pitch; }
                landedAt = -1;
                if (pitch < 38) pitch = Ext.Damp(pitch, 38, 1.5f, dt);
            }
            else if (framing)
            {
                if (landedAt < 0) { if (w.grounded) landedAt = clock; }
                else if (clock - landedAt > .4f)
                {
                    pitch = Ext.Damp(pitch, prePitch, 4, dt);
                    if (Mathf.Abs(pitch - prePitch) < .3f) { pitch = prePitch; framing = false; }
                }
            }
        }

        void Place(float dt, bool snap = false)
        {
            clock += dt;
            float pt = Mathf.Min(pitch + tilt, 80);
            Quaternion rot = Quaternion.Euler(pt, yaw, 0);
            float want = zoom * Mathf.Lerp(1, .78f, Mathf.Clamp01((pt - 40) / 35f));
            Vector3 back = rot * Vector3.back;
            if (Classic)
            {
                if (fades.Count > 0) ClearFades();
                tilt = 0;
                float d = want;
                if (Physics.SphereCast(focus, .22f, back, out var hit, want, Wick.Mask, QueryTriggerInteraction.Ignore)) d = Mathf.Max(.6f, hit.distance - .05f);
                pull = d < pull ? d : Ext.Damp(pull, d, 3, dt);
            }
            else
            {
                Occlude(back, want, dt, snap);
                // wedged in: lift the view a little so you see over what's crowding you
                tightT = !snap && pull < (tilt > 1 ? 3.5f : 2.5f) && pull < want - .3f ? tightT + dt : 0;
                tilt = snap ? 0 : Ext.Damp(tilt, tightT > .5f ? Mathf.Lerp(4, 10, Mathf.InverseLerp(2.5f, .6f, pull)) : 0, 2.5f, dt);
                Fades(dt);
            }
            dist = pull;
            Vector3 pos = focus + back * dist;
            if (shake > 0) { pos += Random.insideUnitSphere * shake * .15f; shake = Mathf.MoveTowards(shake, 0, dt * 3); }
            transform.SetPositionAndRotation(pos, rot);
        }

        // ---- occluders ----
        const float FadeTo = .75f;
        readonly RaycastHit[] hits = new RaycastHit[64];   // compound junk has many colliders; an overflow could drop the nearest
        readonly Dictionary<int, Vector2> seen = new Dictionary<int, Vector2>();   // collider -> (first, last) time in the way
        static readonly List<int> stale = new List<int>();

        /// Pulls in only for solid, still junk that has been in the way for 0.12 s, and eases back out. Swinging, spinning
        /// and thin junk is faded instead, as is solid junk while the camera is still easing in past it.
        void Occlude(Vector3 back, float want, float dt, bool snap)
        {
            var w = Wick.I; Collider self = w ? w.cc : null; Piece under = w ? w.groundPiece : null;
            int n = Physics.SphereCastNonAlloc(focus, .22f, back, hits, want, Wick.Mask, QueryTriggerInteraction.Ignore);
            float d = want;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                // a cast that starts inside something reports it at 0 m; the old single cast skipped those too
                if (h.distance <= 0 || h.collider == self) continue;
                var p = Piece.Of(h.collider);
                if (p && p != under && SeeThrough(p, back)) continue;
                int id = h.collider.GetInstanceID();
                // after a snap (respawn, recenter) what's in the way counts at once, or the camera would drift out and back in
                if (!seen.TryGetValue(id, out var s) || clock - s.y > .1f) s.x = snap ? clock - 1 : clock;
                s.y = clock; seen[id] = s;
                if (snap || clock - s.x >= .12f) d = Mathf.Min(d, Mathf.Max(.6f, h.distance - .05f));
            }
            pull = snap ? d : Ext.Damp(pull, d, d < pull ? 12 : 6, dt);
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.distance <= 0 || h.collider == self || h.distance > pull + .2f) continue;
                var p = Piece.Of(h.collider); if (!p) continue;
                bool thin = p != under && SeeThrough(p, back);
                if (thin || h.distance < pull - .05f) Fade(p);
            }
            if (seen.Count > 64)
            {
                stale.Clear(); foreach (var kv in seen) if (clock - kv.Value.y > 1) stale.Add(kv.Key);
                foreach (var k in stale) seen.Remove(k);
            }
        }

        /// Moving junk, or junk under 3 m thick along the view, is better looked through than pulled in front of.
        static bool SeeThrough(Piece p, Vector3 back)
        {
            if (p.mech is Mech.Spin or Mech.Swing or Mech.Sway or Mech.Bob or Mech.Drift or Mech.Flap) return true;
            Vector3 s = p.bounds.size;
            return Mathf.Abs(s.x * back.x) + Mathf.Abs(s.y * back.y) + Mathf.Abs(s.z * back.z) < 3;
        }

        // ---- fading ----
        /// A faded piece wears a copy of its MW/Prop materials with the _MW_FADE dither turned on (so ordinary props never pay
        /// for the discard), and its own _Fade amount through a property block. It comes back 0.3 s after it clears.
        class Faded { public Piece p; public Renderer[] rends; public Material[][] orig, swap; public bool[] hadBlock; public float amount, last; }
        readonly List<Faded> fades = new List<Faded>();
        static readonly Dictionary<Material, Material> twins = new Dictionary<Material, Material>();
        static readonly int FadeId = Shader.PropertyToID("_Fade"), EmissionId = Shader.PropertyToID("_Emission");
        static MaterialPropertyBlock mpb; static Shader prop;
        public int FadedCount => fades.Count;

        void Fade(Piece p)
        {
            foreach (var x in fades) if (x.p == p) { x.last = clock; return; }
            prop ??= Shader.Find("MW/Prop");
            var f = new Faded { p = p, last = clock, rends = p.renderers.ToArray() };
            f.orig = new Material[f.rends.Length][]; f.swap = new Material[f.rends.Length][]; f.hadBlock = new bool[f.rends.Length];
            for (int k = 0; k < f.rends.Length; k++)
            {
                var r = f.rends[k]; if (!r) continue;
                var mats = r.sharedMaterials; var sw = (Material[])mats.Clone(); bool any = false;
                for (int j = 0; j < mats.Length; j++) if (mats[j] && mats[j].shader == prop) { sw[j] = Twin(mats[j]); any = true; }
                if (!any) continue;
                f.orig[k] = mats; f.swap[k] = sw; f.hadBlock[k] = r.HasPropertyBlock(); r.sharedMaterials = sw;
            }
            fades.Add(f);
        }

        static Material Twin(Material m)
        {
            if (twins.TryGetValue(m, out var t) && t) return t;
            // per-renderer copies (rods, the moon) die with their course: drop their twins when the cache grows
            if (twins.Count > 256)
            {
                var dead = new List<Material>(); foreach (var kv in twins) if (!kv.Key) dead.Add(kv.Key);
                foreach (var k in dead) { if (twins[k]) Object.Destroy(twins[k]); twins.Remove(k); }
            }
            t = new Material(m) { name = m.name + " (fade)", enableInstancing = false }; t.EnableKeyword("_MW_FADE");
            twins[m] = t; return t;
        }

        void Fades(float dt)
        {
            for (int i = fades.Count - 1; i >= 0; i--)
            {
                var f = fades[i];
                if (!f.p) { fades.RemoveAt(i); continue; }
                bool on = clock - f.last < .3f;
                f.amount = Mathf.MoveTowards(f.amount, on ? FadeTo : 0, dt * (on ? 6 : 5));
                if (!on && f.amount <= 0) { Restore(f); fades.RemoveAt(i); continue; }
                mpb ??= new MaterialPropertyBlock();
                for (int k = 0; k < f.rends.Length; k++)
                {
                    if (f.orig[k] == null || !f.rends[k]) continue;
                    // glowing rods and the moon change emission at run time; keep the copy in step
                    for (int j = 0; j < f.orig[k].Length; j++)
                        if (f.swap[k][j] != f.orig[k][j] && f.orig[k][j]) f.swap[k][j].SetColor(EmissionId, f.orig[k][j].GetColor(EmissionId));
                    // keep anything else on the renderer's block (a hazard flash) and only add our amount
                    f.rends[k].GetPropertyBlock(mpb); mpb.SetFloat(FadeId, f.amount); f.rends[k].SetPropertyBlock(mpb);
                }
            }
        }

        static void Restore(Faded f)
        {
            for (int k = 0; k < f.rends.Length; k++)
            {
                var r = f.rends[k]; if (!r || f.orig[k] == null) continue;
                var cur = r.sharedMaterials;
                // someone may have made per-renderer copies (renderer.materials) while it was faded: keep those, minus the dither
                for (int j = 0; j < cur.Length; j++)
                    if (j < f.swap[k].Length && cur[j] == f.swap[k][j]) cur[j] = f.orig[k][j];
                    else if (cur[j] && cur[j].IsKeywordEnabled("_MW_FADE")) cur[j].DisableKeyword("_MW_FADE");
                r.sharedMaterials = cur;
                // a renderer that had no block of its own gets none back (so the SRP batcher takes it again); else just zero ours
                if (!f.hadBlock[k]) r.SetPropertyBlock(null);
                else { mpb ??= new MaterialPropertyBlock(); r.GetPropertyBlock(mpb); mpb.SetFloat(FadeId, 0); r.SetPropertyBlock(mpb); }
            }
        }

        void ClearFades() { foreach (var f in fades) if (f.p) Restore(f); fades.Clear(); }
    }
}
