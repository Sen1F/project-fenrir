// A wolf's head made of fire, from the side, its jaws open. Its outline is a pair of distance fields, one
// for the skull and one for the lower jaw, which turns on its hinge. Bright along every edge, thin within,
// and torn into flame towards the neck.
Shader "Fenrir/Stage/SpellJaws"
{
    Properties
    {
        [HDR] _EdgeColour ("Edge", Color) = (0.55, 0.05, 0.01, 1)
        [HDR] _BodyColour ("Body", Color) = (1.9, 0.52, 0.08, 1)
        [HDR] _CoreColour ("Heart", Color) = (2.6, 1.75, 0.75, 1)
        _Open ("How far the jaw has dropped, radians", Float) = 0
        _Fade ("How far gone it is", Range(0, 1)) = 0
        _White ("How white it burns", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+14" }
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
                half4 _EdgeColour;
                half4 _BodyColour;
                half4 _CoreColour;
                float _Open;
                half  _Fade;
                half  _White;
            CBUFFER_END

            TEXTURE2D(_WolfHead); SAMPLER(sampler_WolfHead);     // r skull, g lower jaw, b lines: distance to their edge, a half on it

            // As in WolfDrawing.
            #define FROM  float2(-1.0, -0.75)
            #define SPAN  float2(1.8, 1.6)
            #define HINGE float2(-0.12, -0.08)

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 at : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.at = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float t = _StageTime;
                float2 p = i.at;
                half back = saturate(0.15 - p.x);      // 0 at the face, about 1 where the mane ends
                half2 a = SAMPLE_TEXTURE2D(_SpellNoise, sampler_SpellNoise, p * float2(0.35, 0.8) + float2(t * 1.3, 0)).rg;
                half2 b = SAMPLE_TEXTURE2D(_SpellNoise, sampler_SpellNoise, p * float2(0.9, 2.1) + float2(t * 2.2, 0.4) + a * 0.1).rg;
                half n = a.r * 0.6 + b.g * 0.4 - 0.5;
                // Its own flames drag the outline back.
                p.x += n * 0.22 * back;
                half2 head = SAMPLE_TEXTURE2D(_WolfHead, sampler_WolfHead, (p - FROM) / SPAN).rb - 0.5;
                float s, c; sincos(_Open, s, c);
                float2 d = p - HINGE;
                float2 l = HINGE + float2(d.x * c - d.y * s, d.x * s + d.y * c);
                half jaw = SAMPLE_TEXTURE2D(_WolfHead, sampler_WolfHead, (l - FROM) / SPAN).g - 0.5;

                half in0 = max(head.r, jaw) + n * (0.05 + 0.55 * back) - back * back * 0.16 - _Fade * (0.35 + 0.4 * b.r);
                half cut = smoothstep(0.0, 0.035, in0);
                half rim = saturate(1.0 - min(abs(head.r) + saturate(-head.r) * 4.0, abs(jaw) + saturate(-jaw) * 4.0) * 7.5);
                half lines0 = smoothstep(-0.02, 0.03, head.g);
                half flow = b.r * b.r;
                half heat = rim * 0.95 + lines0 * 0.9 + 0.14 + 0.42 * flow + _White * 0.25;
                half3 colour = SpellRamp(_EdgeColour.rgb, _BodyColour.rgb, _CoreColour.rgb, heat);
                colour = lerp(colour, half3(3.4, 3.0, 2.4), saturate(rim * rim * 0.35 + lines0 * 0.3 + _White * rim * 0.6));
                half strong = (0.35 + 0.65 * saturate(rim + lines0 + flow * 0.8)) * (1.0 - _Fade * 0.6);
                return half4(colour * strong, 0.42 * strong) * cut;
            }
            ENDHLSL
        }
    }
}
