Shader "Project/HazHoyo"
{
    Properties
    {
        _Color ("Color Haz", Color) = (1.0, 0.86, 0.30, 0.72)
        _PulseSpeed ("Velocidad Pulso", Range(0.0, 4.0)) = 0.75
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
            Name "HazHoyo"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha One
            Cull Off
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _PulseSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionHCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 viewDirWS = normalize(GetWorldSpaceViewDir(input.positionWS));
                float ndotv = abs(dot(normalize(input.normalWS), viewDirWS));
                float softEdge = pow(ndotv, 1.35);

                float verticalFade = pow(saturate(1.0 - input.uv.y), 1.6);
                float baseGlow = pow(saturate(1.0 - input.uv.y), 6.0) * 0.9;

                float pulse = sin((input.uv.y * 4.0 - _Time.y * _PulseSpeed) * 6.2831853) * 0.5 + 0.5;
                float wave = 0.78 + 0.22 * pow(pulse, 2.0);
                float rays = 0.86 + 0.14 * sin(input.uv.x * 37.69911 + _Time.y * 0.7);

                float alpha = saturate((verticalFade * wave * rays + baseGlow) * softEdge * _Color.a);
                half3 col = _Color.rgb * (1.0 + baseGlow * 0.85);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
