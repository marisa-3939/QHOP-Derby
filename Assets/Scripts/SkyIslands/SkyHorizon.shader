Shader "QHop/SkyHorizon" { SubShader { Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
 Pass { Cull Off ZWrite Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct V {float4 pos:SV_POSITION;float3 dir:TEXCOORD0;};
 V vert(float4 p:POSITION){V o;o.pos=TransformObjectToHClip(p.xyz);o.dir=p.xyz;return o;}
 float hash(float n){return frac(sin(n*132.7)*43758.545);}
 float4 frag(V i):SV_Target {
 float3 d=normalize(i.dir);float h=d.y;
 float3 col=lerp(float3(.67,.85,.96),float3(.16,.49,.85),smoothstep(-.08,.52,h));
 float az=atan2(d.x,d.z)*2.86;
 for(int j=0;j<2;j++){
 float x=az*(j+1)+j*2.4;float n=floor(x);
 float crest=-.06+j*.033+hash(n+3*j)*.05+.04*sqrt(saturate(1-pow(abs(frac(x)-.5)*2,2)));
 float veil=smoothstep(crest+.004,crest-.002,h)*smoothstep(-.28,-.08,h);
 col=lerp(col,j==0?float3(.88,.94,1):float3(.78,.89,.97),veil*.82);
 }
 return float4(col,1);}
 ENDHLSL
 } } }
