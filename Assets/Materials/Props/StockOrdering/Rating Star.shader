Shader "NeighbourhoodMart/Rating Star"
{
    Properties
    {
        _RimColor ("Rim", Color) = (0.8, 0.65, 0.36, 1)
        _EmptyColor ("Empty", Color) = (0.08, 0.17, 0.16, 1)
        _FilledColor ("Filled", Color) = (1, 0.78, 0.28, 1)
        _FillAmount ("Fill", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _RimColor;
                half4 _EmptyColor;
                half4 _FilledColor;
                float _FillAmount;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // The star mesh stores its horizontal position and inner edge in the UVs.
                float feather = fwidth(input.uv.x);
                float filled = 1.0 - smoothstep(_FillAmount - feather, _FillAmount + feather, input.uv.x);
                half4 inside = lerp(_EmptyColor, _FilledColor, filled);
                return lerp(_RimColor, inside, smoothstep(0.88, 0.98, input.uv.y));
            }
            ENDHLSL
        }
    }
}
