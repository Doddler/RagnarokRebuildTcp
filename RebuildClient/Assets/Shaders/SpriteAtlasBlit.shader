Shader "Hidden/Ragnarok/SpriteAtlasBlit"
{
    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        float4 vert(uint id : SV_VertexID) : SV_POSITION
        {
            return GetFullScreenTriangleVertexPosition(id);
        }
        ENDHLSL

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            Texture2D<float4> _Atlas;
            float2 _Origin;

            float4 frag(float4 position : SV_POSITION) : SV_Target
            {
                return _Atlas.Load(int3(position.xy - _Origin, 0));
            }
            ENDHLSL
        }

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            Texture2DArray<float4> _Slices;
            int _Slice;

            float4 frag(float4 position : SV_POSITION) : SV_Target
            {
                return _Slices.Load(int4(position.xy, _Slice, 0));
            }
            ENDHLSL
        }

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            float4 frag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
