using System;
using System.Collections.Generic;
using UnityEngine;

namespace MW
{
    /// Wick's tuning in one value. It's a struct so a test can copy the whole set, change a number, play, and put the
    /// original back (A/B), without touching the code that reads it.
    public struct Feel
    {
        public float Run, JumpVel, JumpVelLow, PuffVel, GroundAccel, GroundDecel, AirAccel, IceAccel, IceDecel;
        public float HeatMax, HeatRefill, FloatFall, Coyote, Buffer, Terminal, StepUp;
        public float FloatPressGap;   // a fresh press in the air floats this long after the press (the puff goes first)
        public float FloatHeldDelay;  // a press held on from a ground jump floats only after this much descent
        public float ClamberTime, LedgeMin, LedgeMax;   // grabbing a ledge above
        public float MantleTime, LipMin, LipMax;        // hopping up a low lip at our shins

        public static Feel Default => new Feel
        {
            Run = 6, JumpVel = 10, JumpVelLow = 10.5f, PuffVel = 7.5f, GroundAccel = 70, GroundDecel = 55, AirAccel = 20, IceAccel = 7, IceDecel = 1.4f,
            HeatMax = 1.1f, HeatRefill = 1.4f, FloatFall = 3.2f, Coyote = .11f, Buffer = .13f, Terminal = 48, StepUp = .35f,
            FloatPressGap = .12f, FloatHeldDelay = .15f,
            ClamberTime = .36f, LedgeMin = .45f, LedgeMax = 1.65f,
            MantleTime = .18f, LipMin = .2f, LipMax = .45f,
        };
        /// The set Wick plays with right now.
        public static Feel Now = Default;
    }

    /// Wick's movement. A CharacterController with our own physics: run, jump, Ember Puff (one boost in the air), Lantern
    /// Float (hold jump while falling, uses Heat), clambering up ledges, riding moving junk and being shoved by it.
    [DefaultExecutionOrder(0)]
    public partial class Wick : MonoBehaviour
    {
        public static Wick I;
        // tuning lives in Feel.Now; these two are read all over the game
        public static float Run => Feel.Now.Run;
        public static float HeatMul = 1;                      // the lantern heat assist
        public static float HeatMax => Feel.Now.HeatMax * HeatMul;
        public float Gravity => zone != null ? zone.gravity : 30f;
        public float JumpV => Gravity < 25 ? Feel.Now.JumpVelLow : Feel.Now.JumpVel;

        public CharacterController cc;
        public Vector3 vel;
        public bool grounded, puffReady = true, floating, sliding, clambering, frozen;
        public float heat = HeatMax, airTime, groundTime, coyote, buffer, stun, idle, lastJumpPress = -9;
        public Collider ground; public Piece groundPiece; public Vector3 groundNormal = Vector3.up, groundPoint;
        public float fallTop;                 // highest point since last standing
        public float yaw;                     // facing
        public Zone zone;
        public Vector3 extForce;              // wind, horn blasts this frame
        public float updraft;                 // lift this frame
        public float hotAirAt = -9;           // last time we were in an updraft's hot air
        public float lanternRadius = 4.5f;
        public bool justLanded; public float landSpeed;
        public bool puffedThisJump, floatedThisJump;
        public int jumps;
        public float descendT;                // how long we've been coming down this airtime
        public bool heldFromGround;           // jump is still held from the press that left the ground
        public float ClamberProgress => clambering ? Mathf.Clamp01(clamberT) : 0;

        // carried by a moving platform
        Transform carrier; Vector3 carrierLocal; Quaternion carrierRot; Vector3 carrierVel;
        // clamber
        Vector3 clamberFrom, clamberTo; float clamberT, clamberDur = .36f; Transform clamberOn; Vector3 clamberLocal;
        readonly Collider[] overlap = new Collider[16];
        CapsuleCollider proxy;   // the same shape as the controller, for penetration tests
        readonly RaycastHit[] hits = new RaycastHit[8];
        public event Action<float, Vector3> Landed;   // fall height, position
        public event Action Jumped, Puffed;
        public static int Mask = ~0;

