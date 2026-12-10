using UnityEngine;

namespace MW
{
    /// A save point: a little lighthouse lantern. Touch it to light it; the sea sends you back to the highest one lit.
    public class Beacon : MonoBehaviour
    {
        public int index; public Node node; public bool lit;
        public Transform flame; Light glow; Renderer halo; Transform anchor; Vector3 local;
        static Material haloMat;

        public Vector3 Spawn => transform.position + Vector3.up * .05f + (node != null ? (node.Depart - transform.position).Flat().normalized * .9f : Vector3.forward);
        public float Face => node != null ? Mathf.Atan2((node.Depart - transform.position).x, (node.Depart - transform.position).z) * Mathf.Rad2Deg : 0;

        public static Beacon Make(int index, Node node, Vector3 at, Transform anchor, Transform parent)
        {
            var g = new GameObject("Beacon " + index);
            g.transform.SetParent(parent, false); g.transform.position = at;
            var b = g.AddComponent<Beacon>(); b.index = index; b.node = node; b.anchor = anchor;
            if (anchor) b.local = anchor.InverseTransformPoint(at);
            var prefab = Kit.Load("shared", "beacon");
            if (prefab)
            {
                var m = Instantiate(prefab, g.transform, false).transform;
                b.flame = Kit.Find(m, "beacon_Flame");
            }
            else
            {
                var s = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(s.GetComponent<Collider>());
                s.transform.SetParent(g.transform, false); s.transform.localScale = new Vector3(.6f, .5f, .6f); s.transform.localPosition = Vector3.up * .5f;
                s.GetComponent<Renderer>().sharedMaterial = Kit.StandIn(new Color(.7f, .7f, .72f));
            }
            if (b.flame) b.flame.gameObject.SetActive(false);
            haloMat ??= new Material(Shader.Find("MW/Glow")) { color = new Color(3f, 1.5f, .5f) };
            var h = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(h.GetComponent<Collider>());
            h.transform.SetParent(g.transform, false); h.transform.localPosition = Vector3.up * .85f; h.transform.localScale = Vector3.one * 1.6f;
            b.halo = h.GetComponent<Renderer>(); b.halo.sharedMaterial = haloMat; b.halo.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; b.halo.enabled = false;
            b.glow = new GameObject("Light").AddComponent<Light>(); b.glow.transform.SetParent(g.transform, false); b.glow.transform.localPosition = Vector3.up * .9f;
            b.glow.type = LightType.Point; b.glow.color = new Color(1, .7f, .4f); b.glow.range = 7; b.glow.intensity = 0; b.glow.enabled = false;
            return b;
        }

        public void SetLit(bool on, bool fanfare)
        {
            lit = on;
            if (flame) flame.gameObject.SetActive(on);
            halo.enabled = on; glow.enabled = on; glow.intensity = on ? 3.5f : 0;
            if (on && fanfare)
            {
                Sfx.At("beacon_light", transform.position, 1);
                Fx.Burst(transform.position + Vector3.up, new Color(1, .7f, .3f), 40);
                In.Rumble(.15f, .35f, .3f);
            }
        }

        void Update()
        {
            if (anchor) transform.position = anchor.TransformPoint(local);
            if (lit) { glow.intensity = 3.2f + Mathf.Sin(Time.time * 7 + index) * .3f + Mathf.Sin(Time.time * 17) * .15f; return; }
            var w = Wick.I;
            if (w && (w.transform.position - transform.position).sqrMagnitude < 1.8f * 1.8f) Game.I.LightBeacon(this);
        }
    }

    /// A glowing ember in a cage, usually somewhere risky. Each one buys a trip back to your last beacon.
    public class Ember : MonoBehaviour
    {
        public int id; Transform anchor; Vector3 local; Transform spin;
        public static Ember Make(int id, Vector3 at, Transform anchor, Transform parent)
        {
            var g = new GameObject("Ember " + id); g.transform.SetParent(parent, false); g.transform.position = at;
            var e = g.AddComponent<Ember>(); e.id = id; e.anchor = anchor; if (anchor) e.local = anchor.InverseTransformPoint(at);
            var prefab = Kit.Load("shared", "ember");
            e.spin = new GameObject("spin").transform; e.spin.SetParent(g.transform, false);
            if (prefab) Instantiate(prefab, e.spin, false).transform.localScale = Vector3.one * 1.4f;
            var h = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(h.GetComponent<Collider>());
            h.transform.SetParent(e.spin, false); h.transform.localPosition = Vector3.up * .25f; h.transform.localScale = Vector3.one * .9f;
            h.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("MW/Glow")) { color = new Color(3f, 1.1f, .3f) };
            var l = new GameObject("Light").AddComponent<Light>(); l.transform.SetParent(g.transform, false); l.transform.localPosition = Vector3.up * .3f;
            l.type = LightType.Point; l.color = new Color(1, .55f, .2f); l.range = 4; l.intensity = 2;
            if (Save.Data.emberTaken.Contains(id)) g.SetActive(false);
            return e;
        }
        void Update()
        {
            if (anchor) transform.position = anchor.TransformPoint(local);
            spin.localRotation = Quaternion.Euler(0, Time.time * 70, 0); spin.localPosition = Vector3.up * Mathf.Sin(Time.time * 2 + id) * .12f;
            var w = Wick.I;
            if (w && (w.transform.position + Vector3.up * .5f - transform.position).sqrMagnitude < 1.1f * 1.1f) Game.I.TakeEmber(this);
        }
    }
}
