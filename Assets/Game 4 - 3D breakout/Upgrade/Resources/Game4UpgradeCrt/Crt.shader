// Post-process for the CRT screen (used by CrtScreen.cs, built-in render pipeline).
// Barrel curvature, scanlines, a little RGB fringe, phosphor glow, vignette and film grain.
// Lives in a Resources folder so Shader.Find still works in builds.
Shader "Hidden/Game4Upgrade/Crt"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
    }

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            float _Curvature;
            float _ScanlineStrength;
            float _ScanlineCount;
            float _Vignette;
            float _Aberration;
            float _Glow;
            float _Noise;
            float _Roll;
            float4 _BackColor;

            // Barrel distortion. The middle of each edge maps exactly onto the picture's edge,
            // so only the corners are pushed out (and get covered by the rounded glass corners).
            float2 Warp(float2 uv)
            {
                float2 p = uv * 2.0 - 1.0;
                p *= 1.0 + float2(p.y * p.y, p.x * p.x) * _Curvature;
                return p * 0.5 + 0.5;
            }

            float4 frag(v2f_img i) : SV_Target
            {
                float2 uv = Warp(i.uv);
                float2 uvc = saturate(uv);

                // Soft edge where the warped picture ends.
                float2 aa = _MainTex_TexelSize.xy * 1.5;
                float2 edge = min(uv, 1.0 - uv);
                float mask = saturate(edge.x / aa.x) * saturate(edge.y / aa.y);

                // RGB fringe grows towards the edges.
                float2 fromCentre = uvc - 0.5;
                float3 col;
                col.r = tex2D(_MainTex, saturate(uvc + fromCentre * _Aberration)).r;
                col.g = tex2D(_MainTex, uvc).g;
                col.b = tex2D(_MainTex, saturate(uvc - fromCentre * _Aberration)).b;

                // Phosphor glow: bright areas bleed a little into their surroundings.
                float2 o = _MainTex_TexelSize.xy * 2.5;
                float3 blur = tex2D(_MainTex, saturate(uvc + float2(o.x, 0.0))).rgb
                            + tex2D(_MainTex, saturate(uvc - float2(o.x, 0.0))).rgb
                            + tex2D(_MainTex, saturate(uvc + float2(0.0, o.y))).rgb
                            + tex2D(_MainTex, saturate(uvc - float2(0.0, o.y))).rgb;
                blur *= 0.25;
                col += blur * blur * _Glow;

                // Scanlines in screen space, so the lines stay a whole number of pixels apart.
                float wave = 0.5 + 0.5 * cos(i.uv.y * _ScanlineCount * 6.2831853);
                float scan = 1.0 - _ScanlineStrength * (1.0 - wave);
                col *= scan / (1.0 - 0.5 * _ScanlineStrength);

                // Darker towards the corners.
                float v = i.uv.x * i.uv.y * (1.0 - i.uv.x) * (1.0 - i.uv.y);
                col *= lerp(1.0, saturate(pow(v * 16.0, 0.25)), _Vignette);

                // Slow rolling brightness wave and a little grain.
                col *= 1.0 + _Roll * sin(i.uv.y * 6.0 - _Time.y * 1.5);
                float n = frac(sin(dot(i.uv * _MainTex_TexelSize.zw + _Time.y * 60.0, float2(12.9898, 78.233))) * 43758.5453);
                col += (n - 0.5) * _Noise;

                return float4(lerp(_BackColor.rgb, col, mask), 1.0);
            }
            ENDCG
        }
    }

    Fallback Off
}