        void Awake()
        {
            I = this;
            cc = gameObject.Get<CharacterController>();
            cc.height = .92f; cc.radius = .27f; cc.center = new Vector3(0, .47f, 0);
            cc.slopeLimit = 52; cc.stepOffset = Feel.Now.StepUp; cc.skinWidth = .025f; cc.minMoveDistance = 0;
            Mask = ~(1 << 2); // ignore "Ignore Raycast" (triggers, decor)
            var px = new GameObject("Proxy"); px.layer = 2; px.transform.SetParent(transform, false);
            proxy = px.AddComponent<CapsuleCollider>(); proxy.isTrigger = true; proxy.center = cc.center; proxy.height = cc.height; proxy.radius = cc.radius * .96f;
        }

        public void Teleport(Vector3 p, float face)
        {
            cc.enabled = false; transform.position = p; cc.enabled = true;
            vel = Vector3.zero; yaw = face; carrier = null; fallTop = p.y; clambering = false; grounded = false; airTime = 0;
            buffer = 0; coyote = 0; descendT = 0; heldFromGround = false;   // a press from before the warp doesn't follow us
            haveSafe = false; wedgedT = 0;   // where he last stood was somewhere else
            Physics.SyncTransforms();
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 1 / 30f);
            if (dt <= 0 || frozen) return;
            In.Poll();
            zone = Zones.At(transform.position.y);
            justLanded = false;
            var f = Feel.Now;

            // 1. ride whatever we were standing on last frame
            if (carrier)
            {
                Vector3 now = carrier.TransformPoint(carrierLocal), delta = now - transform.position;
                Vector3 f0 = (carrierRot * Vector3.forward).Flat(), f1 = (carrier.rotation * Vector3.forward).Flat();
                if (f0.sqrMagnitude > .1f && f1.sqrMagnitude > .1f) yaw += Vector3.SignedAngle(f0, f1, Vector3.up);
                carrierVel = Vector3.Lerp(carrierVel, delta / dt, .5f);
                if (delta.sqrMagnitude < 4) cc.Move(delta);
            }
            Depenetrate(dt);

            // read the press before a clamber can return early, so a press mid-clamber chains into a jump at the top
            if (In.JumpDown) { buffer = f.Buffer; lastJumpPress = Time.time; heldFromGround = false; }
            if (!In.Jump) heldFromGround = false;
            if (clambering) { Clamber(dt); return; }

            // 2. input relative to the camera
            Vector3 wish = Vector3.zero;
            if (stun <= 0)
            {
                var cam = CameraRig.I ? CameraRig.I.transform : null;
                Vector3 fw = cam ? cam.forward.Flat().normalized : Vector3.forward, r = cam ? cam.right.Flat().normalized : Vector3.right;
                if (In.Bot) { fw = Vector3.forward; r = Vector3.right; }
                wish = fw * In.Move.y + r * In.Move.x;
                if (wish.sqrMagnitude > 1) wish.Normalize();
            }
            stun -= dt;
            idle = In.Move.sqrMagnitude > .01f || In.Jump || In.Look.sqrMagnitude > .01f ? 0 : idle + dt;

            Surface surf = groundPiece ? groundPiece.surface : null;
            bool slippery = grounded && surf != null && surf.slippery;

            // 3. horizontal movement
            Vector3 h = vel.Flat();
            if (grounded && !sliding)
            {
                Vector3 target = wish * f.Run;
                float acc = slippery ? (wish.sqrMagnitude > .01f ? f.IceAccel : f.IceDecel) : (wish.sqrMagnitude > .01f ? f.GroundAccel : f.GroundDecel);
                h = Vector3.MoveTowards(h, target, acc * dt);
            }
            else
            {
                Vector3 target = wish * f.Run;
                // air control: you can steer and brake, but you can't speed past a run unless something threw you
                float hs = h.magnitude;
                Vector3 add = (target - h); if (add.sqrMagnitude > 0) add = Vector3.ClampMagnitude(add, f.AirAccel * dt);
                if (hs > f.Run * 1.05f && Vector3.Dot(add, h) > 0) add -= h.normalized * Vector3.Dot(add, h.normalized);
                h += wish.sqrMagnitude > .01f ? add : Vector3.zero;
                if (hs > f.Run * 1.05f) h = Vector3.MoveTowards(h, h.normalized * f.Run, 2.5f * dt); // momentum bleeds off slowly
            }
            if (wish.sqrMagnitude > .02f) yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(wish.x, wish.z) * Mathf.Rad2Deg, 900 * dt);

