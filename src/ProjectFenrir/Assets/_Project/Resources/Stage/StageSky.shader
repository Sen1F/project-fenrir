// A night sky: cold cloud over the haze of the horizon. Drawn on a dome round the camera, behind everything.
Shader "Fenrir/Stage/Sky"
{
    Properties
    {
        _Top ("Overhead", Color) = (0.048, 0.072, 0.118, 1)
        _Dark ("Cloud", Color) = (0.032, 0.042, 0.062, 1)
        _Lit ("Cloud with the light behind it", Color) = (0.160, 0.225, 0.335, 1)
        _Haze ("Horizon, against the haze", Float) = 1.35
        _HazeHeight ("Horizon falloff", Float) = 5.0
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
                half4 _Dark;
                half4 _Lit;
                half  _Haze;
                half  _HazeHeight;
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
                half up = max(d.y, 0.0);

                float2 uv = d.xz / (up + 0.22) * 0.16;
                half slow = SAMPLE_TEXTURE2D(_StageSurface, sampler_StageSurface, uv + _StageTime * float2(0.0025, -0.004)).r;
                half fast = SAMPLE_TEXTURE2D(_StageSurface, sampler_StageSurface, uv * 2.1 + _StageTime * float2(-0.006, -0.009) + slow * 0.12).r;
                half cloud = smoothstep(0.36, 0.62, slow * 0.62 + fast * 0.38);

                // The light stands high behind the enemy and comes through where the cloud is thin.
                half towards = saturate(dot(d, _StageSunDir.xyz));
                half thin = saturate((fast - slow) * 2.6 + 0.5);
                half3 sky = lerp(_Top.rgb, _Lit.rgb, towards * towards * 0.45);
                half3 lid = lerp(_Dark.rgb, _Lit.rgb, thin * (0.25 + 0.75 * towards * towards));
                half3 color = lerp(sky, lid, cloud * 0.9);
                // Everything far off ends in the same haze as the hills do.
                color = lerp(color, StageFogColor(d) * _Haze * lerp(0.85, 1.12, thin), exp(-up * _HazeHeight));
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
