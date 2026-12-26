// A wide, shallow pane of the element, hung in front of an open hand and seen from behind. Only its edge
// burns; the middle is thin glass, and its few veins run in the shape of a wolf's head. What is behind must stay
// readable, so nothing in the middle is bright except for a moment where a blow meets the edge.
// One mesh, one draw. Lengths are in shares of the pane: 1 is its edge; z points at the enemy.
Shader "Fenrir/Stage/SpellShield"
{
    Properties
    {
        [HDR] _EdgeColour ("Edge", Color) = (0.55, 0.05, 0.01, 1)
        [HDR] _BodyColour ("Body", Color) = (1.9, 0.52, 0.08, 1)
        [HDR] _CoreColour ("Heart", Color) = (2.6, 1.75, 0.75, 1)
        _Seed ("Which one", Float) = 0
        _Grow ("How far it has spread from the hand", Range(0, 1)) = 1
        _Gone ("How far it has been drawn back into the hand", Range(0, 1)) = 0
        _Broken ("Seconds since it broke, below 0 while whole", Float) = -1
        _Torn ("How much blows have cracked it", Range(0, 1)) = 0
        _Hot ("0 embers, 1 fire, 2 white", Range(0, 2)) = 1
        _Hit ("Last blow: where, seconds ago, weight", Vector) = (0, 1, 10, 0)
        _Flash ("What is left of the light of a perfect block", Range(0, 1)) = 0
        _Wakes ("How far the last blow has woken the wolf", Range(0, 1)) = 0
        _Palm ("Where the hand is", Vector) = (0, 0, 0, 0)
        _Trail ("What the flames lag behind by", Vector) = (0, 0, 0, 0)
        _Ground ("Height of the ground", Float) = 0
        _Glow ("Brightness", Float) = 0.6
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
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "SpellCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4  _EdgeColour;
                half4  _BodyColour;
                half4  _CoreColour;
                float4 _Hit;
                float4 _Palm;
                float4 _Trail;
                float  _Seed;
                float  _Broken;
                float  _Ground;
                half   _Flash;
                half   _Wakes;
                half   _Grow;
                half   _Gone;
                half   _Torn;
                half   _Hot;
                half   _Glow;
            CBUFFER_END

            TEXTURE2D(_WolfVeins); SAMPLER(sampler_WolfVeins);   // r head, g lower jaw, b eyes: distance to their edge, a half on it

            #define TALL 0.85             // the pane's height against its width: distances on it are round
            #define RIM 0.982
            #define HOLDS 0.07            // it goes dark and stands a moment before it falls
            // As in WolfDrawing.cs; the way is the one its jaw opens, along the tilted head.
            #define WOLF_FROM float2(-1.0, 0.10)
            #define WOLF_SPAN float2(2.0, 1.0)
            #define WOLF_REACH 0.08
            #define WOLF_MIDDLE float2(0.350, 0.460)
            #define JAW_WAY (float2(-0.4067, -0.9135) * 0.079)
            #define DENT 0.13

            struct Attributes
            {
                float3 at   : POSITION;       // where on the pane, z 0; the flames on its edge: which way in turns, height, 1
                float3 cell : TEXCOORD0;      // the middle of its splinter, and a number of its own
                float2 lip  : TEXCOORD1;      // -1 to 1 across the splinter, both ways
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 pane : TEXCOORD0;      // as at, w how much there is of it
                float3 lip  : TEXCOORD1;      // and the splinter's number
            };

            half2 Noise(float2 uv) { return SAMPLE_TEXTURE2D(_SpellNoise, sampler_SpellNoise, uv).rg; }
            float Hash(float a) { return frac(sin(a * 127.1 + 11.7) * 4375.85); }
            float Far(float2 q) { return length((q - _Hit.xy) * float2(1.0, TALL)); }
            float3 Turned(float3 v, float3 axis, float by)
            {
                float s, c; sincos(by, s, c);
                return v * c + cross(axis, v) * s + axis * (dot(axis, v) * (1.0 - c));
            }
            // An ordinary blow bends the edge in where it lands; it rings a little.
            float Bent() { return exp(-_Hit.z * 9.0) * cos(_Hit.z * 20.0) * _Hit.w; }

            float3 OnPane(float2 q)
            {
                float near = exp(-pow(Far(q), 2.0) * 9.0) * Bent();
                float3 at = float3(q * (1.0 - DENT * near), 1.0 - dot(q, q) - near * 0.7);
                float open = 1.0 - (1.0 - _Grow) * (1.0 - _Grow), shut = _Gone * _Gone;
                return lerp(float3(_Palm.xy, 0), at, open * (1.0 - shut));
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.pane = float4(v.at, _Grow * (1.0 - _Gone));
                o.lip  = float3(v.lip, v.cell.z);
                float3 world;
                if (v.at.z > 0.5)
                {
                    // Short over the enemy, long only out at the sides, where nothing has to be read.
                    float s, c; sincos(v.at.x * 6.28318, s, c);
                    float tall = (0.035 + 0.22 * smoothstep(0.70, 1.0, abs(c))) * lerp(0.5, 1.0, saturate(_Hot)), y = v.at.y;
                    float2 q = float2(c, s);
                    world = TransformObjectToWorld(_Broken >= 0.0 ? 0.0 : OnPane(q * RIM) + float3(q * (tall * y * 0.75) + float2(0, tall * y * 0.6), 0) + _Trail.xyz * (y * y));
                }
                else if (_Broken < 0.0)
                {
                    world = TransformObjectToWorld(OnPane(v.at.xy));
                }
                else
                {
                    // It bursts apart, and every piece falls, slides a little and lies.
                    float own = v.cell.z, t = max(0.0, _Broken - HOLDS), thrown = Hash(own + 0.2);
                    float3 from = TransformObjectToWorld(OnPane(v.cell.xy)), piece = TransformObjectToWorld(OnPane(v.at.xy)) - from;
                    float3 ahead = TransformObjectToWorldDir(float3(0, 0, 1)), aside = TransformObjectToWorldDir(float3(v.cell.xy + 1e-3, 0));
                    aside.y *= 0.25;      // they fall, and leave the enemy to be seen
                    float3 speed = aside * (0.4 + 1.2 * Hash(own + 0.1)) + ahead * (0.1 + 3.0 * thrown * thrown) + float3(0, -0.4 + 0.8 * Hash(own + 0.3), 0);
                    float lands = (speed.y + sqrt(speed.y * speed.y + 19.6 * max(0.02, from.y - _Ground - 0.02))) / 9.8;
                    float air = min(t, lands), lies = max(0.0, t - lands);
                    from += speed * air + float3(0, -4.9 * air * air, 0) + float3(speed.x, 0, speed.z) * ((1.0 - exp(-lies * 7.0)) / 9.0);
                    float3 axis = normalize(float3(Hash(own + 0.4) - 0.5, Hash(own + 0.5) - 0.5, Hash(own + 0.6) - 0.5) + 1e-3);
                    piece = Turned(piece * lerp(1.0, 0.72, saturate(t * 6.0)), axis, air * (5.0 + 9.0 * Hash(own + 0.7)));
                    piece.y *= 1.0 - 0.75 * saturate(lies * 12.0);
                    world = from + piece;
                }
                o.positionCS = TransformWorldToHClip(world);
                return o;
            }

            half3 Ramp(half heat) { return SpellRamp(_EdgeColour.rgb, _BodyColour.rgb, _CoreColour.rgb, heat); }

            half4 Flames(Varyings i)
            {
                half cold = saturate(1.0 - _Hot);
                float t = _StageTime, turn = i.pane.x + _Seed, y = i.pane.y;
                half2 a = Noise(float2(turn * 9.0 + y * 0.10, y * 0.14 - t * 0.55));
                half2 b = Noise(float2(turn * 24.0 + y * 0.20, y * 0.22 - t * 1.05) + a * 0.05);
                half gap = Noise(float2(turn * 2.3, 0.31 + t * 0.02)).r;
                half v = 0.36 - y * 0.75 + (a.r * 0.55 + b.g * 0.45 - 0.5) * 3.6 * (0.22 + y) - smoothstep(0.5, 1.0, y) * 1.2 - saturate(gap - 0.42) * 2.6 - cold * 0.25;
                half cut = smoothstep(0.0, 0.14, v) * i.pane.w;
                return half4(Ramp(saturate(v * 0.9)) * (cut * _Glow), cut * 0.22);
            }

            // Dark at once, only its edges still red; then it burns away from them on the ground.
            half4 Splinter(Varyings i)
            {
                half2 n = Noise(i.pane.xy * 0.9 + i.lip.z);
                float r = length(i.pane.xy);
                clip(1.0 - r);
                half e = max(max(abs(i.lip.x), abs(i.lip.y)), smoothstep(0.80, 1.0, r)), eaten = saturate((_Broken - 0.55) / 0.75);
                half left = n.g * 0.7 + (1.0 - e) * 0.45 - eaten * 1.15;
                clip(left);
                half burns = saturate(1.0 - left * 9.0) * saturate(eaten * 8.0), lip = smoothstep(0.80, 0.97, e);
                half heat = lerp(0.9, 0.42, saturate(_Broken * 12.0)) * lip * (0.5 + n.r) + burns * 0.8 + 0.05;
                half cover = lerp(0.25, 0.72, saturate(_Broken * 10.0)) * (1.0 - eaten * 0.6);
                return half4(Ramp(heat) * (saturate(heat * 1.6) * _Glow), cover);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                if (i.pane.z > 0.5) return Flames(i);
                if (_Broken >= 0.0) return Splinter(i);
                half white = saturate(_Hot - 1.0), cold = saturate(1.0 - _Hot);
                float2 q = i.pane.xy;
                float t = _StageTime, r = length(q);
                half n = Noise(q * 0.5 + float2(_Seed + t * 0.01, -t * 0.05)).r, m = Noise(q * 1.1 + float2(_Seed, -t * 0.09)).g;
                float2 bent = (float2(n, m) - 0.5) * 0.22;
                half inside = smoothstep(1.0, RIM, r);

                // The edge: one line, uneven as a flame's is, and what it lends the glass beside it.
                half thin = lerp(0.0035, 0.0110, n) * (1.0 + 0.5 * white), offRim = (r - RIM + (m - 0.5) * 0.012) / thin;
                half rim  = exp(-offRim * offRim) * (0.55 + 0.9 * m) * (0.75 + 0.35 * n);
                half soft = exp(-saturate(1.0 - r) * 16.0) * inside;

                // Veins, out of the hand and in from the edge. Most of the middle has none.
                half crack = SAMPLE_TEXTURE2D(_StageSurface, sampler_StageSurface, q * 0.42 + bent + _Seed).g;
                half vein  = saturate(1.0 - crack * (15.0 - 9.0 * m));
                half palm  = exp(-length((q - _Palm.xy) * float2(1.0, TALL)) * 4.6);
                float2 p = float2(q.x, q.y * TALL), offWolf = p - WOLF_MIDDLE;
                vein *= 1.0 - 0.85 * exp(-dot(offWolf, offWolf) * 7.0);       // the head has veins of its own
                half heat  = rim * 0.78 + soft * 0.20 + vein * vein * inside * (0.04 + 0.44 * palm + 0.34 * smoothstep(0.72, 1.0, r)) * smoothstep(0.30, 0.75, n)
                           + inside * (0.018 + 0.05 * n * n * smoothstep(0.45, 1.0, r));

                // A blow: one tight point of white on the edge. A perfect block adds two thin rings that run over the
                // pane; an ordinary one cracks it round about.
                float far = Far(q);
                half flash = _Flash * _Flash, struck = exp(-_Hit.z * 16.0) * _Hit.w;
                half spot = exp(-far * far * 900.0) * flash * 2.4 + exp(-far * far * 170.0) * flash * 0.35 + exp(-far * far * 420.0) * struck * 1.8;
                if (_Flash > 0.0)
                {
                    float runs = (1.0 - _Flash) * 1.6;
                    half2 ring = half2((far - runs) / 0.028, (far - runs * 0.62) / 0.022);
                    ring = exp(-ring * ring);
                    // Short sparks that fly off the point.
                    float2 off = q - _Hit.xy;
                    half ray = smoothstep(0.62, 0.80, Noise(float2(atan2(off.y, off.x) * 0.95, _Seed)).g), at = (far - runs * 0.30) / 0.045;
                    spot += ray * exp(-at * at) * _Flash * 0.7;
                    heat += (ring.x + 0.5 * ring.y) * _Flash * inside * 0.55;
                }
                half cracked = saturate(1.2 - far * 1.7) * exp(-_Hit.z * 3.0) * _Hit.w + _Torn * 0.22 * smoothstep(0.4, 1.0, r);
                if (cracked > 0.01) heat += saturate(1.0 - SAMPLE_TEXTURE2D(_StageSurface, sampler_StageSurface, q * 0.8 + bent + 0.3).g * 14.0) * cracked * inside * 0.75;

                // The wolf: hardly brighter than the veins until a blow wakes its eyes and what lies nearest to the blow. The jaw
                // opens a little at a perfect block and shuts with its light.
                float2 at = (p + (half2(m, n) - 0.5) * 0.012 - WOLF_FROM) / WOLF_SPAN;
                half3 wolf = SAMPLE_TEXTURE2D(_WolfVeins, sampler_WolfVeins, at).rgb;
                if (_Flash > 0.0) wolf.g = SAMPLE_TEXTURE2D_LOD(_WolfVeins, sampler_WolfVeins, at - JAW_WAY * sqrt(_Flash) / WOLF_SPAN, 0).g;
                wolf = (wolf - 0.5) * WOLF_REACH;
                half ember = max(wolf.r, wolf.g), flickers = 0.25 + 0.95 * smoothstep(0.28, 0.66, m), wakes = _Wakes * exp(-far * far * 5.5);
                half stroke = smoothstep(-0.0025, 0.0035, ember) * flickers;
                half2 halo = saturate((exp(min(half2(ember, wolf.b), 0.0) * 60.0) - 0.10) / 0.9);
                heat += inside * (stroke * (0.16 + wakes) + halo.x * (0.022 * flickers + 0.30 * wakes) + halo.y * (0.06 + 0.35 * _Wakes)
                                + smoothstep(-0.003, 0.005, wolf.b) * (0.14 + 0.17 * m + saturate(wolf.b * 45.0) * 0.22 + 1.2 * _Wakes));

                heat *= lerp(1.0, 0.62, cold);
                half3 colour = Ramp(heat) * saturate(heat * 1.6) + half3(3.4, 3.0, 2.4) * saturate(spot + rim * white * 0.6);
                half cover = inside * lerp(0.10, 0.20, smoothstep(0.5, 1.0, r)) + rim * 0.35 + stroke * 0.10;
                // While it spreads the whole of it is hotter.
                colour += Ramp(0.5) * ((1.0 - _Grow) * inside * 0.35);
                return half4(colour * _Glow, saturate(cover)) * i.pane.w;
            }
            ENDHLSL
        }
    }
}