            // 4. vertical
            float g = Gravity;
            coyote = grounded ? f.Coyote : coyote - dt;
            buffer -= dt;
            floating = false;
            if (buffer > 0 && coyote > 0 && stun <= 0) DoJump(ref h);
            else if (!grounded && In.JumpDown && puffReady && airTime > .08f && stun <= 0)
            {
                // a press just before touching down meant "jump", not "puff": keep the puff and hold the press for the landing frame
                if (vel.y < 0 && LandingSoon(g, dt, out float tHit)) buffer = Mathf.Max(f.Buffer, tHit + 3 * dt);
                else
                {
                    vel.y = Mathf.Max(vel.y, f.PuffVel * (g < 25 ? .9f : 1));
                    puffReady = false; buffer = 0; puffedThisJump = true;
                    Puffed?.Invoke();
                }
            }
            if (!grounded)
            {
                descendT = vel.y < 0 ? descendT + dt : 0;
                if (Time.time - hotAirAt < .3f) heldFromGround = false;   // holding the lantern up into hot air is deliberate
                // a jump held on from the ground only floats once we've been coming down a while; a fresh press floats at once
                bool meant = !heldFromGround || descendT >= f.FloatHeldDelay;
                bool wantFloat = In.Jump && meant && vel.y < 0 && heat > 0 && Time.time - lastJumpPress > f.FloatPressGap && stun <= 0;
                if (wantFloat)
                {
                    floating = true; floatedThisJump = true;
                    heat -= dt;
                    vel.y = Mathf.Max(vel.y - g * .25f * dt, -f.FloatFall);
                    if (vel.y < -f.FloatFall) vel.y = Ext.Damp(vel.y, -f.FloatFall, 10, dt);
                }
                else vel.y -= g * dt;
                vel.y = Mathf.Max(vel.y, -f.Terminal);
                airTime += dt;
            }
            else { heat = Mathf.Min(HeatMax, heat + dt * f.HeatRefill); descendT = 0; }

            // updrafts lift, wind pushes
            if (updraft > 0) { vel.y = Mathf.Min(vel.y + updraft * dt, 9.5f); if (vel.y > 0) fallTop = Mathf.Max(fallTop, transform.position.y); }
            h += extForce.Flat() * dt; vel.y += extForce.y * dt;
            updraft = 0; extForce = Vector3.zero;

            // slopes too steep to stand on push you down them
            sliding = grounded && groundNormal.y < Mathf.Cos(cc.slopeLimit * Mathf.Deg2Rad) && groundNormal.y > .05f;
            if (sliding) { Vector3 down = Vector3.ProjectOnPlane(Vector3.down, groundNormal).normalized; h += down.Flat() * g * .9f * dt; vel.y = Mathf.Min(vel.y, down.y * 6); }

            vel.x = h.x; vel.z = h.z;
            if (grounded && vel.y <= 0) vel.y = -2f; // stick to the ground and down gentle slopes

            // 5. move
            Vector3 before = transform.position;
            var flags = cc.Move(vel * dt);
            if ((flags & CollisionFlags.Above) != 0 && vel.y > 0) vel.y = 0;
            if (!grounded) fallTop = Mathf.Max(fallTop, transform.position.y);
            // walked into something and got less than half the way: a low lip may want a hop up
            Vector3 meantMove = (vel * dt).Flat();
            bool blocked = (flags & CollisionFlags.Sides) != 0 && (transform.position - before).Flat().sqrMagnitude < meantMove.sqrMagnitude * .25f;

            // 6. what are we standing on?
            bool was = grounded;
            Probe();
            if (grounded && !was && vel.y <= .1f) Land();
            if (!grounded)
            {
                if (was) { carrier = null; if (vel.y <= 0) vel.y = 0; }
                TryClamber(wish, blocked);
            }
            else
            {
                groundTime += dt;
                if (blocked) TryClamber(wish, true);
            }

            // carried next frame by what we're on (movers only)
            if (grounded && ground && groundPiece && groundPiece.moving)
            {
                if (carrier != ground.transform) carrierVel = Vector3.zero;
                carrier = ground.transform; carrierLocal = carrier.InverseTransformPoint(transform.position); carrierRot = carrier.rotation;
            }
            else if (grounded) { carrier = null; carrierVel = Vector3.zero; }
            else if (carrier) { carrier = null; }

