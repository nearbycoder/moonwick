Shader "MW/Sky"
{
    // A procedural skybox driven by Sky.cs: a three-colour gradient, sun, drifting high cloud, stars, aurora and the moon.
    Properties
    {
        _Zenith("Zenith", Color) = (.2,.45,.9,1) _Horizon("Horizon", Color) = (.8,.88,1,1) _Below("Below", Color) = (.7,.8,.9,1)
        _SunColor("Sun", Color) = (1,.9,.7,1) _SunSize("Sun size", Float) = .03 _SunGlow("Sun glow", Float) = .6
        _Stars("Stars", Range(0,1)) = 0 _Aurora("Aurora", Range(0,1)) = 0 _Cirrus("High cloud", Range(0,1)) = .5
        _MoonDir("Moon direction", Vector) = (0,.6,.8,0) _MoonLit("Moon lit", Range(0,1)) = 0 _MoonSize("Moon size", Float) = .06 _MoonVis("Moon visible", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment F
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Zenith, _Horizon, _Below, _SunColor; float _SunSize, _SunGlow, _Stars, _Aurora, _Cirrus, _MoonLit, _MoonSize, _MoonVis; float4 _MoonDir;
            CBUFFER_END
            struct A { float3 p : POSITION; }; struct Vy { float4 cs : SV_POSITION; float3 d : TEXCOORD0; };
            Vy V(A v) { Vy o; o.cs = TransformObjectToHClip(v.p); o.d = v.p; return o; }
            float H(float3 p) { p = frac(p * .3183099 + .1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float N(float3 x) { float3 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(H(i), H(i + float3(1,0,0)), f.x), lerp(H(i + float3(0,1,0)), H(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(H(i + float3(0,0,1)), H(i + float3(1,0,1)), f.x), lerp(H(i + float3(0,1,1)), H(i + float3(1,1,1)), f.x), f.y), f.z); }
            float Fbm(float3 p) { float a = .5, s = 0; for (int k = 0; k < 5; k++) { s += a * N(p); p = p * 2.03 + 1.7; a *= .5; } return s; }
            half4 F(Vy i) : SV_Target
            {
                float3 d = normalize(i.d); float y = d.y; float t = _Time.y;
                half3 c = y > 0 ? lerp(_Horizon.rgb, _Zenith.rgb, pow(saturate(y), .45)) : lerp(_Horizon.rgb, _Below.rgb, pow(saturate(-y * 3), .6));
                Light l = GetMainLight(); float3 sd = l.direction; float sdot = dot(d, sd);
                // sun disc and glow (the glow also warms the horizon toward the sun)
                half disc = smoothstep(1 - _SunSize * .02, 1 - _SunSize * .016, sdot);
                half glow = pow(saturate(sdot), 8 / max(_SunGlow, .01)) * _SunGlow + pow(saturate(sdot), 400) * 2;
                c += _SunColor.rgb * (disc * 18 + glow) * saturate(y * 6 + .6);
                // high wispy cloud
                if (_Cirrus > 0 && y > 0)
                {
                    float2 uv = d.xz / (y + .12);
                    float w = Fbm(float3(uv * 1.3 + float2(t * .004, t * .002), t * .01)); w = smoothstep(.48, .85, w) * _Cirrus * saturate(y * 4);
                    half3 cc = lerp(_Horizon.rgb * 1.05, _SunColor.rgb, saturate(sdot * .5 + .5) * .6);
                    c = lerp(c, cc, w * .7);
                }
                // stars
                if (_Stars > 0)
                {
                    float3 sp = d * 220; float3 cell = floor(sp); float h = H(cell); float3 f = frac(sp) - .5;
                    half star = smoothstep(.09, 0, length(f + (float3(H(cell + 3), H(cell + 7), H(cell + 11)) - .5) * .6)) * step(.86, h);
                    star *= .55 + .45 * sin(t * (1 + h * 4) + h * 40);
                    half band = pow(saturate(1 - abs(dot(d, normalize(float3(.3, .25, 1))))), 6); // a faint galaxy band
                    c += (star * (.6 + h * 2.4) + band * Fbm(d * 9) * .25) * _Stars * saturate(y * 3 + .3) * half3(.85, .9, 1);
                }
                // aurora curtains
                if (_Aurora > 0 && y > 0)
                {
                    float2 uv = d.xz / (y + .35);
                    float k = Fbm(float3(uv.x * 2.2 + t * .03, uv.y * .5, t * .05));
                    float curtain = pow(saturate(1 - abs(frac(uv.x * .35 + k * 1.4) - .5) * 2.4), 3);
                    half3 ac = lerp(half3(.15, 1, .55), half3(.55, .3, 1), saturate(y * 2 + k - .5));
                    c += ac * curtain * smoothstep(0, .25, y) * smoothstep(.9, .3, y) * _Aurora * 1.6;
                }
                // the moon: dark until the finale lights it
                float3 md = normalize(_MoonDir.xyz); float mdot = dot(d, md);
                half mdisc = smoothstep(cos(_MoonSize), cos(_MoonSize * .97), mdot) * _MoonVis;
                if (mdisc > 0)
                {
                    float3 q = normalize(d - md * mdot); half crater = Fbm(q * 14 + 3) * .5 + Fbm(d * 60) * .2;
                    half3 dark = half3(.04, .045, .06) + crater * .03, lit = half3(1, .93, .78) * (1.6 + crater);
                    c = lerp(c, lerp(dark, lit, _MoonLit), mdisc);
                }
                c += half3(1, .85, .6) * pow(saturate(mdot), 600 / (.2 + _MoonLit)) * _MoonLit * 1.5 * _MoonVis;
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
