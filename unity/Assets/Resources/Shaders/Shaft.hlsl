// What you see looking down the shaft of a hatch, see Hatch.shader.
#ifndef DEADSIX_SHAFT_INCLUDED
#define DEADSIX_SHAFT_INCLUDED

float ShaftDice(float2 p)
{
    float3 q = frac(p.xyx * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float ShaftNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(ShaftDice(i), ShaftDice(i + float2(1, 0)), f.x), lerp(ShaftDice(i + float2(0, 1)), ShaftDice(i + float2(1, 1)), f.x), f.y);
}

float ShaftClouds(float2 p)
{
    return ShaftNoise(p) * 0.5 + ShaftNoise(p * 2.3 + 17.0) * 0.3 + ShaftNoise(p * 5.1 + 41.0) * 0.2;
}

// at: on the opening. way: the way you look. box: half as wide, how deep, half as long. sky: the light from above. lamp: the light in the tunnel.
float3 Shaft(float3 at, float3 way, float3 box, float3 sky, float3 lamp, float smoke)
{
    way = normalize(way);
    way.y = min(way.y, -0.0005);
    float2 over = float2(abs(way.x) < 0.0001 ? 0.0001 : way.x, abs(way.z) < 0.0001 ? 0.0001 : way.z);
    float2 side = float2(over.x > 0.0 ? 1.0 : -1.0, over.y > 0.0 ? 1.0 : -1.0);
    float2 walls = max((side * box.xz - at.xz) / over, 0.0);
    float down = -(box.y + at.y) / way.y;
    float far = min(min(walls.x, walls.y), down);
    float3 hit = at + way * far;
    float3 normal;
    float2 uv;
    if (far == down)
    {
        normal = float3(0, 1, 0);
        uv = hit.xz;
    }
    else if (walls.x < walls.y)
    {
        normal = float3(-side.x, 0, 0);
        uv = float2(hit.z + side.x * 7.0, hit.y);
    }
    else
    {
        normal = float3(0, 0, -side.y);
        uv = float2(hit.x + side.y * 13.0, hit.y);
    }

    // concrete cast between boards, with rust and water running down it
    float clouds = ShaftClouds(uv * 3.1), grain = ShaftNoise(uv * 95.0);
    float3 color = float3(0.27, 0.255, 0.235) * (0.55 + 0.75 * clouds) * (0.86 + 0.28 * grain);
    if (normal.y < 0.5)
    {
        float board = frac(uv.y / 0.42);
        color *= 1.0 - 0.45 * smoothstep(0.035, 0.0, min(board, 1.0 - board));
        float run = smoothstep(0.52, 0.78, ShaftClouds(float2(uv.x * 9.0, uv.y * 0.55)));
        color = lerp(color, float3(0.075, 0.050, 0.032), run * 0.7);
    }
    else
        color *= 0.55;

    // the tunnel at the bottom
    float up = hit.y + box.y;
    float3 own = 0;
    bool door = normal.z < -0.5 && up < 1.95 && abs(hit.x) < 0.40;
    if (door)
    {
        float k = saturate(up / 1.95);
        own = lamp * (0.35 + 0.9 * smoothstep(0.1, 0.9, k) * (1.0 - smoothstep(0.93, 1.0, k))) * (0.8 + 0.4 * clouds);
        own *= smoothstep(0.40, 0.34, abs(hit.x));
        color *= 0.25;
    }

    // the ladder: two sides and a rung every 30 cm, in front of the wall at the back
    float plane_ = -box.z + 0.13;
    float t = (plane_ - at.z) / over.y;
    if (over.y < 0.0 && t > 0.0 && t < far)
    {
        float3 p = at + way * t;
        float beam = (abs(p.x) - 0.205) / 0.021;
        float rung = (frac(p.y / 0.30 + 0.5) - 0.5) * 0.30 / 0.014;
        bool isBeam = abs(beam) < 1.0, isRung = !isBeam && abs(rung) < 1.0 && abs(p.x) < 0.205;
        if (isBeam || isRung)
        {
            float bend = isBeam ? beam : rung;
            normal = normalize(isBeam ? float3(bend * (p.x > 0.0 ? 1.0 : -1.0), 0.0, sqrt(1.0 - bend * bend) + 0.01) : float3(0.0, bend, sqrt(1.0 - bend * bend) + 0.01));
            hit = p;
            up = hit.y + box.y;
            own = 0;
            float worn = ShaftNoise(p.xy * 60.0);
            color = lerp(float3(0.13, 0.060, 0.030), float3(0.36, 0.34, 0.31), isRung ? 0.35 + 0.5 * worn : 0.6 * worn);
        }
    }

    // light: from the opening, less and less further down, and from the tunnel
    float deep = -hit.y;
    float open = exp(-deep * 1.05) * (0.55 + 0.45 * saturate(normal.y + 0.6));
    float3 bulb = float3(0.0, 1.45 - box.y, box.z - 0.02), to = bulb - hit;
    float apart = dot(to, to) + 0.12;
    float glow = (0.25 + 0.75 * saturate(dot(normal, to / sqrt(apart)))) / apart * 0.75;
    float corner = min(box.x - abs(hit.x), box.z - abs(hit.z));
    float3 c = color * (sky * open + lamp * glow) * lerp(0.6, 1.0, smoothstep(0.0, 0.16, max(corner, normal.y * 0.05))) + own;
    return lerp(c, float3(0.10, 0.095, 0.09) * (sky + lamp * 0.35), smoke * saturate(0.35 + 0.5 * ShaftClouds(at.xz * 3.0 + smoke * 2.0)));
}
#endif
