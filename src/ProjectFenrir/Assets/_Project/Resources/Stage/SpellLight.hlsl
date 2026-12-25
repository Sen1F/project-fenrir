#ifndef FENRIR_SPELL_LIGHT
#define FENRIR_SPELL_LIGHT

// The light of the player's casts, for any surface of the stage. Colours are black when nothing burns.
#define SPELL_LIGHTS 4
float4 _SpellLightAt[SPELL_LIGHTS];         // xyz where, w one over the square of its range
half4  _SpellLightColour[SPELL_LIGHTS];

// Where a cast has burnt a body: a ragged ring that glows on. It is worked out along the line the cast
// flew, so it lies on whatever armour is there.
#define SPELL_SCORCHES 4
float4 _SpellScorchAt[SPELL_SCORCHES];      // xyz where, w its radius, 0 for none
float4 _SpellScorchWay[SPELL_SCORCHES];     // xyz the way the cast flew, w its heat, 1 to 0

half3 SpellScorch(float3 positionWS, half3 normalWS)
{
    half3 glow = 0;
    for (int i = 0; i < SPELL_SCORCHES; i++)
    {
        float3 d = positionWS - _SpellScorchAt[i].xyz;
        float deep = dot(d, _SpellScorchWay[i].xyz);
        float3 off = d - _SpellScorchWay[i].xyz * deep;
        float radius = _SpellScorchAt[i].w;
        if (radius <= 0.0 || abs(deep) > 0.35 || dot(off, off) > radius * radius * 2.0) continue;
        half heat = _SpellScorchWay[i].w;
        half r = length(off) / radius;
        half rough = sin(off.x * 97.0 + off.y * 61.0 + i * 3.1) * sin(off.y * 113.0 - off.x * 43.0 + i) * 0.6 + sin(off.x * 211.0 - off.y * 167.0) * 0.4;
        half edge = saturate(1.0 - abs(r - 0.72 + rough * 0.20) * 4.2);
        half within = saturate(1.0 - r * 1.1 + rough * 0.35) * heat * heat;
        half facing = saturate(0.25 - dot(normalWS, _SpellScorchWay[i].xyz) * 1.2);
        glow += lerp(half3(1.0, 0.06, 0.008), half3(1.0, 0.33, 0.045), heat * heat) * ((edge * edge + within * 0.8) * facing * heat);
    }
    return glow * 22.0;       // it is laid on dark steel like a light, and must still glow
}

half3 SpellLight(float3 positionWS, half3 normalWS)
{
#ifdef SPELL_UNBURNT
    half3 light = 0;
#else
    half3 light = SpellScorch(positionWS, normalWS);
#endif
    for (int i = 0; i < SPELL_LIGHTS; i++)
    {
        float3 to = _SpellLightAt[i].xyz - positionWS;
        float square = dot(to, to);
        half fade = saturate(1.0 - square * _SpellLightAt[i].w);
        // A flame has size: it reaches a little round a corner.
        half facing = saturate(dot(normalWS, to * rsqrt(max(square, 1e-4))) * 0.8 + 0.2);
        light += _SpellLightColour[i].rgb * (facing * fade * fade / (0.25 + square));
    }
    return light;
}
#endif
