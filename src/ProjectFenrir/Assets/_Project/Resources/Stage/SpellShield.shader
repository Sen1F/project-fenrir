// A round shield of an element, seen from behind by the one who carries it: a burning rim, a second ring
// turning against it, and between them only threads of fire, so that the enemy is read through it.
// Blows tear pieces out of it. The mesh is a shallow dome; its uv runs from -1 to 1 across the disc.
Shader "Fenrir/Stage/SpellShield"
{
    Properties
    {
        [HDR] _EdgeColour ("Edge", Color) = (0.55, 0.05, 0.01, 1)
        [HDR] _BodyColour ("Body", Color) = (1.9, 0.52, 0.08, 1)
        [HDR] _CoreColour ("Heart", Color) = (2.6, 1.75, 0.75, 1)
        _Seed ("Which one", Float) = 0
        _Grow ("How far it has spread from the hand", Range(0, 1)) = 1
        _Fade ("How far gone it is", Range(0, 1)) = 0
        _Torn ("How much has been torn out of it", Range(0, 1)) = 0
        _Hot ("0 embers, 1 fire, 2 white", Range(0, 2)) = 1
        _Hit ("Last blow: where, seconds ago, weight", Vector) = (0, 0, 10, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+12" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "SpellCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4  _EdgeColour;
                half4  _BodyColour;
                half4  _CoreColour;
                float4 _Hit;
                float  _Seed;
                half   _Grow;
                half   _Fade;
                half   _Torn;
                half   _Hot;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            // One fixed level: where the turn jumps from 1 to 0 the card would pick the smallest, and draw a seam.
            half2 Noise(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_SpellNoise, sampler_SpellNoise, uv, 1).rg; }
            half Thread(half n) { half r = 1.0 - abs(n * 2.0 - 1.0); r *= r; return r * r * r; }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 q = i.uv;
                half r = length(q);
                float turn = atan2(q.y, q.x) * 0.159155;
                half cold = saturate(1.0 - _Hot), white = saturate(_Hot - 1.0);
                float t = _StageTime;

                // Whole repeats round the ring close it without a seam. The threads wind outwards.
                float wind = turn + r * 0.22;
                half2 a = Noise(float2(turn * 2.0 + t * 0.07 + _Seed, r * 0.42 - t * 0.38));
                half2 b = Noise(float2(turn * 5.0 - t * 0.11, r * 0.90 - t * 0.75 + _Seed) + a * 0.05);
                half2 c = Noise(float2(wind * 4.0 + _Seed, r * 0.24 - t * 0.55) + a * 0.04);
                half n = a.r * 0.55 + b.g * 0.45 - 0.5;

                // What blows have torn away: bites out of the rim that reach inwards.
                half bite = saturate((Noise(float2(turn * 2.0 + _Seed * 3.0, 0.37 + _Seed)).g - 0.62 + _Torn * 0.42) * 4.0) * saturate(_Torn * 4.0);
                half ragged = bite * saturate(r * 1.7 - 0.35);

                // The rim wavers and is never equally strong all the way round.
                half at = 0.74 * _Grow;
                half off = r - at - (a.g - 0.5) * 0.10 - (b.r - 0.5) * 0.05;
                half strong = saturate(0.35 + a.r * 1.05);
                // Flames rise: the rim licks further at the top than below.
                half reach = lerp(8.0, 3.4, saturate(q.y * 0.6 + 0.45)) * lerp(1.0, 1.5, white) * lerp(1.0, 1.5, cold);
                half rim = off < 0.0 ? saturate(1.0 + off * lerp(12.0, 26.0, cold)) : saturate(1.0 - off * reach);
                half v = rim * lerp(0.62, 0.95, strong) + n * lerp(2.3, 1.2, white) * saturate(0.40 + off * 5.0) - lerp(0.26, 0.36, cold) - ragged * 1.1 - _Fade * 1.5;
                v *= saturate((1.0 - r) * 8.0);
                half cut = smoothstep(0.0, 0.24, v);
                half heat = saturate(v * 0.92) + Thread(c.r) * 0.40 * cut * (1.0 - cold);

                // The second ring, thinner, and the boss over the fist.
                half ring = saturate(1.0 - abs(r - at * 0.52 - n * 0.09) * 17.0) * (0.35 + b.r * 0.8);
                half boss = saturate(1.0 - r * 5.0 / max(0.2, _Grow));

                // Between them it is nearly clear.
                half within = saturate(-off * 7.0);
                half threads = Thread(c.g) * (0.20 + 0.55 * smoothstep(0.30, 1.0, r / max(at, 0.05))) + Thread(b.r) * 0.10;
                half web = saturate(1.0 - SAMPLE_TEXTURE2D(_StageSurface, sampler_StageSurface, q * 0.36 + _Seed).g * 9.0);

                half far = distance(q, _Hit.xy);
                half wave = saturate(1.0 - abs(far - _Hit.z * 5.0) * 5.5) * saturate(1.0 - _Hit.z * 2.6) * _Hit.w;
                half scar = saturate(1.0 - far * 2.0) * saturate(1.0 - _Hit.z * 1.8) * _Hit.w;
                half woken = threads + wave * (0.35 + web) + scar * (0.25 + web) + web * white * 0.55;
                half inner = (woken + ring * 0.42) * within * (1.0 - ragged) + boss * 0.42 * (0.5 + b.g);
                inner *= saturate(1.0 - _Fade * 1.6) * lerp(1.0, 0.55, cold);

                half strength = lerp(lerp(1.0, 0.20, cold), 1.9, white);
                half3 colour = SpellRamp(_EdgeColour.rgb, _BodyColour.rgb, _CoreColour.rgb, heat * strength) * cut * lerp(1.0, 0.75, cold);
                colour += SpellRamp(_EdgeColour.rgb, _BodyColour.rgb, _CoreColour.rgb, saturate(inner) * strength * 0.75) * saturate(inner) * 0.85;
                half cover = cut * 0.45 + saturate(inner) * 0.16 + within * 0.07 * (1.0 - _Fade);
                return half4(colour, cover);
            }
            ENDHLSL
        }
    }
}
