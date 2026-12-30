// Second pass of the three-ink look: each ink is looked up with its own slide (more as drift rises),
// outlines are found where depth or direction jumps, and missing ink shows the paper behind.
Shader "Strangers/Print"
{
    Properties { _MainTex ("Seen", 2D) = "black" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            sampler2D _MainTex; float2 _Px; float3 _Paper, _Warm, _Light, _Dark, _OWarm, _OLight, _ODark, _OKey; float _Key;
            float4 at(float2 p) { return tex2Dlod(_MainTex, float4(p, 0, 0)); }
            float2 slid(float2 u, float3 o) { float2 c = (u - .5) / _Px; float s = sin(o.z), k = cos(o.z); return (float2(k * c.x + s * c.y, -s * c.x + k * c.y) - o.xy) * _Px + .5; }
            float ink(float2 p, float k)
            {
                float s = 0.;
                for (int i = 0; i < 4; i++) s += step(abs(fmod(at(p + (float2(i % 2, i / 2) - .5) * .5 * _Px).r, 8.) - k), .25);
                return s * .25;
            }
            float outline(float2 p)
            {
                float4 c = at(p); float cg = floor(c.r / 8. + .01), e = 0.;
                // Surfaces seen edge-on change depth quickly without being an edge.
                float lean = 1. - sqrt(max(0., 1. - dot(c.gb, c.gb))), width = _Px.y < .0008 ? 1.5 : 1.25;
                for (int i = 0; i < 8; i++)
                {
                    float a = i * .7854; float4 q = at(p + float2(cos(a), sin(a)) * _Px * width);
                    e += step(.05 + lean * .25, abs(q.a - c.a) / max(min(q.a, c.a), 1e-4)) + step(.45, distance(q.gb, c.gb)) + step(.5, abs(floor(q.r / 8. + .01) - cg));
                }
                return smoothstep(.5, 3., e);
            }
            float h(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float4 frag(v2f_img v) : SV_Target
            {
                float2 u = v.uv; float3 col = _Paper;
                col = lerp(col, _Warm, ink(slid(u, _OWarm), 1.));
                col = lerp(col, _Light, ink(slid(u, _OLight), 2.));
                col = lerp(col, _Dark, ink(slid(u, _ODark), 3.));
                col = lerp(col, _Dark, outline(slid(u, _OKey)) * _Key);
                col *= .95 + .08 * h(floor(u / _Px / 1.5));
                return float4(col, 1.);
            }
            ENDCG
        }
    }
}
