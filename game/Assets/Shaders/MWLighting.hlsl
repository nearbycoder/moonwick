#ifndef MW_LIGHTING_INCLUDED
#define MW_LIGHTING_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
// Set every frame by Sky.cs from the current altitude: hemisphere ambient, distance fog, and the cloud sea height.
half3 _MW_Sky, _MW_Equator, _MW_Ground; float4 _MW_Fog; half4 _MW_FogColor; half4 _MW_CloudColor; float _MW_CloudY;
// Wick's lantern: position (xyz) and radius (w). Moth-glass and the lantern glow read it.
float4 _MW_Lantern; half4 _MW_LanternColor;
// Height fog (x: height under which haze builds, y: density per metre below it, z: distance over which it comes in) and
// how strongly silhouettes catch the sky (day .35, night .8).
float4 _MW_HeightFog; half _MW_Rim;

half3 MWAmbient(float3 p, half3 n)
{
    half up = n.y * .5 + .5;
    return up > .5 ? lerp(_MW_Equator, _MW_Sky, (up - .5) * 2) : lerp(_MW_Ground, _MW_Equator, up * 2);
}
half3 MWFog(half3 c, float3 p)
{
    float d = distance(p, _WorldSpaceCameraPos); float f = 1 - exp(-max(0, d - _MW_Fog.x) * _MW_Fog.y);
    // junk far below you sinks into haze, so the drop reads as deep
    float fh = (1 - exp(-max(0, _MW_HeightFog.x - p.y) * _MW_HeightFog.y)) * saturate(d / max(_MW_HeightFog.z, 1));
    f = 1 - (1 - f) * (1 - fh);
    c = lerp(c, _MW_FogColor.rgb, f * _MW_FogColor.a);
    // things sinking into the cloud sea fade into it
    half under = saturate((_MW_CloudY - p.y) / 30.0);
    return lerp(c, _MW_CloudColor.rgb, under * under * _MW_CloudColor.a);
}
// Bright metal fades toward white the way film does instead of clipping to a flat colour.
half3 MWRollOff(half3 c, half amount)
{
    half peak = max(c.r, max(c.g, c.b));
    half t = saturate((peak - .55) / (peak + 1.4)) * amount;
    c = lerp(c, half3(1, .80, .55) * peak, t);
    return c * lerp(1, 1 / (1 + max(0, peak - .8) * 1.1), amount);
}
half4 MWShade(float3 posWS, float4 posCS, half3 n, half3 albedo, half metallic, half smooth, half ao, half3 emission, half3 gi)
{
    InputData i = (InputData)0; i.positionWS = posWS; i.positionCS = posCS; i.normalWS = normalize(n); i.viewDirectionWS = GetWorldSpaceNormalizeViewDir(posWS);
    i.shadowCoord = TransformWorldToShadowCoord(posWS); i.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(posCS); i.shadowMask = half4(1,1,1,1); i.bakedGI = gi;
    SurfaceData s = (SurfaceData)0; s.albedo = albedo; s.metallic = metallic; s.smoothness = smooth; s.occlusion = ao; s.emission = emission; s.alpha = 1; s.normalTS = half3(0,0,1);
    half4 c = UniversalFragmentPBR(i, s);
    // soft rim from the sky, so silhouettes read against the busy background
    half rim = pow(1 - saturate(dot(i.normalWS, i.viewDirectionWS)), 4) * _MW_Rim;
    c.rgb += _MW_Sky * rim * ao;
    // Wick's lantern adds a warm, cheap, unshadowed glow to everything close to him (the real light only reaches a few metres)
    float3 tl = _MW_Lantern.xyz - posWS; float dl = length(tl); half fall = saturate(1 - dl / max(_MW_Lantern.w, .01)); fall *= fall;
    c.rgb += albedo * _MW_LanternColor.rgb * fall * saturate(dot(i.normalWS, tl / max(dl, 1e-3)) * .6 + .4);
    c.rgb = MWRollOff(c.rgb, metallic);
    c.rgb = MWFog(c.rgb, posWS); return c;
}
#endif
