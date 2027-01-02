// Multiplies the picture by itself, which is the darkening the old cavifree cavity pass gave (without its edge lines).
// Done entirely by blending: no picture copy, no depth or normals.
Shader "Warehouse/SquareDarken"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "SquareDarken"
            ZTest Always
            ZWrite Off
            Cull Off
            Blend Zero DstColor, Zero One

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Vert(uint id : SV_VertexID) : SV_POSITION
            {
                float2 uv = float2((id << 1) & 2, id & 2);
                return float4(uv * 2.0 - 1.0, 0.0, 1.0);
            }

            half4 Frag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
