Shader "QHop/SkyFacet" {
 Properties { [HideInInspector] _Cull("Depth pass culling",Float)=0
 _Tint("Tint",Color)=(1,1,1,1) }
 SubShader { Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
 Pass { Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
 #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 #include "SkyDaylight.hlsl"
 struct In {float4 position:POSITION; float4 color:COLOR;};
 struct V {float4 position:SV_POSITION; float3 world:TEXCOORD0; float4 color:COLOR;};
 half4 _Tint;
 float _SkyMapView;
 V vert(In v){V o;o.world=TransformObjectToWorld(v.position.xyz);o.position=TransformWorldToHClip(o.world);o.color=v.color;return o;}
 half4 frag(V i):SV_Target {
 float3 n=normalize(cross(ddy(i.world),ddx(i.world)));
 n=dot(n,_WorldSpaceCameraPos-i.world)<0?-n:n;
 Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
 float3 light=CourseLight(n,i.world,sun.direction,sun.color,lerp(sun.shadowAttenuation,1,_SkyMapView));
 float3 col=i.color.rgb*_Tint.rgb*light;
 if(i.color.a<.6){
 float2 q=floor(float2(i.world.x*.86+i.world.z*.5,i.world.z*.86-i.world.x*.5)*6);
 float pebble=frac(sin(dot(q,float2(17.17,53.93)))*43758.5453);
 float grain=(pebble-.5)*.058+(sin(i.world.x*.38+i.world.z*.23)+sin(i.world.z*.61))*.019;
 // Retain enough neutral bounce for dark horses against sunset sand.
 col=lerp(col,i.color.rgb*_Tint.rgb,.27);
 col*=1+grain*(1-smoothstep(18,82,distance(i.world,_WorldSpaceCameraPos)));
 }
 return half4(CourseHighlights(col),1);}
 ENDHLSL
 } UsePass "QHop/MeadowStone/SKYCASTER" UsePass "Universal Render Pipeline/Unlit/DepthOnly"
 UsePass "Universal Render Pipeline/Unlit/DepthNormalsOnly"
 } }
