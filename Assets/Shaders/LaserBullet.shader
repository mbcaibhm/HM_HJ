Shader "SpaceCoop/LaserBullet"
{
    Properties
    {
        [MainColor] [HDR] _Color ("Laser Color", Color) = (0.0, 0.95, 1.1, 1)
        [HDR] _CoreColor ("Core Color", Color) = (0.85, 1.35, 1.45, 1)
        _CorePower ("Core Tightness", Range(1.0, 10.0)) = 5.0
        _EdgeSoftness ("Edge Softness", Range(0.05, 0.8)) = 0.22
        _PulseSpeed ("Pulse Speed", Float) = 18.0
        _PulseAmount ("Pulse Amount", Range(0, 0.3)) = 0.1
        _Alpha ("Alpha", Range(0, 1)) = 0.98
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "LaserBullet"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float  localZ      : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _CoreColor;
                float _CorePower;
                float _EdgeSoftness;
                float _PulseSpeed;
                float _PulseAmount;
                float _Alpha;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionHCS = posInputs.positionCS;
                output.positionWS  = posInputs.positionWS;
                output.normalWS    = TransformObjectToWorldNormal(input.normalOS);
                output.localZ      = input.positionOS.z;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 viewDirWS = normalize(GetWorldSpaceViewDir(input.positionWS));
                float3 normalWS  = normalize(input.normalWS);

                float ndotv = saturate(dot(normalWS, viewDirWS));
                float bodyAlpha = smoothstep(0.0, _EdgeSoftness, ndotv);
                float core = pow(ndotv, _CorePower);

                float wave = 1.0 + sin(input.localZ * 14.0 - _Time.y * _PulseSpeed) * _PulseAmount;

                half3 col = lerp(_Color.rgb, _CoreColor.rgb, core * 0.7h) * wave;
                half alpha = saturate(bodyAlpha * _Alpha);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
