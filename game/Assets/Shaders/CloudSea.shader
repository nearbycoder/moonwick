Shader "MW/CloudSea"
{
    // The endless sea of cloud far below the spire. A big flat disc that follows the camera horizontally. A three-step
    // parallax march gives it 12 m of relief, the edges of the puffs catch a silver lining when you look toward the sun,
    // and with distance it fades into the sky's own below-horizon colour, so it meets the sky without a line.
    Properties { _Top("Lit top", Color) = (1,1,1,1) _Shade("Shade", Color) = (.6,.66,.8,1) _Scale("Scale", Float) = .012 _Speed("Speed", Float) = .02 _Relief("Relief (m)", Float) = 12 }
    SubShader
    {
        Tags { "Queue"="Transparent-50" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex V
            #pragma fragment F
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Top, _Shade; float _Scale, _Speed, _Relief;
            CBUFFER_END
            half4 _MW_Horizon, _MW_Below; float _MW_Lite;
            struct A { float3 p : POSITION; }; struct Vy { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; };
            Vy V(A v) { Vy o; o.ws = TransformObjectToWorld(v.p); o.cs = TransformWorldToHClip(o.ws); return o; }
            float H(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float N(float2 x) { float2 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f); return lerp(lerp(H(i), H(i + float2(1,0)), f.x), lerp(H(i + float2(0,1)), H(i + float2(1,1)), f.x), f.y); }
            float Fbm(float2 p, int oct) { float a = .5, s = 0; for (int k = 0; k < oct; k++) { s += a * N(p); p = mul(float2x2(1.6, 1.2, -1.2, 1.6), p) + 3.1; a *= .5; } return s; }
            half4 F(Vy i) : SV_Target
            {
                float t = _Time.y * _Speed; float2 drift = float2(t, t * .6);
                float3 ray = i.ws - _WorldSpaceCameraPos; float d = length(ray); ray /= d;
                float2 p = i.ws.xz * _Scale;
                // relief: the plane is the top of a layer _Relief deep; step down it along the view ray until the ray is
                // inside a puff (cloud height h says how near the top the puff reaches)
                if (_MW_Lite < .5)
                {
                    float2 step = ray.xz / max(-ray.y, .12) * (_Relief * _Scale) / 3;
                    float2 q = p; float prev = 1;
                    [unroll] for (int k = 0; k < 3; k++)
                    {
                        float depth = k / 3.0, h0 = Fbm(q + drift, 3) * 1.25;
                        if (h0 > 1 - depth) break;
                        q += step;
                    }
                    p = q;
                }
                float h = Fbm(p + drift, 5); float h2 = Fbm(p * 2.1 - float2(t * 1.3, 0) + h, 3);
                float e = .08, h4 = Fbm(p + drift, 4), hx = Fbm(p + float2(e, 0) + drift, 4), hz = Fbm(p + float2(0, e) + drift, 4);
                float3 n = normalize(float3(h4 - hx, .08, h4 - hz));
                Light l = GetMainLight(); half lit = saturate(dot(n, l.direction) * .6 + .5);
                half3 c = lerp(_Shade.rgb, _Top.rgb * (.6 + .4 * l.color), lit * (.6 + h2 * .5));
                c += l.color * pow(saturate(dot(reflect(ray, n), l.direction)), 12) * .12;
                // a silver lining on the thin edges of the puffs when you look toward the sun
                half toSun = smoothstep(.8, .99, dot(ray, l.direction)) + smoothstep(.55, 1, dot(ray.xz, normalize(l.direction.xz + 1e-4)) * (1 - abs(l.direction.y))) * .35;
                c += l.color * toSun * saturate(1.2 - h * 1.6) * 1.4;
                // into the sky's colour for this direction (as MW/Sky draws it below the horizon) with distance
                half3 sky = lerp(_MW_Horizon.rgb, _MW_Below.rgb, pow(saturate(-ray.y * 3), .6));
                half far = 1 - exp(-d / 1400); c = lerp(c, sky, far * far * .5 + far * .5);
                half a = saturate(.8 + h * .4);
                return half4(c, a);
            }
            ENDHLSL
        }
    }
}
