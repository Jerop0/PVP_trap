// Soldiers and weapons. Style 0 shows them as they were made. 1 = cloth or matt paint, 2 = metal, 3 = crystal, 4 = glowing lines.
// Cloth is recognised by its missing colour, so skin, flags and wood keep theirs.
Shader "RuneTrap/Paint"
{
    Properties
    {
        _Color ("Colour", Color) = (1,1,1,1)
        _MainTex ("Texture", 2D) = "white" {}
        _Noise ("Pattern", 2D) = "gray" {}
        _A ("Dark", Color) = (0,0,0,1)
        _B ("Middle", Color) = (0.5,0.5,0.5,1)
        _C ("Light", Color) = (1,1,1,1)
        _Style ("Style", Float) = 0
        _Own ("Pattern of the texture itself", Float) = 1
        _Scale ("Pattern size", Float) = 1
        _Low ("Darkest cloth", Float) = 0.02
        _High ("Lightest cloth", Float) = 0.35
        _Gloss ("Shine", Float) = 0.15
        _Flash ("Hit flash", Color) = (1,0.2,0.15,0)
        _Ghost ("Cloak", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200
        CGPROGRAM
        #pragma surface surf BlinnPhong addshadow vertex:vert nolightmap nodynlightmap nodirlightmap
        #pragma target 3.0
        sampler2D _MainTex, _Noise;
        fixed4 _Color, _A, _B, _C, _Flash;
        half _Style, _Own, _Scale, _Low, _High, _Gloss, _Ghost;
        // A phone passes at most ten values from the corners to the points, so only what is really needed is in here.
        struct Input { float2 uv_MainTex; float3 place; float3 worldPos; };

        void vert (inout appdata_full v, out Input o) { UNITY_INITIALIZE_OUTPUT(Input, o); o.place = v.vertex.xyz; }

        void surf (Input IN, inout SurfaceOutput o)
        {
            // The cloak lets only a few points through, so it needs no sorting.
            if (_Ghost > 0) { float3 p = floor(IN.worldPos * 70); clip(frac(sin(dot(p, float3(12.9898, 78.233, 37.719))) * 43758.5453) - _Ghost); }
            fixed4 t = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            half lum = dot(t.rgb, half3(0.3, 0.59, 0.11)), sat = max(t.r, max(t.g, t.b)) - min(t.r, min(t.g, t.b));
            half rim = 1 - saturate(dot(normalize(_WorldSpaceCameraPos - IN.worldPos), o.Normal));
            half3 c = t.rgb;
            half gloss = _Gloss;
            half3 glow = 0;
            if (_Style > 0.5)
            {
                half n = _Own > 0.5 ? saturate((lum - _Low) / (_High - _Low)) : sqrt(tex2D(_Noise, IN.place.zy * 2.6 * _Scale + IN.place.x * 0.7).r);
                if (_Own < 0.5 && _Style > 1.5 && _Style < 3.5) n = 0.55 + (n - 0.5) * 0.45;       // metal and crystal are calm
                half3 paint = n < 0.5 ? lerp(_A.rgb, _B.rgb, n * 2) : lerp(_B.rgb, _C.rgb, n * 2 - 1);
                half mask = _Own > 0.5 ? 1 - smoothstep(0.03, 0.09, sat - lum * 0.16) : 1;
                half shade = _Own > 0.5 ? 1 : lerp(0.65, 1.5, saturate(lum * 9));
                if (_Style > 1.5 && _Style < 2.5) { gloss = 0.9; shade *= 0.75 + rim * 0.8; }
                else if (_Style > 2.5 && _Style < 3.5) { gloss = 1; glow = _C.rgb * pow(rim, 2.5) * 0.9 + _B.rgb * 0.12; }
                else if (_Style > 3.5) { half line_ = smoothstep(0.045, 0.0, abs(n - 0.52)); glow = _C.rgb * line_ * 1.6; paint = lerp(_A.rgb, _B.rgb, smoothstep(0.55, 0.8, n) * 0.6); gloss = 0.6; }
                c = lerp(c, paint * shade, mask);
                glow *= mask;
            }
            o.Albedo = lerp(c, _Flash.rgb, _Flash.a * 0.5);
            o.Emission = glow + _Flash.rgb * _Flash.a * 0.25 + c * (1 - rim) * 0.16 + rim * rim * rim * half3(0.022, 0.026, 0.03);
            o.Gloss = gloss;
            o.Specular = 0.35;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
