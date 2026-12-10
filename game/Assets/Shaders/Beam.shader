Shader "MW/Beam"
{
    // A lighthouse beam (or the next beacon's glimmer column): additive light in the air, brightest along its axis and
    // soft at the edges, fading along its length (uv.y), with slow dust drifting through it in world space and a soft
    // edge where it cuts into junk. _Flare 1 draws a distant beacon instead: a camera-facing pin of light (uv quad).
    Properties
    {
        [HDR] _Color("Color", Color) = (1, .74, .42, 1)
        _Intensity("Intensity", Float) = 1
        _Dust("Dust", Range(0, 1)) = .6
        _Falloff("Length falloff", Float) = 1.4
        _Flare("Flare (0 beam, 1 pin)", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+6" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Blend One One ZWrite Off Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex V
            #pragma fragment F
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "MWLighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Color; float _Intensity, _Dust, _Falloff, _Flare;
            CBUFFER_END
            float _MW_NoDepth, _MW_Lite;
            struct A { float3 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct Vy { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; float3 n : TEXCOORD2; float d : TEXCOORD3; };
            Vy V(A v)
            {
                Vy o; o.ws = TransformObjectToWorld(v.p); o.cs = TransformWorldToHClip(o.ws); o.uv = v.uv;
                o.n = TransformObjectToWorldNormal(v.n); o.d = -TransformWorldToView(o.ws).z; return o;
            }
            float H3(float3 p) { p = frac(p * .3183099 + .1); p *= 17; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float N3(float3 x)
            {
                float3 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(H3(i), H3(i + float3(1, 0, 0)), f.x), lerp(H3(i + float3(0, 1, 0)), H3(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(H3(i + float3(0, 0, 1)), H3(i + float3(1, 0, 1)), f.x), lerp(H3(i + float3(0, 1, 1)), H3(i + 1), f.x), f.y), f.z);
            }
            half4 F(Vy i) : SV_Target
            {
                half k;
                if (_Flare > .5)
                {
                    // a pin of light with a faint cross, so a far beacon reads as a star you lit
                    float2 q = (i.uv - .5) * 2; float r = length(q);
                    k = exp(-r * r * 14) * 1.6 + exp(-r * 3.5) * .25;
                    k += (saturate(1 - abs(q.x) * 22) + saturate(1 - abs(q.y) * 22)) * saturate(1 - r) * .35;
                    k *= .85 + .15 * sin(_Time.y * 3 + i.ws.x + i.ws.z);
                }
                else
                {
                    float v = i.uv.y;
                    float3 vd = normalize(_WorldSpaceCameraPos - i.ws);
                    // soft edges: a cone seen side-on is brightest down its middle, where you look through the most light
                    half edge = pow(saturate(abs(dot(normalize(i.n), vd))), 2.2);
                    half len = pow(saturate(1 - v), _Falloff) * smoothstep(0, .025, v);
                    // dust: world-fixed motes drifting slowly, so a sweeping beam lights them up as it passes
                    half dust = 1;
                    if (_MW_Lite < .5 && _Dust > 0)
                    {
                        float3 p = i.ws * .35 + float3(0, -_Time.y * .25, _Time.y * .1);
                        dust = lerp(1, .4 + 1.2 * N3(p), _Dust);
                    }
                    k = edge * len * dust;
                    // a soft edge where it cuts through junk, and none right in front of your face
                    if (_MW_NoDepth < .5)
                    {
                        float z = LinearEyeDepth(SampleSceneDepth(i.cs.xy / _ScaledScreenParams.xy), _ZBufferParams);
                        k *= saturate((z - i.d) / 1.5);
                    }
                    k *= smoothstep(1, 7, i.d);
                }
                half3 c = _Color.rgb * (_Intensity * k);
                // through the haze: an additive light fades the way the fog would hide it
                c = MWFog(c, i.ws) - MWFog(0, i.ws);
                return half4(max(c, 0), 0);
            }
            ENDHLSL
        }
    }
}
