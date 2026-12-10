using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace MW
{
    /// A free orbit camera behind Wick. Mouse or right stick turns it; it pulls in rather than clip through junk, and
    /// widens a little when you're falling fast.
    [DefaultExecutionOrder(50)]
    public class CameraRig : MonoBehaviour
    {
        public static CameraRig I;
        public Camera cam; public float yaw, pitch = 14, dist = 6.2f, zoom = 6.2f;
        Vector3 focus; float shake, fovKick, pull; public bool cinematic; public Vector3 cinePos, cineLook;
        public float baseFov = 62;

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

        public void Snap(float faceYaw)
        {
            yaw = faceYaw; pitch = 14; var w = Wick.I; if (!w) return;
            focus = w.transform.position + Vector3.up * .9f; Place(1);
        }
        public void Shake(float k) => shake = Mathf.Max(shake, k);

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            if (cinematic)
            {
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
                if (In.Recenter) { yaw = w.yaw; pitch = 14; }
                // gamepads and touch get a gentle nudge to sit behind you when you run
                if (In.Last != Device.Keyboard && In.Look.sqrMagnitude < .001f && w.grounded && In.Move.sqrMagnitude > .3f)
                    yaw = Mathf.MoveTowardsAngle(yaw, w.yaw, Mathf.Abs(In.Move.x) * 50 * dt);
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
            cam.fieldOfView = baseFov + fovKick;
            Place(dt);
        }

        void Place(float dt)
        {
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0);
            float want = zoom * Mathf.Lerp(1, .78f, Mathf.Clamp01((pitch - 40) / 35f));
            Vector3 back = rot * Vector3.back;
            // pull in when something is between Wick and the camera
            float d = want;
            if (Physics.SphereCast(focus, .22f, back, out var hit, want, Wick.Mask, QueryTriggerInteraction.Ignore)) d = Mathf.Max(.6f, hit.distance - .05f);
            pull = d < pull ? d : Ext.Damp(pull, d, 3, dt);
            dist = pull;
            Vector3 pos = focus + back * dist;
            if (shake > 0) { pos += Random.insideUnitSphere * shake * .15f; shake = Mathf.MoveTowards(shake, 0, dt * 3); }
            transform.SetPositionAndRotation(pos, rot);
        }
    }
}
