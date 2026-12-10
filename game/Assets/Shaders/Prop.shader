Shader "MW/Prop"
{
    Properties
    {
        [MainColor] _Color("Color", Color) = (1,1,1,1)
        _Metallic("Metallic", Range(0,1)) = 0
        _Smooth("Smoothness", Range(0,1)) = .5
        [HDR] _Emission("Emission", Color) = (0,0,0,0)
        [NoScaleOffset] _Bump("Detail Normal", 2D) = "bump" {}
        _BumpAmt("Normal Strength", Float) = .5
        _Tile("Detail Tiling (1/m)", Float) = 1
        _Grunge("Grunge", Range(0,1)) = .35
        _Wear("Edge Wear", Range(0,1)) = .4
        _WearColor("Wear Color", Color) = (1,1,1,1)
        _Vary("Per-part Variation", Range(0,1)) = .1
        _Local("Object-space detail", Range(0,1)) = 0
        _Flash("Flash", Range(0,1)) = 0
        _Fade("Camera Fade", Range(0,1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half4 _Color, _Emission, _WearColor; float _Metallic, _Smooth, _BumpAmt, _Tile, _Grunge, _Wear, _Vary, _Local, _Flash, _Cull, _Fade;
        CBUFFER_END
        struct A { float4 pos : POSITION; float3 n : NORMAL; float4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
        // Screen-door fade for junk between Wick and the camera (CameraRig): a 4x4 ordered pattern drops pixels as _Fade
        // rises, so there's nothing to sort. Only the _MW_FADE copy of a material the rig swaps in carries the discard,
        // so the normal opaque props keep early-z and tile GPUs' hidden-surface removal.
        static const float MWBayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
        void MWDither(float4 cs)
        {
            #if defined(_MW_FADE)
            uint2 q = (uint2)cs.xy & 3u; clip((MWBayer[q.y * 4 + q.x] + .5) / 16 - _Fade);
            #endif
        }
        ENDHLSL
        Pass
        {
            Name "ForwardLit" Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex V
            #pragma fragment F
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE   // one cascade (Low, Phone) or several
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_local_fragment _ _MW_FADE
            #include "MWLighting.hlsl"
            TEXTURE2D(_Bump); SAMPLER(sampler_Bump); TEXTURE2D(_MW_Grunge); SAMPLER(sampler_MW_Grunge);
            struct Vy { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float4 c : COLOR; float3 lp : TEXCOORD2; float3 ln : TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID };
            Vy V(A v)
            {
                Vy o; UNITY_SETUP_INSTANCE_ID(v); UNITY_TRANSFER_INSTANCE_ID(v, o); o.ws = TransformObjectToWorld(v.pos.xyz); o.n = TransformObjectToWorldNormal(v.n); o.c = v.c;
                float3 s = float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21), length(UNITY_MATRIX_M._m02_m12_m22)); o.lp = v.pos.xyz * s; o.ln = v.n; o.cs = TransformWorldToHClip(o.ws); return o;
            }
            half4 F(Vy i, bool ff : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i); MWDither(i.cs);
                half3 n = normalize(i.n) * (ff ? 1 : -1); bool loc = _Local > .5; float3 p = (loc ? i.lp : i.ws) * _Tile; half3 tn = loc ? normalize(i.ln) : n;
                // triplanar, but a projection that barely shows is skipped (most surfaces face one axis), so the
                // gradients are taken once up front and every sample uses them
                half3 w = pow(abs(tn), 5); w = max(w / (w.x + w.y + w.z) - .02, 0); w /= (w.x + w.y + w.z);
                float3 dx = ddx(p), dy = ddy(p);
                half4 g = 0; half3 d = 0; bool bump = _BumpAmt > 0;
                float2 ux = p.zy + i.c.b * 3.7, uy = p.xz + i.c.b * 1.3, uz = p.xy + i.c.b * 2.1;
                UNITY_BRANCH if (w.x > 0)
                {
                    g += SAMPLE_TEXTURE2D_GRAD(_MW_Grunge, sampler_MW_Grunge, p.zy * .31, dx.zy * .31, dy.zy * .31) * w.x;
                    if (bump) { half3 b = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(_Bump, sampler_Bump, ux, dx.zy, dy.zy), _BumpAmt); d += half3(0, b.y, b.x) * w.x; }
                }
                UNITY_BRANCH if (w.y > 0)
                {
                    g += SAMPLE_TEXTURE2D_GRAD(_MW_Grunge, sampler_MW_Grunge, p.xz * .31, dx.xz * .31, dy.xz * .31) * w.y;
                    if (bump) { half3 b = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(_Bump, sampler_Bump, uy, dx.xz, dy.xz), _BumpAmt); d += half3(b.x, 0, b.y) * w.y; }
                }
                UNITY_BRANCH if (w.z > 0)
                {
                    g += SAMPLE_TEXTURE2D_GRAD(_MW_Grunge, sampler_MW_Grunge, p.xy * .31, dx.xy * .31, dy.xy * .31) * w.z;
                    if (bump) { half3 b = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(_Bump, sampler_Bump, uz, dx.xy, dy.xy), _BumpAmt); d += half3(b.x, b.y, 0) * w.z; }
                }
                if (bump) { if (loc) d = TransformObjectToWorldDir(d, false); n = normalize(n + d); }
                half vao = i.c.r, wear = saturate(i.c.g * 1.4 - .08) * _Wear;
                half3 c = _Color.rgb * (1 + (i.c.b - .5) * _Vary * 2) * lerp(1, lerp(.62, 1.22, g.r) * lerp(.92, 1.06, g.g), _Grunge) * lerp(1, g.a, _Grunge * .7);
                half wm = saturate(wear * smoothstep(.25, .75, g.r * .6 + g.g * .5 + wear * .25)); c = lerp(c, _WearColor.rgb, wm * .75);
                half sm = saturate(_Smooth * lerp(1, lerp(.72, 1.12, g.g) * (1 - g.b * .35), _Grunge)); half3 gi = MWAmbient(i.ws, n);
                half ao = vao; gi *= .55 + .45 * ao;
                half4 o = MWShade(i.ws, i.cs, n, c, saturate(_Metallic), sm, ao, _Emission.rgb, gi);
                o.rgb = lerp(o.rgb, half3(1, 1, 1), _Flash); return o;
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" } ZWrite On ZTest LEqual ColorMask 0 Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex V
            #pragma fragment F
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            float4 V(A v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v); float3 p = TransformObjectToWorld(v.pos.xyz), n = TransformObjectToWorldNormal(v.n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l = normalize(_LightPosition - p);
                #else
                float3 l = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p, n, l)));
            }
            half4 F() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ColorMask R Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex V
            #pragma fragment F
            #pragma multi_compile_instancing
            #pragma multi_compile_local_fragment _ _MW_FADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            float4 V(A v) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(v); return TransformObjectToHClip(v.pos.xyz); }
            half4 F(float4 c : SV_POSITION) : SV_Target { MWDither(c); return c.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormals" } Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex V
            #pragma fragment F
            #pragma multi_compile_instancing
            #pragma multi_compile_local_fragment _ _MW_FADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            struct Vy { float4 cs : SV_POSITION; float3 n : TEXCOORD0; };
            Vy V(A v) { Vy o; UNITY_SETUP_INSTANCE_ID(v); o.n = TransformObjectToWorldNormal(v.n); o.cs = TransformObjectToHClip(v.pos.xyz); return o; }
            half4 F(Vy i) : SV_Target { MWDither(i.cs); return half4(NormalizeNormalPerPixel(i.n), 0); }
            ENDHLSL
        }
        Pass
        {
            Name "MotionVectors" Tags { "LightMode"="MotionVectors" } ColorMask RG Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex V
            #pragma fragment F
            #pragma multi_compile_instancing
            #pragma multi_compile_local_fragment _ _MW_FADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            struct M { float3 pos : POSITION; float3 old : TEXCOORD4; UNITY_VERTEX_INPUT_INSTANCE_ID }; struct Vy { float4 cs : SV_POSITION; float4 now : TEXCOORD0; float4 was : TEXCOORD1; };
            Vy V(M v)
            {
                Vy o; UNITY_SETUP_INSTANCE_ID(v); o.cs = TransformObjectToHClip(v.pos); o.now = mul(_NonJitteredViewProjMatrix, mul(UNITY_MATRIX_M, float4(v.pos, 1)));
                o.was = mul(_PrevViewProjMatrix, mul(UNITY_PREV_MATRIX_M, float4(unity_MotionVectorsParams.x == 1 ? v.old : v.pos, 1))); return o;
            }
            half4 F(Vy i) : SV_Target
            {
                MWDither(i.cs); if (unity_MotionVectorsParams.y == 0) return 0; float2 d = i.now.xy / i.now.w - i.was.xy / i.was.w;
                #if UNITY_UV_STARTS_AT_TOP
                d.y = -d.y;
                #endif
                return half4(d * .5, 0, 0);
            }
            ENDHLSL
        }
    }
}
