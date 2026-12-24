// Glowing ground: lava, poison, portals. Two moving layers of the same noise texture.
Shader "RuneTrap/Flow"
{
    Properties { _Color ("Dark", Color) = (0.3,0.03,0,1) _Hot ("Bright", Color) = (1,0.65,0.1,1) _MainTex ("Noise", 2D) = "white" {} _Speed ("Speed", Float) = 0.06 }
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Offset -1, -1
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            sampler2D _MainTex; fixed4 _Color, _Hot; float _Speed;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 world : TEXCOORD1; UNITY_FOG_COORDS(2) };
            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy * 2 - 1;
                o.world = mul(unity_ObjectToWorld, v.vertex).xz * 0.16;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                float t = _Time.y * _Speed;
                float a = tex2D(_MainTex, i.world + float2(t, t * 0.6)).r, b = tex2D(_MainTex, i.world * 1.7 - float2(t * 0.8, t)).r;
                float hot = smoothstep(0.42, 0.78, a * 0.55 + b * 0.55);
                float r = length(i.uv) + (a - 0.5) * 0.25;
                fixed4 c = lerp(_Color, _Hot, hot);
                c.rgb += _Hot.rgb * smoothstep(0.75, 0.95, r) * 0.35;
                c.a *= smoothstep(1.0, 0.9, r);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
}
