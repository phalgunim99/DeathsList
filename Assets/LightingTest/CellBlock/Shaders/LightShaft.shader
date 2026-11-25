// Fake volumetric light shaft for URP (which has no volumetric lighting).
// Drawn on a cone mesh whose apex axis is local -Y, top at y = 0, bottom at y = -_Length.
// Each pixel computes exactly how far the view ray travels inside the cone (clipped by scene depth),
// so shafts brighten when you look along or up through them and are occluded by geometry.
// With _Mirror on, a Y-mirrored copy draws the shaft's reflection on wet floor pixels.
Shader "Blackridge/LightShaft"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (0.55, 0.68, 0.9, 1)
        _Intensity ("Intensity (per metre)", Float) = 0.08
        _RTop ("Radius at top", Float) = 1
        _RBot ("Radius at bottom", Float) = 2
        _Length ("Length", Float) = 10
        _TopFade ("Top fade (0-1)", Float) = 0.04
        _BottomFalloff ("Brightness at bottom", Float) = 0.35
        _EdgeSoftness ("Edge softness", Float) = 1.6
        _NoiseStrength ("Streak strength", Range(0, 1)) = 0.45
        _NoiseSpeed ("Streak drift", Float) = 0.04
        _NearFade ("Fade near camera (m)", Float) = 2.5
        [Toggle] _Mirror ("Floor reflection copy", Float) = 0
        _FloorY ("Floor height", Float) = 0
        _Reflectance ("Reflectance", Float) = 0.8
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "Shaft"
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
                float _Intensity, _RTop, _RBot, _Length, _TopFade, _BottomFalloff, _EdgeSoftness, _NoiseStrength, _NoiseSpeed, _NearFade, _Mirror, _FloorY, _Reflectance;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float4 screenPos  : TEXCOORD2;
            };

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float ValueNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            // Length of ray o + t d (t in [tMin, tMax]) inside the truncated cone, plus the segment midpoint.
            void ConeSegment(float3 o, float3 d, float tMin, float tMax, out float len, out float tMid)
            {
                len = 0; tMid = 0;
                float k = (_RBot - _RTop) / _Length;            // radius growth per metre down
                float h = _RTop / max(k, 1e-4) - o.y;           // height of the apex above the ray origin
                float A = d.x * d.x + d.z * d.z - k * k * d.y * d.y;
                float B = 2 * (o.x * d.x + o.z * d.z + k * k * h * d.y);
                float C = o.x * o.x + o.z * o.z - k * k * h * h;

                float s0 = tMin, s1 = tMax;                     // clip to the slab -L <= y <= 0
                if (abs(d.y) > 1e-5)
                {
                    float ta = -o.y / d.y, tb = (-_Length - o.y) / d.y;
                    s0 = max(s0, min(ta, tb)); s1 = min(s1, max(ta, tb));
                }
                else if (o.y > 0 || o.y < -_Length) return;
                if (s1 <= s0) return;

                float disc = B * B - 4 * A * C;
                if (abs(A) < 1e-6)
                {
                    if (abs(B) < 1e-6) { if (C <= 0) { len = s1 - s0; tMid = (s0 + s1) * 0.5; } return; }
                    float tr = -C / B;
                    float a0 = B > 0 ? s0 : max(s0, tr), a1 = B > 0 ? min(s1, tr) : s1;
                    len = max(a1 - a0, 0); tMid = (a0 + a1) * 0.5;
                    return;
                }
                if (disc < 0) { if (A < 0) { len = s1 - s0; tMid = (s0 + s1) * 0.5; } return; }
                float sq = sqrt(disc);
                float lo = min((-B - sq) / (2 * A), (-B + sq) / (2 * A));
                float hi = max((-B - sq) / (2 * A), (-B + sq) / (2 * A));
                if (A > 0)
                {
                    float a0 = max(s0, lo), a1 = min(s1, hi);
                    len = max(a1 - a0, 0); tMid = (a0 + a1) * 0.5;
                }
                else
                {
                    float l1 = max(min(s1, lo) - s0, 0), l2 = max(s1 - max(s0, hi), 0);
                    len = l1 + l2;
                    tMid = l1 > l2 ? (s0 + min(s1, lo)) * 0.5 : (max(s0, hi) + s1) * 0.5;
                }
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionOS = v.positionOS.xyz;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.screenPos = ComputeScreenPos(o.positionCS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // Ray from the camera through this pixel, in object space (the shaft has unit scale,
                // or a -1 Y mirror for the floor reflection copy, so distances match world space).
                float3 camOS = TransformWorldToObject(_WorldSpaceCameraPos);
                float3 d = normalize(i.positionOS - camOS);

                float2 suv = i.screenPos.xy / i.screenPos.w;
                float eye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float3 dirWS = normalize(i.positionWS - _WorldSpaceCameraPos);
                float3 camFwd = -UNITY_MATRIX_V[2].xyz;
                float sceneDist = eye / max(dot(dirWS, camFwd), 1e-3);

                float tMin = 0, tMax = sceneDist, reflectWeight = 1;
                if (_Mirror > 0.5)
                {
                    // Mirrored copy below the floor: only the part of the ray beyond a floor pixel counts,
                    // which is exactly the reflected ray travelling up through the real shaft.
                    float3 hitWS = _WorldSpaceCameraPos + dirWS * sceneDist;
                    if (abs(hitWS.y - _FloorY) > 0.04 || dirWS.y > -0.001) discard;
                    tMin = sceneDist;
                    tMax = 1e5;
                    float fresnel = 0.04 + 0.96 * pow(1 - abs(dirWS.y), 5);
                    float ripple = lerp(0.55, 1.0, ValueNoise(hitWS.xz * 5.0));
                    reflectWeight = fresnel * _Reflectance * ripple;
                }

                float segLen, tMid;
                ConeSegment(camOS, d, tMin, tMax, segLen, tMid);
                float chord = segLen * reflectWeight;
                float tIn = tMid - segLen * 0.5, tOut = tMid + segLen * 0.5;

                // Integrate the soft-edged density along the in-shaft segment. A per-pixel jitter on the
                // sample positions turns banding into fine noise, which the film grain hides.
                const int N = 10;
                float jitter = Hash(i.positionCS.xy + frac(_Time.y) * 17.0);
                float density = 0;
                for (int k = 0; k < N; k++)
                {
                    float t = tIn + segLen * (k + jitter) / N;
                    float3 p = camOS + d * t;
                    float s = saturate(-p.y / _Length);
                    float r = lerp(_RTop, _RBot, s);
                    float edge = pow(saturate(1 - length(p.xz) / r), _EdgeSoftness);
                    float height = smoothstep(0, _TopFade, s) * lerp(1, _BottomFalloff, s);
                    float2 around = p.xz / max(length(p.xz), 1e-3);       // seamless around the axis
                    float n = ValueNoise(around * 2.5 + float2(s * 3.0 - _Time.y * _NoiseSpeed, 0));
                    float nearFade = saturate(t / max(_NearFade, 1e-3));   // keeps the view readable from inside a beam
                    density += edge * height * nearFade * lerp(1 - _NoiseStrength, 1, n);
                }
                density /= N;
                float3 mid = camOS + d * tMid;

                half3 col = _Color.rgb * (_Intensity * chord * density);

                float4 midCS = TransformWorldToHClip(TransformObjectToWorld(mid));
                col = MixFogColor(col, half3(0, 0, 0), ComputeFogFactor(midCS.z));
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
