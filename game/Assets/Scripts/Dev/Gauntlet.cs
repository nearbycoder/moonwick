using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace MW
{
    /// Phone checks (tools/gauntlet.sh): the picture-size controller steps the right way at the right time and stops at its
    /// limits; a finger's look movement is turned by look speed exactly once; a small stick push is ignored; a frame of
    /// the touch controls with three fingers down allocates nothing; small scenery is on its culling layer with the right
    /// distances. Logs 'MW GAUNTLET ok|FAIL <what>' and 'MW GAUNTLET done, N failed'.
    public class Gauntlet : MonoBehaviour
    {
        int fails; readonly StringBuilder log = new StringBuilder();
        void Check(bool ok, string what) { if (!ok) fails++; string l = $"MW GAUNTLET {(ok ? "ok" : "FAIL")} {what}"; log.AppendLine(l); Debug.Log(l); }

        IEnumerator Start()
        {
            Adapt();
            Look();
            yield return Fingers();
            Culling();
            yield return Glyphs();
            Debug.Log($"MW GAUNTLET done, {fails} failed");
            Destroy(this);
        }

        static float Run(float ms, float secs, ref int steps, float budget = 1000f / 60)
        {
            float t = 0; const float dt = 1f / 60;
            while (t < secs) { if (Gfx.Adapt(ms, dt, budget)) steps++; t += dt; }
            return Gfx.Scale;
        }

        void Adapt()
        {
            int steps = 0;
            Gfx.ResetAdapt(.75f);
            Run(16, 30, ref steps);
            Check(steps == 0 && Mathf.Approximately(Gfx.Scale, .75f), $"16 ms frames hold the scale at 75% ({steps} steps)");
            Gfx.ResetAdapt(.75f); steps = 0;
            Run(24, 1.9f, ref steps);
            Check(steps == 0, "a slow patch under 2 s changes nothing");
            Run(24, .5f, ref steps);
            Check(steps == 1 && Mathf.Abs(Gfx.Scale - .70f) < .001f, $"2 s over budget: one step down to 70% ({Gfx.Scale:0.00})");
            Run(24, 30, ref steps);
            Check(Mathf.Abs(Gfx.Scale - Gfx.MinScale) < .001f, $"stays slow: stops at 55% ({Gfx.Scale:0.00}, {steps} steps)");
            steps = 0;
            Run(15, 30, ref steps);
            Check(steps == 0, "15 ms (inside the band) holds still");
            Run(9, 3.5f, ref steps);
            Check(steps == 0, "fast for under 4 s changes nothing");
            Run(9, 1, ref steps);
            Check(steps == 1 && Mathf.Abs(Gfx.Scale - .60f) < .001f, $"4 s well under budget: one step up ({Gfx.Scale:0.00})");
            Run(9, 60, ref steps);
            Check(Mathf.Abs(Gfx.Scale - Gfx.MaxScale) < .001f, $"stays fast: stops at 85% ({Gfx.Scale:0.00})");
            // a single long frame (a hitch) must not step on its own
            Gfx.ResetAdapt(.75f); steps = 0;
            for (int i = 0; i < 600; i++) { if (Gfx.Adapt(i % 120 == 0 ? 120 : 14, 1f / 60, 1000f / 60)) steps++; }
            Check(steps == 0, $"one 120 ms hitch every 2 s doesn't move it ({steps} steps)");
            // at 30 fps (battery saver) the budget is 33 ms: 30 ms frames are fine, where at 60 they'd step down
            Gfx.ResetAdapt(.75f); steps = 0;
            Run(30, 10, ref steps, 1000f / 30);
            Check(steps == 0, "battery saver: 30 ms frames hold");
            Gfx.ResetAdapt(.75f);
        }

        void Look()
        {
            float keep = In.Sensitivity, inv = In.InvertY;
            In.Sensitivity = 2; In.InvertY = 1;
            In.TouchLook = In.TouchLookDelta(new Vector2(10, 0), 1);
            In.Poll();
            float want = 10 * .18f * 2;
            Check(Mathf.Abs(In.Look.x - want) < .01f, $"touch look: 10 px at look speed 2 turns {want:0.00} (got {In.Look.x:0.00})");
            In.Sensitivity = keep; In.InvertY = inv; In.Poll();
            Check(In.Dead(new Vector2(.1f, 0), In.StickDead) == Vector2.zero, "a 10% stick push is ignored");
            Check(In.Dead(new Vector2(1, 0), In.StickDead).x > .999f, "a full stick push is full");
        }

        IEnumerator Fingers()
        {
            var ui = Ui.I; ui.EnsureTouch(); var device = In.Last;
            var ts = InputSystem.AddDevice<Touchscreen>(); ts.MakeCurrent();
            yield return null;
            Vector2 jump = ui.JumpCentre;
            void Finger(int idx, int id, Vector2 pos, UnityEngine.InputSystem.TouchPhase ph) =>
                InputSystem.QueueStateEvent(ts, new TouchState { touchId = id, phase = ph, position = pos, delta = new Vector2(3, 1) });
            Finger(0, 1, new Vector2(Screen.width * .2f, Screen.height * .3f), UnityEngine.InputSystem.TouchPhase.Began);
            Finger(1, 2, new Vector2(Screen.width * .6f, Screen.height * .5f), UnityEngine.InputSystem.TouchPhase.Began);
            Finger(2, 3, jump, UnityEngine.InputSystem.TouchPhase.Began);
            InputSystem.Update();
            ui.TouchTick();
            Check(In.TouchJumpDown, "a finger on the lantern button jumps");
            Finger(0, 1, new Vector2(Screen.width * .25f, Screen.height * .3f), UnityEngine.InputSystem.TouchPhase.Moved);
            Finger(1, 2, new Vector2(Screen.width * .62f, Screen.height * .5f), UnityEngine.InputSystem.TouchPhase.Moved);
            Finger(2, 3, jump, UnityEngine.InputSystem.TouchPhase.Stationary);
            InputSystem.Update();
            for (int i = 0; i < 10; i++) ui.TouchTick();   // warm up
            long before = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 300; i++) ui.TouchTick();
            long bytes = System.GC.GetAllocatedBytesForCurrentThread() - before;
            int down = 0; foreach (var t in ts.touches) if (t.isInProgress) down++;
            Check(down == 3, $"three fingers down ({down})");
            Check(bytes == 0, $"300 frames of touch controls with three fingers allocate nothing ({bytes} bytes)");
            Check(In.TouchMove.x > .3f && In.TouchJump, $"the stick pushes right and the lantern is held ({In.TouchMove.x:0.00})");
            In.TouchLook = Vector2.zero; In.TouchMove = Vector2.zero; In.TouchJump = In.TouchJumpDown = false;
            InputSystem.RemoveDevice(ts); In.Last = device;
            yield return null;
        }

        void Culling()
        {
            var cam = Game.I.rig.cam; int keep = Gfx.Level;
            Gfx.Culling(cam);
            Check(Mathf.Approximately(cam.layerCullDistances[Kit.SmallLayer], Gfx.Phone ? 70 : 180) && cam.layerCullSpherical, $"small scenery culled at {cam.layerCullDistances[Kit.SmallLayer]} m");
            Gfx.Level = 5; Gfx.Culling(cam);
            Check(Mathf.Approximately(cam.layerCullDistances[Kit.SmallLayer], 70), "phones cull small scenery at 70 m");
            Gfx.Level = keep; Gfx.Culling(cam);
            int small = 0, deco = 0;
            foreach (var r in Game.I.course.GetComponentsInChildren<MeshRenderer>(true)) { if (r.gameObject.layer == Kit.SmallLayer) small++; if (r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off) deco++; }
            Check(small > 50, $"{small} small pieces on the culling layer ({deco} without shadows)");   // (80-100 on a 1500-hop course, by how the dressing falls)
            Check(LayerMask.LayerToName(Kit.SmallLayer) == "Small", $"layer 8 is named '{LayerMask.LayerToName(Kit.SmallLayer)}'");
            int landmarksSmall = 0, landmarks = 0;
            foreach (var r in Game.I.course.GetComponentsInChildren<MeshRenderer>(true))
                foreach (var m in r.sharedMaterials) if (m && m.name.EndsWith("(landmark)")) { landmarks++; if (r.gameObject.layer == Kit.SmallLayer) landmarksSmall++; break; }
            Check(landmarks > 0 && landmarksSmall == 0, $"night landmarks stay off the cull layer ({landmarks} brightened, {landmarksSmall} on it)");
            Check(Mathf.Abs(Course.LastLaid - Course.ExpectedHops) <= Course.ExpectedHops / 50, $"the loading bar's hop estimate {Course.ExpectedHops} matches the build ({Course.LastLaid} laid)");
            // players load the bake; the editor generates, and the bake has to be what it generates (Moonwick > Bake course)
            var co = Game.I.course; var bt = Resources.Load<TextAsset>(Course.BakeResource); var bh = Course.Header(bt ? bt.bytes : null);
            Check(bh.fingerprint == co.Fingerprint && bh.world == co.WorldPrint && bh.exact == co.WorldExact,
                  $"the bake is this course ({co.Source} {co.Fingerprint} world {co.WorldPrint}; baked {bh.fingerprint} world {bh.world})");
        }
        // the hints and footers name the buttons on the pad in your hands
        IEnumerator Glyphs()
        {
            var keep = In.Last;
#if UNITY_EDITOR   // the DualSense and XInput layouts are only compiled for desktops and the editor
            var ds = InputSystem.AddDevice<UnityEngine.InputSystem.DualShock.DualSenseGamepadHID>(); ds.MakeCurrent(); In.Last = Device.Pad;
            yield return null; In.Last = Device.Pad;
            Check(In.PadKind == PadKind.PlayStation, $"a DualSense reads as PlayStation ({In.PadKind})");
            Check(In.Glyph("jump") == "[✕]" && In.Glyph("back") == "[○]", $"PlayStation: jump {In.Glyph("jump")}, back {In.Glyph("back")}");
            var tip = Ui.Tip(20, false, 0, false);
            Check(tip != null && tip.Contains("[✕]"), $"the puff hint shows the cross: '{tip}'");
            InputSystem.RemoveDevice(ds);
            var xb = InputSystem.AddDevice<UnityEngine.InputSystem.XInput.XInputController>(); xb.MakeCurrent(); In.Last = Device.Pad;
            Check(In.PadKind == PadKind.Xbox && In.Glyph("jump") == "[A]", $"an Xbox pad jumps on {In.Glyph("jump")} ({In.PadKind})");
            InputSystem.RemoveDevice(xb);
#else
            yield return null;
#endif
            Check(In.Glyph("jump", Device.Pad, PadKind.Switch) == "[B]" && In.Glyph("back", Device.Pad, PadKind.Switch) == "[A]", "Switch: B jumps, A goes back (Nintendo's layout)");
            Check(In.Glyph("jump", Device.Keyboard, PadKind.Generic) == "[k:Space]", $"keyboard jump is {In.Glyph("jump", Device.Keyboard, PadKind.Generic)}");
            Check(In.Glyph("jump", Device.Touch, PadKind.Generic) == "[lantern]", "touch jump is the lantern");
            In.Last = keep;
        }
    }
}
