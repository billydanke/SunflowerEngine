#version 460 core

layout(binding = 0) uniform sampler2D uSceneColor;
layout(binding = 1) uniform sampler2D uSceneDepth;

uniform mat4 uInverseViewProjection;
uniform vec3 uCamera;
uniform vec3 uSun;
uniform float uRadius;
uniform float uHeight;
uniform float uDensity;

in vec2 vUv;
out vec4 fragColor;

const vec2 densityFalloff = vec2(0.31, 0.105);

vec2 sphereInterval(vec3 origin, vec3 ray, float radius)
{
    float projection = dot(origin, ray);
    float discriminant = projection * projection - dot(origin, origin) + radius * radius;
    if (discriminant < 0.0)
        return vec2(1.0, -1.0);

    float halfLength = sqrt(discriminant);
    return vec2(-projection - halfLength, -projection + halfLength);
}

vec2 airDensity(float radius, vec2 scaleHeight)
{
    float altitude = max(radius - uRadius, 0.0);
    // Taper to zero at the top of the shell so its boundary has no visible edge.
    return max(exp(-altitude / scaleHeight) - exp(-1.0 / densityFalloff), 0.0);
}

vec3 transmittance(vec2 opticalDepth, vec3 rayleigh, float mie)
{
    return exp(-(rayleigh * opticalDepth.x + 1.12 * mie * opticalDepth.y));
}

vec3 sunlight(vec3 point, float radius, vec2 scaleHeight, vec3 rayleigh, float mie)
{
    float alongSun = dot(point, uSun);
    float elevation = alongSun / radius;
    float relativeRadius = uRadius / radius;
    float horizon = -sqrt(max(1.0 - relativeRadius * relativeRadius, 0.0));
    float visible = smoothstep(horizon - 0.012, horizon + 0.012, elevation);
    if (visible <= 0.0)
        return vec3(0.0);

    float outerRadius = uRadius + uHeight;
    float exitDistance = sqrt(max(outerRadius * outerRadius - radius * radius + alongSun * alongSun, 0.0)) - alongSun;
    float beforeClosest = max(-alongSun, 0.0);
    float closest = sqrt(radius * radius - beforeClosest * beforeClosest);
    float rising = max(elevation, 0.0);

    // Approximate the sun path around its densest point. Curvature keeps the
    // effective length finite at the horizon, where a flat air column diverges.
    vec2 effectiveLength = 2.0 * scaleHeight /
        (rising + sqrt(rising * rising + 2.0 * scaleHeight / closest));
    vec2 lightDepth = airDensity(closest, scaleHeight) *
        (min(effectiveLength, beforeClosest) + min(effectiveLength, max(exitDistance - beforeClosest, 0.0)));
    float twilight = (1.0 - smoothstep(0.03, 0.32, elevation)) * min(uDensity, 1.0);
    vec3 warmLight = mix(vec3(1.0), vec3(1.58, 0.62, 0.18), twilight);
    return visible * transmittance(lightDepth, rayleigh, mie) * warmLight;
}

void main()
{
    vec3 scene = texture(uSceneColor, vUv).rgb;
    vec2 ndc = vUv * 2.0 - 1.0;
    vec4 farPoint = uInverseViewProjection * vec4(ndc, 1.0, 1.0);
    vec3 ray = normalize(farPoint.xyz - uCamera * farPoint.w);
    vec2 segment = sphereInterval(uCamera, ray, uRadius + uHeight);
    float start = max(segment.x, 0.0);
    float end = segment.y;
    float depth = texture(uSceneDepth, vUv).r;
    bool hitTerrain = depth < 1.0;
    vec3 surface = vec3(0.0);

    if (hitTerrain)
    {
        // The engine uses zero-to-one clip depth; the sampled depth is already NDC z.
        vec4 hit = uInverseViewProjection * vec4(ndc, depth, 1.0);
        surface = hit.xyz / hit.w;
        end = min(end, dot(surface - uCamera, ray));
    }

    float sunAngle = dot(ray, uSun);
    float sunDisk = hitTerrain ? 0.0 : smoothstep(0.99965, 0.99980, sunAngle);
    if (end <= start && sunDisk == 0.0)
    {
        fragColor = vec4(scene, 1.0);
        return;
    }

    vec3 sceneLight = pow(scene, vec3(2.2)) + sunDisk * vec3(1.45, 1.22, 0.85);
    vec2 scaleHeight = uHeight * densityFalloff;
    vec3 rayleigh = uDensity * vec3(0.020, 0.048, 0.115);
    float mie = uDensity * 0.023;

    float surfaceRadius = length(surface);
    if (hitTerrain && surfaceRadius < uRadius + uHeight)
    {
        float day = smoothstep(-0.08, 0.25, dot(surface, uSun) / surfaceRadius);
        sceneLight *= mix(vec3(1.0), sunlight(surface, surfaceRadius, scaleHeight, rayleigh, mie), 0.32 * day);
    }

    const float pi = 3.14159265;
    const float g = 0.74;
    float rayleighPhase = (3.0 / (16.0 * pi)) * (1.0 + sunAngle * sunAngle);
    float miePhase = (1.0 - g * g) / (4.0 * pi * pow(1.0 + g * g - 2.0 * g * sunAngle, 1.5));

    const int steps = 8;
    float stepLength = max(end - start, 0.0) / float(steps);
    vec2 opticalDepth = vec2(0.0);
    vec3 scattered = vec3(0.0);
    if (stepLength > 0.0)
    {
        for (int step = 0; step < steps; ++step)
        {
            vec3 point = uCamera + ray * (start + (float(step) + 0.5) * stepLength);
            float radius = length(point);
            vec2 sampleDepth = airDensity(radius, scaleHeight) * stepLength;
            vec3 airLight = rayleigh * (sampleDepth.x * rayleighPhase) + mie * (sampleDepth.y * miePhase);
            scattered += airLight * sunlight(point, radius, scaleHeight, rayleigh, mie) *
                transmittance(opticalDepth + sampleDepth * 0.5, rayleigh, mie);
            opticalDepth += sampleDepth;
        }
    }

    vec3 color = sceneLight * transmittance(opticalDepth, rayleigh, mie) + 8.0 * scattered;
    fragColor = vec4(pow(max(color, vec3(0.0)), vec3(1.0 / 2.2)), 1.0);
}
