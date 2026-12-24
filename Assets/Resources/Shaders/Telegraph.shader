// Danger shapes on the ground. A solid outline, moving stripes and a filling sweep:
// readable without colour, and never switched off by low graphics.
Shader "RuneTrap/Telegraph"
{
    Properties
    {
        _Color ("Colour", Color) = (1,0.3,0.15,1)
        _Shape ("0 circle, 1 lane, 2 flame wedges, 3 ring, 4 cone, 5 marker", Float) = 0
        _Fill ("Countdown", Range(0,1)) = 0
        _Aspect ("Length / width", Float) = 1
        _Angle ("Cone half angle", Float) = 0.6
        _Stripes ("Stripes", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Offset -2, -2
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            fixed4 _Color; float _Shape, _Fill, _Aspect, _Angle, _Stripes;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy * 2 - 1; return o; }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 p = i.uv;
                float r = length(p), edge = 0, body = 0, fill = 0;
                float turn = atan2(-p.x, p.y);
                if (turn < 0) turn += 6.2831853;
                if (_Shape < 0.5)                       // circle
                {
                    clip(1 - r);
                    edge = smoothstep(0.93, 0.95, r) + smoothstep(0.02, 0, abs(r - _Fill)) * step(0.02, _Fill);
                    fill = step(r, _Fill); body = 1;
                }
                else if (_Shape < 1.5)                  // lane, along +y
                {
                    float2 d = float2(1 - abs(p.x), (1 - abs(p.y)) * _Aspect);
                    edge = step(min(d.x, d.y), 0.1);
                    fill = step(p.y * 0.5 + 0.5, _Fill); body = 1;
                    float arrow = frac((p.y * _Aspect - abs(p.x)) * 0.5 - _Time.y * 1.4);
                    edge += step(arrow, 0.14) * 0.5;
                }
                else if (_Shape < 2.5)                  // three burning wedges
                {
                    clip(1 - r);
                    float a = fmod(turn, 2.0943951);
                    clip(0.9 - a);
                    float side = min(a, 0.9 - a) * r;
                    edge = step(side, 0.02) + smoothstep(0.96, 0.98, r); body = 1; fill = _Fill;
                }
                else if (_Shape < 3.5)                  // shockwave with three gaps
                {
                    clip(1 - r);
                    float a = fmod(turn, 2.0943951);
                    float gap = min(a, 2.0943951 - a);
                    clip(gap - 0.376);
                    float band = abs(r - _Fill);
                    edge = smoothstep(0.06, 0.03, band); body = smoothstep(0.16, 0, band) * step(r, _Fill); fill = 1;
                    clip(edge + body - 0.01);
                }
                else if (_Shape < 4.5)                  // cone along +y
                {
                    clip(1 - r);
                    float a = abs(atan2(p.x, p.y));
                    clip(_Angle - a);
                    edge = step((_Angle - a) * r, 0.025) + smoothstep(0.95, 0.97, r); body = 1; fill = step(r, _Fill);
                }
                else                                    // friendly marker: two thin rings and ticks
                {
                    clip(1 - r);
                    float tick = step(0.7, frac(turn * 1.9098593 + _Time.y * 0.15));
                    edge = smoothstep(0.94, 0.96, r) + smoothstep(0.8, 0.82, r) * (1 - smoothstep(0.86, 0.88, r)) * tick;
                    body = 0.5; fill = step(r, _Fill);
                }
                float stripe = step(0.6, frac((p.x + p.y) * 3 + _Time.y * 0.5)) * _Stripes;
                float alpha = saturate(saturate(edge) * 0.95 + body * (0.14 + stripe * 0.13 + fill * 0.3));
                return fixed4(_Color.rgb * (1 + saturate(edge) * 0.35), alpha * _Color.a);
            }
            ENDCG
        }
    }
}
