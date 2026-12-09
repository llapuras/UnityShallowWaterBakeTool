// Adapted from UnityRefractionURP, Copyright (c) 2022 jiaozi158. MIT, see ThirdPartyNotices.md.
#ifndef RIVER_REFRACTION_INCLUDED
#define RIVER_REFRACTION_INCLUDED
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Refraction.hlsl"
void RefractionModelBox_float(half3 viewDir, float3 position, half3 normal, half ior, half Thickness, out half rayDistance, out float3 rayPositionWS, out half3 rayDirWS)
{
    RefractionModelResult refractedRay = RefractionModelBox(viewDir, position, normal, ior, Thickness);

    rayDistance = refractedRay.dist;
    rayPositionWS = refractedRay.positionWS;
    rayDirWS = refractedRay.rayWS;
}
void EdgeOfScreenFade_float(float2 screenUV, half fadeRcpLength, out half fadeFactor)
{
    float2 coordCS = screenUV * 2 - 1;
    float2 t = Remap10(abs(coordCS.xy), fadeRcpLength, fadeRcpLength);
    fadeFactor = Smoothstep01(t.x) * Smoothstep01(t.y);
}
#endif
