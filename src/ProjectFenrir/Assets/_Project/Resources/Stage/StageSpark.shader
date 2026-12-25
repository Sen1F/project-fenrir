// One burst of sparks where steel meets steel. The mesh holds only random numbers; the flight is
// worked out here from the burst's age, so a hit-stop freezes it with everything else.
Shader "Fenrir/Stage/Spark"
{
    Properties
    {
        _Age ("Age in seconds", Float) = 10
        _Life ("Life in seconds", Float) = 0.6
        _Speed ("Speed", Float) = 5
        _Aim ("Main direction", Vector) = (0, 1, 0, 0.5)
        _Size ("Size", Float) = 0.012
        _Color ("Colour", Color) = (1, 0.6, 0.25, 1)
        _Ground ("Ground height", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+10" }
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
                float4 _Aim;
                half4  _Color;
                float  _Age;
                float  _Life;
                float  _Speed;
                float  _Size;
                float  _Ground;
            CBUFFER_END

            struct Attributes { float4 seed : TANGENT; float2 corner : TEXCOORD0; float3 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 corner : TEXCOORD0; half3 color : TEXCOORD1; };

            float3 Flight(float3 start, float3 velocity, float age)
            {
                float drag = 2.6;
                float3 p = start + velocity * (1.0 - exp(-drag * age)) / drag;
                p.y -= 2.6 * age * age;
                p.y = max(p.y, _Ground + 0.01);
                return p;
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float4 s = v.seed;
                float angle = s.x * 6.2831853;
                float up = s.y * 2.0 - 1.0;
                float3 any = float3(cos(angle) * sqrt(1.0 - up * up), up, sin(angle) * sqrt(1.0 - up * up));
                float3 velocity = normalize(any * _Aim.w + _Aim.xyz) * _Speed * lerp(0.25, 1.25, s.z * s.z);
                float life = _Life * lerp(0.35, 1.0, s.w);
                float age = _Age;
                float3 start = TransformObjectToWorld(float3(0, 0, 0));

                float3 head = TransformWorldToView(Flight(start, velocity, age));
                float3 tail = TransformWorldToView(Flight(start, velocity, max(age - 0.028, 0.0)));
                float2 along = head.xy - tail.xy;
                float len = max(length(along), 1e-4);
                along /= len;
                float left = saturate(1.0 - age / life);
                // Never thinner than a pixel or so, never fatter near the eye than far off.
                float size = _Size * lerp(0.35, 1.0, s.y * s.y) * sqrt(left) * clamp(-head.z * 0.45, 0.25, 1.4);
                float3 view = v.corner.y > 0 ? head : tail;
                view.xy += along * v.corner.y * size + float2(along.y, -along.x) * v.corner.x * size;
                o.positionCS = left > 0 ? TransformWViewToHClip(view) : float4(0, 0, 0, 1);
                o.corner = v.corner;
                o.color = lerp(_Color.rgb * half3(1.0, 0.45, 0.18), _Color.rgb, left) * left * (0.6 + 1.9 * left);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half r = saturate(1.0 - i.corner.x * i.corner.x);
                half taper = saturate(i.corner.y * 0.5 + 0.5);
                return half4(i.color * r * taper, 0);
            }
            ENDHLSL
        }
    }
}
