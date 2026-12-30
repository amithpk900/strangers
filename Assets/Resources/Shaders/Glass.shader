// A mirror shows what the house looks like from behind the glass (drawn just before). When she no
// longer knows her own face, the three inks of the reflection come apart: _Split.
Shader "Strangers/Glass"
{
    SubShader
    {
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            sampler2D _Seen; float _Split;
            struct F { float4 pos : SV_POSITION; float4 s : TEXCOORD0; };
            F vert(float4 v : POSITION) { F o; o.pos = UnityObjectToClipPos(v); o.s = ComputeScreenPos(o.pos); return o; }
            float4 at(float2 p) { return tex2Dlod(_Seen, float4(p, 0, 0)); }
            float id(float2 p) { return fmod(at(p).r, 8.); }
            float4 frag(F v) : SV_Target
            {
                float2 p = v.s.xy / v.s.w; float4 c = at(p);
                if (_Split > 0.)
                {
                    float k = 0.;
                    if (abs(id(p + _Split * float2(.9, .35)) - 1.) < .25) k = 1.;
                    if (abs(id(p + _Split * float2(-1., .1)) - 2.) < .25) k = 2.;
                    if (abs(id(p + _Split * float2(.15, -1.)) - 3.) < .25) k = 3.;
                    c.r = floor(c.r / 8. + .01) * 8. + k;
                }
                return c;
            }
            ENDCG
        }
    }
}
