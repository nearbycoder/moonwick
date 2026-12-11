Shader "MW/Glow"
{
    // Soft additive halo for flames, embers and beacons. Brighter toward the centre of a sphere, with a flicker.
    // _Near > 0 dims it to a quarter as the camera comes within that many metres, so a halo meant to read from afar
    // doesn't blow out the screen when you stand beside it.
    Properties { [HDR] _Color("Color", Color) = (2,1.2,.5,1) _Power("Falloff", Float) = 2 _Flicker("Flicker", Float) = .15 _Near("Dim within (m)", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One One ZWrite Off Cull Back
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment F
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Color; float _Power, _Flicker, _Near;
            CBUFFER_END
            struct A { float3 p : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID }; struct Vy { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; };
            Vy V(A v) { Vy o; UNITY_SETUP_INSTANCE_ID(v); o.ws = TransformObjectToWorld(v.p); o.n = TransformObjectToWorldNormal(v.n); o.cs = TransformWorldToHClip(o.ws); return o; }
            half4 F(Vy i) : SV_Target
            {
                half f = pow(saturate(dot(normalize(i.n), GetWorldSpaceNormalizeViewDir(i.ws))), _Power);
                float t = _Time.y * 9 + i.ws.x * 3 + i.ws.z * 2;
                half fl = 1 + (sin(t) * .5 + sin(t * 2.3 + 1) * .3 + sin(t * 5.1) * .2) * _Flicker;
                half near = _Near > 0 ? lerp(.25, 1, smoothstep(_Near * .3, _Near, distance(i.ws, _WorldSpaceCameraPos))) : 1;
                return half4(_Color.rgb * f * fl * near, 0);
            }
            ENDHLSL
        }
    }
}
