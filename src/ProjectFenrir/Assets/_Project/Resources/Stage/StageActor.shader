// Whoever fights: the enemy, and the player's own arms and blade. Vertex colour: r shade baked into
// the shape, g embers, b edge of a blade, a how freely it hangs. A model has to have them:
// without them every vertex counts as all of it. The surface is packed like the stage's own,
// which a material without one is given.
Shader "Fenrir/Stage/Actor"
{
    Properties
    {
        _Base ("Colour", Color) = (0.06, 0.06, 0.07, 1)
        [NoScaleOffset] _Rust ("Colour over it", 2D) = "white" {}
        [NoScaleOffset] _Surface ("Surface: height, cracks, slope", 2D) = "black" {}
        _Scale ("Texture repeats per metre", Float) = 1.2
        _Bump ("Relief", Float) = 0.6
        _Gloss ("Gloss", Range(0, 1)) = 0.4
        _Rim ("Rim light", Float) = 1
        _Ember ("Ember share", Range(0, 1)) = 0
        _Glow ("Glows all over", Range(0, 1)) = 0
        _Edge ("Blade edge share", Range(0, 1)) = 0
        _Sway ("Hanging share", Range(0, 1)) = 0
        _Heat ("Heat", Range(0, 2)) = 0
        _HeatFlat ("Heat share of the flat of a blade", Range(0, 2)) = 0.35
        _HeatColor ("Heat colour", Color) = (1, 0.35, 0.08, 1)
        _Hurt ("Hurt", Range(0, 1)) = 0
        _Burn ("Burnt away", Range(0, 1)) = 0
        _Fogged ("Fog share", Range(0, 1)) = 1
        _ShadowAlpha ("Shadow", Range(0, 1)) = 0.7
        _ShadowGround ("Ground height", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "StageCommon.hlsl"
        #include "SpellLight.hlsl"

        TEXTURE2D(_Surface);  SAMPLER(sampler_Surface);
        TEXTURE2D(_Rust);     SAMPLER(sampler_Rust);

        CBUFFER_START(UnityPerMaterial)
            half4 _Base;
            half4 _HeatColor;
            float _Scale;
            half  _Bump;
            half  _Gloss;
            half  _Rim;
            half  _Ember;
            half  _Glow;
            half  _Edge;
            half  _Sway;
            half  _Heat;
            half  _HeatFlat;
            half  _Hurt;
            half  _Burn;
            half  _Fogged;
            half  _ShadowAlpha;
            float _ShadowGround;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; };

        float3 Hang(float3 p, half amount)
        {
            float t = _StageTime * 1.9 + p.y * 2.2 + p.x * 1.7;
            return p + float3(sin(t), 0, cos(t * 0.83)) * (0.035 * amount * _Sway);
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                half4  color      : TEXCOORD2;
                float2 uv         : TEXCOORD3;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = Hang(TransformObjectToWorld(v.positionOS.xyz), v.color.a);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS   = TransformObjectToWorldNormal(v.normalOS);
                o.color      = v.color;
                o.uv         = v.uv * _Scale;
                return o;
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                half4 surface = SAMPLE_TEXTURE2D(_Surface, sampler_Surface, i.uv);
                clip(surface.r * 0.75 + surface.g * 0.25 - _Burn * 1.02 + 0.001);

                half3 n = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                half3 toEye = normalize(_WorldSpaceCameraPos - i.positionWS);
                half3 across = normalize(cross(half3(0, 1, 0), n) + half3(1e-3, 0, 0));
                half3 upward = cross(n, across);
                half2 slope = (surface.ba - 0.5) * 2.0;
                n = normalize(n + (across * slope.x + upward * slope.y) * _Bump);

                half shade = i.color.r * lerp(0.6, 1.15, surface.r);
                half sun = dot(n, _StageSunDir.xyz);
                half facing = saturate(dot(n, toEye));
                half flicker = StageFlickerAt(i.positionWS);

                half3 light = _StageSkyColor.rgb * (0.55 + 0.45 * n.y);
                light += _StageKeyColor.rgb * saturate(dot(n, normalize(toEye + half3(-0.55, 0.75, 0))));
                light += _StageSunColor.rgb * saturate(sun);
                light += _StageFireColor.rgb * saturate(0.35 - n.y * 0.4 + abs(n.x) * 0.5) * 0.10 * flicker;
                light += SpellLight(i.positionWS, n);
                half3 color = _Base.rgb * SAMPLE_TEXTURE2D(_Rust, sampler_Rust, i.uv).rgb * light * shade;

                // The fire behind catches every edge. This is what draws the figure.
                half edge = 1.0 - facing;
                half rim = edge * edge * edge * saturate(sun * 0.7 + 0.75);
                color += _StageSunColor.rgb * rim * _Rim * lerp(0.5, 1.2, surface.r);

                half3 half0 = normalize(toEye + _StageSunDir.xyz + half3(0, 0.6, 0));
                half shine = pow(saturate(dot(n, half0)), lerp(8.0, 60.0, _Gloss)) * _Gloss;
                half3 half1 = normalize(toEye + half3(-0.6, 0.8, 0));
                half cool = pow(saturate(dot(n, half1)), lerp(6.0, 40.0, _Gloss)) * _Gloss;
                color += (_StageSunColor.rgb * shine + _StageKeyColor.rgb * cool * 2.2) * shade;

                half ember = saturate(i.color.g * _Ember + _Hurt * 0.5);
                color += StageEmbers(surface.g, ember, surface.r, i.positionWS, flicker) * (1.0 + _Hurt * 2.0);
                color += _StageEmberColor.rgb * _Glow * i.color.g * (0.8 + 0.4 * surface.r) * flicker;

                half hot = _Edge * i.color.b;
                color += _HeatColor.rgb * _Heat * (hot * 3.2 + _Edge * _HeatFlat * lerp(0.4, 1.0, surface.r));
                color += _StageSunColor.rgb * hot * 0.22;

                // Glowing lip of whatever is burning away.
                half lip = saturate(1.0 - (surface.r * 0.75 + surface.g * 0.25 - _Burn * 1.02) * 9.0) * step(0.001, _Burn);
                color += _StageEmberColor.rgb * lip * 2.5;

                float3 dir;
                half fog = StageFogAmount(i.positionWS, dir) * _Fogged;
                return half4(lerp(color, StageFogColor(dir), fog), 1);
            }
            ENDHLSL
        }

        // The long shadow the horizon throws towards the player, laid flat on the ground.
        Pass
        {
            Name "GroundShadow"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1
            Cull Off
            Stencil { Ref 1 Comp NotEqual Pass Replace }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half fade : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 p = Hang(TransformObjectToWorld(v.positionOS.xyz), v.color.a);
                float drop = max(p.y - _ShadowGround, 0.0);
                p -= _StageSunDir.xyz / _StageSunDir.y * drop;
                p.y = _ShadowGround + 0.015;
                o.positionCS = TransformWorldToHClip(p);
                o.uv = v.uv * _Scale;
                o.fade = saturate(1.0 - drop * 0.30);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 surface = SAMPLE_TEXTURE2D(_Surface, sampler_Surface, i.uv);
                clip(surface.r * 0.75 + surface.g * 0.25 - _Burn * 1.02 + 0.001);
                return half4(0.012, 0.010, 0.012, _ShadowAlpha * i.fade);
            }
            ENDHLSL
        }
    }
}
