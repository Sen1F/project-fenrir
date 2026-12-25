// Sparks adrift in the air. Every one is flown by this shader from its own four random numbers, so
// hundreds of them cost the game nothing but one draw.
Shader "Fenrir/Stage/Ember"
{
    Properties
    {
        _Box ("Volume in metres", Vector) = (16, 7, 16, 0)
        _Size ("Size", Float) = 0.02
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "StageCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Box;
                float  _Size;
            CBUFFER_END

            struct Attributes { float4 seed : TANGENT; float2 corner : TEXCOORD0; float3 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 corner : TEXCOORD0; half3 color : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float4 s = v.seed;
                float speed = lerp(0.25, 1.1, s.w);
                float3 drift = float3(0.55, 1.0, -0.35) * speed * _StageTime;
                // The volume travels with the camera and wraps, so there is always the same number in view.
                float3 cell = s.xyz + drift / _Box.xyz;
                float3 local = (frac(cell - _WorldSpaceCameraPos / _Box.xyz) - 0.5) * _Box.xyz;
                float3 p = _WorldSpaceCameraPos + local;
                p.x += sin(_StageTime * (0.7 + s.x * 1.3) + s.y * 40.0) * 0.35;
                p.z += cos(_StageTime * (0.6 + s.z * 1.1) + s.x * 40.0) * 0.30;

                float3 view = TransformWorldToView(p);
                float size = _Size * lerp(0.35, 1.0, s.x * s.x);
                float2 lean = float2(0.45, 0.9);
                float2 off = v.corner.x * float2(lean.y, -lean.x) * size + v.corner.y * lean * size * lerp(1.0, 2.4, speed);
                view.xy += off;
                o.positionCS = TransformWViewToHClip(view);
                o.corner = v.corner;

                float3 edge = 1.0 - abs(local / _Box.xyz * 2.0);
                half fade = saturate(min(edge.x, min(edge.y, edge.z)) * 4.0) * saturate((-view.z - 0.7) * 0.8);
                half twinkle = 0.55 + 0.45 * sin(_StageTime * lerp(2.0, 9.0, s.y) + s.z * 60.0);
                o.color = _StageEmberColor.rgb * fade * twinkle * lerp(0.4, 1.5, s.y);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half r = saturate(1.0 - dot(i.corner, i.corner));
                return half4(i.color * r * r, 0);
            }
            ENDHLSL
        }
    }
}
