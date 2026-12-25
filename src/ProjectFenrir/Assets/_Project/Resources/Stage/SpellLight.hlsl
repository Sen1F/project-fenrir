#ifndef FENRIR_SPELL_LIGHT
#define FENRIR_SPELL_LIGHT

// The light of the player's casts, for any surface of the stage. Colours are black when nothing burns.
#define SPELL_LIGHTS 4
float4 _SpellLightAt[SPELL_LIGHTS];         // xyz where, w one over the square of its range
half4  _SpellLightColour[SPELL_LIGHTS];

half3 SpellLight(float3 positionWS, half3 normalWS)
{
    half3 light = 0;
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
