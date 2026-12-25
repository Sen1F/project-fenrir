// The burning horizon under a lid of smoke. Drawn on a dome round the camera, behind everything.
Shader "Fenrir/Stage/Sky"
{
    Properties
    {
        _Top ("Overhead", Color) = (0.030, 0.036, 0.055, 1)
        _Smoke ("Smoke", Color) = (0.016, 0.015, 0.020, 1)
        _Band ("Horizon", Color) = (0.95, 0.36, 0.11, 1)
        _Core ("Heart of the fire", Color) = (1, 0.7, 0.3, 1)
        _BandHeight ("Horizon falloff", Float) = 7.5
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Background" "Queue" = "Geometry+400" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "StageCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Top;
                half4 _Smoke;
                half4 _Band;
                half4 _Core;
                half  _BandHeight;
            CBUFFER_END

            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.dir = positionOS.xyz;
                o.positionCS = TransformWorldToHClip(positionOS.xyz * 50.0 + _WorldSpaceCameraPos);
                #if UNITY_REVERSED_Z
                    o.positionCS.z = 1e-6 * o.positionCS.w;
                #else
                    o.positionCS.z = o.positionCS.w * 0.999999;
                #endif
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float2 sun = normalize(_StageSunDir.xz);
                half towards = saturate(dot(normalize(d.xz + 1e-4), sun));
                half up = max(d.y, 0.0);

                float2 uv = d.xz / (up + 0.22) * 0.16;
                half slow = SAMPLE_TEXTURE2D(_StageSurface, sampler_StageSurface, uv + _StageTime * float2(0.0025, -0.004)).r;
                half fast = SAMPLE_TEXTURE2D(_StageSurface, sampler_StageSurface, uv * 2.1 + _StageTime * float2(-0.006, -0.009) + slow * 0.12).r;
                half smoke = smoothstep(0.34, 0.60, slow * 0.6 + fast * 0.4);

                half band = exp(-up * _BandHeight) * (0.10 + 0.90 * pow(towards, 3.0));
                half core = exp(-up * _BandHeight * 2.6) * pow(towards, 22.0);
                half3 color = lerp(_Top.rgb, _Smoke.rgb, smoke);
                // The fire lights the smoke from below, brightest where the smoke is thin.
                // Thick smoke hides the fire but takes its colour on the underside.
                half lit = saturate((fast - slow) * 3.0 + 0.5);
                // Further up, the fire's colour is lost in dust.
                half3 dust = dot(_Band.rgb, half3(0.3, 0.5, 0.2)) * half3(1.12, 0.92, 0.88);
                color += lerp(_Band.rgb, dust, saturate(up * 3.4)) * band * lerp(1.1, 0.16 + 0.42 * lit, smoke);
                color += _Core.rgb * core * lerp(1.1, 0.5, smoke) * (0.94 + 0.06 * _StageFlicker.y);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
