Shader "MW/MothGlass"
{
    // Moth-wing glass: only there where Wick's lantern reaches. MothGlass.cs turns its collider on and off with the same radius.
    Properties { _Color("Color", Color) = (1,.8,.5,1) _Edge("Edge", Color) = (1,.6,.25,1) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment F
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Color, _Edge;
            CBUFFER_END
            float4 _MW_Lantern;
            struct A { float3 p : POSITION; float3 n : NORMAL; }; struct Vy { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float3 lp : TEXCOORD2; };
            Vy V(A v) { Vy o; o.ws = TransformObjectToWorld(v.p); o.n = TransformObjectToWorldNormal(v.n); o.lp = v.p; o.cs = TransformWorldToHClip(o.ws); return o; }
            float H(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            half4 F(Vy i) : SV_Target
            {
                float d = distance(i.ws, _MW_Lantern.xyz); float r = _MW_Lantern.w;
                half reveal = smoothstep(r, r * .7, d);
                // a moth-wing pattern of eyes and veins
                float2 q = i.ws.xz * .7 + i.ws.y * .3; float vein = abs(frac(q.x * 1.3 + sin(q.y * 2.1) * .3) - .5);
                half pat = smoothstep(.06, 0, vein) * .5 + smoothstep(.35, .3, distance(frac(q * .5), .5)) * .4;
                half rim = pow(1 - saturate(abs(dot(normalize(i.n), GetWorldSpaceNormalizeViewDir(i.ws)))), 2);
                half3 c = _Color.rgb * (.35 + pat) + _Edge.rgb * rim * 1.5;
                half a = reveal * (.45 + pat * .3 + rim * .4);
                // a faint shimmer even when it is not there, so the player can find it
                float sp = H(floor(i.ws.xz * 3 + floor(_Time.y * 3)));
                half ghost = (1 - reveal) * step(.985, sp) * .9 + (1 - reveal) * .03;
                return half4(c * a + _Edge.rgb * ghost, a + ghost * .5);
            }
            ENDHLSL
        }
    }
}
