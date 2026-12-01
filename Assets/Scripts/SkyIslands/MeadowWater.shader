Shader "QHop/MeadowWater" {
 Properties { [HideInInspector] _Cull("Depth pass culling",Float)=0 }
 SubShader { Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
 Pass {Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
 #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 struct V {float4 p:SV_POSITION;float2 facet:TEXCOORD0;float4 color:COLOR;float3 world:TEXCOORD1;float up:TEXCOORD2;};
 V vert(float4 p:POSITION,float3 normal:NORMAL,float4 c:COLOR,float2 facet:TEXCOORD0){
     V o;o.p=TransformObjectToHClip(p.xyz);o.world=TransformObjectToWorld(p.xyz);
     o.up=abs(TransformObjectToWorldNormal(normal).y);o.color=c;o.facet=facet;return o;
 }
 half4 frag(V i):SV_Target{
     float shadow=GetMainLight(TransformWorldToShadowCoord(i.world)).shadowAttenuation;
     if(i.color.a<.5)return half4(i.color.rgb*lerp(.63,1,shadow),1);
     float edge=i.facet.y-i.facet.x;
     float aa=max(.0001,fwidth(edge));
     float highlight=smoothstep(0,aa,edge);
     float3 rgb=i.color.rgb*(.90+.16*i.up)+highlight*float3(.055,.095,.11);
     return half4(rgb*lerp(.76,1,shadow),1);
 }
 ENDHLSL
 } UsePass "Universal Render Pipeline/Unlit/DepthOnly"
 UsePass "Universal Render Pipeline/Unlit/DepthNormalsOnly"
 } }
