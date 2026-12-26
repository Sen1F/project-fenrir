// Rock, ash and burnt wood. The vertex colour holds the baked light: r open sky, g firelight,
// b embers, a light from behind the enemy. On the ground the texture coordinate says how trodden it is.
Shader "Fenrir/Stage/Solid"
{
    Properties
    {
        _Base ("Colour", Color) = (0.1, 0.1, 0.1, 1)
        _Ash ("Ash on upward faces", Color) = (0.3, 0.28, 0.28, 1)
        _AshAmount ("Ash amount", Range(0, 1)) = 0.6
        _Scale ("Texture repeats per metre", Float) = 0.22
        _Stretch ("Vertical stretch", Float) = 1
        _Bump ("Relief", Float) = 0.8
        _Rim ("Rim light", Float) = 1
        _Fill ("Light from all round", Float) = 1
        _Trodden ("Has trodden ground", Range(0, 1)) = 0
        _OwnUv ("Uses the mesh's own texture coordinates", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "StageCommon.hlsl"
            #include "SpellLight.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Base;
                half4 _Ash;
                half  _AshAmount;
                float _Scale;
                float _Stretch;
                half  _Bump;
                half  _Rim;
                half  _OwnUv;
                half  _Trodden;
                half  _Fill;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                half4  light      : TEXCOORD2;
                float2 uv         : TEXCOORD3;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS   = TransformObjectToWorldNormal(v.normalOS);
                o.light      = v.color;
                o.uv         = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalWS);
                float3 p = i.positionWS;

                // One texture, laid from above on flat ground and from the side on anything upright.
                half flatness = smoothstep(0.45, 0.8, n.y) * (1.0 - _OwnUv);
                float2 side = float2(abs(n.x) > abs(n.z) ? p.z : p.x, p.y * _Stretch) * _Scale;
                float2 uv = flatness > 0.5 ? p.xz * _Scale : lerp(side, i.uv, _OwnUv);
                half4 wide = SAMPLE_TEXTURE2D(_StageSurface, sampler_StageSurface, uv);
                half4 near = SAMPLE_TEXTURE2D(_StageSurface, sampler_StageSurface, uv * 4.3 + 0.37);
                half height = saturate((wide.r * 0.55 + near.r * 0.45 - 0.33) * 1.8 + 0.36);     // deeper hollows than it has
                half2 slope = (wide.ba - 0.5) * 2.0 + (near.ba - 0.5) * 1.2;

                // Where feet have gone the ash is pressed flat and its cracks are closed.
                half trodden = i.uv.x * _Trodden;
                slope *= 1.0 - 0.55 * trodden;
                height = lerp(height, 0.45, trodden * 0.6);

                half3 along = flatness > 0.5 ? half3(1, 0, 0) : (abs(n.x) > abs(n.z) ? half3(0, 0, 1) : half3(1, 0, 0));
                half3 up    = flatness > 0.5 ? half3(0, 0, 1) : half3(0, 1, 0);
                n = normalize(n + (along * slope.x + up * slope.y) * _Bump);

                half open = i.light.r * lerp(0.55, 1.15, height);
                half flicker = StageFlickerAt(p);
                half3 albedo = lerp(_Base.rgb, _Ash.rgb, _AshAmount * saturate(n.y * 1.6 - 0.35) * lerp(0.35, 1.2, height));

                // A way that is walked is pressed pale. It shows even where hardly any light falls.
                albedo = lerp(albedo, _Ash.rgb * lerp(0.95, 1.25, height), trodden * 0.6);

                half3 toEye = normalize(_WorldSpaceCameraPos - p);
                half facingSun = dot(n, _StageSunDir.xyz);
                half3 light = _StageSkyColor.rgb * (0.50 + 0.50 * n.y) * open * _Fill;
                light += _StageSunColor.rgb * saturate(facingSun) * i.light.a;
                light += _StageFireColor.rgb * i.light.g * flicker * lerp(0.6, 1.3, height);
                light += _StageKeyColor.rgb * saturate(dot(n, toEye)) * 0.35 * open * _Fill;

                light += SpellLight(p, n);

                half edge = 1.0 - saturate(dot(n, toEye));
                edge *= edge * edge;
                half3 color = albedo * light;
                color += _StageSunColor.rgb * edge * saturate(facingSun + 0.65) * lerp(0.45, 1.0, i.light.a) * open * _Rim * 0.20;
                color += StageEmbers(wide.g, i.light.b * (1.0 - trodden), near.r * 0.5 + wide.r * 0.5, p, flicker);
                return half4(StageApplyFog(color, p), 1);
            }
            ENDHLSL
        }
    }
}
