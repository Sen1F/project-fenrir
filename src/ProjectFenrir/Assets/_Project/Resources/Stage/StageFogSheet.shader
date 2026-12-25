// A standing sheet of drifting fog. Several, one behind another, give the place its depth.
Shader "Fenrir/Stage/Fog"
{
    Properties
    {
        _Density ("Density", Range(0, 1)) = 0.3
        _Drift ("Drift", Float) = 0.2
        _Warmth ("Warmth", Range(0, 1)) = 0.5
        _Size ("Size in metres", Vector) = (30, 3, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-100" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "StageCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Size;
                half  _Density;
                float _Drift;
                half  _Warmth;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; half near : TEXCOORD2; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                // Thins out as the player walks into it, so it never slaps across the screen.
                float ahead = -TransformWorldToView(o.positionWS).z;
                o.near = saturate((ahead - 1.5) / 4.0);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 metres = i.uv * _Size.xy;
                float2 a = metres * float2(0.045, 0.085) + float2(_StageTime * _Drift * 0.045, _StageTime * 0.004);
                float2 b = metres * float2(0.10, 0.17) - float2(_StageTime * _Drift * 0.03, _StageTime * 0.009) + 0.4;
                half shape = SAMPLE_TEXTURE2D(_StageSurface, sampler_StageSurface, a).r * 0.62
                           + SAMPLE_TEXTURE2D(_StageSurface, sampler_StageSurface, b).r * 0.38;
                half top  = 1.0 - i.uv.y;
                half ends = saturate(i.uv.x * 5.0) * saturate((1.0 - i.uv.x) * 5.0);
                half body = saturate(shape * 1.9 - 0.45 - i.uv.y * 0.55) * top * ends;
                half foot = saturate(i.uv.y * 6.0);

                float3 dir = normalize(i.positionWS - _WorldSpaceCameraPos);
                half3 color = lerp(_StageFogCold.rgb * 1.6, StageFogColor(dir) * 1.15 + _StageFogHot.rgb * 0.12, _Warmth);
                return half4(color, saturate(body * foot * _Density * 1.6) * i.near);
            }
            ENDHLSL
        }
    }
}
