using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MW
{
    public enum Hop { Start, Jump, Puff, Float, Bounce, Lift }

    /// One stop on the climb: where you land on a piece, and where you leave it for the next.
    public class Node
    {
        public int index; public Piece piece; public Zone zone; public Hop hop;
        public Transform landOn, departOn; public Vector3 landLocal, departLocal;
        public Vector3 Land => landOn ? landOn.TransformPoint(landLocal) : landLocal;
        public Vector3 Depart => departOn ? departOn.TransformPoint(departLocal) : departLocal;
        public int beacon = -1; public float gap, dy;
        public bool crux; public string seq;           // the hop before a beacon; the zone sequence this hop is part of
        public Vector3 landAt, departAt;               // where Land and Depart were when the course was laid out
    }

    /// Builds the whole spire from a fixed seed. It knows how far Wick can jump, so it lays a main path of reachable hops
    /// that spirals and wanders up through all twelve zones, with beacons, side branches to embers, junk below the hard
    /// jumps to catch falls, and scenery.
    public partial class Course : MonoBehaviour
    {
        public static Course I;
        public const uint Seed = 20261210;
        public readonly List<Node> nodes = new List<Node>();
        public readonly List<Beacon> beacons = new List<Beacon>();
        public readonly List<Ember> embers = new List<Ember>();
        public readonly List<Piece> pieces = new List<Piece>();
        public Transform[] zoneRoots;
        public Vector3 moonCentre; public float moonRadius; public Transform moonWick; public Piece moon;
        public float progress; public string status = "";
        public const int ExpectedHops = 1595;   // stops laid by the main loop (the moon's stair and ledge come after); Gauntlet checks it
        public static int LastLaid;              // what the last build actually laid
        public static float YieldMs = 12;
        public static bool OldYields;   // for timing: a frame every 12 hops, as the loader used to
        public uint restPrint;   // RestPrint() when the build finished
        public readonly Dictionary<int, (Piece piece, Vector3 at)> assists = new Dictionary<int, (Piece, Vector3)>();
        /// A short hash of the course's shape, made when it's built. Saves keep it, so a save from another version of
        /// the generator is noticed and moved to a fair beacon instead of into thin air (see Game.CheckCourse).
        public string Fingerprint;
        /// Makes Build throw at once (also -mw-breakbuild), to test the screen that says the world couldn't be built.
        public static bool Break;
        public static readonly Color MoonCold = new Color(.55f, .6f, .8f) * .16f, MoonWarm = new Color(1, .78f, .5f) * .42f;
        public readonly Dictionary<Piece, int> catchTo = new Dictionary<Piece, int>();   // catch junk -> the stop its route leads back to
        Rng rng;
        readonly Dictionary<string, int> fails = new Dictionary<string, int>();
        // where we're leaving from: the spots of the piece we stand on, so each try can leave from the side it heads to
        List<Kit.Spot> fromSpots; Kit.Spot fromLand; float fromWalk; Vector3 usedDepart;
        void Fail(string k) => fails[k] = fails.GetValueOrDefault(k) + 1;
        readonly List<Bounds> taken = new List<Bounds>();
        float spiralSign = 1, targetRadius = 14; int segmentLeft;

        void Awake() { I = this; }

        /// Generates the course from the seed (the editor, and -mw-live) or rebuilds it from the bake the editor made
        /// (players): see CourseBake.cs.
        public IEnumerator Build()
        {
            if (Break || Args.Has("-mw-breakbuild")) throw new System.InvalidOperationException("the build was broken on purpose (-mw-breakbuild)");
            var bake = Live(out string why) ? null : BakeBytes();
            if (bake == null) Debug.Log("MW course: generating from the seed (" + why + ")");
            var e = bake != null ? Load(bake) : Generate();
            while (e.MoveNext()) yield return e.Current;
        }

        IEnumerator Generate()
        {
            LoadProf.Begin();
            Kit.Building = true; beginLog = new List<Piece>(); configLog = new HashSet<Piece>();
            int baked = Kit.Prebake();
            var sinceYield = System.Diagnostics.Stopwatch.StartNew();
            rng = new Rng(Seed);
            zoneRoots = new Transform[Zones.All.Count];
            for (int i = 0; i < zoneRoots.Length; i++) { zoneRoots[i] = new GameObject(Zones.All[i].id).transform; zoneRoots[i].SetParent(transform, false); }

            // the broken lighthouse on the rocks, where it starts
            var z0 = Zones.All[0];
            var start = Kit.Spawn(new PieceDef("lighthouse_base", Role.Big, Surf.Stone, new Vector3(10, 10, 9), Prim.Cyl) { tilt = 0 }, z0, zoneRoots[0], Vector3.zero, 0, 1, true, rng);
            Register(start);
            var spots = Kit.Probe(start);
            Vector3 topCentre = start.bounds.center.WithY(start.bounds.max.y);
            var land = Best(spots, s => s.p.y * 3 - (s.p - topCentre).Flat().magnitude, 8);   // the top deck, near the middle
            var n0 = NewNode(start, z0, Hop.Start, land, land);
            AddBeacon(n0, spots, land.p);
            Vector2 headingDir = new Vector2(1, 0);
            Vector3 depart = PickDepart(spots, land, Dir(headingDir), 4f).p;
            n0.departOn = Anchor(start, land); n0.departLocal = n0.departOn ? n0.departOn.InverseTransformPoint(depart) : depart;
            HarbourDressing(z0);

            int sinceEmber = 0, built = 0;
            float segT = 0; int segK = 0, cruxLeft = 0;   // estimated seconds and hops since the last beacon; crux run-in
            for (int zi = 0; zi < Zones.All.Count; zi++)
            {
                var z = Zones.All[zi];
                int inZone = 0;
                while (true)
                {
                    float y = nodes[^1].Land.y;
                    if (y >= z.y1 && inZone > 4) break;
                    float prog = Mathf.Clamp01((y - z.y0) / (z.y1 - z.y0));
                    bool first = inZone == 0;
                    // a beacon about every BeaconSeconds of climbing: the three hops before it are the crux, the three after
                    // it a breather. Near the top of a zone the next zone's first beacon ends the segment instead.
                    float rise = inZone > 8 ? (y - zoneStartY) / inZone : .75f, left = (z.y1 - y) / Mathf.Max(.2f, rise);
                    // about 100 s a segment, but 5-8 beacons in every zone (the moon's own two count towards the last): the zone
                    // picks how many, then splits the climb that's left evenly between the ones still to place, the last segment
                    // ending at the next zone's first beacon
                    float perHop = inZone > 8 ? zoneT / inZone : HopGuess, zoneEst = zoneT + left * perHop;
                    bool lastZone = zi == Zones.All.Count - 1;
                    // (it only ever grows: a zone that turns out longer than its first hops suggested gets more, never fewer)
                    if (first) zoneWant = lastZone ? 4 : 5;
                    if (inZone >= 9) zoneWant = Mathf.Max(zoneWant, Mathf.Clamp(Mathf.RoundToInt(zoneEst / BeaconSeconds), lastZone ? 4 : 5, lastZone ? 6 : 8));
                    int still = zoneWant - zoneBeacons;
                    float segTarget = inZone > 8 ? (still > 0 ? (segT + left * perHop) / (still + 1) : float.MaxValue) : BeaconSeconds;
                    if (!first && seq == null && cruxLeft == 0 && segK >= 6 && still > 0 && left > 6 && segT + 3 * perHop >= segTarget) cruxLeft = 3;
                    if (!first && seq == null && cruxLeft == 0 && segK >= 6 && left <= 3.5f && left > 0) cruxLeft = Mathf.Max(1, Mathf.CeilToInt(left));
                    // the zone's signature runs: about one every 25 hops and at least three in every zone that has them, never
                    // in the crux (a run started late in a segment holds the crux back until it's done)
                    float seqEvery = Mathf.Clamp((inZone + left) / 3.8f, 9, 25);
                    if (first) { sinceSeq = 0; seqNext = rng.Range(.25f, .45f); }
                    if (seq == null && !first && z.sequences.Count > 0 && cruxLeft == 0 && segK >= 1 && sinceSeq >= seqNext * seqEvery && left > 6
                        && (segT + 3 * perHop < segTarget || seqCount[z.index] + (left - 6) / seqEvery < 3)) StartSequence(z);
                    bool crux = cruxLeft == 1, wantBeacon = crux && left > 2.5f && zoneBeacons < zoneWant;
                    float d = Mathf.Clamp01(z.difficulty + prog * DiffRamp + (segK < 3 ? -.25f : 0) + (cruxLeft > 0 ? .2f : 0));
                    var prev = nodes[^1];
                    var def = PickDef(z, first || wantBeacon, prev, inZone);
                    // how do we get there?
                    Hop hop; float gap, dy;
                    PlanHop(z, prev, d, first, crux, cruxLeft > 0, def.mech, out hop, out gap, out dy);
                    System.Func<Piece, Kit.Spot, List<Kit.Spot>, bool> accept = null;
                    if (seq != null) SequenceStep(z, prev, d, ref def, ref hop, ref gap, ref dy, ref accept);
                    headingDir = NextHeading(depart, headingDir, z);
                    bool placed = Place(def, z, depart, headingDir, gap, dy, hop, out var piece, out var landSpot, out var pspots, true, accept);
                    if (!placed && seq != null)
                    {
                        // no room for the sequence's hop: drop the run and carry on with an ordinary one
                        Fail("seq-abandoned:" + seq.name); seq = null; sinceSeq = 0; seqNext = .2f;   // and try another a few hops on
                        def = PickDef(z, first || wantBeacon, prev, inZone);
                    }
                    // no room for that hop: plan another (a long leap that won't fit is often fine a little shorter or lower)
                    for (int again = 0; !placed && again < 2; again++)
                    {
                        PlanHop(z, prev, d, first, crux, cruxLeft > 0, def.mech, out hop, out gap, out dy);
                        placed = Place(def, z, depart, headingDir, gap, dy, hop, out piece, out landSpot, out pspots, true);
                    }
                    if (!placed)
                    {
                        // try a plain hop with an easy piece before giving up on this step
                        def = PickDef(z, true, prev, inZone); hop = Hop.Jump; gap = 1.4f; dy = .4f;
                        if (!Place(def, z, depart, Rotate(headingDir, 60 * spiralSign), gap, dy, hop, out piece, out landSpot, out pspots, true))
                        { Debug.LogWarning($"MW course: stuck at node {nodes.Count} in {z.id}, forcing a step"); usedDepart = depart; ForceStep(z, depart, headingDir, out piece, out landSpot, out pspots); hop = Hop.Jump; }
                    }
                    if (fromSpots != null && (usedDepart - depart).sqrMagnitude > .01f)
                    {
                        // the hop left from another side of the last piece than we first thought
                        var dspot = Best(fromSpots, s => -(s.p - usedDepart).sqrMagnitude, 0);
                        prev.departOn = Anchor(prev.piece, dspot); prev.departLocal = prev.departOn ? prev.departOn.InverseTransformPoint(usedDepart) : usedDepart;
                    }
                    var node = NewNode(piece, z, hop, landSpot, landSpot);
                    node.gap = gap; node.dy = dy; node.crux = cruxLeft > 0;   // the crux run: the last three hops into a beacon
                    if (first) { zoneStartY = landSpot.p.y; zoneT = 0; zoneBias = 0; }
                    // steer the zone's mean success (by Predict) onto its place on the curve
                    if (!first && hop is not (Hop.Bounce or Hop.Lift))
                        zoneBias = Mathf.Clamp(zoneBias + BiasGain * (ZoneMean(zi) - Predict(z, hop, gap, dy, piece.def.mech)), -.35f, .25f);
                    float hs = HopSeconds(hop, gap, prev.piece, piece);
                    inZone++; sinceEmber++; built++; segK++; segT += hs; zoneT += hs;
                    if (cruxLeft > 0) cruxLeft--;
                    if (first && zi == 0) { zoneBeacons = 1; segT = 0; segK = 0; }   // the harbour's own beacon, one hop back, is its first
                    else if (first || wantBeacon) { zoneBeacons = first ? 1 : zoneBeacons + 1; AddBeacon(node, pspots, landSpot.p); segLog.Add(segT); segT = 0; segK = 0; cruxLeft = 0; }
                    // where we leave from
                    var nextDir = NextHeadingPeek(landSpot.p, headingDir, z);
                    var dep = PickDepart(pspots, landSpot, Dir(nextDir), piece.def.role == Role.Big ? 5.5f : 3.5f);
                    fromWalk = piece.def.role == Role.Big ? 5.5f : 3.5f; bool fixedDep = false;
                    if (seq != null)
                    {
                        node.seq = seq.name;
                        // walks and rides leave from the far end: along the girder or the ice, round the gear
                        if (SequenceDepart(seq, seqStep, piece, pspots, landSpot, out var far)) { dep = far; fixedDep = true; headingDir = new Vector2((far.p - landSpot.p).x, (far.p - landSpot.p).z).normalized; if (seq.name == "gear ride") headingDir = Outward(piece, far.p, headingDir); }
                        if (seqStep == 0) Debug.Log($"MW SEQ {z.id} {seq.name} {node.index}");
                        if (++seqStep >= seq.length) { seq = null; sinceSeq = 0; seqNext = rng.Range(.7f, 1.05f); seqCount[z.index]++; }
                    }
                    else sinceSeq++;
                    depart = dep.p; fromSpots = fixedDep ? null : pspots; fromLand = landSpot;
                    node.departOn = Anchor(piece, dep); node.departLocal = node.departOn ? node.departOn.InverseTransformPoint(depart) : depart;

                    // falls from hard hops, and from rods and horns that knock you off, land on junk that leads back
                    Vector3 hopDir = (landSpot.p - prev.Depart).Flat().normalized;
                    if (hop == Hop.Puff || hop == Hop.Float || gap > 3.2f || rng.Chance(CatchPlain)) Catch(z, prev.Depart, hopDir, node.index);
                    if (piece.mech is Mech.Lightning or Mech.Horn) Catch(z, landSpot.p, piece.mech == Mech.Horn ? piece.volDir.Flat().normalized : landSpot.p.Flat().normalized, node.index);
                    if (sinceEmber >= 9 && node.beacon < 0 && rng.Chance(.5f) && SideEmber(z, node, pspots, landSpot, d)) sinceEmber = 0;
                    if (rng.Chance(.55f)) Dressing(z, landSpot.p);
                    // a frame for the loading screen every few dozen milliseconds of work: often enough to animate, rarely
                    // enough that a phone waiting on its display doesn't double the load
                    if (OldYields ? built % 12 == 0 : sinceYield.ElapsedMilliseconds >= YieldMs)
                    {
                        progress = .97f * Mathf.Clamp01(built / (float)ExpectedHops); status = z.name;
                        LoadProf.Pause(); yield return null; LoadProf.Resume(); sinceYield.Restart();
                    }
                }
            }
            fromSpots = null;
            LoadProf.Push("finale"); Finale(); LoadProf.Pop();
            foreach (var n in nodes) { n.landAt = n.Land; n.departAt = n.Depart; }
            Debug.Log("MW SEQ per zone: " + string.Join(" ", seqCount));
            LogBeacons();
            LoadProf.Push("assists"); Assists(); LoadProf.Pop();
            LoadProf.Push("icicles"); Icicles(); LoadProf.Pop();
            Fingerprint = Hash();
            Debug.Log($"MW FINGERPRINT {Fingerprint} hops {nodes.Count}");
            progress = 1;
            Kit.ProbeDone();
            Kit.Building = false;
            LastLaid = built; Debug.Log(LoadProf.End() + $", {built} hops laid, {baked} meshes cooked ahead");
            restPrint = RestPrint(); Debug.Log($"MW course print {restPrint:X8}");
            Source = "generated"; Settle(); Finished();
            Baked = Snapshot(); beginLog = null; configLog = null;
            CompareWithBake();
            var fl = new List<string>(); foreach (var kv in fails) fl.Add(kv.Key + "=" + kv.Value); fl.Sort();
            Debug.Log("MW course fails: " + string.Join(", ", fl));
            Debug.Log($"MW course catches: {catches} routes, {catchTo.Count} pieces; catch {swCatch.ElapsedMilliseconds} ms, place {swPlace.ElapsedMilliseconds} ms");
            Debug.Log($"MW course built: {nodes.Count} hops, {beacons.Count} beacons, {embers.Count} embers, {pieces.Count} pieces, {Kit.Missing} missing models, top {nodes[^1].Land.y:0}m");
        }

        /// A hash of the course at rest (every stop, piece and ember to the centimetre), taken before anything moves, so
        /// a faster loader can prove it builds the same climb.
        public uint RestPrint()
        {
            uint h = 2166136261;
            void Mix(long v) { for (int i = 0; i < 8; i++) { h ^= (uint)(v & 255); h *= 16777619; v >>= 8; } }
            void V(Vector3 p) { Mix(Mathf.RoundToInt(p.x * 100)); Mix(Mathf.RoundToInt(p.y * 100)); Mix(Mathf.RoundToInt(p.z * 100)); }
            Mix(nodes.Count); Mix(beacons.Count); Mix(embers.Count); Mix(pieces.Count); Mix(assists.Count);
            foreach (var n in nodes) { V(n.Land); V(n.Depart); }
            foreach (var p in pieces) { V(p.transform.position); foreach (char ch in p.def.model) Mix(ch); }
            foreach (var e in embers) V(e.transform.position);
            foreach (var b in beacons) V(b.transform.position);
            return h;
        }

        // ---------------------------------------------------------------- choices

        PieceDef PickDef(Zone z, bool roomy, Node prev, int inZone)
        {
            var list = new List<PieceDef>(); float total = 0;
            bool art = false; foreach (var d in z.kit) if (Kit.Has(z, d)) art = true;
            foreach (var d in z.kit)
            {
                if (d.role is Role.Deco or Role.Hazard) continue;
                if (art && !Kit.Has(z, d)) continue;          // once a kit has art, stand-ins drop out
                float w = d.weight;
                if (roomy) { if (d.role != Role.Big) continue; }
                else w = Weight(z, d, prev, inZone);
                list.Add(d); total += w;
            }
            if (list.Count == 0) return PickDef(z, false, prev, inZone);
            float pick = rng.Value * total;
            foreach (var d in list)
            {
                float w = roomy ? d.weight : Weight(z, d, prev, inZone);
                pick -= w; if (pick <= 0) return d;
            }
            return list[^1];
        }

        static float Weight(Zone z, PieceDef d, Node prev, int inZone)
        {
            float w = d.weight;
            if (d.role == Role.Big) w *= .35f;
            if (d.mech != Mech.None && d.mech != Mech.Slippery && prev.piece && prev.piece.def == d) w *= .2f; // not the same trick twice running
            if (d.mech == z.feature) w *= inZone < 4 ? .5f : 1.5f;
            if (prev.piece && prev.piece.def.mech is Mech.Bounce or Mech.Updraft or Mech.Bell && d.mech is Mech.Bounce or Mech.Updraft or Mech.Bell) w *= .3f;
            if (d.mech == Mech.Updraft) w *= z.bias.lift;
            if (d.mech is Mech.Bounce or Mech.Bell) w *= z.bias.bounce;
            return w;
        }

        void PlanHop(Zone z, Node prev, float d, bool first, bool crux, bool hard, Mech to, out Hop hop, out float gap, out float dy)
        {
            // a hop the table says most players would fail is rolled again, unless it's the crux
            for (int roll = 0; ; roll++)
            {
                PlanHop1(z, prev, d, first, crux, hard, to, out hop, out gap, out dy);
                if (crux || roll >= 4 || hop is Hop.Bounce or Hop.Lift || Predict(z, hop, gap, dy, to) >= .4f) break;
                rerolls++;
            }
        }

        void PlanHop1(Zone z, Node prev, float d, bool first, bool crux, bool hard, Mech to, out Hop hop, out float gap, out float dy)
        {
            var pm = prev.piece ? prev.piece.def.mech : Mech.None;
            if (pm is Mech.Bounce or Mech.Bell)
            {
                hop = Hop.Bounce; gap = rng.Range(.6f, 2.4f); dy = rng.Range(2.2f, pm == Mech.Bell ? 2.6f : 3.6f);
            }
            else if (pm == Mech.Updraft)
            {
                hop = Hop.Lift; gap = rng.Range(.6f, 2.0f); dy = rng.Range(3.5f, 6.5f);
            }
            else
            {
                float roll = rng.Value;
                // plain short jumps are near-certain whatever the zone (you can always puff), so harder ground has fewer of them
                float pFloat = first ? 0 : Mathf.Max(0, d - .3f) * .2f, pPuff = first ? 0 : .12f + .55f * d, pClimb = first ? 0 : .12f + .15f * d;
                // the run into a beacon is mostly lantern work and tall clambers; the crux hop itself rolls again for a puff or float
                if (hard) { pFloat = Mathf.Max(0, d - .2f) * .3f; pPuff = .5f; pClimb = .3f; }
                if (crux) { pFloat = Mathf.Max(0, d - .2f) * .45f; pPuff = .55f; pClimb = .15f; }
                bool low = z.gravity < 25; float reach = low ? Mathf.Sqrt(30f / z.gravity) * 10.5f / 10f : 1;
                // in low gravity a float of 7-10 m is a sure thing; the hard hops there are long rising leaps
                if (low) { pFloat *= .25f; pClimb += .1f; }
                // the zone's taste in hops
                var b = z.bias;
                float wF = pFloat * b.flt, wP = pPuff * b.puff, wC = pClimb * b.climb, wJ = Mathf.Max(.05f, 1 - pFloat - pPuff - pClimb) * b.jump;
                float sum = wF + wP + wC + wJ; pFloat = wF / sum; pPuff = wP / sum; pClimb = wC / sum;
                // a zone running easier than its place on the curve swaps some sure jumps for lantern work and clambers
                float pHard = pFloat + pPuff + pClimb;
                if (!first && !hard && pHard > 0)
                {
                    float k = Mathf.Clamp(pHard * (1 - 3 * zoneBias), .05f, .92f) / pHard;
                    pFloat *= k; pPuff *= k; pClimb *= k;
                }
                // how hard: a success to aim for from the difficulty, then the longest gap (or tallest climb) that keeps it,
                // by Predict. Easy hops spread over the easy range; hard ones sit near the edge of what's makeable.
                float sHop = Mathf.Clamp(TargetS(d) + zoneBias + rng.Range(-.06f, .08f), crux ? .3f : .4f, .99f);
                float edge = Mathf.Lerp(rng.Range(.2f, 1f), 1, Mathf.Clamp01(d * 1.5f));
                if (first) { hop = Hop.Jump; gap = rng.Range(.9f, 1.6f); dy = rng.Range(-.2f, .8f); }
                else if (roll < pFloat + pPuff)
                {
                    // a puff, or a float when it's longer than a puff carries (5.5 m, half as far again in low gravity)
                    bool fl = roll < pFloat;
                    dy = fl ? rng.Range(-2.6f, -.6f) : rng.Range(low ? .4f : 0, Mathf.Min(2.4f, 1.3f + .9f * d)) * (low ? 1.9f : 1);
                    float g0 = low ? (fl ? 7 : 3.8f) : fl ? 4.8f : 2.6f, g1 = GapFor(z, dy, sHop, g0, low ? (fl ? 10 : 13f) : fl ? 10 : 9f, to);
                    gap = Mathf.Lerp(g0, g1, edge);
                    hop = fl || (!low && gap > 5.5f) ? Hop.Float : Hop.Puff;
                }
                else if (roll < pFloat + pPuff + pClimb && (hard || Predict(z, Hop.Jump, .9f * reach, low ? 2.3f : 1.5f, to) >= sHop - .08f))
                {
                    // a tall step: jump and clamber up the lip (in low gravity, a tall jump)
                    hop = Hop.Jump; gap = rng.Range(.6f, 1.3f) * reach;
                    float u1 = low ? 3.2f : 2.15f, u = 1.5f;
                    for (float x = 1.5f; x <= u1; x += .02f) if (Predict(z, Hop.Jump, gap, x, to) >= sHop) u = x; else break;
                    dy = Mathf.Lerp(1.5f, u, edge);
                }
                else
                {
                    hop = Hop.Jump; dy = rng.Range(-.2f, Mathf.Min(1.4f, .8f + .8f * d)) * (low ? 1.5f : 1);
                    gap = rng.Range(.9f, 1.5f + 1.6f * d) * reach;
                }
            }
            if (z.wind > 0 && hop is Hop.Float or Hop.Puff) gap -= .4f;   // the gusts make long hops longer
        }

        /// The longest gap (from g0 up to g1) that Predict says still keeps success at s or better.
        float GapFor(Zone z, float dy, float s, float g0, float g1, Mech to)
        {
            float best = g0;
            for (float g = g0; g <= g1; g += .05f) { if (Predict(z, Hop.Puff, g, dy, to) >= s) best = g; else break; }
            return best;
        }

        /// The success a hop at difficulty d should have: about 1 when easy, down to about .5 at the top.
        public static float TargetS(float d) => 1 - SDrop * Mathf.Pow(Mathf.Clamp01(d), SCurve);
        public static float SDrop = .65f, SCurve = 1.5f;

        // ---------------------------------------------------------------- sequences

        Sequence seq; int seqStep, sinceSeq; float seqNext = 1; readonly int[] seqCount = new int[16];

        void StartSequence(Zone z)
        {
            float total = 0; foreach (var q in z.sequences) total += q.chance;
            float pick = rng.Value * total;
            foreach (var q in z.sequences) { pick -= q.chance; if (pick <= 0) { seq = q; break; } }
            seq ??= z.sequences[^1]; seqStep = 0;
        }

        PieceDef SeqDef(Zone z)
        {
            var defs = z.kit.FindAll(d => System.Array.IndexOf(seq.models, d.model) >= 0 && (Kit.Has(z, d) || !AnyArt(z)));
            return defs.Count > 0 ? rng.Pick(defs) : null;
        }

        /// One hop of the active sequence: which junk and what kind of hop.
        void SequenceStep(Zone z, Node prev, float d, ref PieceDef def, ref Hop hop, ref float gap, ref float dy, ref System.Func<Piece, Kit.Spot, List<Kit.Spot>, bool> accept)
        {
            var sd = SeqDef(z);
            bool bounced = hop is Hop.Bounce or Hop.Lift;   // a hop off a drum or out of a chimney stays what it is
            switch (seq.name)
            {
                case "sugar sprint": def = sd ?? def; if (!bounced) { hop = Hop.Jump; gap = rng.Range(1.2f, 1.7f); dy = rng.Range(-.3f, .3f); } break;
                case "lily run": def = sd ?? def; if (!bounced) { hop = Hop.Jump; gap = rng.Range(1.3f, 2.0f); dy = rng.Range(-.3f, .3f); } break;
                case "shelf climb": def = sd ?? def; if (!bounced) { hop = Hop.Jump; gap = rng.Range(.6f, 1.2f); dy = rng.Range(1.6f, 1.9f); } break;
                case "kite chain": def = sd ?? def; break;
                case "drum line": def = sd ?? def; if (!bounced) { hop = Hop.Jump; gap = rng.Range(1f, 1.6f); dy = rng.Range(0, .6f); } break;
                case "chimney lift": def = sd ?? def; if (!bounced) { hop = Hop.Jump; gap = rng.Range(1f, 1.6f); dy = rng.Range(0, .6f); } break;
                case "gear ride":
                    def = sd ?? def; if (!bounced && hop is Hop.Float) { hop = Hop.Puff; gap = rng.Range(2.4f, 3f); dy = rng.Range(0, 1f); }
                    accept = (p, land, sp) => FarSpot(sp, land, s => RimAngle(p, land.p, s.p) is >= 120 and <= 180 && (s.p - p.bounds.center).Flat().magnitude > p.bounds.extents.x * .5f, out _);
                    break;
                case "girder walk":
                case "ice slide":
                    if (seqStep == 0)
                    {
                        def = sd ?? def; if (!bounced && hop is Hop.Float or Hop.Puff) { hop = Hop.Jump; gap = rng.Range(1.2f, 2f); dy = rng.Range(-.4f, .5f); }
                        float walk = seq.name == "girder walk" ? 6f : 3.5f;
                        accept = (p, land, sp) => FarSpot(sp, land, s => (s.p - land.p).Flat().magnitude >= walk, out _);
                    }
                    else if (!bounced) { hop = Hop.Puff; gap = rng.Range(2.8f, 3.3f + 1.2f * d); dy = rng.Range(0f, 1.2f); }
                    break;
                case "blind float":
                    def = sd ?? def;
                    if (seqStep == 1 && !bounced) { hop = Hop.Float; gap = rng.Range(5f, 5.6f + 1.4f * d); dy = rng.Range(-2.4f, -.8f); }
                    break;
                case "long leap":
                    def = sd ?? def;
                    if (seqStep == 1 && !bounced) { hop = Hop.Puff; gap = rng.Range(9f, 10f); dy = rng.Range(-.5f, .5f); }
                    break;
            }
        }

        /// Where a walk or a ride leaves from: the girder's far end, the far side of the ice, round the gear.
        bool SequenceDepart(Sequence q, int step, Piece p, List<Kit.Spot> sp, Kit.Spot land, out Kit.Spot far)
        {
            far = default;
            if (step != 0) return false;
            return q.name switch
            {
                "gear ride" => FarSpot(sp, land, s => RimAngle(p, land.p, s.p) is >= 120 and <= 180 && (s.p - p.bounds.center).Flat().magnitude > p.bounds.extents.x * .5f, out far),
                "girder walk" => FarSpot(sp, land, s => (s.p - land.p).Flat().magnitude >= 6f, out far),
                "ice slide" => FarSpot(sp, land, s => (s.p - land.p).Flat().magnitude >= 3.5f, out far),
                _ => false,
            };
        }

        static bool FarSpot(List<Kit.Spot> sp, Kit.Spot land, System.Func<Kit.Spot, bool> ok, out Kit.Spot far)
        {
            far = default; float best = -1;
            foreach (var s in sp)
            {
                if (s.around < 3 || Mathf.Abs(s.p.y - land.p.y) > .35f || !ok(s)) continue;
                float v = (s.p - land.p).Flat().magnitude + s.around * .05f;
                if (v > best) { best = v; far = s; }
            }
            return best >= 0;
        }

        static float RimAngle(Piece p, Vector3 a, Vector3 b)
        {
            Vector3 c = p.bounds.center; return Vector3.Angle((a - c).Flat(), (b - c).Flat());
        }

        static Vector2 Outward(Piece p, Vector3 at, Vector2 fallback)
        {
            Vector3 o = (at - p.bounds.center).Flat(); if (o.sqrMagnitude < .01f) return fallback;
            o.Normalize(); return new Vector2(o.x, o.z);
        }

        // ---------------------------------------------------------------- difficulty

        public static float BeaconSeconds = 100, HopGuess = 5.5f, DiffRamp = .075f;
        /// The mean success each zone aims for: .95 in the harbour down to .65 in the Dark, evenly; the Starwell aims lower
        /// because its moon stairs at the end are a sure thing and count towards it.
        public static float ZoneMean(int zi) => zi >= Zones.All.Count - 1 ? .55f : .95f - .03f * zi;
        public static float BiasGain = .08f;
        float zoneStartY, zoneT, zoneBias; int rerolls, zoneBeacons, zoneWant = 6; readonly List<float> segLog = new List<float>();

        /// A rough time for a decent player to make a hop, counting a few retries (x2.5): run-up and flight, plus waiting
        /// for moving junk and timing the lantern.
        static float HopSeconds(Hop hop, float gap, Piece from, Piece to)
        {
            float pen = hop switch { Hop.Puff => .3f, Hop.Float => .8f, Hop.Lift => 1f, _ => 0 };
            foreach (var p in new[] { from, to })
                if (p) pen += p.mech switch
                {
                    Mech.Spin or Mech.Swing or Mech.Sway or Mech.Drift or Mech.Flap or Mech.Lightning or Mech.Horn => .75f,
                    Mech.Bob or Mech.Sink or Mech.Crumble or Mech.Slippery or Mech.MothGlass => .3f,
                    _ => 0,
                };
            return (gap / 6f + 1.2f + pen) * 2.5f;
        }

        /// How often a player makes a hop like this: the reach envelope the forgiving bot measured on plain blocks
        /// (HopTable), times what real junk costs: clambers up odd-shaped lips (measured on the course, by rise), and a
        /// little for everything else; then what the junk you land on costs (MechS).
        public static float Predict(Zone z, Hop hop, float gap, float dy, Mech to = Mech.None)
        {
            bool low = z.gravity < 25;
            // (in low gravity the blocks overstate how much a rise costs on a long leap)
            float s = HopTable.S("Any", low, gap, low && hop != Hop.Jump ? dy * .7f : dy) * .96f;
            if (!low && gap > 6.5f) s *= .93f;   // long floats onto real junk land a little worse than onto the test blocks
            bool climb = hop == Hop.Jump && (low ? dy > 2.2f : dy > 1.45f);
            if (climb) s = Mathf.Min(s, ClimbS(low ? dy - .9f : dy));
            return Mathf.Min(1, s * MechS(to, low ? gap / 1.48f : gap, climb) * ZoneFit[Mathf.Clamp(z.index, 0, ZoneFit.Length - 1)]);
        }

        /// What's left over per zone (the forgiving bot's success over Predict, two runs of iteration 8 agreeing to .01):
        /// the shapes, light and weather each zone's junk brings that the blocks and the mechanics above don't capture.
        static readonly float[] ZoneFit = { .99f, 1f, 1.02f, 1.015f, 1.035f, .98f, 1.16f, 1.19f, 1.015f, .975f, 1.13f, .99f };

        /// What landing on moving or tricky junk costs, by the gap (in normal-gravity metres), measured by the forgiving bot
        /// on the course (iteration 8): long arrivals onto ice slide off, a pane you can't see until late is fine from 6 m
        /// and mostly missed from 7, kites swing away from you, spinning rims throw clambers.
        public static float MechS(Mech m, float gap, bool climb)
        {
            float Ramp(float a, float b, float lo) => Mathf.Lerp(1, lo, Mathf.Clamp01((gap - a) / (b - a)));
            return m switch
            {
                Mech.Drift => .4f,
                Mech.MothGlass => climb ? .35f : Ramp(6.5f, 8, .45f),
                Mech.Slippery => climb ? 1 : Ramp(5, 9, .4f),
                Mech.Sway => .83f * Ramp(3, 6, .8f),
                Mech.Sink => Ramp(5, 7, .88f),
                Mech.Lightning => .82f,
                Mech.Spin => climb ? .6f : .97f,
                Mech.Swing => .95f,
                Mech.Horn => .92f,
                Mech.Bell => .94f,
                _ => 1f,
            };
        }
        static float ClimbS(float dy) => dy < 1.45f ? .9f : dy < 2.0f ? Mathf.Lerp(.78f, .64f, (dy - 1.45f) / .55f) : Mathf.Lerp(.64f, .35f, (dy - 2.0f) / .3f);

        void LogBeacons()
        {
            var per = new int[Zones.All.Count]; foreach (var b in beacons) per[b.node.zone.index]++;
            var gaps = new List<int>(); for (int i = 1; i < beacons.Count; i++) gaps.Add(beacons[i].node.index - beacons[i - 1].node.index);
            float mean = 0; foreach (var g in segLog) mean += g; mean /= Mathf.Max(1, segLog.Count);
            float var_ = 0; foreach (var g in segLog) var_ += (g - mean) * (g - mean); float cv = Mathf.Sqrt(var_ / Mathf.Max(1, segLog.Count)) / Mathf.Max(1, mean);
            var hist = new int[8]; foreach (var g in segLog) hist[Mathf.Clamp((int)(g / 25), 0, 7)]++;
            float hm = 0; foreach (var g in gaps) hm += g; hm /= Mathf.Max(1, gaps.Count);
            float hv = 0; foreach (var g in gaps) hv += (g - hm) * (g - hm); float hcv = Mathf.Sqrt(hv / Mathf.Max(1, gaps.Count)) / Mathf.Max(1, hm);
            // spacing inside each zone (zones differ in length, and each gets 5-8 beacons, so the global cv mixes the two)
            float zcv = 0; int zn = 0;
            for (int zi = 0; zi < Zones.All.Count; zi++)
            {
                var g = new List<float>(); for (int i = 0; i < segLog.Count && i + 1 < beacons.Count; i++) if (beacons[i + 1].node.zone.index == zi && beacons[i].node.zone.index == zi) g.Add(segLog[i]);
                if (g.Count < 2) continue;
                float m = 0; foreach (var x in g) m += x; m /= g.Count; float v = 0; foreach (var x in g) v += (x - m) * (x - m);
                zcv += Mathf.Sqrt(v / g.Count) / m; zn++;
            }
            Debug.Log($"MW BEACONS per zone: {string.Join(" ", per)}; segment seconds mean {mean:0} cv {cv:0.00} (within zones {zcv / Mathf.Max(1, zn):0.00}); histogram (25 s bins) {string.Join(" ", hist)}; hops between {Min(gaps)}-{Max(gaps)} (mean {hm:0.0}, cv {hcv:0.00}); rerolled {rerolls}");
        }
        static int Min(List<int> l) { int m = int.MaxValue; foreach (var x in l) m = Mathf.Min(m, x); return m; }
        static int Max(List<int> l) { int m = int.MinValue; foreach (var x in l) m = Mathf.Max(m, x); return m; }

        static Vector3 Dir(Vector2 h) => new Vector3(h.x, 0, h.y).normalized;
        static Vector2 Rotate(Vector2 v, float deg) { float r = deg * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r); return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c); }

        /// The path winds around the spire: spirals, swings out to far islands, comes back in.
        Vector2 NextHeading(Vector3 from, Vector2 cur, Zone z)
        {
            if (--segmentLeft <= 0)
            {
                segmentLeft = rng.Range(6, 15);
                float roll = rng.Value;
                targetRadius = roll < .2f ? z.RadiusMax + rng.Range(4, 14) : roll < .4f ? z.RadiusMin : rng.Range(z.RadiusMin + 2, z.RadiusMax);
                if (rng.Chance(.35f)) spiralSign = -spiralSign;
            }
            return Steer(from, cur, rng.Range(-38f, 38f));
        }
        Vector2 NextHeadingPeek(Vector3 from, Vector2 cur, Zone z) => Steer(from, cur, 0);
        Vector2 Steer(Vector3 from, Vector2 cur, float noise)
        {
            Vector2 p = new Vector2(from.x, from.z); float rad = p.magnitude;
            Vector2 radial = rad > .1f ? p / rad : new Vector2(1, 0), tangent = new Vector2(-radial.y, radial.x) * spiralSign;
            Vector2 want = tangent + radial * Mathf.Clamp((targetRadius - rad) / 7f, -1.4f, 1.4f);
            want = Rotate(want.normalized, noise);
            // turn gradually, so the path reads as a route
            return Vector2.Lerp(cur.normalized, want.normalized, .7f).normalized;
        }

        // ---------------------------------------------------------------- placing

        bool Place(PieceDef def, Zone z, Vector3 depart, Vector2 heading, float gap, float dy, Hop hop, out Piece piece, out Kit.Spot land, out List<Kit.Spot> spots, bool flexible = false,
                   System.Func<Piece, Kit.Spot, List<Kit.Spot>, bool> accept = null)
        {
            LoadProf.Push("place");
            try { return PlaceInner(def, z, depart, heading, gap, dy, hop, out piece, out land, out spots, flexible, accept); }
            finally { LoadProf.Pop(); }
        }
        bool PlaceInner(PieceDef def, Zone z, Vector3 depart, Vector2 heading, float gap, float dy, Hop hop, out Piece piece, out Kit.Spot land, out List<Kit.Spot> spots, bool flexible,
                        System.Func<Piece, Kit.Spot, List<Kit.Spot>, bool> accept)
        {
            piece = null; land = default; spots = null; usedDepart = depart;
            swPlace.Start(); try {
            for (int attempt = 0; attempt < 12; attempt++)
            {
                Vector2 hd = Rotate(heading, attempt == 0 ? 0 : (attempt % 2 == 1 ? 1 : -1) * (12 + attempt * 9));
                Vector3 dir = Dir(hd);
                float g = gap * (attempt > 7 ? .8f : 1);
                Vector3 dep = depart;
                if (flexible && fromSpots != null) { var ds = PickDepart(fromSpots, fromLand, dir, fromWalk); if (ds.around > 0) dep = ds.p; }
                Vector3 target = dep + dir * g + Vector3.up * dy;
                float scale = def.scale * (1 + rng.Range(-def.scaleVar, def.scaleVar));
                var p = Kit.Spawn(def, z, zoneRoots[z.index], target, rng.Range(0, 360f), scale, true, rng);
                if (def.mech == Mech.Horn) Hazard.AimHorn(p, dir, 35);   // it blows along the route, not off the spire
                var sp = Kit.Probe(p);
                var inner = sp.FindAll(s => s.around >= 7);
                if (inner.Count == 0) inner = sp.FindAll(s => s.around >= 3);
                if (inner.Count == 0) { fails["nospot:" + def.model] = fails.GetValueOrDefault("nospot:" + def.model) + 1; Kill(p); continue; }
                // land on the near side of the piece, a step in from its edge
                var near = Best(inner, s => -Vector3.Dot(s.p - p.bounds.center, dir) - Mathf.Abs(s.p.y - p.bounds.max.y) * .3f, 1);
                Vector3 shift = target - near.p;
                p.transform.position += shift; Physics.SyncTransforms();
                for (int i = 0; i < sp.Count; i++) { var s = sp[i]; s.p += shift; sp[i] = s; }
                near.p += shift; p.bounds = Kit.WorldBounds(p);
                // a clamber needs a wall to grab: thin and rounded pieces only take hops you can jump onto outright
                if (hop == Hop.Jump && near.p.y - dep.y > 1.45f && Clamberable(p, near.p, dep) == false) { Fail("thin"); Kill(p); continue; }
                if (!Free(p, dep, near.p, hop)) { Kill(p); continue; }
                if (accept != null && !accept(p, near, sp)) { Fail("seq-shape"); Kill(p); continue; }
                Register(p); usedDepart = dep;
                piece = p; land = near; spots = sp;
                return true;
            }
            return false;
            } finally { swPlace.Stop(); }
        }

        void ForceStep(Zone z, Vector3 depart, Vector2 heading, out Piece piece, out Kit.Spot land, out List<Kit.Spot> spots)
        {
            // the zone's own smallest plain step with a proper top to stand on (never a harbour crate up in the clouds),
            // else its smallest plain big piece, else a stand-in block in the zone's colours
            Vector3 target = depart + Dir(heading) * 1.4f + Vector3.up * .5f;
            var defs = z.kit.FindAll(d => d.role == Role.Step && d.mech == Mech.None && (Kit.Has(z, d) || !AnyArt(z)));
            defs.Sort((a, b) => Vol(a).CompareTo(Vol(b)));
            var big = z.kit.FindAll(d => d.role == Role.Big && d.mech == Mech.None && (Kit.Has(z, d) || !AnyArt(z)));
            big.Sort((a, b) => Vol(a).CompareTo(Vol(b))); defs.AddRange(big);   // (no step with a flat top: a plain big piece)
            defs.Add(new PieceDef(z.id + "_step", Role.Step, Surf.Stone, new Vector3(2, 2, 1), Prim.Box));
            foreach (var def in defs)
            {
                var p = Kit.Spawn(def, z, zoneRoots[z.index], target, 0, def.scale, true, rng);
                var sp = Kit.Probe(p);
                var pb = p.bounds;
                // the highest roomy spots, and they have to be the top of the piece (a big piece may have a lid or a rail above)
                float hy = float.MinValue; foreach (var s in sp) if (s.around >= 7) hy = Mathf.Max(hy, s.p.y);
                var top = hy > pb.max.y - (def.role == Role.Big ? 3f : .35f) ? sp.FindAll(s => s.around >= 7 && s.p.y > hy - .35f) : new List<Kit.Spot>();
                if (top.Count == 0 && def != defs[^1]) { Kill(p); continue; }
                var spot = top.Count > 0 ? Best(top, s => -(s.p - pb.center).Flat().sqrMagnitude, 0) : new Kit.Spot { p = new Vector3(pb.center.x, pb.max.y, pb.center.z), around = 9 };
                // seat its top at the target, so a forced step always climbs
                Vector3 shift = target - spot.p;
                p.transform.position += shift; Physics.SyncTransforms(); p.bounds = Kit.WorldBounds(p);
                for (int i = 0; i < sp.Count; i++) { var s = sp[i]; s.p += shift; sp[i] = s; }
                spot.p += shift;
                Register(p);
                piece = p; land = spot; spots = sp;
                return;
            }
            throw new System.InvalidOperationException("unreachable");
        }

        static float Vol(PieceDef d) => d.size.x * d.size.y * d.size.z * d.scale * d.scale * d.scale;

        /// Nothing in the way: the new piece doesn't sit inside old ones, and there's room to fly and land.
        bool Free(Piece p, Vector3 from, Vector3 to, Hop hop)
        {
            // boxes are loose around rotated junk, so only the core of each has to stay clear; the real checks are the
            // headroom over the landing and the clear arc below
            var b = Core(p.bounds);
            int start = Mathf.Max(0, taken.Count - 400);
            for (int i = start; i < taken.Count; i++) if (Core(taken[i]).Intersects(b)) { Fail("overlap"); return false; }
            // the landing spot needs headroom, from anything but this piece
            int mask = Wick.Mask;
            var col = Physics.OverlapCapsule(to + Vector3.up * .4f, to + Vector3.up * 2.2f, .35f, mask, QueryTriggerInteraction.Ignore);
            foreach (var c in col) if (!p.colliders.Contains(c)) { Fail("headroom"); return false; }
            // going up onto a spot behind a rim (a boat's floor, a pot's inside): the lip would block the clamber
            if (to.y - from.y > .6f)
            {
                Vector3 back = (from - to).Flat().normalized;
                if (Physics.SphereCast(to + Vector3.up * .55f, .22f, back, out var rim, 1.6f, mask, QueryTriggerInteraction.Ignore) && p.colliders.Contains(rim.collider)) { Fail("rim"); return false; }
            }
            // the arc of the jump is clear (checked as two straight legs over the top)
            float apex = Mathf.Max(from.y, to.y) + (hop == Hop.Bounce || hop == Hop.Lift ? 1.0f : 1.6f);
            Vector3 mid = Vector3.Lerp(from, to, .5f).WithY(apex);
            foreach (var (a, bb) in new[] { (from + Vector3.up * .6f, mid), (mid, to + Vector3.up * .6f) })
            {
                var hits = Physics.SphereCastAll(a, .3f, (bb - a).normalized, (bb - a).magnitude, mask, QueryTriggerInteraction.Ignore);
                foreach (var h in hits) if (!p.colliders.Contains(h.collider) && Vector3.Distance(h.point, from) > 1.2f) { var hp = Piece.Of(h.collider); Fail("arc:" + (hp == null ? "?" : hp == nodes[^1].piece ? "prev" : hp.def.role.ToString())); return false; }
            }
            return true;
        }

        /// Does this piece sit in the flight of a hop (the same two legs over the top that Free checks)?
        static bool ArcHits(Piece p, Vector3 from, Vector3 to, Hop hop)
        {
            float apex = Mathf.Max(from.y, to.y) + (hop == Hop.Bounce || hop == Hop.Lift ? 1.0f : 1.6f);
            Vector3 mid = Vector3.Lerp(from, to, .5f).WithY(apex);
            foreach (var (a, b) in new[] { (from + Vector3.up * .6f, mid), (mid, to + Vector3.up * .6f) })
                foreach (var h in Physics.SphereCastAll(a, .35f, (b - a).normalized, (b - a).magnitude, Wick.Mask, QueryTriggerInteraction.Ignore))
                    if (p.colliders.Contains(h.collider)) return true;
            // and not in the headroom over either end
            foreach (var c in Physics.OverlapCapsule(to + Vector3.up * .4f, to + Vector3.up * 2.2f, .4f, Wick.Mask, QueryTriggerInteraction.Ignore)) if (p.colliders.Contains(c)) return true;
            return false;
        }

        /// Is there a near-vertical face under the landing lip, at chest height of someone jumping from the departure?
        bool Clamberable(Piece p, Vector3 land, Vector3 from)
        {
            Vector3 dir = (land - from).Flat().normalized;
            Physics.SyncTransforms();
            for (float h = .3f; h <= 1.1f; h += .4f)
            {
                Vector3 o = new Vector3(from.x, land.y - h, from.z);
                if (Physics.SphereCast(o, .12f, dir, out var hit, (land - from).Flat().magnitude + .3f, Wick.Mask, QueryTriggerInteraction.Ignore)
                    && p.colliders.Contains(hit.collider) && hit.normal.y < .5f && Vector3.Dot(hit.normal, dir) < -.4f) return true;
            }
            return false;
        }

        static Bounds Core(Bounds b) { var e = b.extents; return new Bounds(b.center, new Vector3(Mathf.Max(.2f, e.x * 1.3f - .3f), Mathf.Max(.2f, e.y * 1.5f - .2f), Mathf.Max(.2f, e.z * 1.3f - .3f))); }

        /// An FNV-1a hash over the hop, beacon and ember counts and every landing to the centimetre. It reads the course
        /// and never the random numbers, so making it can't change what gets built.
        public string Hash()
        {
            uint h = 2166136261;
            void Mix(int v) { for (int i = 0; i < 4; i++) { h ^= (uint)(v >> (i * 8)) & 0xFFu; h *= 16777619; } }
            Mix(nodes.Count); Mix(beacons.Count); Mix(embers.Count);
            foreach (var n in nodes) { var l = n.Land; Mix(Mathf.RoundToInt(l.x * 100)); Mix(Mathf.RoundToInt(l.y * 100)); Mix(Mathf.RoundToInt(l.z * 100)); }
            return h.ToString("x8");
        }

        /// Every standable piece gets an id, its index in `pieces`, which saves use to find it again. Only the last piece
        /// is ever taken back out (a stepping stone that blocks a hop), so the ids stay equal to the indexes.
        void Register(Piece p)
        {
            p.bounds = Kit.WorldBounds(p);
            p.id = pieces.Count;
            taken.Add(p.bounds); pieces.Add(p);
        }
        // (at once, not at the end of the frame: in the editor's bake there are no frames, and nothing should be left to hit)
        static void Kill(Piece p) { p.gameObject.SetActive(false); Object.DestroyImmediate(p.gameObject); Physics.SyncTransforms(); }

        static Kit.Spot Best(List<Kit.Spot> list, System.Func<Kit.Spot, float> score, int minAround)
        {
            Kit.Spot best = default; float bs = float.MinValue; bool found = false;
            foreach (var s in list) { if (s.around < minAround) continue; float v = score(s); if (v > bs) { bs = v; best = s; found = true; } }
            if (!found && list.Count > 0) return Best(list, score, 0);
            return best;
        }

        Kit.Spot PickDepart(List<Kit.Spot> spots, Kit.Spot land, Vector3 dir, float maxWalk)
        {
            return Best(spots, s =>
            {
                Vector3 d = s.p - land.p;
                if (d.Flat().magnitude > maxWalk || Mathf.Abs(d.y) > .35f) return -999;
                return Vector3.Dot(d, dir) - (s.around < 7 ? 1.5f : 0);
            }, 5);
        }

        Transform Anchor(Piece p, Kit.Spot s) => p.moving || p.mech is Mech.Sink or Mech.Flap or Mech.Crumble ? (s.on ? s.on.transform : p.mover) : null;

        Node NewNode(Piece p, Zone z, Hop hop, Kit.Spot land, Kit.Spot depart)
        {
            var n = new Node { index = nodes.Count, piece = p, zone = z, hop = hop };
            n.landOn = Anchor(p, land); n.landLocal = n.landOn ? n.landOn.InverseTransformPoint(land.p) : land.p;
            n.departOn = n.landOn; n.departLocal = n.landLocal;
            p.node = n.index;
            nodes.Add(n);
            p.phase = rng.Range(0f, 10f);
            ConfigureMech(p);
            p.Begin();
            return n;
        }

        // ---------------------------------------------------------------- mechanics setup

        public static void ConfigureMech(Piece p)
        {
            configLog?.Add(p);
            // the smoke, sounds and glowing parts only in play: the editor's bake has no use for them (and they can't be
            // made outside play), and nothing here that the course is laid out by depends on them
            bool show = Application.isPlaying;
            var b = p.bounds; string m = p.def.model;
            switch (p.mech)
            {
                case Mech.Spin:
                    p.speed = m switch { "gear_large" => 16, "gear_small" => -27, "carousel" => 20, "orrery_ring" => 9, "windmill" => 42, "weathervane" => 30, _ => 18 };
                    if (p.mover != p.model && m != "weathervane")
                    {
                        // a part spins about its thinnest direction (the hub of a windmill's sails)
                        var mf = p.mover.GetComponentInChildren<MeshFilter>();
                        if (mf && mf.sharedMesh)
                        {
                            var s = mf.sharedMesh.bounds.size; Vector3 ax = s.x < s.y && s.x < s.z ? Vector3.right : s.y < s.z ? Vector3.up : Vector3.forward;
                            p.axis = p.mover.parent.InverseTransformDirection(mf.transform.TransformDirection(ax)).normalized;
                        }
                    }
                    else p.axis = Vector3.up;
                    break;
                case Mech.Swing:
                    p.axis = Vector3.right; p.amp = m == "pendulum" ? 34 : 22; p.speed = (Mathf.PI * 2) / (m == "pendulum" ? 4.8f : 3.8f);
                    break;
                case Mech.Flap:
                {
                    var l = Kit.Find(p.model, m + "_CoverL"); var r = Kit.Find(p.model, m + "_CoverR");
                    var list = new List<Transform>(); if (l) list.Add(l); if (r) list.Add(r);
                    p.flaps = list.ToArray(); p.flapAxes = new Vector3[list.Count]; p.flapRest = new Quaternion[list.Count];
                    for (int i = 0; i < list.Count; i++)
                    {
                        var t = list[i]; p.flapRest[i] = t.localRotation;
                        var rend = t.GetComponentInChildren<Renderer>();
                        Vector3 off = (rend ? rend.bounds.center : t.position) - t.position; off.y = 0;
                        Vector3 worldAxis = Vector3.Cross(off.normalized, Vector3.up) * -1; // turns the cover's far edge upward
                        if (off.sqrMagnitude < 1e-4f) worldAxis = t.right;
                        p.flapAxes[i] = Quaternion.Inverse(t.parent.rotation * t.localRotation) * worldAxis;
                        p.flapAxes[i] = Quaternion.Inverse(Quaternion.identity) * p.flapAxes[i];
                    }
                    p.moving = list.Count > 0;
                    break;
                }
                case Mech.Updraft:
                    p.volBase = new Vector3(b.center.x, b.max.y - .2f, b.center.z); p.volRadius = 1.9f; p.volHeight = 13;
                    if (show) Fx.Column(p.volBase, p.volHeight, m == "kettle" ? new Color(1, 1, 1, .5f) : new Color(.55f, .52f, .5f, .55f), p.transform);
                    if (show) Sfx.Loop3D("steam_loop", p.volBase, .45f, p.transform);
                    break;
                case Mech.Horn:
                    if (!Hazard.HornMouth(p, out p.volBase, out p.volDir)) { p.volBase = b.center; p.volDir = p.transform.forward; }
                    break;
                case Mech.Lightning:
                    p.volBase = new Vector3(b.center.x, b.max.y, b.center.z);
                    if (show) p.reach = Hazard.Shell(p.transform, p.volBase + Vector3.down * 7, 4.2f, 11, new Color(.4f, .62f, 1.9f));
                    if (show) foreach (var r in p.renderers) foreach (var mat in r.materials) if (mat.HasProperty("_Metallic") && mat.GetFloat("_Metallic") > .5f) { p.rodGlow = mat; break; }
                    break;
            }
            if (show && p.mech is Mech.Spin && (m == "gear_large" || m == "gear_small")) Sfx.Loop3D("gear_loop", b.center, .4f, p.transform);
        }

        // ---------------------------------------------------------------- extras

        void AddBeacon(Node n, List<Kit.Spot> spots, Vector3 land)
        {
            var spot = Best(spots, s =>
            {
                float d = (s.p - land).Flat().magnitude;
                return Mathf.Abs(s.p.y - land.y) > .3f ? -99 : -Mathf.Abs(d - 1.6f) + s.around * .05f;
            }, 6);
            var b = Beacon.Make(beacons.Count, n, spot.p, spot.on ? spot.on.transform : null, zoneRoots[n.zone.index]);
            n.beacon = b.index; beacons.Add(b);
        }

        /// Junk under a hard hop to catch the fall: a piece under the likely fall line, joined to a stop below by plain hops
        /// (at most 2.4 m across and 1 m up each, up to CatchLinks more pieces), so a fall costs height but drops you onto
        /// climbing you know.
        public static System.Diagnostics.Stopwatch swCatch = new System.Diagnostics.Stopwatch(), swPlace = new System.Diagnostics.Stopwatch();
        void Catch(Zone z, Vector3 from, Vector3 dir, int i)
        {
            swCatch.Start(); try { Catch1(z, from, dir, i); } finally { swCatch.Stop(); }
        }
        void Catch1(Zone z, Vector3 from, Vector3 dir, int i)
        {
            var defs = z.kit.FindAll(d => d.role == Role.Step && d.mech is Mech.None or Mech.Slippery && (Kit.Has(z, d) || !AnyArt(z)));
            if (defs.Count == 0) return;
            if (dir.sqrMagnitude < .01f) dir = from.Flat().sqrMagnitude > .01f ? from.Flat().normalized : Vector3.forward;
            // the stops below this one that a catch could lead back to, the highest first, spread out
            int tried = 0, lastJ = int.MaxValue;
            Vector3 mid = FallLine(from, dir, 8);
            for (int j = i - 4; j >= Mathf.Max(1, i - 80) && tried < 2; j--)
            {
                Vector3 L = nodes[j].Land; float below = from.y - L.y;
                if (below < CatchBelow.x || below > CatchBelow.y || (L - mid).Flat().magnitude > CatchReach || lastJ - j < 3) continue;
                tried++; lastJ = j;
                if (CatchRoute(z, defs, from, dir, i, j)) { catches++; return; }
            }
            Fail(tried == 0 ? "catch-nostop" : "catch-noroute");
        }
        public static Vector2 CatchBelow = new Vector2(3, 18); public static float CatchReach = 12, CatchPlain = .12f; public static int CatchLinks = 2; int catches;

        /// Where someone who ran off toward 'dir' is after dropping 'depth' metres: a run's speed carries on while gravity
        /// pulls (6t across, 15t² down).
        static Vector3 FallLine(Vector3 from, Vector3 dir, float depth) => from + dir * (.8f + Wick.Run * Mathf.Sqrt(depth / 15f)) + Vector3.down * depth;

        bool CatchRoute(Zone z, List<PieceDef> defs, Vector3 from, Vector3 dir, int i, int j)
        {
            Vector3 L = nodes[j].Land;
            Vector3 outward = from.Flat().sqrMagnitude > .01f ? from.Flat().normalized : dir;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                int takenMark = taken.Count; var route = new List<Piece>();
                float below = from.y - L.y, depth = Mathf.Clamp(rng.Range(5f, 12f), 3f, below + 1f);
                Vector3 at = FallLine(from, dir, depth) + outward * rng.Range(0f, 1.2f) + new Vector3(rng.Range(-.8f, .8f), 0, rng.Range(-.8f, .8f));
                var cdef = PickWide(defs);
                // cheap checks before spawning anything: the stop is in plain-hop range, and the spot isn't inside junk
                if ((L - at).Flat().magnitude > (CatchLinks + 1) * 2.4f + 3f || L.y - at.y > (CatchLinks + 1) * .9f) { Fail("catch-far"); continue; }
                var guess = new Bounds(at + Vector3.down * cdef.size.z * cdef.scale * .5f, new Vector3(cdef.size.x, cdef.size.z, cdef.size.y) * cdef.scale * .7f);
                bool hit = false;
                for (int k = Mathf.Max(0, taken.Count - 400); k < taken.Count && !hit; k++) if (Core(taken[k]).Intersects(guess)) hit = true;
                if (hit) { Fail("catch-overlap"); continue; }
                var c = SpawnCatch(cdef, z, at, out var spot, out var sp);
                if (c == null || !CatchClear(c, spot.p, i, j)) { if (c) Kill(c); continue; }
                Register(c); route.Add(c);
                // then straight to the stop if it's a plain hop, or up to two more pieces toward it
                Vector3 cur = PickDepart(sp, spot, (L - spot.p).Flat().normalized, 3.5f).p; bool ok = false;
                for (int k = 0; k <= CatchLinks; k++)
                {
                    if (PlainHop(cur, L) && ArcClear(cur, L, route, nodes[j].piece)) { ok = true; break; }
                    if (k == CatchLinks) break;
                    Vector3 d = (L - cur).Flat(); float dist = d.magnitude; int left = Mathf.Max(1, Mathf.CeilToInt(dist / 2.6f) - 1);
                    float gap = Mathf.Clamp(dist / (left + 1), 1.0f, 2.2f), dy = Mathf.Clamp((L.y - cur.y) / (left + 1), -2.5f, .8f);
                    if (!Place(rng.Pick(defs), z, cur, new Vector2(d.x, d.z).normalized, gap, dy, Hop.Jump, out var cp, out var cs, out var csp)) break;
                    route.Add(cp);
                    if (!CatchClear(cp, cs.p, i, j, true)) break;
                    cur = PickDepart(csp, cs, (L - cs.p).Flat().normalized, 3.5f).p;
                }
                if (ok)
                {
                    foreach (var q in route) { q.phase = rng.Range(0, 10f); ConfigureMech(q); q.Begin(); catchTo[q] = j; }
                    return true;
                }
                foreach (var q in route) { pieces.Remove(q); Kill(q); }
                taken.RemoveRange(takenMark, taken.Count - takenMark);
            }
            return false;
        }

        /// Wide junk catches more: pick by footprint.
        PieceDef PickWide(List<PieceDef> defs)
        {
            float total = 0; foreach (var d in defs) total += d.size.x * d.size.y * d.scale * d.scale;
            float pick = rng.Value * total;
            foreach (var d in defs) { pick -= d.size.x * d.size.y * d.scale * d.scale; if (pick <= 0) return d; }
            return defs[^1];
        }

        /// A piece dropped so a roomy spot on its top sits at 'at'.
        Piece SpawnCatch(PieceDef def, Zone z, Vector3 at, out Kit.Spot spot, out List<Kit.Spot> spots)
        {
            spot = default; spots = null;
            var p = Kit.Spawn(def, z, zoneRoots[z.index], at, rng.Range(0, 360f), def.scale * (1 + rng.Range(-def.scaleVar, def.scaleVar)), true, rng);
            var sp = Kit.Probe(p);
            var inner = sp.FindAll(s => s.around >= 7); if (inner.Count == 0) inner = sp.FindAll(s => s.around >= 4);
            if (inner.Count == 0) { Kill(p); return null; }
            Vector3 c = p.bounds.center;
            var best = Best(inner, s => s.around * .2f - (s.p - c).Flat().magnitude - Mathf.Abs(s.p.y - p.bounds.max.y), 0);
            Vector3 shift = at - best.p;
            p.transform.position += shift; Physics.SyncTransforms();
            for (int k = 0; k < sp.Count; k++) { var s = sp[k]; s.p += shift; sp[k] = s; }
            best.p += shift; p.bounds = Kit.WorldBounds(p);
            spot = best; spots = sp; return p;
        }

        /// The catch stays out of the way: not inside other junk, room to stand, and clear of every hop between the stop it
        /// leads to and the hop above it.
        bool CatchClear(Piece p, Vector3 spot, int i, int j, bool placed = false)
        {
            if (!placed)
            {
                var b = Core(p.bounds);
                for (int k = Mathf.Max(0, taken.Count - 400); k < taken.Count; k++) if (Core(taken[k]).Intersects(b)) { Fail("catch-overlap"); return false; }
                foreach (var c in Physics.OverlapCapsule(spot + Vector3.up * .4f, spot + Vector3.up * 2.2f, .35f, Wick.Mask, QueryTriggerInteraction.Ignore))
                    if (!p.colliders.Contains(c)) { Fail("catch-headroom"); return false; }
            }
            var pb = p.bounds; pb.Expand(1f);
            for (int k = Mathf.Max(1, j - 2); k <= i; k++)
            {
                Vector3 a = nodes[k - 1].Depart, e = nodes[k].Land;
                var hb = new Bounds(a, Vector3.zero); hb.Encapsulate(e); hb.Encapsulate(Vector3.Lerp(a, e, .5f) + Vector3.up * 2.6f); hb.Expand(new Vector3(0, 2.4f, 0));
                if (!hb.Intersects(pb)) continue;
                if (ArcHits(p, a, e, nodes[k].hop)) { Fail("catch-blocks"); return false; }
            }
            return true;
        }

        static bool PlainHop(Vector3 from, Vector3 to) { float up = to.y - from.y; return (to - from).Flat().magnitude <= 2.4f && up <= 1.0f && up >= -5f; }

        bool ArcClear(Vector3 from, Vector3 to, List<Piece> route, Piece end)
        {
            float apex = Mathf.Max(from.y, to.y) + 1.6f;
            Vector3 mid = Vector3.Lerp(from, to, .5f).WithY(apex);
            foreach (var (a, b) in new[] { (from + Vector3.up * .6f, mid), (mid, to + Vector3.up * .6f) })
                foreach (var h in Physics.SphereCastAll(a, .3f, (b - a).normalized, (b - a).magnitude, Wick.Mask, QueryTriggerInteraction.Ignore))
                {
                    var hp = Piece.Of(h.collider);
                    if (hp == end || route.Contains(hp) || Vector3.Distance(h.point, from) < 1.2f) continue;
                    return false;
                }
            return true;
        }

        bool SideEmber(Zone z, Node node, List<Kit.Spot> spots, Kit.Spot land, float d)
        {
            Vector3 fwd = (node.Depart - node.Land).Flat(); if (fwd.sqrMagnitude < .01f) fwd = land.p.Flat().normalized;
            Vector3 side = Quaternion.Euler(0, rng.Sign * rng.Range(70f, 115f), 0) * fwd.normalized;
            var from = Best(spots, s => Mathf.Abs(s.p.y - land.p.y) > .3f ? -99 : Vector3.Dot(s.p - land.p, side), 5);
            bool hard = rng.Chance(.4f + d * .4f);
            float gap = hard ? rng.Range(3.6f, 4.6f + d) : rng.Range(2.2f, 3.2f), dy = rng.Range(-1.5f, hard ? 1.6f : 1.0f);
            var defs = z.kit.FindAll(x => x.role == Role.Step && x.mech is Mech.None or Mech.Bob or Mech.Sway or Mech.Slippery && (Kit.Has(z, x) || !AnyArt(z)));
            if (defs.Count == 0) return false;
            Vector2 h = new Vector2(side.x, side.z);
            if (!Place(rng.Pick(defs), z, from.p, h, gap, dy, hard ? Hop.Puff : Hop.Jump, out var p, out var spot, out _)) return false;
            p.phase = rng.Range(0, 10f); ConfigureMech(p); p.Begin();
            sideHops.Add((from.p, spot.p, hard ? Hop.Puff : Hop.Jump));
            catchTo[p] = node.index;   // the way back from an ember is the hop you took to it
            var e = Ember.Make(embers.Count, spot.p + Vector3.up * .75f, Anchor(p, spot), zoneRoots[z.index]);
            embers.Add(e);
            return true;
        }

        /// Where the sea sends you: not the highest beacon you'd lit below where the fall began, but the one before it, so
        /// missing everything never costs less than landing on the junk below.
        public int SeaBeacon(int lit, float fallTop)
        {
            int pick = 0;
            for (int i = 0; i <= Mathf.Min(lit, beacons.Count - 1); i++) if (beacons[i].transform.position.y <= fallTop + 2) pick = i;
            return Mathf.Max(0, pick - 1);
        }

        bool AnyArt(Zone z) { foreach (var d in z.kit) if (Kit.Has(z, d)) return true; return false; }

        /// Junk floating around the path that you can't stand on: it makes the spire feel full and huge.
        void Dressing(Zone z, Vector3 near)
        {
            var defs = z.kit.FindAll(d => Kit.Has(z, d) || !AnyArt(z));
            if (defs.Count == 0) return;
            var def = rng.Pick(defs);
            Vector2 off = rng.InCircle().normalized * rng.Range(9f, 22f);
            Vector3 pos = near + new Vector3(off.x, rng.Range(-8f, 8f), off.y);
            float scale = def.scale * rng.Range(.9f, 1.8f);
            var p = Kit.Spawn(def, z, zoneRoots[z.index], pos, rng.Range(0, 360f), scale, false, rng);
            p.model.localRotation = Quaternion.Euler(rng.Range(-25f, 25f), 0, rng.Range(-25f, 25f)) * p.model.localRotation;
            p.mech = def.mech is Mech.Spin or Mech.Bob or Mech.Sway or Mech.Drift ? def.mech : Mech.None;
            if (p.mech == Mech.Spin) { p.speed = rng.Range(-12f, 12f); p.axis = Vector3.up; }
            p.phase = rng.Range(0, 10f); p.Begin();
        }

        void HarbourDressing(Zone z)
        {
            var boats = z.kit.FindAll(d => d.model.StartsWith("rowboat") || d.model.StartsWith("buoy") || d.model == "barrel" || d.model == "crate_a");
            for (int i = 0; i < 26; i++)
            {
                var def = rng.Pick(boats);
                Vector2 off = rng.InCircle().normalized * rng.Range(12f, 70f);
                var p = Kit.Spawn(def, z, zoneRoots[0], new Vector3(off.x, -.35f, off.y), rng.Range(0, 360f), def.scale, true, rng);
                p.mech = Mech.Bob; p.phase = rng.Range(0, 10f); p.Begin(); p.amp = .15f;
            }
        }

        /// Hops the test bot couldn't make (listed in Resources/assist.txt) get a stepping stone halfway. This runs after
        /// everything else, on its own random numbers, so it never changes the rest of the course.
        /// tools/assist.sh builds without stones to find the hops that need them. Kept in the editor session, because
        /// entering play mode reloads scripts and would clear a plain static.
        public static bool NoAssists
        {
#if UNITY_EDITOR
            get => UnityEditor.SessionState.GetBool("MW.NoAssists", false); set => UnityEditor.SessionState.SetBool("MW.NoAssists", value);
#else
            get => false; set { }
#endif
        }
        void Assists()
        {
            var txt = Resources.Load<TextAsset>("assist"); if (!txt || NoAssists) return;
            var keep = rng;
            foreach (var line in txt.text.Split('\n'))
            {
                if (!int.TryParse(line.Trim(), out int i) || i < 1 || i >= nodes.Count) continue;
                var a = nodes[i - 1]; var b = nodes[i]; var z = b.zone;
                rng = new Rng(Seed ^ (uint)(i * 7919));
                Vector3 from = a.Depart, to = b.Land;
                Vector3 h = (to - from).Flat(); float dist = h.magnitude; if (dist < .5f) h = Vector3.forward; else h /= dist;
                var steps = z.kit.FindAll(d => d.role == Role.Step && d.mech is Mech.None or Mech.Slippery && Kit.Has(z, d));
                if (steps.Count == 0) continue;
                bool done = false;
                for (int k = 0; k < 12 && !done; k++)
                {
                    // straight between the two, then further and further off to either side, shorter or longer
                    float ang = (k % 2 == 0 ? 1 : -1) * (k / 2) * 14f, f = k < 6 ? .45f : (k < 9 ? .3f : .6f);
                    float gap = Mathf.Clamp(dist * f, .8f, 2.2f), dy = Mathf.Clamp((to.y - from.y) * (f + .05f), -1f, 1.1f);
                    var side = Quaternion.Euler(0, ang, 0) * h;
                    if (Place(rng.Pick(steps), z, from, new Vector2(side.x, side.z), gap, dy, Hop.Jump, out var p, out var spot, out _))
                    {
                        // it mustn't get in the way of the hops either side
                        bool blocks = false;
                        for (int j = Mathf.Max(1, i - 3); j <= Mathf.Min(nodes.Count - 1, i + 3) && !blocks; j++)
                            if (j != i && ArcHits(p, nodes[j - 1].Depart, nodes[j].Land, nodes[j].hop)) blocks = true;
                        if (blocks) { pieces.Remove(p); taken.RemoveAt(taken.Count - 1); Kill(p); Fail("stone-blocks"); continue; }
                        assists[i] = (p, spot.p); done = true;
                    }
                }
                if (!done) Debug.LogWarning($"MW course: no stepping stone fits at hop {i}");
            }
            rng = keep;
            if (assists.Count > 0) Debug.Log($"MW course: {assists.Count} stepping stones");
        }

        void MoonGlow() { if (Application.isPlaying) foreach (var r in moon.renderers) foreach (var m in r.materials) if (m.HasProperty("_Emission")) m.SetColor("_Emission", MoonCold); }

        /// The moon: a 60 m stone moon (origin at its bottom centre) with a spiral ledge from a shelf at 16 m up to a flat top
        /// at 59.4 m, where the great wick stands in a socket. A stair of star shards climbs from the last hop to the shelf.
        void Finale()
        {
            var z = Zones.All[^1]; var last = nodes[^1];
            Vector3 from = last.Depart;
            Vector3 outward = from.Flat().normalized; if (outward.sqrMagnitude < .1f) outward = Vector3.forward;
            var def = new PieceDef("moon", Role.Big, Surf.Stone, new Vector3(60, 60, 60), Prim.Sphere) { tilt = 0, scaleVar = 0 };
            moon = Kit.Spawn(def, z, zoneRoots[z.index], Vector3.zero, 0, 1, true, rng);
            moonRadius = 30;
            var spots = Kit.Probe(moon);
            float baseY = moon.transform.position.y;
            // the landing shelf: the lowest roomy place on the ledge
            var shelf = Best(spots, s => s.p.y > baseY + 11 && s.p.y < baseY + 24 ? -s.p.y : float.MinValue, 5);
            if (shelf.p.y < baseY + 11) shelf = Best(spots, s => s.p.y, 3);
            // turn the moon so its shelf faces the spire, and put the shelf 14 m out and 13 m up from the last hop
            Vector3 off = shelf.p - moon.transform.position; Vector3 u = off.Flat().normalized; if (u.sqrMagnitude < .1f) u = Vector3.right;
            float turn = Vector3.SignedAngle(u, -outward, Vector3.up);
            Vector3 W = from + outward * 14 + Vector3.up * 13;
            moon.transform.rotation = Quaternion.Euler(0, turn, 0) * moon.transform.rotation;
            moon.transform.position = W - Quaternion.Euler(0, turn, 0) * off;
            Physics.SyncTransforms();
            spots = Kit.Probe(moon);
            shelf = Best(spots, s => -(s.p - W).sqrMagnitude, 3);
            baseY = moon.transform.position.y;
            moonCentre = moon.transform.position + Vector3.up * moonRadius;

            // star shards up to the shelf
            var shard = z.kit.Find(d => d.model == "star_shard") ?? z.kit[0];
            Vector3 cur = from;
            for (int i = 0; i < 30; i++)
            {
                Vector3 to = shelf.p - (shelf.p - cur).Flat().normalized * .8f;
                Vector3 hd3 = (to - cur).Flat(); float dist = hd3.magnitude, dyRem = to.y - cur.y;
                if (dist < 3.4f && dyRem < 1.2f) break;
                // wide, tall steps: in low gravity a 1.2 m step under the next shard bumps your head on it
                int n = Mathf.Max(1, Mathf.Max(Mathf.CeilToInt(dyRem / 1.8f), Mathf.CeilToInt(dist / 3.6f)));
                float gap = Mathf.Clamp(dist / n, 2.2f, 3.2f), dy = Mathf.Clamp(dyRem / n, -.5f, 1.8f);
                if (!Place(shard, z, cur, new Vector2(hd3.x, hd3.z).normalized, gap, dy, Hop.Jump, out var p, out var spot, out var sp))
                { ForceStep(z, cur, new Vector2(hd3.x, hd3.z).normalized, out p, out spot, out sp); }
                var n2 = NewNode(p, z, Hop.Jump, spot, spot); n2.gap = gap; n2.dy = dy;
                cur = PickDepart(sp, spot, (shelf.p - spot.p).Flat().normalized, 2.5f).p;
                n2.departOn = Anchor(p, spot); n2.departLocal = n2.departOn ? n2.departOn.InverseTransformPoint(cur) : cur;
            }
            Register(moon);
            // a faint cold glow so the goal reads from far below; the ending fills it with warm light
            MoonGlow();
            var onShelf = NewNode(moon, z, Hop.Jump, shelf, shelf);
            AddBeacon(onShelf, spots, shelf.p);

            // up the ledge, a stop every 3 m of height, each the nearest ledge spot to the one before
            Vector3 at = shelf.p; int k = 0;
            for (float h = shelf.p.y + 3; h < baseY + 55; h += 3)
            {
                Vector3 prevAt = at;
                var next = Best(spots, s => Mathf.Abs(s.p.y - h) < .9f ? -(s.p - prevAt).Flat().sqrMagnitude : float.MinValue, 2);
                if (Mathf.Abs(next.p.y - h) >= .9f) continue;
                at = next.p;
                var ln = NewNode(moon, z, Hop.Jump, next, next);
                if (++k == 6) AddBeacon(ln, spots, next.p);
            }
            // the top, and the wick in its socket
            var top = moon.transform.position + Vector3.up * 59.45f;
            var wickDef = new PieceDef("moon_wick", Role.Big, Surf.Soft, new Vector3(1.2f, 1.2f, 6), Prim.Cyl) { tilt = 0, scaleVar = 0 };
            var w = Kit.Spawn(wickDef, z, zoneRoots[z.index], top, 0, 1, true, rng);
            moonWick = w.transform; Register(w);
            var stand = Best(spots, s => s.p.y > top.y - 1 ? -Mathf.Abs((s.p - top).Flat().magnitude - 4.5f) : float.MinValue, 3);
            var fin = NewNode(moon, z, Hop.Jump, stand, stand);
            Debug.Log($"MW moon: shelf {shelf.p.y - baseY:0.0} m, ledge stops {k}, top {stand.p.y - baseY:0.0} m");
        }
    }
}
