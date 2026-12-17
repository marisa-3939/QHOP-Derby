Shader "QHop/SkyHorizon" {
 SubShader { Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
 Pass { Cull Off ZWrite Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "SkyDaylight.hlsl"
 struct V {float4 pos:SV_POSITION;float3 dir:TEXCOORD0;};
 V vert(float4 p:POSITION){V o;o.pos=TransformObjectToHClip(p.xyz);o.dir=p.xyz;return o;}

 // Periodic, piecewise linear silhouettes. All three banks meet at the azimuth seam.
 float Ridge(float angle,float count,float seed){
     float u=angle*count;
     float2 cell=frac((floor(u)+float2(0,1))/count)*count;
     float2 h=frac(sin(round(cell)*31.73+seed)*4371.3);
     return lerp(h.x,h.y,frac(u));
 }
 float4 frag(V i):SV_Target {
     float3 d=normalize(i.dir);
     float3 zenith=_CourseSun.w>0?_CourseZenith:float3(.095,.39,.84);
     float3 horizon=CourseHorizon();
     float3 sun=_CourseSun.w>0?_CourseSun.xyz:normalize(float3(.56,.67,-.49));
     float facing=saturate(dot(d,sun));
     float glow=pow(facing,8);
     float3 light=CourseCloud();
     float3 col=lerp(horizon,zenith,smoothstep(-.05,.36,d.y));
     col=lerp(col,zenith*.59,smoothstep(.28,1,d.y));
     col=lerp(col,light,.38*glow);
     col+=light*(.14*pow(facing,110)+.55*smoothstep(.99845,.99872,facing));

     float az=atan2(d.x,d.z)/6.2831853+.5;
     [unroll] for(int j=0;j<3;j++){
         float low=Ridge(az,13+j*4,8.3+j);
         float ridge=Ridge(az,53+21*j,3.2+j);
         float crest=.055-.042*j-.12*(1-low)+ridge*.044+.014*Ridge(az,149+10*j,9.3+j);
         float edge=crest-d.y;
         float mask=smoothstep(-.0008,.0008,edge)*smoothstep(-.24,-.08,d.y);
         float3 shade=lerp(zenith,horizon,.56+.11*j);
         float3 bank=lerp(shade,light,saturate(.76-.19*j+glow*.2-6*edge+.18*ridge));
         bank=lerp(bank,light,.44*(1-smoothstep(.003,.012,edge)));
         col=lerp(col,bank,mask*(.36+.17*j));
     }
     return float4(col,1);
 }
 ENDHLSL
 } } }
