Shader "MW/Ocean"
{
    // The harbour sea: a flat plane that follows the camera, shaded as water. Eight summed Gerstner-style waves give the
    // normal (each fades out once it's smaller than a few pixels, so the far sea doesn't shimmer), the realtime sky probe
    // gives the reflection, the sun a hot glint, the crests foam streaks and light shining through, and it fades into
    // the sky's horizon colour so there's no line where the plane ends.
    Properties
    {
        _Deep("Deep", Color) = (.015,.07,.10,1) _Scatter("Through-crest", Color) = (.06,.34,.36,1) _FoamAmt("Foam", Range(0,1)) = .55
        _Chop("Chop", Range(0,2)) = 1 _Speed("Speed", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Geometry+10" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half4 _Deep, _Scatter; float _FoamAmt, _Chop, _Speed;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "ForwardLit" Tags { "LightMode"="UniversalForward" }
            ZWrite On Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex V
            #pragma fragment F
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            half4 _MW_Horizon, _MW_Below; half3 _MW_Sky, _MW_Equator; float _MW_Lite;
            struct A { float3 p : POSITION; }; struct Vy { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; };
            Vy V(A v) { Vy o; o.ws = TransformObjectToWorld(v.p); o.cs = TransformWorldToHClip(o.ws); return o; }

            float H2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float N2(float2 x) { float2 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f); return lerp(lerp(H2(i), H2(i + float2(1,0)), f.x), lerp(H2(i + float2(0,1)), H2(i + float2(1,1)), f.x), f.y); }

            // one wave: direction, wavelength (m), amplitude (m). Adds its slope to n and its height to h.
            void Wave(float2 x, float2 dir, float len, float amp, float t, float px, inout float3 n, inout float h)
            {
                float k = 6.2831853 / len, w = sqrt(9.8 * k) * _Speed;
                // gone once a wavelength is under ~6 pixels: no aliasing sparkle on the far sea
                float vis = saturate(len / (px * 6) - 1);
                amp *= vis; dir = normalize(dir);
                float th = k * dot(dir, x) - w * t, s, c; sincos(th, s, c);
                n.xz -= dir * (k * amp * c) * _Chop;
                h += amp * s;
            }

            half4 F(Vy i) : SV_Target
            {
                float3 p = i.ws; float t = _Time.y;
                float3 toCam = _WorldSpaceCameraPos - p; float d = length(toCam); half3 v = toCam / d;
                float px = max(length(fwidth(p.xz)), 1e-4);         // metres per pixel here
                // big swells drift in from the open sea; their size changes slowly across the bay
                float2 x = p.xz; float mod_ = .65 + .7 * N2(x / 260 + t * .01);
                float3 n = float3(0, 1, 0); float h = 0;
                Wave(x, float2(1, .3), 38, .42 * mod_, t, px, n, h);
                Wave(x, float2(-.4, 1), 23, .28 * mod_, t, px, n, h);
                Wave(x, float2(.8, -.6), 13.5, .15, t, px, n, h);
                Wave(x, float2(-.9, -.2), 7.7, .08, t, px, n, h);
                float hBig = h;
                if (_MW_Lite < .5)
                {
                    Wave(x, float2(.3, .95), 4.1, .045, t, px, n, h);
                    Wave(x, float2(.95, .1), 2.7, .028, t, px, n, h);
                    Wave(x, float2(-.6, .8), 1.6, .016, t, px, n, h);
                    Wave(x, float2(.55, -.84), 1.05, .01, t, px, n, h);
                }
                n = normalize(n);

                Light l = GetMainLight(); half3 L = l.direction;
                // reflection of the sky (the realtime probe Sky.cs keeps at the camera), strongest at grazing angles
                half3 r = reflect(-v, n); r.y = abs(r.y);
                half fres = .02 + .98 * pow(1 - saturate(dot(n, v)), 5);
                half3 refl = GlossyEnvironmentReflection(r, .04, 1);
                // the water body: dark, lit a little from above, glowing green-blue where light comes through a crest
                half3 amb = (_MW_Sky * .6 + _MW_Equator * .4);
                half3 body = _Deep.rgb * (amb * 1.2 + l.color * saturate(dot(n, L)) * .35);
                half through = pow(saturate(dot(-v, L) * .6 + .4), 3) * saturate(hBig * .9 + .35) * saturate(1 - v.y * 1.5);
                body += _Scatter.rgb * through * (l.color * .5 + amb * .5);
                half3 c = lerp(body, refl, fres);
                // the sun: a hot pin-point glint and a softer sheen around it
                half3 hv = normalize(L + v); half nh = saturate(dot(n, hv));
                c += l.color * (pow(nh, 900) * 40 + pow(nh, 120) * .9) * saturate(L.y * 8 + .2);
                // foam: streaks along the wind on the biggest crests
                if (_FoamAmt > 0)
                {
                    float2 q = float2(dot(x, float2(1, .3)), dot(x, float2(-.3, 1))) / 1.044;
                    float streak = N2(q * float2(.09, .9) + float2(t * .35, 0)) * .65 + N2(q * float2(.25, 2.3) - t * .2) * .35;
                    half foam = smoothstep(.62, .95, hBig / (.9 * mod_ + .4) * .5 + .5 * streak) * _FoamAmt * saturate(1 - px * .5);
                    c = lerp(c, (amb + l.color * saturate(L.y + .2)) * .9, foam * .75);
                }
                // hazing toward the sky's own colour at that angle, but the sea still reads as a band out to the plane's edge
                // (4.5 km), where it has become exactly the sky so the edge is the horizon
                half3 sky = lerp(_MW_Horizon.rgb, _MW_Below.rgb, pow(saturate(v.y * 3), .6));   // as MW/Sky draws below the horizon
                c = lerp(c, sky, max((1 - exp(-d / 1600)) * .8, smoothstep(3000, 4400, length(p.xz - _WorldSpaceCameraPos.xz))));
                return half4(c, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ColorMask R Cull Off
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment F
            float4 V(float3 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p); }
            half4 F(float4 c : SV_POSITION) : SV_Target { return c.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormals" } Cull Off
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment F
            float4 V(float3 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p); }
            half4 F(float4 c : SV_POSITION) : SV_Target { return half4(0, 1, 0, 0); }
            ENDHLSL
        }
    }
}
