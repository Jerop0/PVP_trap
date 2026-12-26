// Ground and walls: one texture, painted shadows in the corners (vertex colours), sun and sky light.
Shader "RuneTrap/World"
{
    Properties { _Color ("Colour", Color) = (1,1,1,1) _MainTex ("Texture", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 150
        CGPROGRAM
        #pragma surface surf Lambert addshadow nolightmap nodynlightmap nodirlightmap
        #pragma target 3.0
        sampler2D _MainTex;
        fixed4 _Color;
        struct Input { float2 uv_MainTex; fixed4 color : COLOR; };
        void surf (Input IN, inout SurfaceOutput o)
        {
            fixed4 t = tex2D(_MainTex, IN.uv_MainTex) * _Color * IN.color;
            o.Albedo = t.rgb;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
