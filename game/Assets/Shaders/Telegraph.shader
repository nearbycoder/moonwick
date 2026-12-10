Shader "MW/Telegraph"
{
    // A hazard's reach, drawn as a soft additive shell (a lightning rod's knock tube). uv.y runs up the shell.
    // _Charge fills it from the bottom; where the shell cuts through junk a bright line marks the ground it covers.
    Properties { [HDR] _Color("Color", Color) = (.6,.8,2.5,1) _Charge("Charge", Range(0,1)) = 0 _Alpha("Alpha", Range(0,1)) = .2 _Line("Ground line width (m)", Float) = .35 }
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Blend One One ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex V
            #pragma fragment F
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Color; float _Charge, _Alpha, _Line;
            CBUFFER_END
            float _MW_NoDepth;
            struct A { float3 p : POSITION; float2 uv : TEXCOORD0; }; struct Vy { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float d : TEXCOORD1; float3 ws : TEXCOORD2; };
            Vy V(A v) { Vy o; o.ws = TransformObjectToWorld(v.p); o.cs = TransformWorldToHClip(o.ws); o.uv = v.uv; o.d = -TransformWorldToView(o.ws).z; return o; }
            // an anti-aliased line where x crosses 0, about `px` pixels wide
            // (w is the screen-space rate of the continuous coordinate, so a frac() wrap can't read as a line)
            half Line(float x, float w, float px) { return saturate(1 - abs(x) / max(w * px, 1e-5)); }
            half4 F(Vy i) : SV_Target
            {
                float t = _Time.y, v = i.uv.y;
                half ends = smoothstep(0, .06, v) * smoothstep(1, .9, v);
                // an electric cage rather than a fog: thin ribs, a ring at each end, faint falling ticks between them
                float u18 = i.uv.x * 18, wu = fwidth(u18), wv = fwidth(v);
                float ru = frac(u18 + .5) - .5;
                half rib = Line(ru, wu, 1.2) * (.55 + .45 * sin(v * 9 - t * 4 + i.uv.x * 40));
                half rings = Line(v - .02, wv, 1.6) + Line(v - .98, wv, 1.6) + Line(frac(v * 5 - t * .35) - .5, wv * 5, 1) * .25;
                // as it charges a bright front climbs the cage, with a faint glow behind it
                half front = exp(-abs(v - _Charge) * 40) * step(.01, _Charge);
                half fill = step(v, _Charge) * _Charge * (.5 + .5 * sin(v * 30 - t * 12));
                half k = (_Alpha + _Charge * .6) * (rib * .9 * ends + rings * .8) + (_Alpha * .05 + fill * .07 + front * .8) * ends;
                // the ground ring: where the cage cuts through the junk inside it
                if (_MW_NoDepth < .5)
                {
                    float z = LinearEyeDepth(SampleSceneDepth(i.cs.xy / _ScaledScreenParams.xy), _ZBufferParams);
                    half g = saturate(1 - abs(z - i.d) / _Line);
                    k += g * g * (_Alpha * 2.5 + _Charge * 2.5) * smoothstep(0, .02, v) * smoothstep(1, .96, v);
                }
                // fade very close to the camera so you can stand inside it and still see
                k *= smoothstep(.4, 2.5, i.d);
                return half4(_Color.rgb * k, 0);
            }
            ENDHLSL
        }
    }
}
