Shader "MW/Particle"
{
    // _Cell >= 0 picks one cell of Fx's 4x4 atlas (dot, smoke, streak, star, ring, leaf, confetti, moth, snow, rain).
    Properties { _Tex("Tex", 2D) = "white" {} _Add("Additive", Range(0,1)) = 0 _Boost("Boost", Float) = 1 _Soft("Soft fade", Float) = 0 _Near("Fade closer than", Float) = 0 _Cell("Atlas cell", Float) = -1 [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha ZWrite Off Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex V
            #pragma fragment F
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_Tex); SAMPLER(sampler_Tex); float _Add, _Boost, _Soft, _Near, _Cell; float _MW_NoDepth;
            struct A { float3 p : POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; }; struct Vy { float4 cs : SV_POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; float d : TEXCOORD1; };
            Vy V(A v)
            {
                Vy o; float3 w = TransformObjectToWorld(v.p); o.cs = TransformWorldToHClip(w); o.c = v.c; o.d = -TransformWorldToView(w).z;
                // a cell of the atlas, inset a texel so mips don't bleed in from the neighbours
                o.uv = _Cell < 0 ? v.uv : (float2(fmod(_Cell, 4), floor(_Cell / 4)) + lerp(.03, .97, saturate(v.uv))) * .25;
                return o;
            }
            half4 F(Vy i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_Tex, sampler_Tex, i.uv); half a = t.a * i.c.a; if (_Near > 0) a *= smoothstep(_Near * .4, _Near, i.d); if (_Soft > 0 && _MW_NoDepth < .5) { float z = LinearEyeDepth(SampleSceneDepth(i.cs.xy / _ScaledScreenParams.xy), _ZBufferParams); a *= saturate((z - i.d) * _Soft); }
                return half4(t.rgb * i.c.rgb * _Boost * a, a * (1 - _Add));
            }
            ENDHLSL
        }
    }
}
