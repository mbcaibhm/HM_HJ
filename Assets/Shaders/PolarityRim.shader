Shader "SpaceCoop/PolarityRim"
{
    Properties
    {
        [HDR] _Color ("Rim Color", Color) = (0.34, 1.43, 3.15, 1)
        _Power ("Fresnel Power", Float) = 1.35
        _SmoothMin ("Smoothstep Min", Float) = 0.02
        _SmoothMax ("Smoothstep Max", Float) = 0.75
        _Alpha ("Alpha Multiplier", Range(0, 1)) = 0.95

        [Header(Shield Noise and Jitter)]
        _NoiseScale ("Noise Scale", Float) = 9.0
        _NoiseSpeed ("Noise Scroll Speed", Float) = 2.8
        _NoiseStrength ("Noise Strength", Range(0, 1)) = 0.45
        _JitterSpeed ("Jitter Speed", Float) = 24.0
        _JitterAmount ("Jitter Amount", Range(0, 0.5)) = 0.16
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
            Name "PolarityRim"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha One
            ZWrite Off
            Cull Off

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
                float3 positionOS  : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Power;
                float _SmoothMin;
                float _SmoothMax;
                float _Alpha;
                float _NoiseScale;
                float _NoiseSpeed;
                float _NoiseStrength;
                float _JitterSpeed;
                float _JitterAmount;
            CBUFFER_END

            float hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float noise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float n000 = hash31(i + float3(0, 0, 0));
                float n100 = hash31(i + float3(1, 0, 0));
                float n010 = hash31(i + float3(0, 1, 0));
                float n110 = hash31(i + float3(1, 1, 0));
                float n001 = hash31(i + float3(0, 0, 1));
                float n101 = hash31(i + float3(1, 0, 1));
                float n011 = hash31(i + float3(0, 1, 1));
                float n111 = hash31(i + float3(1, 1, 1));

                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);

                float nxy0 = lerp(nx00, nx10, f.y);
                float nxy1 = lerp(nx01, nx11, f.y);
                return lerp(nxy0, nxy1, f.z);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionHCS = posInputs.positionCS;
                output.positionWS  = posInputs.positionWS;
                output.normalWS    = TransformObjectToWorldNormal(input.normalOS);
                output.positionOS  = input.positionOS.xyz;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 viewDirWS = normalize(GetWorldSpaceViewDir(input.positionWS));
                float3 normalWS  = normalize(input.normalWS);

                // Two-layer scrolling 3D noise across the shield sphere
                float3 p1 = input.positionOS * _NoiseScale + float3(0.0, _Time.y * _NoiseSpeed, _Time.y * (_NoiseSpeed * 0.6));
                float3 p2 = input.positionOS * (_NoiseScale * 2.1) - float3(_Time.y * (_NoiseSpeed * 0.8), 0.0, _Time.y * (_NoiseSpeed * 1.1));
                float n = noise3D(p1) * 0.65 + noise3D(p2) * 0.35;

                // Subtle high-frequency shield jitter / flicker
                float jitter = (sin(_Time.y * _JitterSpeed + input.positionOS.y * 16.0) * 0.5 + 0.5)
                             * (sin(_Time.y * (_JitterSpeed * 1.73) + n * 6.2831) * 0.5 + 0.5);
                float jitterMod = 1.0 + (jitter - 0.5) * 2.0 * _JitterAmount;

                // Modulate Fresnel rim slightly with noise so the shield edge shimmers organically
                float ndotv = saturate(abs(dot(normalWS, viewDirWS)));
                float fresnel = pow(1.0 - ndotv, max(0.001, _Power));
                float noisyFresnel = fresnel * lerp(1.0, 0.72 + n * 0.68, _NoiseStrength);

                float rim = smoothstep(_SmoothMin, max(_SmoothMin + 0.001, _SmoothMax), noisyFresnel);

                // Subtle inner shield energy ripple so the surface isn't completely flat
                float innerRipple = n * 0.14 * _NoiseStrength;
                float shieldMask = saturate(rim + innerRipple) * jitterMod;

                half3 col = _Color.rgb * shieldMask;
                half alpha = saturate(shieldMask * _Alpha);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
