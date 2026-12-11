using UnityEngine;

namespace MW
{
    /// Why Wick left the ground, for the Keeper: knocked off (lightning, icicles), shoved (a horn blast, an orchard gust), sugar
    /// that crumbled, a book that shut, setting off across moth-glass on a low flame, or slipping off ice and ink. Watched from LateUpdate, after
    /// everything has moved, so it needs nothing from the movement code itself.
    public partial class Wick
    {
        public string lastCause; public float causeTime = -99, airborneAt = -99;
        bool causeHooked, wasGrounded; int jumpFrame = -1; Piece lastGround; float lastStun, lastGroundAt = -9; Vector3 lastPos;

        /// The cause counts for a fall when it came within 3 s of leaving the ground.
        public string FallCause => lastCause != null && Mathf.Abs(causeTime - airborneAt) <= 3 ? lastCause : null;
        public void NoteCause(string c) { lastCause = c; causeTime = Time.time; if (Keeper.Log) Debug.Log($"MW CAUSE {c} at y {transform.position.y:0.0}"); }

        void LateUpdate()
        {
            if (!causeHooked)
            {
                causeHooked = true;
                // a coyote jump just after walking off ice was a choice, not a slip
                Jumped += () => { jumpFrame = Time.frameCount; if (lastCause == "ice" && Time.time - causeTime < .2f) lastCause = null; };
            }
            if (!frozen && !clambering)
            {
                var zone = Zones.At(transform.position.y);   // where he is now (Wick.zone waits for his next Update after a teleport)
                bool warped = (transform.position - lastPos).sqrMagnitude > 4;   // a teleport (a warp, a respawn, the bot) isn't a take-off
                if (wasGrounded && !grounded) airborneAt = Time.time;
                if (wasGrounded && !grounded && !warped)
                {
                    bool jumped = Time.frameCount - jumpFrame <= 2;   // the jump fires a frame or so before he leaves the ground
                    var p = Time.time - lastGroundAt < .15f ? lastGround : null;
                    if (p && p.mech == Mech.Flap && FlapAngle(p) > 40) NoteCause("flap");
                    else if (p && !jumped && p.surface.slippery && stun <= 0) NoteCause("ice");
                    // in the Moth-Glass Dark on a low flame: the panes only light within your lantern, and it's shrunk
                    else if ((p && p.mech == Mech.MothGlass || zone != null && zone.index == 10) && heat < HeatMax * .3f) NoteCause("glass");
                }
                // the floor went: sugar that crumbled, or moth-glass that went out, within .3 s of standing on it (a shaking
                // cube can bounce him clear for a frame first, so this doesn't wait for a take-off)
                var g = lastGround;
                if (g && g.mech is Mech.Crumble or Mech.MothGlass && Time.time - lastGroundAt < .3f && g.colliders.Count > 0 && !g.colliders[0].enabled
                    && !(lastCause is "crumble" or "glass" && Time.time - causeTime < 1))
                    NoteCause(g.mech == Mech.Crumble ? "crumble" : "glass");
                // knocked: the stun only ever jumps up when something hits him
                if (stun > lastStun + .05f) NoteCause(Near(Mech.Icicle, 15) ? "icicle" : "lightning");   // an icicle hangs up to 12 m above where it hits
                if (!grounded && !warped)
                {
                    // in a horn's blast, or an orchard gust, while airborne (on the ground neither can move him much)
                    // only early in the airtime, and never over a cause already noted for it (a long fall from a book can
                    // pass through the orchard as a gust blows: it was still the book)
                    bool shoved = lastCause != null && causeTime >= airborneAt - .05f || Time.time - airborneAt > 3;
                    if (!shoved && InBlast()) NoteCause("horn");
                    else if (!shoved && Gust.Phase == Gust.State.Blow && Gust.Strength > .5f && zone != null && zone.wind > 0) NoteCause("gust");
                }
                else if (groundTime > .5f) lastCause = null;
            }
            // the piece he last stood on: the frame a crumbling cube's collider goes, he can still count as grounded on nothing
            if (grounded && groundPiece) { lastGround = groundPiece; lastGroundAt = Time.time; }
            wasGrounded = grounded; lastStun = stun; lastPos = transform.position;
        }

        static float FlapAngle(Piece p) => p.flaps != null && p.flaps.Length > 0 ? Quaternion.Angle(p.flaps[0].localRotation, p.flapRest[0]) : 0;

        bool Near(Mech m, float r)
        {
            foreach (var v in Piece.Volumes) if (v.mech == m && (v.transform.position - transform.position).sqrMagnitude < r * r) return true;
            return false;
        }

        bool InBlast()
        {
            Vector3 p = transform.position + Vector3.up * .5f;
            foreach (var v in Piece.Volumes)
            {
                if (v.mech != Mech.Horn || Mathf.Repeat(Time.time + v.phase, 5.5f) <= 4f) continue;
                Vector3 d = p - v.volBase; float along = Vector3.Dot(d, v.volDir);
                if (along > 0 && along < 14 && (d - v.volDir * along).sqrMagnitude < 9) return true;   // Piece.Volume's force volume
            }
            return false;
        }
    }
}
