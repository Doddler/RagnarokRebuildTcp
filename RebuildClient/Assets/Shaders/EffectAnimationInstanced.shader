Shader "Ragnarok/EffectAnimationInstanced"
{
    Properties
    {
        _MainTex ("Atlas", 2D) = "white" {}
        _Frames ("Animation", 2D) = "black" {}
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("BlendSource", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("BlendDestination", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+10"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "ForceNoShadowCasting" = "True"
            "DisableBatching" = "True"
        }

        Cull Off
        Blend [_SrcBlend] [_DstBlend]
        ZWrite Off
        ZTest Always

        Pass
        {
            Tags{ "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_local_fragment _ MULTIPLY_ALPHA

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            Texture2D<float4> _Frames;

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _FrameOrigin)
            UNITY_INSTANCING_BUFFER_END(Props)

            struct appdata
            {
                float3 corner : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                v2f o = (v2f)0;
                float4 frame = UNITY_ACCESS_INSTANCED_PROP(Props, _FrameOrigin);
                if (v.corner.z >= frame.y)
                {
                    o.vertex.w = 1;
                    return o;
                }

                uint quad = (uint)frame.x + (uint)v.corner.z;
                uint columns = (uint)frame.z;
                uint2 origin = uint2(quad % columns * 5, quad / columns);
                float2 offset = _Frames.Load(int3(origin.x + 4, origin.y, 0)).xy;
                float4x4 localToWorld = GetObjectToWorldMatrix();
                localToWorld._m03_m13_m23 = mul(localToWorld, float4(offset, 0, 1)).xyz;

                uint row = (uint)v.corner.y;
                float4 pair = _Frames.Load(int3(origin.x + row, origin.y, 0));
                float4 rect = _Frames.Load(int3(origin.x + 2, origin.y, 0));
                float2 pos = v.corner.x > 0 ? pair.zw : pair.xy;

                o.vertex = TransformWorldToHClip(mul(localToWorld, float4(pos, 0, 1)).xyz);
                o.uv = float2(v.corner.x > 0 ? rect.z : rect.x, row > 0 ? rect.w : rect.y);
                o.color = _Frames.Load(int3(origin.x + 3, origin.y, 0));
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half4 col = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
#if MULTIPLY_ALPHA
                return col * i.color * i.color.a;
#else
                return col * i.color;
#endif
            }
            ENDHLSL
        }
    }
}
