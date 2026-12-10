Shader "MW/Vortex"
{
    // The Updraft's wall: an open cylinder of spiralling cloud far out round the spire, seen from inside. Vista.cs builds up
    // to three of them; Sky.cs sets _Tint (the haze colour, for the thin parts) and _Rim (the horizon colour, for the streaks).
    Properties
    {
        [NoScaleOffset] _Noise("Tiling fbm (R, G)", 2D) = "gray" {}
        _Tint("Haze", Color) = (.7,.75,.8,1) _Rim("Streaks", Color) = (.9,.92,.95,1)
        _Radius("Radius (m)", Float) = 420 _Speed("Wind speed (m/s)", Float) = 16 _Seed("Seed", Float) = 0 _Alpha("Opacity", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent-40" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment F
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Tint, _Rim; float _Radius, _Speed, _Seed, _Alpha;
            CBUFFER_END
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            float _MW_CloudY;
            struct A { float3 p : POSITION; float2 uv : TEXCOORD0; };
            struct Vy { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float a : TEXCOORD1; };
            Vy V(A v) { Vy o; o.ws = TransformObjectToWorld(v.p); o.cs = TransformWorldToHClip(o.ws); o.a = v.uv.x; return o; }
            half4 F(Vy i) : SV_Target
            {
                float t = _Time.y, h = i.ws.y;
                // it rises out of the cloud sea (or the real sea, below it) and opens to space at the top; most of the wall
                // you can see below the cloud floor is fully faded, so skip the noise there (the branch is coherent in big
                // screen areas)
                float floorY = max(_MW_CloudY, 0);
                half fade = smoothstep(floorY, floorY + 60, h) * (1 - smoothstep(1350, 1600, h));
                if (fade <= 0) return 0;
                // a goes once round the wall (0..1, from the mesh so there is no seam in its derivatives). The streaks flow
                // along themselves at the wind speed: u = angle + t * speed / radius, in turns.
                float turn = t * _Speed / (6.2831853 * _Radius);
                // v climbs the wall, sheared by exactly one tile per turn so the streaks spiral (about 470 m per turn, like
                // height * .002 + angle * .15) and still wrap seamlessly; it also drifts up, because the Updraft lifts
                float v = h * .0021 - t * .004 + i.a;
                float x1 = (i.a - turn) * 2 + _Seed;
                half n1 = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, float2(x1, v * 2)).r;
                half n2 = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, float2((i.a - turn * 1.6) * 3 - _Seed, v * 4 + .37)).g;
                half streak = saturate(smoothstep(.35, .7, n1) * .85 + smoothstep(.5, .85, n2) * .4 - .1);
                // relief: where the cloud thins going up the wall is a streak's top, which faces the sky and catches light
                half above = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, float2(x1, (v + .018) * 2)).r;
                half relief = saturate(.5 + (n1 - above) * 5);

                // lit by the sun: the wall faces the axis, so the far side of the whirlwind catches the light. The thin haze
                // between streaks is the shaded fog colour; the streaks are the horizon colour, lit on top.
                Light l = GetMainLight();
                float3 n = normalize(float3(-i.ws.x, 0, -i.ws.z));
                half lit = saturate(dot(n, l.direction) * .5 + .5);
                half3 sun = l.color / max(1, max(l.color.r, max(l.color.g, l.color.b)));
                half3 haze = _Tint.rgb * (.55 + .2 * lit);
                half3 body = _Rim.rgb * (1 + .25 * lit) * lerp(.7, 1.25, relief) + sun * lit * .12;
                half3 c = lerp(haze, body, streak);
                // a silver edge on the streaks between you and the sun
                float3 look = -GetWorldSpaceNormalizeViewDir(i.ws);
                c += sun * pow(saturate(dot(look, l.direction)), 8) * streak * .35;

                half alpha = lerp(.25, .55, streak) * _Alpha;
                alpha *= fade;
                // thinner at eye level, so the near spire reads against plain sky; it shows in full above and below
                alpha *= lerp(.7, 1, smoothstep(40, 300, abs(h - _WorldSpaceCameraPos.y)));
                return half4(c, alpha);
            }
            ENDHLSL
        }
    }
}
