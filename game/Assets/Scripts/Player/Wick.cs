using System;
using System.Collections.Generic;
using UnityEngine;

namespace MW
{
    /// Wick's movement. A CharacterController with our own physics: run, jump, Ember Puff (one boost in the air), Lantern
    /// Float (hold jump while falling, uses Heat), clambering up ledges, riding moving junk and being shoved by it.
    [DefaultExecutionOrder(0)]
    public class Wick : MonoBehaviour
    {
        public static Wick I;
        // tuning
        public const float Run = 6f, JumpVel = 10f, PuffVel = 7.5f, GroundAccel = 70, GroundDecel = 55, AirAccel = 20, IceAccel = 7, IceDecel = 1.4f;
        public const float HeatMax = 1.1f, FloatFall = 3.2f, Coyote = .11f, Buffer = .13f, Terminal = 48f, StepUp = .35f;
        public float Gravity => zone != null ? zone.gravity : 30f;
        public float JumpV => Gravity < 25 ? 10.5f : JumpVel;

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

        // carried by a moving platform
        Transform carrier; Vector3 carrierLocal; Quaternion carrierRot; Vector3 carrierVel;
        // clamber
        Vector3 clamberFrom, clamberTo; float clamberT; Transform clamberOn; Vector3 clamberLocal;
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
            cc.slopeLimit = 52; cc.stepOffset = StepUp; cc.skinWidth = .025f; cc.minMoveDistance = 0;
            Mask = ~(1 << 2); // ignore "Ignore Raycast" (triggers, decor)
            var px = new GameObject("Proxy"); px.layer = 2; px.transform.SetParent(transform, false);
            proxy = px.AddComponent<CapsuleCollider>(); proxy.isTrigger = true; proxy.center = cc.center; proxy.height = cc.height; proxy.radius = cc.radius * .96f;
        }

        public void Teleport(Vector3 p, float face)
        {
            cc.enabled = false; transform.position = p; cc.enabled = true;
            vel = Vector3.zero; yaw = face; carrier = null; fallTop = p.y; clambering = false; grounded = false; airTime = 0;
            Physics.SyncTransforms();
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 1 / 30f);
            if (dt <= 0 || frozen) return;
            In.Poll();
            zone = Zones.At(transform.position.y);
            justLanded = false;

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

            if (clambering) { Clamber(dt); return; }

            // 2. input relative to the camera
            Vector3 wish = Vector3.zero;
            if (stun <= 0)
            {
                var cam = CameraRig.I ? CameraRig.I.transform : null;
                Vector3 f = cam ? cam.forward.Flat().normalized : Vector3.forward, r = cam ? cam.right.Flat().normalized : Vector3.right;
                if (In.Bot) { f = Vector3.forward; r = Vector3.right; }
                wish = f * In.Move.y + r * In.Move.x;
                if (wish.sqrMagnitude > 1) wish.Normalize();
            }
            stun -= dt;
            if (In.JumpDown) { buffer = Buffer; lastJumpPress = Time.time; }
            idle = In.Move.sqrMagnitude > .01f || In.Jump || In.Look.sqrMagnitude > .01f ? 0 : idle + dt;

            Surface surf = groundPiece ? groundPiece.surface : null;
            bool slippery = grounded && surf != null && surf.slippery;

