// POLISH: stylized grass for Lone Hero (URP). Blades sway in the wind, get darker at the root,
// some tips are dry/yellow, they receive sun shadows and cloud shadows, and shrink away in the distance.
// Used with GPU instancing by LHGrassField.
Shader "LH/StylizedGrass"
{
    Properties
    {
        _BaseColor ("Root Color", Color) = (0.13, 0.28, 0.09, 1)
        _TipColor ("Tip Color", Color) = (0.52, 0.78, 0.27, 1)
        _DryColor ("Dry Tip Color", Color) = (0.80, 0.76, 0.36, 1)
        _WindStrength ("Wind Strength", Float) = 0.22
        _WindSpeed ("Wind Speed", Float) = 1.7
        _WindScale ("Wind Wave Size", Float) = 0.06
        _FadeStart ("Shrink Start (m)", Float) = 36
        _FadeEnd ("Shrink End (m)", Float) = 50
        _RootDarkening ("Root Darkening", Range(0, 1)) = 0.45
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _TipColor;
                half4 _DryColor;
                float _WindStrength;
                float _WindSpeed;
                float _WindScale;
                float _FadeStart;
                float _FadeEnd;
                float _RootDarkening;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half dry : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);

                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                float h = saturate(v.uv.y); // 0 at the root, 1 at the tip

                // shrink far away clumps so the grass edge does not pop
                float dist = distance(origin, _WorldSpaceCameraPos.xyz);
                float fade = saturate((_FadeEnd - dist) / max(0.01, _FadeEnd - _FadeStart));
                float3 posOS = v.positionOS.xyz;
                posOS.y *= fade;
                float3 posWS = TransformObjectToWorld(posOS);

                // wind: big slow waves plus a little flutter
                float t = _Time.y * _WindSpeed;
                float wave = sin(t + origin.x * _WindScale * 6.2831 + origin.z * _WindScale * 3.7);
                float flutter = sin(t * 2.3 + origin.z * 0.9 + origin.x * 0.5);
                float w = wave * 0.75 + flutter * 0.25;
                float bend = h * h * _WindStrength * fade;
                posWS.x += w * bend;
                posWS.z += w * bend * 0.55;
                posWS.y -= abs(w) * bend * 0.25;

                o.positionWS = posWS;
                o.positionCS = TransformWorldToHClip(posWS);
                o.uv = v.uv;
                float patch = sin(origin.x * 0.045 + 1.3) * sin(origin.z * 0.052 + 0.4);
                o.dry = (half)(saturate(patch * 1.8 - 0.35) * 0.75 + Hash21(origin.xz) * 0.25);
                o.fogFactor = (half)ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half h = saturate(i.uv.y);
                half3 tip = lerp(_TipColor.rgb, _DryColor.rgb, i.dry);
                half3 albedo = lerp(_BaseColor.rgb, tip, h);
                albedo *= lerp(1.0 - _RootDarkening, 1.0, saturate(h * 1.6));

                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light mainLight = GetMainLight(shadowCoord, i.positionWS, half4(1, 1, 1, 1));
                half3 up = half3(0, 1, 0);
                half ndl = saturate(dot(up, mainLight.direction)) * 0.65 + 0.35;
                half3 direct = mainLight.color * (ndl * mainLight.shadowAttenuation * mainLight.distanceAttenuation);
                half3 ambient = SampleSH(up);
                half3 color = albedo * (direct + ambient);
                color = MixFog(color, i.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
