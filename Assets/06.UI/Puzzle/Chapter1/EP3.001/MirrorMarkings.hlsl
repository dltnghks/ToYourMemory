#ifndef MIRROR_MARKINGS_INCLUDED
#define MIRROR_MARKINGS_INCLUDED

float4 _LineMappingX;
float4 _LineMappingY;
float4 _DotMappingX;
float4 _DotMappingY;
float _LineVisible;
float _DotVisible;
float _MarkingEnabled;

float MirrorInside(float2 p, float2 lower, float2 upper)
{
    float2 mask = step(lower, p) * step(p, upper);
    return mask.x * mask.y;
}

float2 MirrorSourcePoint(float2 pixelPosition, float4 rowX, float4 rowY)
{
    return float2(dot(rowX.xy, pixelPosition) + rowX.z, dot(rowY.xy, pixelPosition) + rowY.z);
}

void MirrorMarkSamples(sampler2D tex, float2 uv, out float3 lineDelta, out float3 dotDelta,
    out float lineInside, out float dotInside, out float2 lineSource, out float2 dotSource)
{
    const float2 size = float2(1050.0, 730.0);
    float2 pixelPosition = uv * size;
    lineSource = MirrorSourcePoint(pixelPosition, _LineMappingX, _LineMappingY);
    dotSource = MirrorSourcePoint(pixelPosition, _DotMappingX, _DotMappingY);
    lineInside = MirrorInside(lineSource, float2(628.0, 332.0), float2(661.0, 367.0)) * _LineVisible;
    dotInside = MirrorInside(dotSource, float2(660.0, 286.0), float2(702.0, 326.0)) * _DotVisible;
    float3 glass = tex2D(tex, float2(620.5, 349.5) / size).rgb;
    lineDelta = (tex2D(tex, lineSource / size).rgb - glass) * lineInside;
    dotDelta = (tex2D(tex, dotSource / size).rgb - glass) * dotInside;
}

float3 MirrorBackground(sampler2D tex, float2 uv, float3 source)
{
    const float2 size = float2(1050.0, 730.0);
    float2 pixelPosition = uv * size;
    float original = max(MirrorInside(pixelPosition, float2(628.0, 332.0), float2(661.0, 367.0)),
        MirrorInside(pixelPosition, float2(660.0, 286.0), float2(702.0, 326.0)));
    float3 glass = tex2D(tex, float2(620.5, 349.5) / size).rgb;
    float3 lineDelta, dotDelta;
    float lineInside, dotInside;
    float2 lineSource, dotSource;
    MirrorMarkSamples(tex, uv, lineDelta, dotDelta, lineInside, dotInside, lineSource, dotSource);
    return lerp(source, lerp(source, glass, original) + lineDelta + dotDelta, _MarkingEnabled);
}
#endif
