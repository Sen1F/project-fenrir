// The large single shapes of a cast. Shape picks which: 0 an orb with a crust that drifts over its hot
// heart, 1 a crescent thrown by a sweep of the hand, 2 a ward, 3 a stream, 4 a ring running over the ground,
// 5 three claws that rake past.
Shader "Fenrir/Stage/SpellBody"
{
    Properties
    {
        _Shape ("Shape", Float) = 0
        [HDR] _EdgeColour ("Edge", Color) = (0.55, 0.05, 0.01, 1)
        [HDR] _BodyColour ("Body", Color) = (1.9, 0.52, 0.08, 1)
        [HDR] _CoreColour ("Heart", Color) = (2.6, 1.75, 0.75, 1)
        _Crust ("Crust", Color) = (0.022, 0.014, 0.014, 1)
        _Seed ("Seed", Float) = 0
        _Grow ("How far it has come out", Range(0, 1)) = 1
        _Fade ("How far it has come apart", Range(0, 1)) = 0
        _Power ("Power", Range(0, 2)) = 1
        _From ("Stream from, width there", Vector) = (0, 0, 0, 0.02)
        _Point ("A stream that is a spear; the end of a cut the hand still holds", Range(-1, 1)) = 0
        _To ("Stream to, width there", Vector) = (0, 0, 1, 0.1)
        _Hit ("Struck at xy, age, weight", Vector) = (0, 0, 10, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+15" }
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
                half4  _Crust;
                float4 _From;
                float4 _To;
                half   _Point;
                float4 _Hit;
                half   _Shape;
                float  _Seed;
                half   _Grow;
                half   _Fade;
                half   _Power;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 way : TEXCOORD1; float3 positionWS : TEXCOORD2; };

            half2 Noise(float2 uv) { return SAMPLE_TEXTURE2D(_SpellNoise, sampler_SpellNoise, uv).rg; }
            half2 NoiseAt(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_SpellNoise, sampler_SpellNoise, uv, 0).rg; }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.uv = v.uv;
                o.way = v.positionOS.xyz;
                float3 p = v.positionOS.xyz;
                if (_Shape < 0.5)
                {
                    float3 d = normalize(p);
                    half bulge = NoiseAt(d.xy * 0.30 + _Seed + _StageTime * float2(0.13, -0.21)).r + NoiseAt(d.zy * 0.34 - _Seed + _StageTime * float2(-0.17, 0.11)).g - 1.0;
                    p = d * (0.5 + bulge * 0.22);
                    p = TransformObjectToWorld(p);
                }
                else if (_Shape < 1.5)
                {
                    // x: the way it was swept; y: the way its flames trail; z: the way it flies.
                    float a = (v.uv.x * 2.0 - 1.0) * 1.15;
                    half lick = NoiseAt(float2(v.uv.x * 0.8 + _Seed, _StageTime * 0.7)).r;
                    float tall = (0.35 + 0.75 * cos(a)) * (0.70 + 0.6 * lick);
                    p = float3(sin(a) * 1.1, (cos(a) - 1.0) * -0.16 + v.uv.y * tall * 0.44, (cos(a) - 1.0) * 0.75 - v.uv.y * tall * 0.30);
                    p = TransformObjectToWorld(p);
                }
                else if (_Shape > 2.5 && _Shape < 3.5)
                {
                    float3 along = _To.xyz - _From.xyz;
                    float x = v.uv.x;
                    p = _From.xyz + along * x;
                    float3 side = normalize(cross(along, _WorldSpaceCameraPos - p));
                    half2 sway = NoiseAt(float2(x * 0.45 - _StageTime * 0.9, _Seed)) - 0.5;
                    float3 up = normalize(cross(side, along));
                    p += (side * sway.x + up * sway.y) * (0.34 * x * (1.0 - x * 0.5) * (1.0 - 0.93 * _Point));
                    p += side * v.uv.y * lerp(_From.w, _To.w, pow(saturate(x), 0.75)) * lerp(1.0, pow(saturate((1.0 - x) * 2.2), 0.7), _Point);
                }
                else if (_Shape > 4.5)
                {
                    // Bent like talons, the middle one ahead, closing towards their points.
                    float x = v.uv.x, k = p.y;
                    float thick = 0.062 * sqrt(saturate(x * 2.2)) * pow(saturate(1.0 - x), 0.55) * (1.0 - 0.18 * abs(k));
                    p = float3((x - 0.5) * (1.0 - 0.14 * abs(k)) - 0.07 * abs(k), k * 0.20 * (1.0 - 0.42 * x * x) + 0.20 * sin(x * 2.6) - 0.12 + v.uv.y * thick, 0.16 * sin(x * 3.14159));
                    p = TransformObjectToWorld(p);
                }
                else p = TransformObjectToWorld(p);
                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                return o;
            }

            half4 Orb(Varyings i)
            {
                float3 d = normalize(i.way);
                float2 roll = _StageTime * float2(0.10, -0.16);
                half side = smoothstep(0.35, 0.65, abs(d.x) / (abs(d.x) + abs(d.z) + 1e-3));
                float2 uvA = d.xy * 0.42 + _Seed + roll, uvB = d.zy * 0.42 - _Seed + roll;
                half2 warp = Noise(uvA * 1.7) - 0.5;
                half crack = lerp(SAMPLE_TEXTURE2D(_StageSurface, sampler_StageSurface, uvA + warp * 0.14).g,
                                  SAMPLE_TEXTURE2D(_StageSurface, sampler_StageSurface, uvB + warp * 0.14).g, side);
                half3 toEye = normalize(_WorldSpaceCameraPos - i.positionWS);
                half3 n = normalize(TransformObjectToWorldDir(d));
                half facing = saturate(dot(n, toEye));
                half n0 = lerp(Noise(uvA * 0.9).g, Noise(uvB * 0.9).g, side);
                half melt = saturate(1.0 - crack * lerp(2.2, 0.75, saturate(_Power * 0.6 + (n0 - 0.5))));
                half heat = melt * melt * 1.1 + pow(1.0 - facing, 2.0) * 0.55;
                half3 colour = lerp(_Crust.rgb, SpellRamp(_EdgeColour.rgb, _BodyColour.rgb, _CoreColour.rgb, heat), saturate(heat * 2.6));
                half v = facing * 1.6 + (n0 - 0.5) * 1.4 - _Fade * 2.4;
                half cut = smoothstep(0.0, 0.22, v);
                return half4(colour * cut, cut);
            }

            half4 Crescent(Varyings i)
            {
                half2 a = Noise(float2(i.uv.x * 0.62 + _Seed, i.uv.y * 0.22 - _StageTime * 0.9));
                half2 b = Noise(float2(i.uv.x * 1.55 - _Seed, i.uv.y * 0.50 - _StageTime * 1.5) + a * 0.12);
                half n = a.r * 0.55 + b.g * 0.45 - 0.5;
                half painted = smoothstep(0.0, 0.10, _Grow * 1.12 - i.uv.x);
                half ends = saturate(sin(i.uv.x * 3.14159) * 1.6);
                ends = lerp(ends, saturate((_Point > 0.0 ? i.uv.x : 1.0 - i.uv.x) * 2.4), abs(_Point));     // full up to the hand
                half v = (1.0 - i.uv.y) * 0.92 * ends + n * 1.9 * (0.22 + i.uv.y) - i.uv.y * 0.36 - (1.0 - ends) * 0.5 - _Fade * 1.3;
                half cut = smoothstep(0.0, 0.26, v) * painted;
                half lead = saturate(1.0 - i.uv.y * 9.0) * ends;
                half heat = saturate(v * 0.72) * (1.0 - _Fade * 0.5) + lead * 0.55;
                half3 colour = SpellRamp(_EdgeColour.rgb, _BodyColour.rgb, _CoreColour.rgb, heat * _Power);
                return half4(colour * cut * 0.8, cut * 0.50);
            }

            half4 Ward(Varyings i)
            {
                float2 q = i.uv * 2.0 - 1.0;
                half r = length(q);
                half turn = atan2(q.y, q.x) * 0.159155;
                // Whole repeats round the ring, so it closes without a seam.
                half2 a = Noise(float2(turn * 2.0 + _Seed, r * 0.30 - _StageTime * 0.26));
                half2 b = Noise(float2(turn * 5.0 - _StageTime * 0.10, r * 0.75 - _StageTime * 0.50) + a * 0.06);
                half n = a.r * 0.55 + b.g * 0.45 - 0.5;
                half at = lerp(0.35, 0.78, _Grow);
                half beyond = r - at;
                half licks = saturate(1.0 - beyond * 6.0) * step(0.0, beyond);
                half band = beyond < 0.0 ? saturate(1.0 + beyond * 16.0) : licks;
                half v = band * 0.80 + n * 1.7 * saturate(0.35 + beyond * 4.0) - 0.26 - _Fade * 1.2 - saturate(beyond) * 1.2;
                v *= saturate((1.0 - r) * 7.0);
                half cut = smoothstep(0.0, 0.10, v);
                half heat = saturate(v * 1.25);

                // Inside there is almost nothing: a web of embers that only wakes where it is struck.
                half web = SAMPLE_TEXTURE2D(_StageSurface, sampler_StageSurface, q * 0.30 + _Seed).g;
                half line0 = saturate(1.0 - web * 9.0);
                half inside = saturate(-beyond * 9.0);
                half far = distance(q, _Hit.xy);
                half wave = saturate(1.0 - abs(far - _Hit.z * 4.2) * 5.0) * saturate(1.0 - _Hit.z * 2.4) * _Hit.w;
                half scar = saturate(1.0 - far * 1.7) * saturate(1.0 - _Hit.z * 1.5) * _Hit.w;
                half woken = (0.05 + 0.13 * smoothstep(0.35, 0.95, r / at) + wave * 1.1 + scar * 1.2) * inside * (1.0 - _Fade);
                half3 colour = SpellRamp(_EdgeColour.rgb, _BodyColour.rgb, _CoreColour.rgb, heat * _Power) * cut;
                colour += _BodyColour.rgb * line0 * woken * _Power + _EdgeColour.rgb * (wave * 0.35 + 0.02) * inside * (1.0 - _Fade);
                return half4(colour, cut * 0.65);
            }

            half4 Jet(Varyings i)
            {
                half x = i.uv.x, y = i.uv.y;
                float len = distance(_From.xyz, _To.xyz);
                half2 a = Noise(float2(x * len * 0.30 - _StageTime * 1.7 + _Seed, y * 0.13 + _Seed));
                half2 b = Noise(float2(x * len * 0.75 - _StageTime * 3.1, y * 0.30 - _Seed) + a * 0.15);
                half n = a.r * 0.5 + b.g * 0.5 - 0.5;
                half body = 1.0 - abs(y + (a.g - 0.5) * 1.1 * x);
                half v = body * 0.95 + n * 1.9 * (0.25 + x) - x * 0.30 - 0.12 - _Fade * 1.3;
                v += _Point * (0.42 - 0.20 * abs(y) - smoothstep(0.70, 1.0, x) * (0.35 + 1.5 * abs(y)));
                v = min(v, (_Grow - x) * 9.0);
                half cut = smoothstep(0.0, 0.12, v) * saturate(x * 24.0);
                half heat = saturate(v * 1.3) * lerp(1.15, 0.72, x);
                half3 colour = SpellRamp(_EdgeColour.rgb, _BodyColour.rgb, _CoreColour.rgb, heat * _Power);
                return half4(colour * cut, cut * 0.55);
            }

            half4 GroundRing(Varyings i)
            {
                float2 q = i.uv * 2.0 - 1.0;
                half r = length(q);
                half turn = atan2(q.y, q.x) * 0.159155;
                half n = Noise(float2(turn * 4.0 + _Seed, r * 0.6 - _StageTime * 0.4)).r - 0.5;
                half beyond = r - _Grow * 0.88 + n * 0.10;
                half v = saturate(1.0 - abs(beyond) * lerp(9.0, 16.0, _Grow)) - _Fade;
                half crack = saturate(1.0 - SAMPLE_TEXTURE2D(_StageSurface, sampler_StageSurface, i.positionWS.xz * 0.55).g * 6.0);
                half behind = saturate(-beyond * 3.0) * crack * (1.0 - _Fade) * saturate(1.0 - r);
                half3 colour = SpellRamp(_EdgeColour.rgb, _BodyColour.rgb, _CoreColour.rgb, v * 0.8) * saturate(v) + _BodyColour.rgb * behind * 0.9;
                return half4(colour * _Power, saturate(v) * 0.4);
            }

            half4 Claws(Varyings i)
            {
                half x = i.uv.x, y = i.uv.y;
                half2 a = Noise(float2(x * 0.55 - _StageTime * 1.3 + _Seed, y * 0.12 + i.positionWS.y * 0.8));
                half2 b = Noise(float2(x * 1.5 - _StageTime * 2.2, y * 0.26 - _Seed) + a * 0.12);
                half n = a.r * 0.5 + b.g * 0.5 - 0.5;
                half head = _Grow * 1.5, behind = head - x;
                half v = (1.0 - y * y) * 0.95 + n * 1.5 - 0.20 - saturate(behind - 0.45) * 1.6 - _Fade * 1.4;
                half cut = smoothstep(0.0, 0.18, v) * smoothstep(0.0, 0.05, behind);
                half heat = saturate(v * 0.75) + saturate(1.0 - behind * 2.6) * 0.40;
                half3 colour = SpellRamp(_EdgeColour.rgb, _BodyColour.rgb, _CoreColour.rgb, heat * _Power);
                return half4(colour * cut, cut * 0.55);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                if (_Shape < 0.5) return Orb(i);
                if (_Shape < 1.5) return Crescent(i);
                if (_Shape < 2.5) return Ward(i);
                if (_Shape < 3.5) return Jet(i);
                if (_Shape < 4.5) return GroundRing(i);
                return Claws(i);
            }
            ENDHLSL
        }
    }
}
