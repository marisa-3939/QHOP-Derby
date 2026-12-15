Shader "QHop/Route Haze" {
 Properties {
    [HideInInspector] _RouteDistance("Route distance and mountain mask",2D)="black"{}
    [HideInInspector] _RouteUV("Route field mapping",Vector)=(0,0,1,1)
    [HideInInspector] _HazeRange("Haze range",Vector)=(0,1,0,0)
 }
 SubShader { Tags { "RenderPipeline"="UniversalPipeline" }
 Pass {
    Cull Off ZWrite Off ZTest Always
    Blend SrcAlpha OneMinusSrcAlpha
    ColorMask RGB
    HLSLPROGRAM
    #pragma vertex Vert
    #pragma fragment Frag
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
    #include "SkyDaylight.hlsl"
    TEXTURE2D(_RouteDistance); SAMPLER(sampler_RouteDistance);
    float4 _RouteUV, _HazeRange;
    float4x4 _WorldToRoute;
    half4 Frag(Varyings input):SV_Target {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
        float2 uv=GetNormalizedScreenSpaceUV(input.positionCS);
        float depth=SampleSceneDepth(uv);
        #if UNITY_REVERSED_Z
            if(depth<=0)discard;
        #else
            if(depth>=1)discard;
            depth=lerp(UNITY_NEAR_CLIP_VALUE,1,depth);
        #endif
        float3 world=ComputeWorldSpacePosition(uv,depth,UNITY_MATRIX_I_VP);
        float2 local=mul(_WorldToRoute,float4(world,1)).xz;
        float2 field=SAMPLE_TEXTURE2D(_RouteDistance,sampler_RouteDistance,(local-_RouteUV.xy)*_RouteUV.zw).rg;
        float travel=distance(world,_WorldSpaceCameraPos)*(1-unity_OrthoParams.w);
        float lateral=smoothstep(_HazeRange.x,_HazeRange.y,field.r);
        float mist=_CourseSun.w>0?_CourseSun.w:_HazeRange.z;
        float haze=mist*lateral*(1-.82*field.g)*lerp(.32,1,smoothstep(42,150,travel)+unity_OrthoParams.w);
        float air=smoothstep(95,420,travel)*.84*(1-.52*field.g);
        float3 veil=lerp(CourseHorizon(),CourseCloud(),.13);
        return half4(veil,1-(1-haze)*(1-air));
    }
    ENDHLSL
 } }
}
