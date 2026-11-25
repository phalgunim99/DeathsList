// A soft additive glow: a radial falloff on a quad. Used for light seen through fog (unaffected by the scene's fog,
// since it IS the fog, lit; faded where it meets geometry so it never shows a hard edge), lamp glare, and the
// reflections of lamps in the wet road (fogged by distance through _FogDensity, no depth fade).
// Brightness is driven per renderer through _Intensity (FogGlowPulse).
Shader "Blackridge/FogGlow"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (0.12, 0.3, 1, 1)
        _Intensity ("Intensity", Float) = 1
        _Falloff ("Falloff (higher = tighter core)", Float) = 2.2
        _Softness ("Depth softness (m); 0 = none, for glows lying on a surface", Float) = 6
        _FogDensity ("Fog (exponential density; 0 = unaffected)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        ZTest LEqual
        Cull Off

        Pass
        {
            Name "FogGlow"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Intensity;
                float _Falloff;
                float _Softness;
                float _FogDensity;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 screenPos : TEXCOORD1; float eyeDepth : TEXCOORD2; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.screenPos = ComputeScreenPos(p.positionCS);
                o.eyeDepth = -p.positionVS.z;
                o.uv = i.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 d = i.uv * 2.0 - 1.0;
                float r = saturate(1.0 - dot(d, d));
                float a = pow(r, _Falloff);
                float2 suv = i.screenPos.xy / i.screenPos.w;
                float scene = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                if (_Softness > 0) a *= saturate((scene - i.eyeDepth) / _Softness);
                a *= exp(-_FogDensity * i.eyeDepth);
                return half4(_Color.rgb * (a * _Intensity), 0);
            }
            ENDHLSL
        }
    }
}
