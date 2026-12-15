Shader "QHop/MeadowCloud" {
 Properties { [HideInInspector] _Cull("Depth pass culling",Float)=2 }
 SubShader { Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
 Pass { HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "SkyDaylight.hlsl"
 struct V {float4 p:SV_POSITION;float3 n:TEXCOORD0;float3 world:TEXCOORD1;};
 V vert(float4 p:POSITION,float3 n:NORMAL){V o;o.world=TransformObjectToWorld(p.xyz);o.p=TransformWorldToHClip(o.world);o.n=TransformObjectToWorldNormal(n);return o;}
 half4 frag(V i):SV_Target{
 float3 face=normalize(cross(ddy(i.world),ddx(i.world)));
 if(dot(face,_WorldSpaceCameraPos-i.world)<0)face=-face;
 float3 n=normalize(lerp(i.n,face,.42));
 float3 dir=_CourseSun.w>0?_CourseSun.xyz:normalize(float3(-.44,.85,-.35));
 float d=smoothstep(-.6,.68,dot(n,dir));
 float3 rgb=lerp(CourseShade(),CourseCloud()*1.09,d);
 return half4(lerp(rgb,CourseHorizon(),.19),1);}
 ENDHLSL } UsePass "Universal Render Pipeline/Unlit/DepthOnly"
 UsePass "Universal Render Pipeline/Unlit/DepthNormalsOnly"
 } }
