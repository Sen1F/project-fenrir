// The small pieces of a cast, all in one mesh: 0 a tongue of flame, 1 a spark, 2 smoke, 3 a soft glow.
// Each is cut out of moving noise, with a crisp edge that eats into it as it ages, so a flame dies
// by coming apart and not by turning see-through.
Shader "Fenrir/Stage/SpellSwarm"
{
    Properties
    {
        [HDR] _EdgeColour ("Edge", Color) = (0.55, 0.05, 0.01, 1)
        [HDR] _BodyColour ("Body", Color) = (1.9, 0.52, 0.08, 1)
        [HDR] _CoreColour ("Heart", Color) = (2.6, 1.75, 0.75, 1)
        _SmokeColour ("Smoke", Color) = (0.035, 0.028, 0.028, 1)
        _Cover ("How much it hides what is behind", Range(0, 1)) = 0.42
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+20" }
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
                half4 _SmokeColour;
                half  _Cover;
            CBUFFER_END

            struct Attributes { float3 positionWS : POSITION; float4 shape : TEXCOORD0; float4 look : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 shape : TEXCOORD0; nointerpolation half4 look : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformWorldToHClip(v.positionWS);
                o.shape = v.shape;
                o.look = v.look;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 c = i.shape.xy;
                float seed = i.shape.z;
                half age = i.shape.w, kind = i.look.x, heat = i.look.y, near = i.look.z;

                if (kind < 0.5)
                {
                    half y = c.y * 0.5 + 0.5;
                    float2 q = float2(c.x * 0.17 + seed * 7.3, y * 0.13 * i.look.w + seed * 3.1 - _StageTime * 0.62);
                    half2 a = SAMPLE_TEXTURE2D(_SpellNoise, sampler_SpellNoise, q).rg;
                    half2 b = SAMPLE_TEXTURE2D(_SpellNoise, sampler_SpellNoise, q * 2.3 - float2(0, _StageTime * 0.45) + a * 0.10).rg;
                    half n = a.r * 0.6 + b.g * 0.4 - 0.5;
                    // Round at the root, drawn out to a point that sways. Soft all over: one tongue is only a
                    // dull red wisp, and where several lie over each other they make the heart of the fire.
                    half wide = 0.92 * sqrt(saturate(y * 4.5)) * pow(saturate(1.02 - y), 0.75);
                    half x = c.x + ((a.g - 0.5) * 1.7 + (b.r - 0.5) * 0.8) * y;
                    half across = x / max(wide, 0.03);
                    half body = 1.0 - across * across;
                    half eaten = smoothstep(0.10, 1.0, age) * 1.05;
                    half v = body * 0.80 + n * 2.0 * (0.25 + y) - y * 0.22 - eaten;
                    half cut = smoothstep(0.0, 0.42, v) * smoothstep(0.0, 0.14, age) * near * saturate((1.0 - abs(c.x)) * 5.0);
                    half hot = saturate(v * (1.05 - y * 0.65)) * heat * (1.0 - age * 0.55);
                    half3 colour = SpellRamp(_EdgeColour.rgb, _BodyColour.rgb, _CoreColour.rgb, hot);
                    return half4(colour * cut * 0.62, cut * _Cover * (1.0 - age * 0.7));
                }
                if (kind < 1.5)
                {
                    half r = saturate(1.0 - dot(c, c));
                    half left = 1.0 - age;
                    half3 colour = SpellRamp(_EdgeColour.rgb, _BodyColour.rgb, _CoreColour.rgb, heat * left * 1.4);
                    return half4(colour * r * r * near * saturate(left * 3.0) * 1.4, 0);
                }
                half soft = saturate(1.0 - dot(c, c));
                if (kind < 2.5)
                {
                    half n = SAMPLE_TEXTURE2D(_SpellNoise, sampler_SpellNoise, c * 0.21 + seed * 5.0 - float2(0, _StageTime * 0.06)).r;
                    half v = saturate(soft * 1.5 + (n - 0.5) * 2.2 - 0.35 - age * 0.75);
                    half a = v * near * heat * 0.55 * smoothstep(0.0, 0.18, age);
                    half3 lit = _SmokeColour.rgb + _EdgeColour.rgb * 0.16 * (1.0 - age);
                    return half4(lit * a, a);
                }
                half out1 = soft * soft * (1.0 - age) * (1.0 - age) * smoothstep(0.0, 0.2, age + 0.1) * near;
                return half4(_BodyColour.rgb * out1 * heat * 0.5, 0);
            }
            ENDHLSL
        }
    }
}
