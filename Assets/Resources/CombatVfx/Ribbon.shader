Shader "Starfall/Combat Ribbon"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off Lighting Off
        Blend One One
        ColorMask RGB
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            struct Input { float4 position : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct Varying { float4 position : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            Varying Vert(Input input)
            {
                Varying output;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }
            fixed4 Frag(Varying input) : SV_Target
            {
                half edge = abs(input.uv.y * 2 - 1);
                half falloff = 1 - smoothstep(.12, 1, edge);
                return fixed4(input.color.rgb * (input.color.a * falloff * falloff), 0);
            }
            ENDCG
        }
    }
    Fallback Off
}
