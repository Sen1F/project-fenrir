// The caster's own hands: dark skin caught by the horizon, soot towards the fingertips, and the element
// showing through where the skin has cracked. Lit by what the hands hold. The map: rg slope, b how open
// the skin lies, a cracks. Vertex colour: r shade, g how far out along a finger, b up from the elbow, a cloth.
Shader "Fenrir/Stage/CasterSkin"
{
    Properties
    {
        _Map ("Skin map", 2D) = "grey" {}
        _Skin ("Skin", Color) = (0.142, 0.090, 0.066, 1)
        _Soot ("Soot", Color) = (0.022, 0.018, 0.019, 1)
        _Cloth ("Wrapping", Color) = (0.060, 0.050, 0.047, 1)
        [HDR] _Inner ("Element under the skin", Color) = (2.2, 0.62, 0.10, 1)
        _Charge ("How strongly it shows", Range(0, 2)) = 0.3
        _Rim ("Rim light", Float) = 0.8
        _Bump ("Relief", Float) = 1.15
        _Hurt ("Hurt", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "SpellCommon.hlsl"
            #define SPELL_UNBURNT
            #define SKY_KEPT_OUT 0.75
            #define OWN_FIRE 1.35
            #include "SpellLight.hlsl"

            TEXTURE2D(_Map);  SAMPLER(sampler_Map);
            CBUFFER_START(UnityPerMaterial)
                half4 _Skin;
                half4 _Soot;
                half4 _Cloth;
                half4 _Inner;
                half  _Charge;
                half  _Rim;
                half  _Bump;
                half  _Hurt;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                half4  tangentWS  : TEXCOORD2;
                half4  color      : TEXCOORD3;
                float2 uv         : TEXCOORD4;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS   = TransformObjectToWorldNormal(v.normalOS);
                o.tangentWS  = half4(TransformObjectToWorldDir(v.tangentOS.xyz), v.tangentOS.w * GetOddNegativeScale());
                o.color      = v.color;
                o.uv         = v.uv;
                return o;
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                half cloth = step(0.5, i.color.a);
                half4 map = SAMPLE_TEXTURE2D(_Map, sampler_Map, i.uv);
                half4 weave = SAMPLE_TEXTURE2D(_StageSurface, sampler_StageSurface, i.uv * 7.0);
                half2 slope = lerp(map.rg * 2.0 - 1.0, (weave.ba - 0.5) * 0.7, cloth) * _Bump;

                half3 n = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                half3 t = normalize(i.tangentWS.xyz);
                half3 b = cross(n, t) * i.tangentWS.w;
                half3 smooth0 = n;
                n = normalize(n + t * slope.x + b * slope.y);

                half3 toEye = normalize(_WorldSpaceCameraPos - i.positionWS);
                half facing = saturate(dot(n, toEye));
                half sun = dot(n, _StageSunDir.xyz);
                half open = i.color.r * lerp(map.b * 1.25, lerp(0.75, 1.0, weave.r), cloth);

                half sooty = saturate(i.color.g * 1.35 - 0.12);
                half3 albedo = lerp(lerp(_Skin.rgb, _Soot.rgb, sooty), _Cloth.rgb * lerp(0.8, 1.05, weave.r), cloth);

                // Skin takes the colour of the sky only in part, or under a blue night it looks like wet stone.
                half3 sky = lerp(_StageSkyColor.rgb, dot(_StageSkyColor.rgb, half3(0.3, 0.5, 0.2)), SKY_KEPT_OUT * (1.0 - cloth));
                half3 key = lerp(_StageKeyColor.rgb, dot(_StageKeyColor.rgb, half3(0.3, 0.5, 0.2)), SKY_KEPT_OUT * (1.0 - cloth));
                half3 light = sky * (0.50 + 0.50 * n.y);
                light += key * saturate(dot(n, normalize(toEye + half3(-0.35, 0.85, 0))));
                light += _StageSunColor.rgb * saturate(sun);
                half3 held = SpellLight(i.positionWS, n);
                light += held * lerp(OWN_FIRE, 0.45, cloth);     // or the sleeve outshines the hand
                half3 color = albedo * light * open;

                // Skin is dull: its sheen is wide and weak, and takes the colour of the skin. The light in the palm shines a little through thin flesh.
                half3 toSky = normalize(toEye + half3(-0.45, 0.9, 0.1));
                half sheen = pow(saturate(dot(n, toSky)), 7.0) * lerp(0.30, 0.02, cloth);
                color += (key * 1.6 + sky) * sheen * open * lerp(albedo * 1.6, 1.0, cloth);
                half through = SpellLight(i.positionWS, -smooth0).r * (1.0 - facing) * (1.0 - cloth) * (0.25 + i.color.g);
                color += _Inner.rgb * through * 0.030;

                half edge = 1.0 - facing;
                half rim = edge * edge * edge * saturate(sun * 0.7 + 0.72);
                color += _StageSunColor.rgb * rim * _Rim * lerp(0.4, 1.0, open) * lerp(1.0, 0.35, cloth);

                // The element runs along the cracks towards the fingertips, in pulses that never repeat evenly.
                half flow = SAMPLE_TEXTURE2D(_SpellNoise, sampler_SpellNoise, float2(i.color.b * 0.9 - _StageTime * 0.23, i.uv.x * 0.7)).r;
                half shown = saturate(map.a * 2.2 - 0.75) * (1.0 - cloth);      // only the middle of a crack: a fine line
                half much = _Charge * lerp(0.55, 1.0, saturate(i.color.g * 1.5 + 0.1)) * (0.35 + 1.3 * flow);
                color += _Inner.rgb * shown * much;
                color += _Inner.rgb * sooty * sooty * saturate(_Charge - 0.55) * 0.10 * (1.0 - cloth) * (0.5 + flow);
                color += half3(0.25, 0.01, 0.0) * _Hurt * edge;
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
