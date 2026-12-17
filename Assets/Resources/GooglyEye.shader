Shader "QHop/GooglyEye"
{
    Properties { _Pupil("Pupil position", Vector) = (0,-0.43,0,0) }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Pupil;
            CBUFFER_END
            struct Varyings { float4 clipPos : SV_POSITION; float2 local : TEXCOORD0; half4 paint : COLOR; };
            Varyings vert(float3 pos : POSITION, float3 normal : NORMAL, half4 paint : COLOR)
            {
                Varyings o;
                o.clipPos = TransformObjectToHClip(pos);
                o.local = pos.xy;
                half light = saturate(dot(normal,half3(-.37,.64,.67)));
                o.paint = half4(lerp(half3(.47,.57,.71), 1.0.xxx,light),paint.a);
                return o;
            }
            float mask(float d, float limit)
            {
                return saturate(.5 + (limit-d) / max(.001, fwidth(d)));
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 q = i.local - _Pupil.xy;
                float2 a = abs(q);
                float oct = max(max(a.x,a.y), (a.x+a.y)*.707107);
                half3 color = lerp(i.paint.rgb,half3(.009,.013,.022), mask(oct,.423));
                float2 glint = abs(q-float2(-.135,.15));
                color = lerp(color,1.0.xxx,mask(glint.x+glint.y,.145));
                return half4(lerp(half3(.035,.042,.06)*i.paint.rgb, color, i.paint.a),1);
            }
            ENDHLSL
        }
    }
}