            if (grounded && groundPiece) groundPiece.Stand(this, dt);
            Unwedge(before, dt);
            lanternRadius = Mathf.Lerp(2.4f, 5.2f, heat / HeatMax) * (floating ? .85f : 1);
            if (transform.position.y < Zones.SeaY - 3) Game.I.Sea();
        }

        /// Leave the ground (or the top of a clamber): keep the platform's momentum and get the puff back.
        void DoJump(ref Vector3 h)
        {
            vel.y = JumpV + Mathf.Max(0, carrierVel.y) * .5f;
            h += carrierVel.Flat() * .8f;   // keep the platform's momentum
            grounded = false; coyote = 0; buffer = 0; puffReady = true; puffedThisJump = floatedThisJump = false; carrier = null; jumps++;
            heldFromGround = In.Jump; descendT = 0;
            Jumped?.Invoke();
        }

        /// Will we touch down on something we can stand on within the jump buffer? Checked under our feet, and again
        /// where our drift will have carried us by then, so a press over an edge we're sailing past still puffs.
        bool LandingSoon(float g, float dt, out float tHit)
        {
            tHit = 0;
            // how far we'll fall in a buffer's time, gravity included, plus the frame's move and the margin Probe grounds us at
            float v = -vel.y, T = Feel.Now.Buffer;
            float reach = Mathf.Max(.3f, v * (T + dt) + .5f * g * T * T + .15f);
            if (!StandableBelow(transform.position, reach, out float d)) return false;
            tHit = (-v + Mathf.Sqrt(v * v + 2 * g * d)) / g;
            return StandableBelow(transform.position + vel.Flat() * tHit, reach + .2f, out _);
        }

        bool StandableBelow(Vector3 feet, float reach, out float dist)
        {
            dist = 0;
            int n = Physics.SphereCastNonAlloc(feet + Vector3.up * .25f, .25f, Vector3.down, hits, reach, Mask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; RaycastHit bh = default;
            for (int i = 0; i < n; i++)
            {
                var hit = hits[i];
                if (hit.collider == cc || hit.collider == proxy || hit.distance <= 0 && hit.point == Vector3.zero) continue;
                if (hit.normal.y < .05f) continue;
                if (hit.distance < best) { best = hit.distance; bh = hit; }
            }
            if (best == float.MaxValue) return false;
            dist = best;
            // the sphere meets edges at a slant: check the surface itself
            return bh.normal.y > .7f || Physics.Raycast(bh.point + Vector3.up * .1f, Vector3.down, out var r, .3f, Mask, QueryTriggerInteraction.Ignore) && r.normal.y > .7f;
        }

        void Probe()
        {
            grounded = false; ground = null; groundPiece = null;
            Vector3 o = transform.position + Vector3.up * (cc.radius + .05f);
            int n = Physics.SphereCastNonAlloc(o, cc.radius * .92f, Vector3.down, hits, .16f + (vel.y < 0 ? -vel.y * Time.deltaTime : 0), Mask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var hit = hits[i];
                if (hit.collider == cc || hit.collider == proxy || hit.distance <= 0 && hit.point == Vector3.zero) continue;
                if (hit.normal.y < .05f) continue;
                if (hit.distance < best) { best = hit.distance; ground = hit.collider; groundNormal = hit.normal; groundPoint = hit.point; }
            }
            if (ground && (cc.isGrounded || best < .12f + Mathf.Max(0, -vel.y * Time.deltaTime)))
            {
                grounded = true;
                groundPiece = Piece.Of(ground);
                // the cast hits edges at an angle; check the real surface under our feet
                if (Physics.Raycast(transform.position + Vector3.up * .3f, Vector3.down, out var r, .6f, Mask, QueryTriggerInteraction.Ignore) && r.normal.y > groundNormal.y)
                    groundNormal = r.normal;
            }
        }

        void Land()
        {
            float fall = fallTop - transform.position.y;
            landSpeed = -vel.y; justLanded = true;
            airTime = 0; groundTime = 0; puffReady = true; fallTop = transform.position.y;
            Surface s = groundPiece ? groundPiece.surface : null;
            if (s != null && s.bounce > 0)
            {
                float b = s.bounce * (In.Jump ? 1.12f : 1f);
                vel.y = b; grounded = false; coyote = 0; puffReady = true; puffedThisJump = floatedThisJump = false;
                groundPiece.Bounced(this);
                fallTop = transform.position.y;
                Landed?.Invoke(Mathf.Max(0, fall), transform.position);
                return;
            }
            if (groundPiece) groundPiece.Land(this, landSpeed);
            Landed?.Invoke(Mathf.Max(0, fall), transform.position);
        }

        /// Wedged: falling, but the controller hasn't moved at all for a while. That happens when he ends up inside a
        /// model's thick parts (the lighthouse gallery at the very first hop did it), where the controller can't get out
        /// and the ground probe can't see a floor, so he'd hang there 'falling' for good. Put him back where he last
        /// stood (on a moving piece, where that spot is now).
        float wedgedT; Transform safeOn; Vector3 safeAt; bool haveSafe;
        public static int Unwedged;
        void Unwedge(Vector3 before, float dt)
        {
            if (grounded && !sliding)
            {
                safeOn = groundPiece && groundPiece.moving && ground ? ground.transform : null;
                safeAt = safeOn ? safeOn.InverseTransformPoint(transform.position) : transform.position; haveSafe = true;
            }
            wedgedT = !grounded && vel.y < -5 && (transform.position - before).sqrMagnitude < 1e-6f ? wedgedT + dt : 0;
            if (wedgedT < .4f || !haveSafe) return;
            Vector3 to = safeOn ? safeOn.TransformPoint(safeAt) : safeAt;
            // Wedged again in the same place moments later: the last footing leads straight back in, so set him down on
            // the landing of the stop he's on instead (a spot the course was built around, clear of the junk's insides).
            bool again = Time.time - lastUnwedgeT < 4 && (transform.position - lastUnwedgeAt).sqrMagnitude < 4;
            lastUnwedgeT = Time.time; lastUnwedgeAt = transform.position;
            var g = Game.I;
            if (again && g && g.course && g.node >= 0 && g.node < g.course.nodes.Count) to = g.course.nodes[g.node].Land;
            Debug.Log($"MW WEDGED at {transform.position}, back to {to}{(again ? " (again: the stop's landing)" : "")}");
            Unwedged++;
            Teleport(to + Vector3.up * .05f, yaw); haveSafe = true;
        }
        float lastUnwedgeT = -99; Vector3 lastUnwedgeAt;

        /// Moving junk shoves Wick out of the way instead of passing through him.
        void Depenetrate(float dt)
        {
            Vector3 p = transform.position, a = p + Vector3.up * cc.radius, b = p + Vector3.up * (cc.height - cc.radius);
            int n = Physics.OverlapCapsuleNonAlloc(a, b, cc.radius * .96f, overlap, Mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = overlap[i];
                if (c == cc || c == proxy) continue;
                if (Physics.ComputePenetration(proxy, p, Quaternion.identity, c, c.transform.position, c.transform.rotation, out var dir, out var dist) && dist > .002f)
                {
                    cc.Move(dir * (dist + .005f));
                    var pc = Piece.Of(c);
                    if (pc && pc.moving && Vector3.Dot(dir, Vector3.up) < .6f)
                    {
                        var push = dir * Mathf.Min(dist / dt, 14f);
                        vel += push.Flat() * .9f; if (push.y > 0) vel.y = Mathf.Max(vel.y, push.y);
                    }
                    p = transform.position;
                }
            }
        }

        /// In the air, grab a ledge above our reach and pull up. In the air or walking, hop up a low lip at our shins
        /// that's too tall to step (on the ground only when it actually stopped us).
        void TryClamber(Vector3 wish, bool blocked)
        {
            if (vel.y > 5 || stun > 0) return;
            if (grounded ? !blocked : airTime < .05f) return;
            Vector3 fwd = wish.sqrMagnitude > .1f ? wish.normalized : Vector3.zero;
            if (fwd == Vector3.zero) return;
            var f = Feel.Now;
            if (!grounded && Ledge(fwd, .55f, .12f, cc.radius + .35f, 1.75f, f.LedgeMin, f.LedgeMax, out var wall, out var top)) StartClamber(wall, top, f.ClamberTime);
            // in the air a lip only counts when we're really moving into it, not just steering back towards one we fell past
            else if ((grounded || Vector3.Dot(vel.Flat(), fwd) > .5f) && Ledge(fwd, .1f, .08f, cc.radius + .15f, .6f, f.LipMin, f.LipMax, out wall, out top))
            {
                // still rising fast enough to clear it on our own: don't interrupt the jump
                float rise = top.point.y - transform.position.y;
                if (!grounded && vel.y > 0 && vel.y * vel.y / (2 * Gravity) > rise + .05f) return;
                StartClamber(wall, top, f.MantleTime);
            }
        }

        /// A wall ahead at height `at`, with a flat top between min and max above our feet and room to stand on it.
        bool Ledge(Vector3 fwd, float at, float r, float reach, float above, float min, float max, out RaycastHit wall, out RaycastHit top)
        {
            top = default;
            if (!Physics.SphereCast(transform.position + Vector3.up * at, r, fwd, out wall, reach, Mask, QueryTriggerInteraction.Ignore)) return false;
            if (wall.normal.y > .5f || Vector3.Dot(wall.normal, fwd) > -.4f) return false;
            // look for the top just above the wall
            Vector3 over = wall.point - wall.normal * .35f; over.y = transform.position.y + above;
            if (!Physics.SphereCast(over, .1f, Vector3.down, out top, above - .15f, Mask, QueryTriggerInteraction.Ignore)) return false;
            if (top.normal.y < .7f) return false;
            float rise = top.point.y - transform.position.y;
            if (rise < min || rise > max) return false;
            Vector3 dest = top.point + Vector3.up * .02f;
            // room to stand up there?
            return !Physics.CheckCapsule(dest + Vector3.up * (cc.radius + .08f), dest + Vector3.up * (cc.height - cc.radius), cc.radius * .9f, Mask, QueryTriggerInteraction.Ignore);
        }

        void StartClamber(RaycastHit wall, RaycastHit top, float dur)
        {
            Vector3 dest = top.point + Vector3.up * .02f;
            clambering = true; clamberT = 0; clamberDur = dur; clamberFrom = transform.position; clamberTo = dest; clamberOn = top.collider.transform;
            clamberLocal = clamberOn.InverseTransformPoint(dest); vel = Vector3.zero; carrier = null;
            grounded = false;   // so nothing re-attaches us to the piece we're leaving for the length of the clamber
            yaw = Mathf.Atan2(-wall.normal.x, -wall.normal.z) * Mathf.Rad2Deg;
            Game.I.Clambered();
        }

        void Clamber(float dt)
        {
            clamberT += dt / clamberDur;
            if (clamberT < 1) buffer -= dt;   // a press needs to last until the top, not past it
            Vector3 to = clamberOn ? clamberOn.TransformPoint(clamberLocal) : clamberTo;
            float t = Mathf.Clamp01(clamberT);
            // up first, then over
            Vector3 mid = new Vector3(clamberFrom.x, to.y + .15f, clamberFrom.z);
            Vector3 p = t < .6f ? Vector3.Lerp(clamberFrom, mid, t / .6f) : Vector3.Lerp(mid, to, (t - .6f) / .4f);
            cc.enabled = false; transform.position = p; cc.enabled = true;
            if (clamberT >= 1)
            {
                clambering = false; vel = Vector3.zero; carrierVel = Vector3.zero; fallTop = transform.position.y; airTime = 0; puffReady = true;
                Probe(); if (grounded && groundPiece) groundPiece.Land(this, 0);
                // pressed during the clamber: jump straight off the top
                if (buffer > 0 && stun <= 0) { Vector3 h = Vector3.zero; DoJump(ref h); vel.x = h.x; vel.z = h.z; }
            }
        }

        /// Knocked about by lightning, falling ice and the like.
        public void Knock(Vector3 v, float stunFor)
        {
            vel = v; grounded = false; carrier = null; stun = Mathf.Max(stun, stunFor); clambering = false; coyote = 0;
            cc.Move(Vector3.up * .05f);
            In.Rumble(.6f, .9f, .25f);
        }
    }
}
