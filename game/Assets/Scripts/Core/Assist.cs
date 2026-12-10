using UnityEngine;

namespace MW
{
    /// Assist mode: off by default and clearly marked when on. Any assist marks the climb as assisted until a new one.
    public static class Assist
    {
        public static readonly float[] Speeds = { 1f, .9f, .8f, .7f }, Heats = { 1f, 1.5f, 2f };
        static Settings S => Save.Data.settings;
        public static float Speed => Speeds[Mathf.Clamp(S.speed, 0, Speeds.Length - 1)];
        public static float Heat => Heats[Mathf.Clamp(S.heat, 0, Heats.Length - 1)];
        public static bool FreeRecall => S.freeRecall == 1;
        public static bool NextStop => S.nextStop == 1;
        public static bool Any(Settings s) => s.speed > 0 || s.heat > 0 || s.freeRecall == 1 || s.nextStop == 1;
    }

    /// The "show the next stop" assist: a cool glowing bead with a thin pillar of light over the next place on the path.
    public class NextStop : MonoBehaviour
    {
        Transform bead, pillar; Renderer[] rs; float shown;

        void Start()
        {
            var mat = new Material(Shader.Find("MW/Glow")) { color = new Color(.45f, 1.25f, 1.6f) };
            mat.SetFloat("_Power", 1.6f); mat.SetFloat("_Flicker", .05f);
            bead = Make(PrimitiveType.Sphere, mat, Vector3.one * .42f);
            pillar = Make(PrimitiveType.Cylinder, mat, new Vector3(.06f, 2.2f, .06f));
            rs = new[] { bead.GetComponent<Renderer>(), pillar.GetComponent<Renderer>() };
        }
        Transform Make(PrimitiveType t, Material m, Vector3 scale)
        {
            var g = GameObject.CreatePrimitive(t); Destroy(g.GetComponent<Collider>()); g.transform.SetParent(transform, false); g.layer = 2;
            g.transform.localScale = scale; var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return g.transform;
        }

        void LateUpdate()
        {
            var g = Game.I; bool on = Assist.NextStop && g && g.state == Game.State.Play && g.course && g.node + 1 < g.course.nodes.Count;
            shown = Mathf.MoveTowards(shown, on ? 1 : 0, Time.unscaledDeltaTime * 3);
            foreach (var r in rs) r.enabled = shown > .01f;
            if (shown <= .01f) return;
            Vector3 p = g.course.nodes[Mathf.Min(g.node + 1, g.course.nodes.Count - 1)].Land;
            float bob = Mathf.Sin(Time.time * 2.4f) * .08f;
            bead.position = p + Vector3.up * (.75f + bob); bead.localScale = Vector3.one * .42f * shown;
            pillar.position = p + Vector3.up * 2.2f; pillar.localScale = new Vector3(.06f, 2.2f, .06f) * shown;
        }
    }
}
