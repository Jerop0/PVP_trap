// Soft two-step light, a thin rim and a hit flash. Vertex colours tint what is built in code; alpha 0 shines by itself.
Shader "RuneTrap/Toon"
{
    Properties
    {
        _Color ("Colour", Color) = (1,1,1,1)
        _MainTex ("Texture", 2D) = "white" {}
        _Emission ("Own light", Color) = (0,0,0,1)
        _Flash ("Hit flash", Color) = (0,0,0,0)
        _RimColor ("Rim", Color) = (0.45,0.6,0.9,1)
        _RimPower ("Rim width", Range(1,8)) = 3.5
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 150
        CGPROGRAM
        #pragma surface surf Step addshadow
        #pragma target 3.0
        sampler2D _MainTex;
        fixed4 _Color, _Emission, _Flash, _RimColor;
        half _RimPower;
        struct Input { float2 uv_MainTex; float3 viewDir; fixed4 color : COLOR; };

        half4 LightingStep (SurfaceOutput s, half3 lightDir, half atten)
        {
            half d = dot(s.Normal, lightDir) * 0.5 + 0.5;
            half l = smoothstep(0.38, 0.62, d) * 0.7 + d * 0.3;
            half4 c;
            c.rgb = s.Albedo * _LightColor0.rgb * (l * atten);
            c.a = s.Alpha;
            return c;
        }

        void surf (Input IN, inout SurfaceOutput o)
        {
            fixed4 t = tex2D(_MainTex, IN.uv_MainTex) * _Color * IN.color;
            half shine = saturate(1 - IN.color.a * 2);          // painted with alpha 0: lamps, runes, gun lights
            o.Albedo = lerp(t.rgb, _Flash.rgb, _Flash.a);
            half rim = pow(1 - saturate(dot(normalize(IN.viewDir), o.Normal)), _RimPower);
            o.Emission = (_Emission.rgb + shine * 1.3) * t.rgb + _RimColor.rgb * (rim * _RimColor.a * 0.55) + _Flash.rgb * (_Flash.a * 0.4);
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
