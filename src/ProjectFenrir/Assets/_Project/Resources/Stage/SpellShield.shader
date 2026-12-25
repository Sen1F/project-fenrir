// A round shield of an element, seen from behind by the one who carries it: broken plates of molten
// glass in three depths, lying over each other like scales and turning against each other, with a wolf
// burnt into them and a torn crown of flame round them. One mesh, one draw: every plate is moved here.
// Lengths are in radii of the shield; z points at the enemy.
Shader "Fenrir/Stage/SpellShield"
{
    Properties
    {
        [HDR] _EdgeColour ("Edge", Color) = (0.55, 0.05, 0.01, 1)
        [HDR] _BodyColour ("Body", Color) = (1.9, 0.52, 0.08, 1)
        [HDR] _CoreColour ("Heart", Color) = (2.6, 1.75, 0.75, 1)
        _Seed ("Which one", Float) = 0
        _Grow ("How far it has spread from the fist", Range(0, 1)) = 1
        _Gone ("How far it has been drawn back into the fist", Range(0, 1)) = 0
        _Broken ("Seconds since it broke, below 0 while whole", Float) = -1
        _Torn ("How much blows have torn out of it", Range(0, 1)) = 0
        _Hot ("0 embers, 1 fire, 2 white", Range(0, 2)) = 1
        _Hit ("Last blow: where, seconds ago, weight", Vector) = (0, 0, 10, 0)
        _Perfect ("Seconds since the last perfect block", Float) = 10
        _Fist ("Where the fist is", Vector) = (0.5, -0.4, 0, 0)
        _Trail ("What the flames lag behind by", Vector) = (0, 0, 0, 0)
        _Ground ("Height of the ground", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _Over ("Plates hide what lies under them", Float) = 6
        [Enum(UnityEngine.Rendering.StencilOp)] _Marks ("and say so", Float) = 2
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
            // The plates come nearest first, and each keeps the ones below from showing through it.
            Stencil { Ref 64 ReadMask 64 WriteMask 64 Comp [_Over] Pass [_Marks] }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "SpellCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4  _EdgeColour;
                half4  _BodyColour;
                half4  _CoreColour;
                float4 _Hit;
                float4 _Fist;
                float4 _Trail;
                float  _Seed;
                float  _Broken;
                float  _Perfect;
                float  _Ground;
                half   _Grow;
                half   _Gone;
                half   _Torn;
                half   _Hot;
            CBUFFER_END

            TEXTURE2D(_WolfFace); SAMPLER(sampler_WolfFace);     // r strokes, g eyes: distance to their edge, a half on it

            #define FIRST_CROWN 2.5
            #define DOME 0.30
            #define HOLDS 0.07            // it goes dark and stands a moment before it falls
            #define FACE_AT float2(0.0, 0.10)
            #define FACE_SIZE 0.86

            struct Attributes
            {
                float3 at    : POSITION;      // plates: corner off the middle, along the ring and outwards. Crown: turn, height
                float4 plate : TEXCOORD0;     // turn, distance from the middle, depth (3 and 4: crown), a number of its own
                float2 shape : TEXCOORD1;     // 0 in the middle of a plate to 1 at its edge, and a number for each corner
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 disc  : TEXCOORD0;     // xy where on the shield, z struck, w depth
                float4 shape : TEXCOORD1;     // as above, z the plate's number, w sheen
                half3  wave  : TEXCOORD2;     // the ripple; how far it is born; -1 at a plate's root to 1 at its tip
            };

            half2 Noise(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_SpellNoise, sampler_SpellNoise, uv, 1).rg; }
            half  Thread(half n) { half r = 1.0 - abs(n * 2.0 - 1.0); r *= r; return r * r * r; }
            float Hash(float a) { return frac(sin(a * 127.1 + 11.7) * 4375.85); }
            float3 Turned(float3 v, float3 axis, float by)
            {
                float s, c; sincos(by, s, c);
                return v * c + cross(axis, v) * s + axis * (dot(axis, v) * (1.0 - c));
            }

            Varyings Crown(Attributes v)
            {
                Varyings o;
                float s, c; sincos(v.at.x * 6.28318, s, c);
                float y = v.at.y, back = v.plate.z - 3.0;
                float cold = saturate(1.0 - _Hot);
                float3 out0 = float3(c, s, 0);
                // Flames rise: long on top, hardly there below, and those at the sides bend up.
                float tall = lerp(0.22, 0.58, saturate(s * 0.55 + 0.5)) * (1.0 + 0.30 * sin(v.at.x * 43.98 + _StageTime * 5.3 + back * 2.0) * sin(v.at.x * 25.13 - _StageTime * 3.7));
                tall *= (1.0 - 0.55 * cold) * _Grow;
                float3 way = normalize(out0 * lerp(1.0, 0.45, y) + float3(0, 0.15 + 0.75 * y, 0));
                float3 at = out0 * (0.80 * lerp(0.4, 1.0, _Grow)) + way * (tall * y) + _Trail.xyz * (y * y);
                at.xy = lerp(at.xy, _Fist.xy, _Gone);
                at.z += DOME * 0.26 + (back * 2.0 - 1.0) * 0.09;
                o.positionCS = TransformObjectToHClip(at);
                o.disc  = float4(at.xy, 0, v.plate.z);
                o.shape = float4(v.at.x, y, back, 0);
                o.wave  = half3(0, saturate((_Grow * 1.5 - frac(v.at.x - atan2(_Fist.y, _Fist.x) * 0.159155)) * 4.0) * (1.0 - _Gone) * (_Broken < 0.0 ? 1.0 : saturate(1.0 - _Broken * 14.0)), 0);
                return o;
            }

            Varyings Vert(Attributes v)
            {
                if (v.plate.z > FIRST_CROWN) return Crown(v);
                Varyings o;
                float own = v.plate.w, depth = v.plate.z, cold = saturate(1.0 - _Hot);
                float fist = atan2(_Fist.y, _Fist.x);

                // Born one after another in a spiral out of the fist, and called back the same way.
                float order = 0.55 * frac((v.plate.x - fist) * 0.159155) + 0.45 * v.plate.y;
                float born = saturate((_Grow * 1.55 - order) / 0.55);
                born = 1.0 - (1.0 - born) * (1.0 - born);
                born *= 1.0 - smoothstep(0.0, 1.0, saturate(_Gone * 1.6 - (1.0 - order) * 0.6));

                float a = v.plate.x + _StageTime * (depth < 0.5 ? 0.13 : depth < 1.5 ? -0.17 : 0.10) - (1.0 - born) * 2.4;
                float s, c; sincos(a, s, c);
                float2 flat0 = lerp(_Fist.xy, float2(c, s) * v.plate.y, born);
                float3 mid = float3(flat0, DOME * (1.0 - v.plate.y * v.plate.y) + 0.05 * sin(own * 40.0));

                float far = distance(flat0, _Hit.xy), ago = _Hit.z;
                float struck = saturate(1.25 - far * 1.7) * _Hit.w;
                float wave = saturate(1.0 - abs(far - ago * 4.5) * 2.6) * saturate(1.0 - ago * 2.2) * _Hit.w;
                float woken = saturate(1.0 - abs(v.plate.y - _Perfect * 6.0) * 1.8) * saturate(1.0 - _Perfect * 3.0);

                float3 along = float3(-s, c, 0), outwards = normalize(float3(c, s, -2.0 * DOME * v.plate.y));
                // Each lies with one side over the next.
                along    = Turned(along, outwards, 0.24 + 0.16 * (own - 0.5));
                outwards = Turned(outwards, along, 0.20 * (Hash(own) - 0.5) - woken * 0.5);
                float3 spot = along * v.at.x + outwards * v.at.y, facing = cross(along, outwards);

                // A blow tips those it met about the point it came down on; they swing back.
                float2 off = flat0 - _Hit.xy;
                float3 hinge = normalize(float3(-off.y, off.x, 0) + float3(1e-4, 0, 0));
                float swing = struck * exp(-ago * 5.0) * cos(ago * 13.0);
                spot   = Turned(spot, hinge, swing * 0.95);
                facing = Turned(facing, hinge, swing * 0.95);
                mid.z -= swing * 0.22 + wave * 0.13;
                mid.xy += normalize(off + 1e-4) * (swing * 0.10);

                float size = born * (1.0 - 0.16 * cold) * (1.0 + 0.10 * woken);
                size *= 1.0 - smoothstep(0.0, 0.25, _Torn * 0.62 - Hash(own + 0.37));      // knocked out until it mends
                float sheen = 0.0;

                float3 world;
                if (_Broken < 0.0)
                {
                    world = TransformObjectToWorld(mid + spot * size);
                }
                else
                {
                    // It bursts apart, and every piece falls, slides a little and lies.
                    float t = max(0.0, _Broken - HOLDS);
                    float3 from = TransformObjectToWorld(mid);
                    float3 ahead = TransformObjectToWorldDir(float3(0, 0, 1)), aside = TransformObjectToWorldDir(float3(flat0 + 1e-3, 0));
                    aside.y *= 0.25;      // they fall, and leave the enemy to be seen
                    float thrown = Hash(own + 0.2);
                    float3 speed = aside * (0.4 + 1.2 * Hash(own + 0.1)) + ahead * (0.1 + 5.2 * thrown * thrown) + float3(0, -0.4 + 0.8 * Hash(own + 0.3), 0);
                    float lands = (speed.y + sqrt(speed.y * speed.y + 19.6 * max(0.02, from.y - _Ground - 0.02))) / 9.8;
                    float air = min(t, lands), lies = max(0.0, t - lands);
                    from += speed * air + float3(0, -4.9 * air * air, 0) + float3(speed.x, 0, speed.z) * ((1.0 - exp(-lies * 7.0)) / 9.0);
                    float3 axis = normalize(float3(Hash(own + 0.4) - 0.5, Hash(own + 0.5) - 0.5, Hash(own + 0.6) - 0.5) + 1e-3);
                    float3 piece = TransformObjectToWorldDir(spot * (size * 1.2), false);
                    piece = Turned(piece, axis, air * (5.0 + 9.0 * Hash(own + 0.7)));
                    piece.y *= 1.0 - 0.75 * saturate(lies * 12.0);
                    world = from + piece;
                }
                float3 look = normalize(world - _WorldSpaceCameraPos);
                float3 shine = normalize(TransformObjectToWorldDir(facing + (v.shape.y - 0.5) * 0.5 * along, false));
                sheen = pow(abs(dot(shine, normalize(float3(0.25, 0.75, 0.0) - look))), 14.0);

                o.positionCS = TransformWorldToHClip(world);
                o.disc  = float4(mid.xy + spot.xy, struck, depth);
                o.shape = float4(v.shape.x, v.shape.y, own, sheen);
                o.wave  = half3(wave + woken, born, v.at.y * 4.2);
                return o;
            }

            half4 Flames(Varyings i)
            {
                half cold = saturate(1.0 - _Hot), white = saturate(_Hot - 1.0);
                float t = _StageTime, turn = i.shape.x, y = i.shape.y, side = i.shape.z * 0.37 + _Seed;
                half2 a = Noise(float2(turn * 5.0 + side, y * 0.16 - t * 0.55));
                half2 b = Noise(float2(turn * 13.0 - side, y * 0.30 - t * 1.05) + a * 0.05);
                half2 gap = Noise(float2(turn * 2.0 + side * 3.0 + t * 0.05, 0.31 + side));
                half n = a.r * 0.6 + b.g * 0.4 - 0.5;
                half v = 0.62 - y * 0.75 + n * 3.0 * (0.25 + y) - smoothstep(0.55, 1.0, y) * 1.3 - saturate(gap.r - 0.54 + _Torn * 0.4) * 2.8 - (1.0 - i.wave.y) * 1.4 - cold * 0.25 + white * 0.10;
                half cut = smoothstep(0.0, 0.12, v);
                half heat = saturate(v * 0.95) * lerp(1.0, 0.5, cold) + white * 0.45 + Thread(b.r) * 0.22;
                half3 colour = SpellRamp(_EdgeColour.rgb, _BodyColour.rgb, _CoreColour.rgb, heat);
                return half4(colour * cut * lerp(0.95, 0.5, cold), cut * 0.30);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                if (i.disc.w > FIRST_CROWN) return Flames(i);
                half cold = saturate(1.0 - _Hot), white = saturate(_Hot - 1.0);
                float2 q = i.disc.xy;
                float t = _StageTime, own = i.shape.z;
                half e = i.shape.x, corner = i.shape.y;
                half2 a = Noise(q * 0.45 + own * 7.3 + float2(t * 0.02, -t * 0.05));
                half2 b = Noise(q * 1.1 + own * 3.1 - float2(0, t * 0.16) + a * 0.12);
                half web = saturate(1.0 - SAMPLE_TEXTURE2D(_StageSurface, sampler_StageSurface, q * 0.42 + own * 5.0).g * 8.0);

                half off  = length(q);
                half open = smoothstep(0.10, 0.95, off);         // the middle stays clear
                half away = smoothstep(0.02, 0.06, _Perfect) * (1.0 - smoothstep(0.24, 0.42, _Perfect));     // the wolf has leapt out of it

                // Glass that is molten at its outward tip and cools towards its root, where the next one
                // lies over it. A dark lip parts each from the plate below.
                half lip  = smoothstep(0.93, 0.96, e), inside = 1.0 - smoothstep(0.80, 0.91, e);
                half tip  = smoothstep(-0.7, 1.0, i.wave.z), rank = lerp(0.34, 1.0, smoothstep(0.25, 0.85, off)) * (1.0 - 0.62 * away);
                half thin = lerp(0.045, 0.075, b.r) * lerp(1.0, 0.6, cold) * (1.0 + 1.1 * white);
                half line0 = saturate(1.1 - abs(e - 0.885) / thin) * lerp(0.10, 1.0, tip * tip) * lerp(0.55, 1.15, a.g) * rank;
                half glass = inside * (0.05 + tip * tip * (0.22 + 0.62 * b.r) * (0.55 + 0.45 * e) + 0.12 * corner) * rank;

                // The wolf, burnt in: each plate holds its piece of it a little out of line with the next.
                float2 f = (q - FACE_AT + (float2(Hash(own), Hash(own + 0.5)) - 0.5) * 0.035) / FACE_SIZE;
                half4 face = SAMPLE_TEXTURE2D(_WolfFace, sampler_WolfFace, f * 0.5 + 0.5);
                half burn = face.r - 0.5 + (b.g - 0.5) * 0.05, eye = face.g - 0.5;
                half stroke = smoothstep(-0.012, 0.035, burn) * (1.0 - lip), charred = smoothstep(-0.17, 0.0, burn) * (1.0 - stroke);
                half gaze = smoothstep(-0.01, 0.03, eye) * (1.0 - lip);
                half wakes = exp(-_Perfect * 4.5) * step(0.0, _Perfect);
                half ripple = i.wave.x;
                half struck = i.disc.z, crack = struck * saturate(1.0 - _Hit.z * 0.9);
                half flash = struck * exp(-_Hit.z * 6.0);

                half fine = saturate(1.0 - SAMPLE_TEXTURE2D(_StageSurface, sampler_StageSurface, q * 1.05 + own * 3.0).g * 6.0) * crack;
                glass *= 1.0 - 0.8 * charred;
                half lines0 = stroke * (0.60 + 0.30 * a.r + 0.25 * saturate(burn * 9.0) + 0.45 * ripple) * lerp(1.0, 0.72, cold) * (1.0 - 0.85 * away);
                half heat = line0 * lerp(0.75, 1.25, white) + glass * lerp(1.0, 0.30, cold) + lines0
                          + gaze * (0.85 + 1.6 * wakes)
                          + web * inside * (0.08 + 0.55 * crack + 0.75 * white + 0.35 * ripple) + fine * inside * 0.8
                          + (ripple * 0.28 + i.shape.w * 0.28 + flash * 0.38) * inside;
                half blaze = line0 * white * 0.9 + web * white * inside * 0.45 + (fine * 0.9 + line0) * flash + gaze * wakes;

                half cover = lip * 0.75 + (1.0 - lip) * (inside * lerp(0.16, 0.62, open) * lerp(1.0, 0.5, cold) + charred * 0.42 + line0 * 0.4 + stroke * 0.4);
                half edge = saturate((1.0 - e) / max(1e-4, fwidth(i.shape.x) * 1.3));
                if (_Broken >= 0.0)
                {
                    // Dark at once, only its cracks still red; then it burns away from its cracks on the ground.
                    half out0 = saturate(_Broken * 16.0), eaten = saturate((_Broken - 0.55) / 0.75);
                    half left = b.r * 0.7 + (1.0 - e) * 0.45 - eaten * 1.15;
                    clip(left);
                    half burns = saturate(1.0 - left * 9.0) * saturate(eaten * 8.0);
                    half falls = smoothstep(HOLDS, HOLDS + 0.10, _Broken) * (1.0 - eaten * 0.6);
                    heat  = lerp(heat, line0 * lerp(0.25, 0.85, falls) + web * inside * 0.34 + tip * b.r * b.r * inside * lerp(0.1, 0.5, falls) + burns * 0.9, out0);
                    blaze *= 1.0 - out0;
                    cover = lerp(cover, 0.88, out0);
                }
                half3 colour = SpellRamp(_EdgeColour.rgb, _BodyColour.rgb, _CoreColour.rgb, heat);
                colour = lerp(colour, half3(3.4, 3.0, 2.4), saturate(blaze));
                colour *= saturate(heat * 1.7 + blaze) * (1.0 - lip) * lerp(1.0, 0.72, cold);
                half there = edge * saturate(i.wave.y * 3.0);
                clip(there - 0.3);        // or its rim would hide what is below without covering it
                return half4(colour, cover) * there;
            }
            ENDHLSL
        }
    }
}
