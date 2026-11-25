// Fake volumetric daylight beam through a window. Drawn on a unit cube (scaled by the transform);
// light travels along local +Z. Each pixel integrates a soft-edged density along the part of the
// view ray inside the box, clipped by scene depth, so beams are occluded by geometry.
Shader "Blackridge/LightBeamBox"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (1, 0.92, 0.78, 1)
        _Intensity ("Intensity (per metre)", Float) = 0.05
        _EdgeSoftness ("Edge softness (0-0.5)", Float) = 0.18
        _EndBrightness ("Brightness at far end", Float) = 0.5
        _NoiseStrength ("Streak strength", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "Beam"
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest Always
            Cull Front

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Intensity, _EdgeSoftness, _EndBrightness, _NoiseStrength;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float4 screenPos : TEXCOORD1; };

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float ValueNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.screenPos = ComputeScreenPos(o.positionCS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 dirWS = normalize(i.positionWS - _WorldSpaceCameraPos);
                float3 o = TransformWorldToObject(_WorldSpaceCameraPos);
                float3 d = TransformWorldToObjectDir(dirWS, false);   // unnormalised: t stays in world metres
                d = d + (abs(d) < 1e-6) * 1e-6;

                float3 t0 = (-0.5 - o) / d, t1 = (0.5 - o) / d;
                float3 tn = min(t0, t1), tf = max(t0, t1);
                float tIn = max(max(tn.x, tn.y), tn.z);
                float tOut = min(min(tf.x, tf.y), tf.z);

                float2 suv = i.screenPos.xy / i.screenPos.w;
                float eye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float sceneDist = eye / max(dot(dirWS, -UNITY_MATRIX_V[2].xyz), 1e-3);
                tIn = max(tIn, 0);
                tOut = min(tOut, sceneDist);
                float seg = max(tOut - tIn, 0);

                const int N = 8;
                float jitter = Hash(i.positionCS.xy + frac(_Time.y) * 13.0);
                float density = 0;
                for (int k = 0; k < N; k++)
                {
                    float3 p = o + d * (tIn + seg * (k + jitter) / N);
                    float edge = smoothstep(0, _EdgeSoftness, 0.5 - abs(p.x)) * smoothstep(0, _EdgeSoftness, 0.5 - abs(p.y));
                    float along = lerp(1, _EndBrightness, saturate(p.z + 0.5)) * smoothstep(-0.5, -0.46, p.z);
                    float n = ValueNoise(p.xy * float2(5, 3) + p.z * 0.5);
                    density += edge * along * lerp(1 - _NoiseStrength, 1, n);
                }
                density /= N;

                half3 col = _Color.rgb * (_Intensity * seg * density);
                float4 midCS = TransformWorldToHClip(TransformObjectToWorld(o + d * (tIn + seg * 0.5)));
                col = MixFogColor(col, half3(0, 0, 0), ComputeFogFactor(midCS.z));
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
