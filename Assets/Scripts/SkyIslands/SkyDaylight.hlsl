#ifndef QHOP_SKY_DAYLIGHT
#define QHOP_SKY_DAYLIGHT
float4 _CourseSun; // direction to the sun, lateral mist opacity (zero outside a course camera)
float3 _CourseShade, _CourseHorizon, _CourseZenith, _CourseCloud;

float3 CourseShade() { return _CourseSun.w>0 ? _CourseShade : float3(.40,.48,.64); }
float3 CourseHorizon() { return _CourseSun.w>0 ? _CourseHorizon : float3(.64,.84,.96); }
float3 CourseCloud() { return _CourseSun.w>0 ? _CourseCloud : float3(1,.98,.93); }

// Keep each polygon flat, with a cool skylight, a warm reflected underside and
// a directional key. Broad light patches break up long uninterrupted surfaces.
float3 CourseLight(float3 n, float3 world, float3 dir, float3 sun, float shadow) {
    float up=saturate(n.y*.5+.5);
    float3 fill=lerp(CourseShade()*.59+float3(.079,.045,.037),CourseShade()*1.10,up);
    float exposure=smoothstep(-.23,.89,dot(n,dir));
    float drift=sin(world.x*.058+world.z*.072)+.7*sin(world.z*.139-world.x*.041);
    float cloud=lerp(.73,1.04,smoothstep(-1.3,.8,drift));
    float3 key=sun*(.66*exposure+.045)*shadow*cloud;
    return fill*(.86+.14*shadow)+key;
}

// Gentle highlight roll-off keeps the snow faces and pale blossom petals distinct.
float3 CourseHighlights(float3 value) {
    float peak=max(value.r,max(value.g,value.b));
    float excess=max(0,peak-.82);
    return value*((min(.82,peak)+excess/(1+excess*5.1))/max(.0001,peak));
}
#endif
