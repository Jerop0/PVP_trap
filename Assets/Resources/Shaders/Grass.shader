// Tall grass. It sways a little and bends away from the player's own hero, so nobody loses sight of themselves.
Shader "RuneTrap/Grass"
{
    Properties { _Color ("Colour", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+20" }
        Cull Off
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            fixed4 _Color;
            float4 _RuneHero;       // x, z of the own hero, set by the game
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; UNITY_FOG_COORDS(0) };
            v2f vert (appdata_full v)
            {
                v2f o;
                float3 w = mul(unity_ObjectToWorld, v.vertex).xyz;
                float tall = w.y;
                float sway = sin(_Time.y * 1.7 + w.x * 1.3 + w.z * 0.9) * 0.07 * tall;
                w.x += sway; w.z += sway * 0.5;
                float2 off = w.xz - _RuneHero.xy;
                float close = saturate(1 - length(off) / 1.7);
                w.xz += normalize(off + 0.001) * close * 0.55 * tall;
                w.y *= 1 - close * 0.5;
                o.pos = mul(UNITY_MATRIX_VP, float4(w, 1));
                half3 light = _LightColor0.rgb * (0.55 + 0.45 * saturate(tall)) + ShadeSH9(half4(0, 1, 0, 1)) * 0.6;
                o.color = fixed4(v.color.rgb * _Color.rgb * light * lerp(0.55, 1.15, saturate(tall)), 1);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }
            fixed4 frag (v2f i) : SV_Target { fixed4 c = i.color; UNITY_APPLY_FOG(i.fogCoord, c); return c; }
            ENDCG
        }
    }
    FallBack "Diffuse"
}
