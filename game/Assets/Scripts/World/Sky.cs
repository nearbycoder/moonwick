using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MW
{
    /// The sky, sun, fog and colour grade, blended between zone looks by how high the camera is. The day ends as you
    /// climb: morning at the harbour, sunset at the carnival, storm, aurora, the dark, then space.
    public class Sky : MonoBehaviour
    {
        public static Sky I;
        public Light sun; public Material sky, cloudMat, seaMat; Transform clouds, sea;
        Volume volume; Bloom bloom; ColorAdjustments grade; WhiteBalance wb; Vignette vignette; Tonemapping tone;
        ReflectionProbe probe; float probeTimer, envTimer;
        public Vista vista; public Air air;
        static float flash;
        public Look now = new Look();
        public float moonLit; public float lanternBoost = 1;
        public static readonly int SkyId = Shader.PropertyToID("_MW_Sky"), EqId = Shader.PropertyToID("_MW_Equator"), GroundId = Shader.PropertyToID("_MW_Ground"),
            FogId = Shader.PropertyToID("_MW_Fog"), FogColId = Shader.PropertyToID("_MW_FogColor"), CloudColId = Shader.PropertyToID("_MW_CloudColor"), CloudYId = Shader.PropertyToID("_MW_CloudY"),
            LanternId = Shader.PropertyToID("_MW_Lantern"), LanternColId = Shader.PropertyToID("_MW_LanternColor"), GrungeId = Shader.PropertyToID("_MW_Grunge");

        public static void Flash(float k) => flash = Mathf.Max(flash, k);

        void Awake()
        {
            I = this;
            sky = new Material(Shader.Find("MW/Sky"));
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = false;
            var g = new GameObject("Sun"); g.transform.SetParent(transform);
            sun = g.AddComponent<Light>(); sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.shadowStrength = .9f;
            sun.shadowBias = .04f; sun.shadowNormalBias = .4f;
            RenderSettings.sun = sun;
            var ld = sun.gameObject.AddComponent<UniversalAdditionalLightData>(); ld.softShadowQuality = SoftShadowQuality.High;
            Shader.SetGlobalTexture(GrungeId, Resources.Load<Texture2D>("Grunge"));

            cloudMat = new Material(Shader.Find("MW/CloudSea"));
            clouds = Plane("Cloud sea", cloudMat, Zones.CloudY);
            seaMat = MakeSea();
            sea = Plane("Sea", seaMat, Zones.SeaY - .4f);
            AwakeAtmosphere();

            volume = new GameObject("Grade").AddComponent<Volume>(); volume.transform.SetParent(transform); volume.isGlobal = true; volume.priority = 10;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>(); volume.sharedProfile = prof;
            tone = prof.Add<Tonemapping>(true); tone.mode.Override(TonemappingMode.ACES);
            bloom = prof.Add<Bloom>(true); bloom.threshold.Override(1.0f); bloom.scatter.Override(.72f); bloom.intensity.Override(.6f); bloom.highQualityFiltering.Override(true);
            grade = prof.Add<ColorAdjustments>(true); grade.postExposure.Override(0); grade.contrast.Override(8); grade.saturation.Override(8);
            wb = prof.Add<WhiteBalance>(true); wb.temperature.Override(0);
            vignette = prof.Add<Vignette>(true); vignette.intensity.Override(.22f); vignette.smoothness.Override(.45f);

            probe = new GameObject("Sky probe").AddComponent<ReflectionProbe>(); probe.transform.SetParent(transform);
            probe.mode = ReflectionProbeMode.Realtime; probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting; probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            probe.size = new Vector3(5000, 5000, 5000); probe.cullingMask = 0; probe.resolution = 128; probe.hdr = true; probe.importance = 0; probe.clearFlags = ReflectionProbeClearFlags.Skybox;
        }

        /// The Updraft made visible (its walls, far junk and gulls) and the air motes. They hang off the sky rather than the
        /// course because they belong to wherever the camera is, not to any zone.
        void Start()
        {
            vista = new GameObject("Vista").AddComponent<Vista>(); vista.transform.SetParent(transform, false);
            air = new GameObject("Air").AddComponent<Air>(); air.transform.SetParent(transform, false);
        }

        Transform Plane(string name, Material m, float y)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Quad); g.name = name; Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(transform); g.transform.rotation = Quaternion.Euler(90, 0, 0); g.transform.localScale = new Vector3(9000, 9000, 1); g.transform.position = new Vector3(0, y, 0);
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            return g.transform;
        }

        static Color L(Color a, Color b, float t) => Color.Lerp(a, b, t);
        static float L(float a, float b, float t) => Mathf.Lerp(a, b, t);
        public static Look Blend(float y)
        {
            var zs = Zones.All; int i = 0;
            while (i < zs.Count - 1 && y > (zs[i + 1].y0 + zs[i + 1].y1) * .5f) i++;
            var a = zs[i].look; var b = i + 1 < zs.Count ? zs[i + 1].look : a;
            float ca = (zs[i].y0 + zs[i].y1) * .5f, cb = i + 1 < zs.Count ? (zs[i + 1].y0 + zs[i + 1].y1) * .5f : ca + 1;
            float t = Mathf.Clamp01((y - ca) / (cb - ca)); t = t * t * (3 - 2 * t);
            return new Look
            {
                zenith = L(a.zenith, b.zenith, t), horizon = L(a.horizon, b.horizon, t), below = L(a.below, b.below, t), sun = L(a.sun, b.sun, t),
                ambSky = L(a.ambSky, b.ambSky, t), ambEq = L(a.ambEq, b.ambEq, t), ambGround = L(a.ambGround, b.ambGround, t), fog = L(a.fog, b.fog, t),
                cloudTop = L(a.cloudTop, b.cloudTop, t), cloudShade = L(a.cloudShade, b.cloudShade, t),
                sunIntensity = L(a.sunIntensity, b.sunIntensity, t), sunPitch = L(a.sunPitch, b.sunPitch, t), sunYaw = Mathf.LerpAngle(a.sunYaw, b.sunYaw, t),
                fogStart = L(a.fogStart, b.fogStart, t), fogDensity = L(a.fogDensity, b.fogDensity, t), stars = L(a.stars, b.stars, t), aurora = L(a.aurora, b.aurora, t),
                cirrus = L(a.cirrus, b.cirrus, t), exposure = L(a.exposure, b.exposure, t), saturation = L(a.saturation, b.saturation, t), contrast = L(a.contrast, b.contrast, t),
                bloom = L(a.bloom, b.bloom, t), temperature = L(a.temperature, b.temperature, t), lantern = L(a.lantern, b.lantern, t),
                heightFog = L(a.heightFog, b.heightFog, t), fillColor = L(a.fillColor, b.fillColor, t), fillIntensity = L(a.fillIntensity, b.fillIntensity, t), rim = L(a.rim, b.rim, t)
            };
        }

        void LateUpdate()
        {
            var cam = Camera.main; if (!cam) return;
            Vector3 cp = cam.transform.position;
            var k = now = Blend(cp.y);
            flash = Mathf.MoveTowards(flash, 0, Time.deltaTime * 4);
            float storm = Zones.At(cp.y).index == 8 ? 1 : 0;
            if (storm > 0 && Random.value < Time.deltaTime * .06f) Flash(.6f);   // distant lightning

            sky.SetColor("_Zenith", k.zenith); sky.SetColor("_Horizon", Color.Lerp(k.horizon, Color.white, flash * .5f)); sky.SetColor("_Below", k.below);
            sky.SetColor("_SunColor", k.sun); sky.SetFloat("_Stars", k.stars); sky.SetFloat("_Aurora", k.aurora); sky.SetFloat("_Cirrus", k.cirrus);
            sun.color = k.sun; sun.intensity = k.sunIntensity + flash * 3;
            sun.transform.rotation = Quaternion.Euler(k.sunPitch, k.sunYaw, 0);
            Shader.SetGlobalColor(SkyId, k.ambSky.linear * (1 + flash)); Shader.SetGlobalColor(EqId, k.ambEq.linear); Shader.SetGlobalColor(GroundId, k.ambGround.linear);
            RenderSettings.ambientSkyColor = k.ambSky; RenderSettings.ambientEquatorColor = k.ambEq; RenderSettings.ambientGroundColor = k.ambGround;
            Shader.SetGlobalVector(FogId, new Vector4(k.fogStart, k.fogDensity, 0, 0));
            Shader.SetGlobalColor(FogColId, new Color(k.fog.linear.r, k.fog.linear.g, k.fog.linear.b, 1));
            Shader.SetGlobalColor(CloudColId, new Color(k.cloudShade.linear.r, k.cloudShade.linear.g, k.cloudShade.linear.b, cp.y > Zones.CloudY + 10 ? 1 : 0));
            Shader.SetGlobalFloat(CloudYId, cp.y > Zones.CloudY + 10 ? Zones.CloudY : -1000);
            cloudMat.SetColor("_Top", k.cloudTop); cloudMat.SetColor("_Shade", k.cloudShade);
            clouds.position = new Vector3(cp.x, Zones.CloudY, cp.z);
            clouds.gameObject.SetActive(cp.y > Zones.CloudY + 6);
            Atmosphere(k, cp);
            sea.position = new Vector3(cp.x, Zones.SeaY - .4f, cp.z);
            sea.gameObject.SetActive(cp.y < Zones.CloudY + 6);
            // the whirlwind's walls take the haze and horizon of wherever you are, and light up with the storm's flashes
            if (vista)
            {
                Color rim = Color.Lerp(Color.Lerp(k.horizon, k.sun, .15f), Color.white, flash * .4f);
                foreach (var m in vista.walls) { m.SetColor("_Tint", k.fog); m.SetColor("_Rim", rim); }
            }

            grade.postExposure.value = k.exposure + flash * 1.2f; grade.contrast.value = k.contrast; grade.saturation.value = k.saturation;
            wb.temperature.value = k.temperature; bloom.intensity.value = k.bloom;

            // the moon at the top of the spire, drawn in the sky until you're close enough to see the real one
            var c = Course.I;
            if (c && c.moon)
            {
                Vector3 to = c.moonCentre - cp; float d = to.magnitude;
                sky.SetVector("_MoonDir", to / Mathf.Max(d, 1)); sky.SetFloat("_MoonSize", Mathf.Atan2(c.moonRadius, Mathf.Max(d, 1)));
                sky.SetFloat("_MoonVis", Mathf.InverseLerp(700, 900, d)); sky.SetFloat("_MoonLit", moonLit);
            }

            // Wick's lantern: shared with every shader (moth-glass and the warm glow on nearby junk)
            var w = Wick.I;
            if (w)
            {
                Vector3 lp = w.transform.position + Vector3.up * .78f;
                Shader.SetGlobalVector(LanternId, new Vector4(lp.x, lp.y, lp.z, w.lanternRadius));
                Shader.SetGlobalColor(LanternColId, new Color(1f, .55f, .22f) * .35f * k.lantern * lanternBoost);
            }

            probe.transform.position = cp;
            if ((probeTimer -= Time.deltaTime) <= 0) { probeTimer = 1.5f; probe.RenderProbe(); }
            if ((envTimer -= Time.deltaTime) <= 0) { envTimer = 2f; DynamicGI.UpdateEnvironment(); }
        }

        // ---------------------------------------------------------------- atmosphere: the sea, the horizon, height fog, night fill
        // (kept together so it merges cleanly with other changes to the sky)
        Light fill;
        public static readonly int HorizonId = Shader.PropertyToID("_MW_Horizon"), BelowId = Shader.PropertyToID("_MW_Below"), HeightFogId = Shader.PropertyToID("_MW_HeightFog"),
            RimId = Shader.PropertyToID("_MW_Rim"), LiteId = Shader.PropertyToID("_MW_Lite"), NoDepthId = Shader.PropertyToID("_MW_NoDepth");

        static Material MakeSea()
        {
            var sh = Shader.Find("MW/Ocean");
            if (sh) return new Material(sh) { name = "Ocean" };
            var m = new Material(Shader.Find("MW/CloudSea")); m.SetFloat("_Scale", .05f); m.SetFloat("_Speed", .05f); return m;
        }

        void AwakeAtmosphere()
        {
            // a soft, shadowless light from opposite the sun: at night it keeps the junk readable without washing out the dark
            fill = new GameObject("Fill").AddComponent<Light>(); fill.transform.SetParent(transform);
            fill.type = LightType.Directional; fill.shadows = LightShadows.None; fill.intensity = 0; fill.enabled = false;
            Shader.SetGlobalFloat(RimId, .35f);
        }

        public static bool AtmosOff; // dev A/B: the pre-iteration-13 look (no height fog, fill or strong rim)
        void Atmosphere(Look k, Vector3 cp)
        {
            if (AtmosOff) { k.heightFog = 0; k.fillIntensity = 0; k.rim = .35f; }
            // the sky's own horizon and below-horizon colours, so the sea and the cloud sea can fade into exactly that
            Shader.SetGlobalVector(HorizonId, Color.Lerp(k.horizon, Color.white, flash * .5f).linear);
            Shader.SetGlobalVector(BelowId, k.below.linear);
            // things far below you sink into haze: thicker the further down, and only past a little distance
            Shader.SetGlobalVector(HeightFogId, new Vector4(cp.y - 25, k.heightFog, 70, 0));
            Shader.SetGlobalFloat(RimId, k.rim);
            Shader.SetGlobalFloat(LiteId, Gfx.Level >= 4 ? 1 : 0);
            Shader.SetGlobalFloat(NoDepthId, Gfx.Level >= 5 ? 1 : 0);
            // the sea: a little of the sky's horizon in its deep colour, more green-blue light through the crests by day
            seaMat.SetColor("_Deep", Color.Lerp(new Color(.02f, .09f, .13f), k.horizon * .2f, .25f));
            seaMat.SetColor("_Scatter", Color.Lerp(new Color(.05f, .36f, .38f), k.sun * .3f, .2f));
            // night fill
            bool on = k.fillIntensity > .01f;
            if (fill.enabled != on) fill.enabled = on;
            if (on)
            {
                fill.color = k.fillColor; fill.intensity = k.fillIntensity * (1 + flash);
                fill.transform.rotation = Quaternion.Euler(38, k.sunYaw + 180, 0);
            }
        }
    }
}
