// Light with no surface of its own: flames, the trail behind a blade, and the marks on the ground
// that say where the player may go. Shape picks which: 0 trail, 1 flame, 2 mark, 3 soft disc, 4 all the
// fires of a place in one mesh, where the tangent of a corner holds width, height, phase and strength.
Shader "Fenrir/Stage/Glow"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.5, 0.2, 1)
        _Strength ("Strength", Float) = 1
        _Shape ("Shape", Float) = 0
        _Phase ("Phase", Float) = 0
        _Near ("A trail is gone this close to the eye, in metres", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+5" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "StageCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half  _Strength;
                half  _Shape;
                float _Phase;
                float _Near;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; float4 shape : TANGENT; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : TEXCOORD1; float3 positionWS : TEXCOORD2; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                if (_Shape > 0.5 && _Shape < 1.5)
                {
                    // Flames always turn to the eye, but only about the upright.
                    float3 centre = TransformObjectToWorld(float3(0, v.positionOS.y, 0));
                    float2 away = normalize(centre.xz - _WorldSpaceCameraPos.xz);
                    float width = length(TransformObjectToWorldDir(float3(1, 0, 0), false));
                    p = centre + float3(away.y, 0, -away.x) * v.positionOS.x * width;
                }
                o.color = v.color;
                if (_Shape > 3.5)
                {
                    float2 off = normalize(p.xz - _WorldSpaceCameraPos.xz);
                    p += float3(off.y, 0, -off.x) * ((v.uv.x - 0.5) * v.shape.x);
                    p.y += (v.shape.w < 0.0 ? v.uv.y - 0.5 : v.uv.y) * v.shape.y;
                    o.color = half4(v.shape.z, v.shape.w, 0, 0);
                }
                o.positionCS = TransformWorldToHClip(p);
                o.positionWS = p;
                o.uv = v.uv;
                return o;
            }

            half Flame(float2 uv, float phase)
            {
                float2 q = float2(uv.x * 0.32 + phase, uv.y * 0.26 - _StageTime * 0.55 + phase * 3.0);
                half n = SAMPLE_TEXTURE2D(_StageSurface, sampler_StageSurface, q).r;
                half m = SAMPLE_TEXTURE2D(_StageSurface, sampler_StageSurface, q * 2.3 + 0.2 - float2(0, _StageTime * 0.3)).r;
                half shape = n * 0.6 + m * 0.4;
                half across = abs(uv.x * 2.0 - 1.0 + (shape - 0.5) * 0.9 * uv.y);
                half body = saturate(1.0 - across * lerp(1.15, 3.4, uv.y));
                return saturate(body * 1.7 + (shape - 0.62) * 1.7 * (0.4 + uv.y) - uv.y * 0.55) * saturate(uv.y * 9.0) * saturate((1.0 - uv.y) * 2.5);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                if (_Shape < 0.5)
                {
                    // Bright along the leading edge, torn towards the tail.
                    half torn = SAMPLE_TEXTURE2D(_StageSurface, sampler_StageSurface, i.uv * float2(0.7, 0.35)).r;
                    half tail = i.uv.x;
                    half out1 = i.uv.y * i.uv.y;
                    half clear = saturate((distance(i.positionWS, _WorldSpaceCameraPos) - _Near) * 1.1);
                    half a = clear * i.color.a * tail * tail * tail * out1 * out1 * saturate(torn * 2.6 - 0.75 + tail * 0.45);
                    half tip = saturate((i.uv.y - 0.90) * 10.0) * tail * tail * i.color.a * clear;
                    half3 c = _Color.rgb * _Strength * (a * 0.75 + tip);
                    return half4(c, a * 0.15);
                }
                if (_Shape > 3.5)
                {
                    float3 way;
                    half hidden = StageFogAmount(i.positionWS, way);
                    if (i.color.g < 0.0)
                    {
                        // Smoke over a pocket, lit from below.
                        half2 m = i.uv * 2.0 - 1.0;
                        half ball = saturate(1.0 - dot(m, m));
                        half puff = SAMPLE_TEXTURE2D(_StageSurface, sampler_StageSurface, i.uv * float2(0.5, 0.35) + float2(i.color.r, i.color.r * 0.7 - _StageTime * 0.03)).r;
                        half a = ball * ball * saturate(puff * 1.7 - 0.25) * lerp(1.0, 0.35, i.uv.y) * -i.color.g;
                        return half4(_Color.rgb * half3(1.0, 0.72, 0.62) * a * _StageFlicker.y * (1.0 - 0.6 * hidden), a * 0.25);
                    }
                    half flame = Flame(i.uv, i.color.r);
                    half3 lit = lerp(_Color.rgb * half3(0.9, 0.30, 0.12), half3(1.0, 0.62, 0.22), saturate(flame * 1.35 - 0.45 - i.uv.y * 0.3));
                    // Haze takes less from what shines by itself.
                    half left = 1.0 - 0.62 * hidden;
                    return half4(lit * flame * _Strength * i.color.g * _StageFlicker.z * left, flame * 0.4 * left);
                }
                if (_Shape < 1.5)
                {
                    half f = Flame(i.uv, _Phase);
                    half3 c = lerp(_Color.rgb * half3(0.9, 0.30, 0.12), half3(1.0, 0.62, 0.22), saturate(f * 1.35 - 0.45 - i.uv.y * 0.3));
                    float3 dir;
                    half fog = StageFogAmount(i.positionWS, dir);
                    return half4(c * f * _Strength * _StageFlicker.z * (1.0 - fog), f * 0.4 * (1.0 - fog));
                }
                float2 q = i.uv * 2.0 - 1.0;
                half r = length(q);
                if (_Shape < 2.5)
                {
                    half beat = frac(_StageTime * 0.42 + _Phase);
                    half ring = saturate(1.0 - abs(r - 0.62) * 13.0);
                    half wave = saturate(1.0 - abs(r - lerp(0.62, 1.0, beat)) * 10.0) * (1.0 - beat) * 0.6;
                    half heart = saturate(1.0 - r * 3.6);
                    half pool = saturate(1.0 - r) * 0.22;
                    half torn = SAMPLE_TEXTURE2D(_StageSurface, sampler_StageSurface, q * 0.23 + _Phase).r;
                    half v = (ring * lerp(0.35, 1.25, torn) + wave + heart * heart * 0.9 + pool);
                    return half4(_Color.rgb * v * _Strength, 0);
                }
                half soft = saturate(1.0 - r);
                return half4(_Color.rgb * soft * soft * _Strength, 0);
            }
            ENDHLSL
        }
    }
}
