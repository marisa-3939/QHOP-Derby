Shader "QHop/MeadowStone" {
 Properties { [HideInInspector] _Cull("Depth pass culling",Float)=0 }
 SubShader { Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
 Pass { Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
 #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 struct V {float4 pos:SV_POSITION; float3 world:TEXCOORD0; float4 color:COLOR;float height:TEXCOORD1;};
 V vert(float4 p:POSITION,float4 c:COLOR){V o;o.world=TransformObjectToWorld(p.xyz);o.pos=TransformWorldToHClip(o.world);o.color=c;o.height=p.y;return o;}
 half4 frag(V i):SV_Target{
 float3 n=normalize(cross(ddy(i.world),ddx(i.world)));
 if(dot(n,_WorldSpaceCameraPos-i.world)<0)n=-n;
 Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
 // Broad sky fill reaches down-facing ledges; the warm key still models each facet.
 float d=smoothstep(-.52,1.0,dot(n,sun.direction))*lerp(.64,1,sun.shadowAttenuation);
 float sky=saturate(.52+.48*n.y);
 float3 bounce=lerp(float3(.64,.67,.82),float3(.83,.89,.98),sky);
 float3 lit=i.color.rgb*(bounce+d*sun.color*.46);
 float wash=.5+.5*sin(dot(i.world,float3(.28,.53,.17))+.85*sin(i.world.z*.41));
 lit*=lerp(.96,1.04,wash)*lerp(.58,1,sun.shadowAttenuation);
 float below=smoothstep(2,23,-i.height);
 lit=lit*lerp(1,.91,below)+float3(.009,.014,.031)*below;
 return half4(lit,1);
 }
 ENDHLSL
 } Pass {
 Name "SKYCASTER"
 Tags { "LightMode"="ShadowCaster" }
 ZWrite On ColorMask 0 Cull Off
 HLSLPROGRAM
 #pragma vertex cast
 #pragma fragment depthOnly
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 float3 _LightDirection;
 float4 cast(float4 vertex:POSITION,float3 normal:NORMAL):SV_POSITION {
     float3 p=TransformObjectToWorld(vertex.xyz);
     float3 n=TransformObjectToWorldNormal(normal);
     n=dot(n,_LightDirection)<0?-n:n;
     float4 clip=TransformWorldToHClip(ApplyShadowBias(p,n,_LightDirection));
     #if UNITY_REVERSED_Z
     clip.z=min(clip.z,clip.w*UNITY_NEAR_CLIP_VALUE);
     #else
     clip.z=max(clip.z,clip.w*UNITY_NEAR_CLIP_VALUE);
     #endif
     return clip;
 }
 half4 depthOnly():SV_Target {return 0;}
 ENDHLSL
 } UsePass "Universal Render Pipeline/Unlit/DepthOnly"
 UsePass "Universal Render Pipeline/Unlit/DepthNormalsOnly"
 } }
