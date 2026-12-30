// First pass of the three-ink look: for each pixel, which ink it is, which way it faces, and how far away it is.
// Red holds outline group * 8 + ink. Specks belong to no ink but keep their outline group, so they get no outlines of their own.
Shader "Strangers/Ink"
{
    Properties { _MainTex ("Picture", 2D) = "white" {} }
    SubShader
    {
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ SKINNED PICTURE
            #pragma target 3.5
            #include "UnityCG.cginc"
            sampler2D _MainTex; float _Missing;
            struct A { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float2 ink : TEXCOORD1; float3 rest : TEXCOORD2; float3 restN : TEXCOORD3; };
            struct F { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float ink : TEXCOORD1; float3 p : TEXCOORD2; float3 n : TEXCOORD3; float3 w : TEXCOORD4; float3 wn : TEXCOORD5; };
            F vert(A v)
            {
                F o; o.pos = UnityObjectToClipPos(v.vertex); o.p = UnityObjectToViewPos(v.vertex.xyz);
                o.n = mul((float3x3)UNITY_MATRIX_V, UnityObjectToWorldNormal(v.normal)); o.uv = v.uv; o.ink = v.ink.x;
                #ifdef SKINNED
                o.w = v.rest; o.wn = v.restN;
                #else
                o.w = v.vertex.xyz; o.wn = v.normal;
                #endif
                return o;
            }
            float h(float2 p) { p = frac(p * float2(.1031, .1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x * 43.7); }
            // Specks sit on the surfaces. Their size follows the distance, fading between two sizes.
            float speck(float2 p, float cell, float amt)
            {
                float2 g = p / cell, i = floor(g), f = frac(g), c = .3 + .4 * float2(h(i + 3.), h(i + 7.));
                return step(h(i + 11.), amt) * step(length((f - c) * float2(1., 1.3)), .08 + .2 * h(i + 17.));
            }
            float4 frag(F v) : SV_Target
            {
                // Both sides are drawn: turn the direction to the side that is seen.
                float3 n = normalize(v.n), face = cross(ddx(v.p), ddy(v.p));
                if (dot(face, v.p) > 0) face = -face;
                if (dot(n, face) < 0) n = -n;
                float id = floor(v.ink + .5), group = id, dist = -v.p.z;
                #ifdef PICTURE
                float3 m = tex2D(_MainTex, v.uv).rgb;
                id = m.r > m.g && m.r > m.b ? 1. : m.b > m.g ? 3. : 2.; group = 5.;
                #endif
                float3 a = abs(v.wn);
                float2 s = a.y > .6 ? v.w.xz : a.x > .6 ? v.w.zy : v.w.xy;
                float l = log2(max(dist, .25) * 2.), k = frac(l), c0 = .011 * exp2(floor(l));
                if (speck(s, c0, _Missing * (1. - k)) + speck(s, c0 * 2., _Missing * k) > 0. && id > 0.) id = 4.;
                return float4(group * 8. + id, n.x, n.y, dist);
            }
            ENDCG
        }
    }
}
