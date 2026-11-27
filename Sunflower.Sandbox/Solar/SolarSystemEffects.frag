#version 460 core

layout(binding = 0) uniform sampler2D uSceneColor;
layout(binding = 1) uniform sampler2D uSceneDepth;

uniform mat4 uInverseViewProjection;
uniform vec3 uRay;
uniform float uDepthSpan;
uniform float uStarRadius;
uniform float uBodyCount;
uniform vec3 uCenters[8];
uniform vec3 uLayers[8]; // surface radius, atmosphere thickness, density

in vec2 vUv;
out vec4 fragColor;

vec3 compositeStar(vec3 color, vec3 origin, inout float sceneDistance)
{
    float centerDistance = dot(-origin, uRay);
    vec3 lateral = origin + centerDistance * uRay;
    float radius = length(lateral) / uStarRadius;
    if (radius <= 1.0)
    {
        float facing = sqrt(max(1.0 - radius * radius, 0.0));
        float surfaceDistance = centerDistance - uStarRadius * facing;
        if (surfaceDistance < sceneDistance)
        {
            sceneDistance = surfaceDistance;
            return mix(vec3(1.0, 0.53, 0.16), vec3(1.0, 0.98, 0.83), smoothstep(0.0, 1.0, facing));
        }
    }
    else if (radius < 3.5 && centerDistance < sceneDistance)
    {
        float altitude = radius - 1.0;
        float halo = 0.48 * exp(-6.0 * altitude) + 0.29 * exp(-2.25 * altitude);
        halo *= 1.0 - smoothstep(2.4, 3.5, radius);
        return color + halo * vec3(1.0, 0.63, 0.28);
    }

    return color;
}

void main()
{
    vec3 color = texture(uSceneColor, vUv).rgb;
    float sceneDistance = texture(uSceneDepth, vUv).r * uDepthSpan;
    vec3 origin = (uInverseViewProjection * vec4(vUv * 2.0 - 1.0, 0.0, 1.0)).xyz;
    color = compositeStar(color, origin, sceneDistance);

    for (int i = 0; i < int(uBodyCount); ++i)
    {
        vec3 center = uCenters[i];
        vec3 layer = uLayers[i];
        float outerRadius = layer.x + layer.y;
        float closest = dot(center - origin, uRay);
        vec3 offset = origin + closest * uRay - center;
        float lateralSquared = dot(offset, offset);
        if (lateralSquared >= outerRadius * outerRadius)
            continue;

        float halfChord = sqrt(outerRadius * outerRadius - lateralSquared);
        float start = max(closest - halfChord, 0.0);
        float stop = min(closest + halfChord, sceneDistance);
        if (lateralSquared < layer.x * layer.x)
            stop = min(stop, closest - sqrt(layer.x * layer.x - lateralSquared));
        if (stop <= start)
            continue;

        // Sample only visible air. Opaque geometry in the depth buffer clips the halo.
        const int samples = 4;
        float stepLength = (stop - start) / float(samples);
        vec3 sun = normalize(-center);
        vec3 glow = vec3(0.0);
        float weight = 0.0;
        for (int sampleIndex = 0; sampleIndex < samples; ++sampleIndex)
        {
            float distance = start + (float(sampleIndex) + 0.5) * stepLength;
            vec3 point = offset + (distance - closest) * uRay;
            float altitude = clamp((length(point) - layer.x) / layer.y, 0.0, 1.0);
            float air = exp(-2.8 * altitude) - exp(-2.8);
            float sunAngle = dot(normalize(point), sun);
            float day = smoothstep(-0.28, 0.35, sunAngle);
            float dusk = 1.0 - smoothstep(-0.10, 0.42, sunAngle);
            vec3 tint = mix(vec3(0.30, 0.66, 1.0), vec3(1.0, 0.52, 0.23), dusk * 0.48);
            float litAir = air * (0.05 + 0.95 * day);
            glow += tint * litAir;
            weight += litAir;
        }

        float opacity = 1.0 - exp(-weight * stepLength * layer.z * 0.48 / layer.y);
        color = mix(color, glow / max(weight, 0.0001), opacity);
    }

    fragColor = vec4(color, 1.0);
}