            // 3. horizontal movement
            Vector3 h = vel.Flat();
            if (grounded && !sliding)
            {
                Vector3 target = wish * Run;
                float acc = slippery ? (wish.sqrMagnitude > .01f ? IceAccel : IceDecel) : (wish.sqrMagnitude > .01f ? GroundAccel : GroundDecel);
                h = Vector3.MoveTowards(h, target, acc * dt);
            }
            else
            {
                Vector3 target = wish * Run;
                // air control: you can steer and brake, but you can't speed past a run unless something threw you
                float hs = h.magnitude;
                Vector3 add = (target - h); if (add.sqrMagnitude > 0) add = Vector3.ClampMagnitude(add, AirAccel * dt);
                if (hs > Run * 1.05f && Vector3.Dot(add, h) > 0) add -= h.normalized * Vector3.Dot(add, h.normalized);
                h += wish.sqrMagnitude > .01f ? add : Vector3.zero;
                if (hs > Run * 1.05f) h = Vector3.MoveTowards(h, h.normalized * Run, 2.5f * dt); // momentum bleeds off slowly
            }
            if (wish.sqrMagnitude > .02f) yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(wish.x, wish.z) * Mathf.Rad2Deg, 900 * dt);

            // 4. vertical
            float g = Gravity;
            coyote = grounded ? Coyote : coyote - dt;
            buffer -= dt;
            floating = false;
            if (buffer > 0 && coyote > 0 && stun <= 0)
            {
                vel.y = JumpV + Mathf.Max(0, carrierVel.y) * .5f;
                h += carrierVel.Flat() * .8f;   // keep the platform's momentum
                grounded = false; coyote = 0; buffer = 0; puffReady = true; puffedThisJump = floatedThisJump = false; carrier = null; jumps++;
                Jumped?.Invoke();
            }
            else if (!grounded && In.JumpDown && puffReady && airTime > .08f && stun <= 0)
            {
                vel.y = Mathf.Max(vel.y, PuffVel * (g < 25 ? .9f : 1));
                puffReady = false; buffer = 0; puffedThisJump = true;
                Puffed?.Invoke();
            }
            if (!grounded)
            {
                bool wantFloat = In.Jump && vel.y < 0 && heat > 0 && Time.time - lastJumpPress > .12f && stun <= 0;
                if (wantFloat)
                {
                    floating = true; floatedThisJump = true;
                    heat -= dt;
                    vel.y = Mathf.Max(vel.y - g * .25f * dt, -FloatFall);
                    if (vel.y < -FloatFall) vel.y = Ext.Damp(vel.y, -FloatFall, 10, dt);
                }
                else vel.y -= g * dt;
                vel.y = Mathf.Max(vel.y, -Terminal);
                airTime += dt;
            }
            else heat = Mathf.Min(HeatMax, heat + dt * 1.4f);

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
            float yBefore = transform.position.y;
            var flags = cc.Move(vel * dt);
            if ((flags & CollisionFlags.Above) != 0 && vel.y > 0) vel.y = 0;
            if (!grounded) fallTop = Mathf.Max(fallTop, transform.position.y);

            // 6. what are we standing on?
            bool was = grounded;
            Probe();
            if (grounded && !was && vel.y <= .1f) Land();
            if (!grounded)
            {
                if (was) { carrier = null; if (vel.y <= 0) vel.y = 0; }
                TryClamber(wish);
            }
            else groundTime += dt;

            // carried next frame by what we're on (movers only)
            if (grounded && ground && groundPiece && groundPiece.moving)
            {
                if (carrier != ground.transform) carrierVel = Vector3.zero;
                carrier = ground.transform; carrierLocal = carrier.InverseTransformPoint(transform.position); carrierRot = carrier.rotation;
            }
            else if (grounded) { carrier = null; carrierVel = Vector3.zero; }
            else if (carrier) { carrier = null; }

            if (grounded && groundPiece) groundPiece.Stand(this, dt);
            lanternRadius = Mathf.Lerp(2.4f, 5.2f, heat / HeatMax) * (floating ? .85f : 1);
            if (transform.position.y < Zones.SeaY - 3) Game.I.Sea();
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

        void TryClamber(Vector3 wish)
        {
            if (vel.y > 5 || stun > 0 || airTime < .05f) return;
            Vector3 fwd = wish.sqrMagnitude > .1f ? wish.normalized : Vector3.zero;
            if (fwd == Vector3.zero) return;
            Vector3 chest = transform.position + Vector3.up * .55f;
            if (!Physics.SphereCast(chest, .12f, fwd, out var wall, cc.radius + .35f, Mask, QueryTriggerInteraction.Ignore)) return;
            if (wall.normal.y > .5f || Vector3.Dot(wall.normal, fwd) > -.4f) return;
            // look for a ledge top just above our reach
            Vector3 over = wall.point - wall.normal * .35f; over.y = transform.position.y + 1.75f;
            if (!Physics.SphereCast(over, .1f, Vector3.down, out var top, 1.6f, Mask, QueryTriggerInteraction.Ignore)) return;
            if (top.normal.y < .7f) return;
            float rise = top.point.y - transform.position.y;
            if (rise < .45f || rise > 1.65f) return;
            Vector3 dest = top.point + Vector3.up * .02f;
            // room to stand up there?
            if (Physics.CheckCapsule(dest + Vector3.up * (cc.radius + .08f), dest + Vector3.up * (cc.height - cc.radius), cc.radius * .9f, Mask, QueryTriggerInteraction.Ignore)) return;
            clambering = true; clamberT = 0; clamberFrom = transform.position; clamberTo = dest; clamberOn = top.collider.transform;
            clamberLocal = clamberOn.InverseTransformPoint(dest); vel = Vector3.zero; carrier = null;
            yaw = Mathf.Atan2(-wall.normal.x, -wall.normal.z) * Mathf.Rad2Deg;
            Game.I.Clambered();
        }

        void Clamber(float dt)
        {
            clamberT += dt / .36f;
            Vector3 to = clamberOn ? clamberOn.TransformPoint(clamberLocal) : clamberTo;
            float t = Mathf.Clamp01(clamberT);
            // up first, then over
            Vector3 mid = new Vector3(clamberFrom.x, to.y + .15f, clamberFrom.z);
            Vector3 p = t < .6f ? Vector3.Lerp(clamberFrom, mid, t / .6f) : Vector3.Lerp(mid, to, (t - .6f) / .4f);
            cc.enabled = false; transform.position = p; cc.enabled = true;
            if (clamberT >= 1)
            {
                clambering = false; vel = Vector3.zero; fallTop = transform.position.y; airTime = 0; puffReady = true;
                Probe(); if (grounded && groundPiece) groundPiece.Land(this, 0);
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
