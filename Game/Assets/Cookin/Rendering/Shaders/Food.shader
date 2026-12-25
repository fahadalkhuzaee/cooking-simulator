Shader "Cookin/Food"
{
    Properties
    {
        _BaseColor ("Raw colour", Color) = (1, 1, 1, 1)
        _Glow ("Selected", Float) = 0
        _Slice ("Slice plane", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _Slice;
            float _Glow;
        CBUFFER_END
        #include "FoodLook.hlsl"

        struct Input
        {
            float4 position : POSITION;
            float3 normal : NORMAL;
            float4 state : TEXCOORD0;
        };

        struct Between
        {
            float4 clip : SV_POSITION;
            float3 world : TEXCOORD0;
            float3 normal : TEXCOORD1;
            float4 state : TEXCOORD2;
        };

        Between Vertex(Input v)
        {
            Between o;
            o.world = TransformObjectToWorld(v.position.xyz);
            o.clip = TransformWorldToHClip(o.world);
            o.normal = TransformObjectToWorldNormal(v.normal);
            o.state = v.state;
            return o;
        }

        // Hides everything in front of the slice.
        void CutAway(float3 world) { if (dot(_Slice.xyz, _Slice.xyz) > 0.5) clip(_Slice.w - dot(world, _Slice.xyz)); }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float4 Fragment(Between i) : SV_Target
            {
                CutAway(i.world);
                float3 normal = normalize(i.normal);
                float3 colour = FoodColour(_BaseColor.rgb, i.state);
                colour = lerp(colour, float3(1.0, 0.47, 0.05), _Glow * (IsMeasuring() ? 0.0 : 0.22));
                if (IsMeasuring())
                {
                    // Nearly flat light, so that colours can be read against the scale.
                    float facing = saturate(dot(normal, normalize(GetWorldSpaceViewDir(i.world))));
                    return float4(colour * (0.82 + 0.18 * facing), 1.0);
                }
                Light light = GetMainLight(TransformWorldToShadowCoord(i.world));
                float3 lit = light.color * saturate(dot(normal, light.direction)) * light.shadowAttenuation;
                AmbientOcclusionFactor shade = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.clip));
                return float4(colour * (lit * shade.directAmbientOcclusion + SampleSH(normal) * shade.indirectAmbientOcclusion), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;

            float4 ShadowVertex(Input v) : SV_POSITION
            {
                float3 world = TransformObjectToWorld(v.position.xyz), normal = TransformObjectToWorldNormal(v.normal);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(world, normal, _LightDirection)));
            }

            float4 Fragment() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            float Fragment(Between i) : SV_Target { CutAway(i.world); return i.clip.z; }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            float4 Fragment(Between i) : SV_Target { CutAway(i.world); return float4(normalize(i.normal), 0.0); }
            ENDHLSL
        }
    }
}
