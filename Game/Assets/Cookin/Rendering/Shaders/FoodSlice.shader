Shader "Cookin/Food Slice"
{
    Properties
    {
        _BaseColor ("Raw colour", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _State ("State", 2D) = "black" {}
        [NoScaleOffset] _Shape ("Shape", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+1" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
        CBUFFER_END
        TEXTURE2D(_State); SAMPLER(sampler_State);
        TEXTURE2D(_Shape); SAMPLER(sampler_Shape);
        #include "FoodLook.hlsl"

        struct Input { float4 position : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Between { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; float3 normal : TEXCOORD1; };

        Between Vertex(Input v)
        {
            UNITY_SETUP_INSTANCE_ID(v);
            Between o;
            o.clip = TransformObjectToHClip(v.position.xyz);
            o.uv = v.uv;
            o.normal = TransformObjectToWorldNormal(float3(0.0, 0.0, -1.0));
            return o;
        }

        void KeepFood(float2 uv) { clip(SAMPLE_TEXTURE2D(_Shape, sampler_Shape, uv).r - 0.5); }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float4 Fragment(Between i) : SV_Target
            {
                KeepFood(i.uv);
                float3 colour = FoodColour(_BaseColor.rgb, SAMPLE_TEXTURE2D(_State, sampler_State, i.uv));
                if (IsMeasuring()) return float4(colour, 1.0);
                Light light = GetMainLight();
                return float4(colour * (light.color * (0.35 + 0.45 * saturate(dot(i.normal, light.direction))) + SampleSH(i.normal)), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            Cull Off
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling
            #pragma fragment Fragment
            float Fragment(Between i) : SV_Target { KeepFood(i.uv); return i.clip.z; }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "DepthNormals" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling
            #pragma fragment Fragment
            float4 Fragment(Between i) : SV_Target { KeepFood(i.uv); return float4(normalize(i.normal), 0.0); }
            ENDHLSL
        }
    }
}
