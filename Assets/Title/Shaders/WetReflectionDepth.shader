// Depth for a reflection in the wet road. A reflection's image lies as far away as the light it reflects (eye to
// road to light), not at the road; depth of field reads the depth buffer, so without this the streak would be
// blurred as if it were the tarmac a few metres away. This draws nothing visible: inside the streak's core it writes
// the reflected image's depth, so depth of field focuses it with its lamp. Drawn in the opaque queue, after the road.
// ZTest Always: the image is always farther than the road the streak lies on, so a depth test would reject it. The
// streaks lie in the open middle of the road, clear of the cars at the kerbs, so nothing in front is overwritten.
// _SourcePos (the light, world space) is set per renderer by WetReflection.
Shader "Blackridge/WetReflectionDepth"
{
    Properties
    {
        _Core ("Core (radius 0-1 that counts as the reflection)", Float) = 0.55
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+40" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _SourcePos;
            float _Core;
        CBUFFER_END
        struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
        struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };
        Varyings vert(Attributes i)
        {
            Varyings o;
            o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.uv = i.uv;
            return o;
        }
        float frag(Varyings i) : SV_Depth
        {
            float2 d = i.uv * 2.0 - 1.0;
            clip(_Core * _Core - dot(d, d));
            float3 eye = GetCameraPositionWS();
            float3 ray = i.positionWS - eye;
            float travelled = length(ray) + length(_SourcePos.xyz - i.positionWS);
            float4 image = TransformWorldToHClip(eye + normalize(ray) * travelled);
            return image.z / image.w;
        }
        ENDHLSL

        Pass
        {
            Name "ReflectionDepth"
            Tags { "LightMode" = "UniversalForward" }
            ColorMask 0
            ZWrite On
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask 0
            ZWrite On
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }
}
