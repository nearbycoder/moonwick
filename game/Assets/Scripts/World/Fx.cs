using System.Collections.Generic;
using UnityEngine;

namespace MW
{
    /// Runs every piece's mechanic before Wick moves, then syncs physics so he stands on where things are now.
    [DefaultExecutionOrder(-100)]
    public class World : MonoBehaviour
    {
        public static float T;    // mechanic clock; frozen while paused
        void Update()
        {
            if (Game.I && Game.I.state == Game.State.Loading) return;   // the course is laid out with everything at rest
            float dt = Mathf.Min(Time.deltaTime, 1 / 30f);
            T += dt;
            var list = Piece.Active;
            Vector3 cam = Camera.main ? Camera.main.transform.position : Vector3.zero;
            for (int i = 0; i < list.Count; i++)
            {
                var p = list[i];
                if (!p.isActiveAndEnabled) continue;
                // far away mechanics that nobody can see or touch can wait
                if (p.mech is Mech.Bob or Mech.Sway or Mech.Drift && (p.transform.position - cam).sqrMagnitude > 160 * 160) continue;
                p.Tick(T, dt);
            }
            Physics.SyncTransforms();
        }
    }

    /// Particles made in code: bursts, sparks, steam columns, puffs and dust, plus lightning bolts.
    public static class Fx
    {
        static Material soft, add; static Texture2D dot;
        static ParticleSystem burst, spark, dust;

        static Texture2D Dot()
        {
            if (dot) return dot;
            const int n = 64; dot = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                float a = Mathf.Clamp01(1 - d); a = a * a * (3 - 2 * a);
                px[y * n + x] = new Color(1, 1, 1, a);
            }
            dot.SetPixels(px); dot.Apply(); return dot;
        }
        public static Material Soft => soft ??= new Material(Shader.Find("MW/Particle")).With(m => { m.SetTexture("_Tex", Dot()); m.SetFloat("_Add", 0); m.SetFloat("_Soft", 1.5f); });
        public static Material Add => add ??= new Material(Shader.Find("MW/Particle")).With(m => { m.SetTexture("_Tex", Dot()); m.SetFloat("_Add", 1); m.SetFloat("_Boost", 3); });
        static T With<T>(this T t, System.Action<T> a) { a(t); return t; }

        static ParticleSystem Make(string name, Material mat, bool world = true)
        {
            var g = new GameObject(name); Object.DontDestroyOnLoad(g);
            var ps = g.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main; m.playOnAwake = false; m.loop = false; m.simulationSpace = world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local; m.maxParticles = 2000;
            var em = ps.emission; em.rateOverTime = 0;
            var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = .3f;
            var r = g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        public static void Burst(Vector3 at, Color c, int count)
        {
            if (!burst)
            {
                burst = Make("Fx Burst", Add);
                var m = burst.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.4f, 1.1f); m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 5f);
                m.startSize = new ParticleSystem.MinMaxCurve(.08f, .3f); m.gravityModifier = .4f;
                var col = burst.colorOverLifetime; col.enabled = true;
                var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) }); col.color = gr;
            }
            var ep = new ParticleSystem.EmitParams { position = at, startColor = c, applyShapeToPosition = true };
            burst.Emit(ep, count);
        }

        public static void Dust(Vector3 at, Color c, int count, float speed = 1.6f)
        {
            if (!dust)
            {
                dust = Make("Fx Dust", Soft);
                var m = dust.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.5f, 1.2f); m.startSpeed = new ParticleSystem.MinMaxCurve(.5f, 2f);
                m.startSize = new ParticleSystem.MinMaxCurve(.25f, .7f); m.gravityModifier = -.05f;
                var sh = dust.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = .25f; sh.rotation = new Vector3(90, 0, 0);
                var col = dust.colorOverLifetime; col.enabled = true;
                var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(.6f, 0), new GradientAlphaKey(0, 1) }); col.color = gr;
                var sz = dust.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .6f, 1, 1.6f));
            }
            var m2 = dust.main; m2.startSpeed = new ParticleSystem.MinMaxCurve(speed * .3f, speed);
            dust.Emit(new ParticleSystem.EmitParams { position = at, startColor = c, applyShapeToPosition = true }, count);
        }

        public static void Spark(Vector3 at, float k)
        {
            if (!spark)
            {
                spark = Make("Fx Spark", Add);
                var m = spark.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.1f, .3f); m.startSpeed = new ParticleSystem.MinMaxCurve(2, 8); m.startSize = new ParticleSystem.MinMaxCurve(.03f, .1f);
            }
            if (Random.value < .2f + k * .6f) spark.Emit(new ParticleSystem.EmitParams { position = at, startColor = new Color(.6f, .8f, 1.5f) }, 1 + (int)(k * 3));
        }

        public static void Bolt(Vector3 from, Vector3 to)
        {
            var g = new GameObject("Bolt"); var lr = g.AddComponent<LineRenderer>();
            lr.sharedMaterial = Add; lr.widthMultiplier = .35f; lr.startColor = lr.endColor = new Color(.7f, .85f, 1.6f);
            var pts = new List<Vector3>();
            for (int i = 0; i <= 14; i++) pts.Add(Vector3.Lerp(from, to, i / 14f) + (i > 0 && i < 14 ? Random.insideUnitSphere * 1.4f : Vector3.zero));
            lr.positionCount = pts.Count; lr.SetPositions(pts.ToArray());
            var l = g.AddComponent<Light>(); l.type = LightType.Point; l.range = 30; l.intensity = 12; l.color = new Color(.7f, .8f, 1); g.transform.position = to + Vector3.up * 3;
            Object.Destroy(g, .18f);
        }

        /// A rising column of steam or smoke over a chimney or kettle; it shows where the updraft is.
        public static void Column(Vector3 at, float height, Color c, Transform parent)
        {
            var ps = Make("Column", Soft, true); ps.transform.SetParent(parent, true); ps.transform.position = at;
            var m = ps.main; m.loop = true; m.startLifetime = height / 4.5f; m.startSpeed = 4.5f; m.startSize = new ParticleSystem.MinMaxCurve(.8f, 1.8f); m.startColor = c; m.playOnAwake = true;
            var em = ps.emission; em.rateOverTime = 14;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 6; sh.radius = .6f; sh.rotation = new Vector3(-90, 0, 0);
            var col = ps.colorOverLifetime; col.enabled = true;
            var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(.8f, .15f), new GradientAlphaKey(0, 1) }); col.color = gr;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .5f, 1, 2.4f));
            ps.Play();
        }
    }
}
