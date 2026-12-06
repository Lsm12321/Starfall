Shader "Starfall/Cinder Lane"
{
    Properties { _MainTex ("Energy masks", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off Lighting Off
        Blend One One
        ColorMask RGB
        Pass
        {
            // The world camera clears stencil with depth each frame. Reserve bits 0-1.
            Stencil { Ref 2 ReadMask 3 WriteMask 3 Comp Greater Pass IncrSat }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _VisibleLength;
            struct Vertex { float4 position : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct Varying { float4 position : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            Varying vert(Vertex v)
            {
                Varying o;
                o.position = UnityObjectToClipPos(v.position);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }
            half flame(float2 uv)
            {
                // Flame cell (2, 2) in the 4 x 4 combat atlas. Inset matches CombatVfx.Layer.
                return tex2D(_MainTex, .5015 + saturate(uv) * .247).a;
            }
            fixed4 frag(Varying i) : SV_Target
            {
                half edge = abs(i.uv.y * 2 - 1);
                half core = 1 - smoothstep(.03, .26, edge);
                half halo = 1 - smoothstep(.12, .94, edge);
                // World-space falloff keeps a growing trail soft from its first visible frame.
                float nearestEnd = min(i.uv.x, 1 - i.uv.x) * _VisibleLength;
                half ends = smoothstep(0, .8, nearestEnd);
                half textureGlow = flame(i.uv) + .42 * flame(1 - i.uv);
                half3 hot = lerp(i.color.rgb, half3(1,1,1), .55);
                half3 light = .60 * i.color.a * ends * (hot * core * core + i.color.rgb * (.36 * halo * halo + textureGlow));
                // Transparent edges must leave the pixel available to the next lane.
                clip(max(light.r, max(light.g, light.b)) - .003);
                return fixed4(light, 0);
            }
            ENDCG
        }
    }
    Fallback Off
}
