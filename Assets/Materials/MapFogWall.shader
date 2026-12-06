Shader "Custom/MapFogWall"
{
    Properties
    {
        _FogColor ("Fog Color", Color) = (0.68, 0.74, 0.78, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.92
        _NoiseScale ("Cloud Scale", Float) = 8
        _FlowSpeed ("Cloud Drift", Float) = 0.025
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
        }

        Pass
        {
            Name "FogWall"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _FogColor;
                half _Opacity;
                float _NoiseScale;
                float _FlowSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1));
                float d = Hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 drift = _Time.y * float2(_FlowSpeed, -_FlowSpeed * 0.7);
                float broad = Noise(input.uv * _NoiseScale + drift);
                float detail = Noise(input.uv * _NoiseScale * 2.3 - drift * 1.4);
                float clouds = broad * 0.7 + detail * 0.3;

                // Keep the barrier dense while letting the fog vary softly in color.
                half shade = 0.68h + (half)clouds * 0.43h;
                half topFade = 1.0h - smoothstep(0.94h, 1.0h, (half)input.uv.y) * 0.3h;
                half alpha = _Opacity * (0.78h + (half)clouds * 0.20h) * topFade;
                half4 color = _FogColor;
                color.rgb *= shade;
                color.a = alpha;
                return color;
            }
            ENDHLSL
        }
    }
}
