#ifndef FENRIR_STAGE_COMMON
#define FENRIR_STAGE_COMMON

// Shared by every shader of a 3D place. All light is baked into the meshes or worked out from the few
// global values below, so nothing here depends on the pipeline's own lights or shadows.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

TEXTURE2D(_StageSurface);  SAMPLER(sampler_StageSurface);   // r height, g crack distance, ba slope

float4 _StageSunDir;        // xyz towards the brightest part of the night sky, behind the enemy
half4  _StageSunColor;      // its light, the strongest there is
half4  _StageSkyColor;      // cold light from all of the sky
half4  _StageKeyColor;      // faint light from behind the player, for whatever faces them
half4  _StageFireColor;
half4  _StageEmberColor;
half4  _StageFogCold;       // the haze
half4  _StageFogHot;        // and where the ravine opens, with the sky behind it
float4 _StagePockets[2];    // the fires that light the enemy, one to each side: xyz where, w how strongly
float4 _StageFog;           // density, height falloff, base height, most it may hide
float4 _StageFlicker;       // four fires' worth of flicker around 1
float  _StageTime;

half3 StageFogColor(float3 dir)
{
    half towards = saturate(dot(dir, normalize(float3(_StageSunDir.x, 0.06, _StageSunDir.z))));
    half glow = towards * towards;
    glow = glow * glow * glow;
    return lerp(_StageFogCold.rgb, _StageFogHot.rgb, glow);
}

// The place as polished metal shows it, blurred: cold sky above, haze at the horizon, a fire to each side.
half3 StageMirrored(float3 positionWS, half3 way)
{
    half3 seen = _StageSkyColor.rgb * smoothstep(-0.15, 0.85, way.y);
    seen += _StageFogHot.rgb * exp(-way.y * way.y * 9.0) * 1.6;
    for (int i = 0; i < 2; i++)
    {
        half towards = saturate(dot(way, normalize(_StagePockets[i].xyz - positionWS)));
        towards *= towards; towards *= towards;
        seen += _StageFireColor.rgb * towards * towards * _StagePockets[i].w;
    }
    return seen;
}

// Firelight on whoever stands between the pockets.
half3 StagePocketLight(float3 positionWS, half3 n)
{
    half2 facing;
    facing.x = saturate(dot(n, normalize(_StagePockets[0].xyz - positionWS)) * 0.75 + 0.25);
    facing.y = saturate(dot(n, normalize(_StagePockets[1].xyz - positionWS)) * 0.75 + 0.25);
    facing *= facing * half2(_StagePockets[0].w, _StagePockets[1].w);
    return _StageFireColor.rgb * (facing.x + facing.y);
}

// How much fog lies between the eye and a point, thickest near the ground.
half StageFogAmount(float3 positionWS, out float3 dir)
{
    float3 ray = positionWS - _WorldSpaceCameraPos;
    float dist = max(length(ray), 1e-3);
    dir = ray / dist;
    float k = _StageFog.y;
    float rise = ray.y * k;
    float through = abs(rise) > 1e-3 ? (1.0 - exp(-rise)) / rise : 1.0;
    float depth = _StageFog.x * dist * exp(-(_WorldSpaceCameraPos.y - _StageFog.z) * k) * through;
    return min(1.0 - exp(-depth), _StageFog.w);
}

half3 StageApplyFog(half3 color, float3 positionWS)
{
    float3 dir;
    half amount = StageFogAmount(positionWS, dir);
    return lerp(color, StageFogColor(dir), amount);
}

half StageFlickerAt(float3 positionWS)
{
    float4 pick = saturate(1.0 - abs(frac(dot(positionWS.xz, float2(0.071, 0.053))) * 4.0 - float4(0.5, 1.5, 2.5, 3.5)));
    return dot(pick, _StageFlicker) + (1.0 - dot(pick, 1.0)) * _StageFlicker.x;
}

// Light that runs along the cracks: hottest in the middle, breathing slowly.
half3 StageEmbers(half crack, half amount, half height, float3 where, half flicker)
{
    // Most of a crack has gone out; what still burns comes and goes along it.
    amount *= smoothstep(0.30, 0.62, height + amount * 0.18);
    half breath = 0.72 + 0.28 * sin(_StageTime * 1.3 + dot(where, float3(1.1, 1.7, 0.9)));
    half width = 0.045 + 0.13 * amount;
    half core = saturate(1.0 - crack / width);
    core *= core;
    half halo = saturate(1.0 - crack / (width * 5.0)) * 0.07;
    return _StageEmberColor.rgb * (core + halo) * amount * breath * flicker;
}
#endif
