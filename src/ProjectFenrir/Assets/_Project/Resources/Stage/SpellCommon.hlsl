#ifndef FENRIR_SPELL_COMMON
#define FENRIR_SPELL_COMMON

#include "StageCommon.hlsl"

TEXTURE2D(_SpellNoise);  SAMPLER(sampler_SpellNoise);   // two soft noises that tile, 0..1 around a half

// What burns, from its cold edge to its bright heart.
half3 SpellRamp(half3 edge, half3 body, half3 core, half heat)
{
    half3 c = lerp(edge, body, saturate(heat * 2.2));
    return lerp(c, core, saturate(heat * 1.8 - 0.9));
}
#endif
