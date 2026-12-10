Shader "MW/CloudSea"
{
    // The endless sea of cloud far below the spire. A big flat disc that follows the camera horizontally.
    Properties { _Top("Lit top", Color) = (1,1,1,1) _Shade("Shade", Color) = (.6,.66,.8,1) _Scale("Scale", Float) = .012 _Speed("Speed", Float) = .02 }
    SubShader
    {
        Tags { "Queue"="Transparent-50" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment F
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Top, _Shade; float _Scale, _Speed;
            CBUFFER_END
            half4 _MW_FogColor; float4 _MW_Fog;
            struct A { float3 p : POSITION; }; struct Vy { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; };
            Vy V(A v) { Vy o; o.ws = TransformObjectToWorld(v.p); o.cs = TransformWorldToHClip(o.ws); return o; }
            float H(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float N(float2 x) { float2 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f); return lerp(lerp(H(i), H(i + float2(1,0)), f.x), lerp(H(i + float2(0,1)), H(i + float2(1,1)), f.x), f.y); }
            float Fbm(float2 p) { float a = .5, s = 0; for (int k = 0; k < 6; k++) { s += a * N(p); p = mul(float2x2(1.6, 1.2, -1.2, 1.6), p) + 3.1; a *= .5; } return s; }
            half4 F(Vy i) : SV_Target
            {
                float t = _Time.y * _Speed; float2 p = i.ws.xz * _Scale;
                float h = Fbm(p + float2(t, t * .6)); float h2 = Fbm(p * 2.1 - float2(t * 1.3, 0) + h);
                float e = .002; float hx = Fbm(p + float2(e * 40, 0) + float2(t, t * .6));  float hz = Fbm(p + float2(0, e * 40) + float2(t, t * .6));
                float3 n = normalize(float3(h - hx, .08, h - hz));
                Light l = GetMainLight(); half lit = saturate(dot(n, l.direction) * .6 + .5);
                half3 c = lerp(_Shade.rgb, _Top.rgb * (.6 + .4 * l.color), lit * (.6 + h2 * .5));
                c += l.color * pow(saturate(dot(reflect(-GetWorldSpaceNormalizeViewDir(i.ws), n), l.direction)), 12) * .12;
                float d = distance(i.ws.xz, _WorldSpaceCameraPos.xz);
                half fog = saturate(d / 2600); c = lerp(c, _MW_FogColor.rgb, fog * .85);
                half a = saturate(.75 + h * .4) * (1 - smoothstep(3000, 4200, d));
                return half4(c, a);
            }
            ENDHLSL
        }
    }
}
