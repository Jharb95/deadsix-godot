// How everything in the loot city looks, ported from maps/city/*.gdshader. One set of functions for all of it: which
// picture and which numbers a corner uses is a number it carries. CityMap.cs hands over the pictures and the numbers;
// tools/unity/pack_city.py writes them. Used by City.shader, and drawn without Unity by tools/unity/draw_city.py.
#ifndef DEADSIX_CITY
#define DEADSIX_CITY

#define SURFACE 0
#define PROP 1
#define CAR 2
#define GLOW 3
#define PAINT 4
#define CHAIN 5

TEXTURE2D_ARRAY(_CitySurfaces);         // colors of walls, roads and floors
TEXTURE2D_ARRAY(_CitySurfaceDetail);    // red, green: how it bends; blue: how rough it is
TEXTURE2D_ARRAY(_CityModels);           // the same for furniture and street things
TEXTURE2D_ARRAY(_CityModelDetail);
TEXTURE2D(_CityPatches);                // soft blotches
TEXTURE2D(_CitySkyPicture);
TEXTURE3D(_CityOutside);                // red: how much sky reaches a spot, green: warm lamps, blue: white lamps, as square roots
TEXTURE3D(_CityInside);
SAMPLER(sampler_CitySurfaces);          // repeats, sharp at an angle
// A sampler named after a picture only works in a shader that also looks at that picture, or Unity refuses the shader and
// draws it pink. The others go by what they do: these two are in Unity's own GlobalSamplers.hlsl.
#define CITY_REPEATS sampler_TrilinearRepeat
#define CITY_ENDS sampler_LinearClamp      // doesn't repeat

#define LOOKS 128
#define ROOMS 48
float4 _CityLook[LOOKS * 4];            // see sort_looks in pack_city.py
float4 _CityRoom[ROOMS * 6];            // home (and its turn), corner of its block of light, where that lies among the others, its cells, two lamp colors

float _CityFlat;                        // 1 while the picture for the map is taken: the same light everywhere

static const float3 SkyLight = float3(0.23, 0.32, 0.56);
static const float LampLight = 1.5;
static const float Pi = 3.14159265;

struct Surf
{
    float3 color, normal, glow, light;  // light: from the sky and from lamps that aren't real lights
    float rough, metal, sky, alpha;     // sky: how much of it this spot sees
};

// The city was made in Godot: there x goes the other way.
float3 Flip(float3 v) { return float3(-v.x, v.yz); }

// The corners say how far down a picture they are, as in the model files. Unity counts from the bottom row up. Without this
// every picture is upside down: nobody sees that on a wall, but a chair gets pieces of leather where its legs should be.
float2 Down(float2 uv) { return float2(uv.x, 1.0 - uv.y); }

float Hash(float2 p)
{
    float3 q = frac(p.xyx * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float4 Blotch(float2 uv) { return SAMPLE_TEXTURE2D(_CityPatches, CITY_REPEATS, uv); }

// ================================================================= light worked out ahead of time
/// at, n and eye the Godot way round
float3 Cells(float3 at, float3 n, float3 eye, int room)
{
    float3 c, p;
    if (room > 0)
    {
        float4 home = _CityRoom[room * 6], from = _CityRoom[room * 6 + 1];
        p = at + n * 0.42 + normalize(eye - at) * 0.3 - home.xyz;       // a little toward the eye: corners would show the room next door
        float s = sin(-home.w), k = cos(-home.w);
        p = float3(p.x * k + p.z * s, p.y, p.z * k - p.x * s);
        p = clamp((p - from.xyz) / 0.5, 0.5, _CityRoom[room * 6 + 3].xyz - 0.5) + _CityRoom[room * 6 + 2].xyz;
        c = SAMPLE_TEXTURE3D_LOD(_CityInside, CITY_ENDS, p / float3(256, 42, 379), 0).rgb;
        c *= c;
        return float3(max(c.r, 0.14), c.gb);            // never pitch dark
    }
    p = at + n * 1.2;
    c = SAMPLE_TEXTURE3D_LOD(_CityOutside, CITY_ENDS, (p - float3(-264, -4, -224)) / float3(528, 48, 448), 0).rgb;
    return lerp(c * c, float3(1, 0, 0), smoothstep(40.0, 44.0, p.y));
}

float3 LightOf(float3 cells, float3 n, int room)
{
    float3 lamps = _CityRoom[room * 6 + 4].rgb * cells.g + _CityRoom[room * 6 + 5].rgb * cells.b;
    return lerp(SkyLight * cells.r * (0.8 + 0.3 * n.y) + lamps * LampLight, 0.85, _CityFlat);
}

// ================================================================= surfaces
/// Bends the normal by a picture laid with these texture coordinates.
float3 Bend(float3 n, float3 at, float2 uv, float2 bend)
{
    float3 dx = ddx(at), dy = ddy(at);
    float2 ux = ddx(uv), uy = ddy(uv);
    float3 a = cross(dy, n), b = cross(n, dx);
    float side = dot(dx, a) < 0.0 ? -1.0 : 1.0;
    float3 t = (a * ux.x + b * uy.x) * side, u = (a * ux.y + b * uy.y) * side;
    float size = max(dot(t, t), dot(u, u));
    if (size < 1e-12)
        return n;
    size = rsqrt(size);
    return normalize(t * (size * bend.x) - u * (size * bend.y) + n * sqrt(max(0.05, 1.0 - dot(bend, bend))));
}

void Surface(inout Surf s, float3 at, float3 n, float4 tint, float2 uv, int look)
{
    float4 a = _CityLook[look * 4], b = _CityLook[look * 4 + 1], c = _CityLook[look * 4 + 2], d = _CityLook[look * 4 + 3];
    float2 place = uv * d.z;                            // in metres
    float4 soft = Blotch(place / 9.0), wide = Blotch(place / 31.0 + 0.37);
    // At shallow angles a pixel covers many asphalt texels. Integrate a
    // broader mip footprint for the colour and normal maps together. Leave
    // close materials, other renderers and the map on their original samples.
    #if defined(DSG_FILTER_CITY_SURFACES)
    float patchSize = max(length(ddx(at)),length(ddy(at)));
    float bias = (_CityFlat < .5 && _DSGCityFinish > .5 && (_DSRoamSky.x > 0 || _DSRoamSky.z > 0 || _DSGCityFinish > 1.5))
        ? smoothstep(.0025,.014,patchSize) * (n.y > .94 && a.y < .5 && d.z > 2.6 ? 1.15 : .30) : 0;
    #define CITY_LAYER(tex,coord) SAMPLE_TEXTURE2D_ARRAY_BIAS(tex, sampler_CitySurfaces, Down(coord), a.y, bias)
    #else
    #define CITY_LAYER(tex,coord) SAMPLE_TEXTURE2D_ARRAY(tex, sampler_CitySurfaces, Down(coord), a.y)
    #endif
    float3 color = CITY_LAYER(_CitySurfaces,uv).rgb;
    float3 detail = CITY_LAYER(_CitySurfaceDetail,uv).rgb;
    if (d.y > 0.5)                                      // a second copy, turned, in patches: hides that the picture repeats
    {
        float2 uv2 = float2(uv.y, -uv.x) * 0.83 + 0.41;
        float k = smoothstep(0.42, 0.58, soft.g);
        color = lerp(color, CITY_LAYER(_CitySurfaces,uv2).rgb, k);
        float3 other = CITY_LAYER(_CitySurfaceDetail,uv2).rgb;
        detail = lerp(detail, float3(1.0 - other.g, other.r, other.b), k);
    }
    #undef CITY_LAYER
    color *= b.rgb * tint.rgb;
    float big = (soft.r + wide.r - 1.0) * b.w;
    color *= 1.0 + big * 1.6;
    float dirt = 0.0;
    if (abs(n.y) < 0.6)
    {
        dirt += c.x * smoothstep(0.52, 0.80, Blotch(float2(place.x / 2.3, place.y / 26.0)).b) * (0.4 + wide.g);
        dirt += c.y * smoothstep(0.85, -0.05, at.y + (soft.b - 0.5) * 1.1);
    }
    dirt = clamp(dirt, 0.0, 0.85);
    color = lerp(color, color * float3(0.36, 0.33, 0.29), dirt);
    float rough = clamp(detail.b * a.z - big * 0.25 + dirt * 0.1, 0.05, 1.0);
    // damp ground: water stands in the low spots, the rest is just darker
    float wet = 1.0 - tint.a;
    float pool = wet * smoothstep(0.50, 0.66, soft.r * 0.6 + wide.b * 0.4);
    s.color = color * (1.0 - 0.42 * wet - 0.2 * pool);
    s.rough = lerp(lerp(rough, rough * 0.62, wet), 0.06, pool);
    s.metal = a.w;
    s.normal = Bend(n, at, uv, (detail.rg * 2.0 - 1.0) * d.x * (1.0 - pool * 0.96));
}

void Car(inout Surf s, float4 tint, float2 uv, int look)
{
    float4 a = _CityLook[look * 4], b = _CityLook[look * 4 + 1], c = _CityLook[look * 4 + 2];
    float4 near = Blotch(uv * 0.9), far = Blotch(uv * 0.23 + 0.4);
    float3 color = b.w > 0.5 ? tint.rgb : b.rgb;
    float dirt = smoothstep(0.75, 0.1, uv.y + (near.r - 0.5) * 0.5) * (0.35 + 0.5 * far.g) + smoothstep(0.55, 0.8, far.r) * 0.12;
    float rough = lerp(a.z, a.z * 0.5, c.x);            // the shine of the clear coat, without a second layer
    float metal = a.w;
    if (tint.a < 0.5)                                   // burnt out
    {
        color = lerp(float3(0.030, 0.027, 0.025), float3(0.20, 0.085, 0.040), smoothstep(0.42, 0.62, near.g * 0.6 + far.b * 0.4));
        color = lerp(color, float3(0.26, 0.25, 0.23), smoothstep(0.62, 0.72, far.r) * 0.6);
        rough = 0.9;
        metal = 0.0;
    }
    else
    {
        color = lerp(color, float3(0.085, 0.075, 0.062), clamp(dirt, 0.0, 0.8));
        rough = lerp(rough, 0.85, saturate(dirt));
    }
    s.color = color;
    s.rough = rough;
    s.metal = metal;
}

Surf Look(float3 at, float3 n, float4 tint, float2 uv, int look, int room, float3 eye)
{
    float4 a = _CityLook[look * 4], b = _CityLook[look * 4 + 1], d = _CityLook[look * 4 + 3];
    Surf s = (Surf)0;                                   // Windows' compiler wants every part filled in before Surface and Car get it
    s.color = b.rgb;
    s.normal = n;
    s.glow = 0;
    s.rough = a.z;
    s.metal = a.w;
    s.alpha = 1.0;
    int kind = (int)(a.x + 0.5);
    if (kind == SURFACE)
        Surface(s, at, n, tint, uv, look);
    else if (kind == PROP)
    {
        float3 detail = SAMPLE_TEXTURE2D_ARRAY(_CityModelDetail, sampler_CitySurfaces, Down(uv), a.y).rgb;
        s.color = SAMPLE_TEXTURE2D_ARRAY(_CityModels, sampler_CitySurfaces, Down(uv), a.y).rgb * b.rgb * lerp(1.0, tint.rgb, b.w);
        s.rough = detail.b * a.z;
        s.normal = Bend(n, at, uv, detail.rg * 2.0 - 1.0);
        s.glow = d.rgb * s.color * 0.2;
    }
    else if (kind == CAR)
        Car(s, tint, uv, look);
    else
        s.glow = d.rgb;
    float3 cells = Cells(at, n, eye, room);
    s.sky = cells.r;
    s.light = LightOf(cells, s.normal, room);
    return s;
}

/// Panes, and glasses on a table: clear when you look straight through, and at a slant it shows more of the light around it.
Surf Glass(float3 at, float3 n, float4 tint, float2 uv, int look, int room, float3 eye)
{
    Surf s = Look(at, n, tint, uv, look, room, eye);
    float slant = 1.0 - saturate(abs(dot(normalize(eye - at), n)));
    slant *= slant * slant;
    s.color = float3(0.02, 0.025, 0.025);
    s.glow = s.light * (0.10 + 0.45 * slant);
    s.rough = 0.06;
    s.alpha = 0.06 + 0.55 * slant;
    return s;
}

// ================================================================= paint on the road, and chain link fences: with holes
Surf Holed(float3 at, float3 n, float4 tint, float2 uv, int look, int room, float3 eye)
{
    Surf s = Look(at, n, tint, uv, look, room, eye);
    s.glow = 0;
    if (_CityLook[look * 4].x > 4.5)                    // wire, crossed
    {
        float2 q = uv * 9.0;
        float2 w = abs(frac(float2(q.x + q.y, q.x - q.y)) - 0.5);
        float wide = max(fwidth(q.x) + fwidth(q.y), 1e-4);
        float wire = smoothstep(0.40 - wide, 0.45, max(w.x, w.y));
        s.alpha = max(wire, saturate(wide - 0.7) * 0.45);
        s.rough = 0.5;
        s.metal = 0.5;
        return s;
    }
    float bump = dot(SAMPLE_TEXTURE2D_ARRAY(_CitySurfaces, sampler_CitySurfaces, Down(at.xz / 2.7), 0).rgb, 0.33);
    float worn = Blotch(at.xz / 3.1).r * 0.45 + Blotch(at.xz / 0.7).g * 0.35 + bump * 0.7;
    // Where the paint is gone the road shows. It's drawn here too, exactly like the road below, so the edge of the paint can be
    // soft: cutting holes gives edges of big square steps. tint.a = how dry the road is, which also says which road it is.
    Surf road = Look(at, n, float4(tint.a > 0.55 ? float3(1, 1, 1) : float3(0.9216, 0.9216, 0.9490), tint.a), at.xz / 2.7, (int)(_CityLook[look * 4 + 2].z + 0.5), room, eye);
    float edge = max(fwidth(worn) * 0.75, 0.015);
    float paint = smoothstep(0.44 - edge, 0.44 + edge, worn) * 0.94;
    s.color = lerp(road.color, tint.rgb * (0.62 + bump * 0.7), paint);
    s.rough = lerp(road.rough, 0.55, paint);
    s.metal = road.metal * (1.0 - paint);
    s.normal = normalize(lerp(road.normal, n, paint * 0.6));
    s.alpha = 1.0;
    return s;
}

// ================================================================= what glass and water show
float3 SkyPicture(float3 r, float blur)
{
    float2 uv = float2(atan2(r.x, -r.z) / (2.0 * Pi) + 0.5, clamp(acos(clamp(r.y, 0.0, 1.0)) / (0.5 * Pi), 0.0, 0.99));
    return SAMPLE_TEXTURE2D_LOD(_CitySkyPicture, CITY_REPEATS, Down(uv), blur).rgb;
}

/// Windows of rooms you can't go into. A flat pane that shows a room behind it (worked out for every pixel, there is no
/// real room), blinds or curtains, the frame when you're far away, and the sky and skyline in the glass.
/// uv: where on the pane, in metres from its lower left corner. tint: two random numbers, how likely the light is on, shop or not.
Surf Window(float3 at, float3 n, float4 tint, float2 uv, float2 pane, int room, float3 eye, out float3 mirror)
{
    float3 right = normalize(cross(float3(0, 1, 0), n));
    float3 dir = normalize(at - eye);
    float3 d = float3(dot(dir, right), dir.y, max(-dot(dir, n), 0.02));     // z goes into the room
    float2 id = tint.rg;
    float shop = step(0.5, tint.a);

    // ---- the room behind it
    float side = lerp(0.9, 2.5, Hash(id + 0.31));
    float deep = lerp(lerp(2.6, 4.2, id.x), 6.5, shop);
    float3 lo = float3(-side, lerp(-0.95, -0.55, shop), 0.0), hi = float3(pane.x + side, pane.y + 0.35, deep);
    float3 p = float3(uv, 0.0);
    // Which way, asked only once: with another test for the sign, looking a hair below level gave a room behind you, and exp()
    // further down made that pixel endlessly bright. Bloom smeared it over half the screen, for one frame.
    float3 ahead = step(0.0, d);
    float3 t = (lerp(lo, hi, ahead) - p) / max(abs(d), 1e-4) * (ahead * 2.0 - 1.0);
    float k = min(t.x, min(t.y, t.z));
    float3 hit = p + d * k;
    float lit = step(Hash(id + 0.77), tint.b);
    float3 paint = lerp(float3(0.50, 0.46, 0.38), float3(0.36, 0.40, 0.42), Hash(id + 0.13));
    paint = lerp(paint, float3(0.46, 0.27, 0.20), step(0.86, Hash(id + 0.57)));
    float3 wall = paint;
    if (k == t.y)
        wall = d.y > 0.0 ? float3(0.66, 0.66, 0.66) : float3(0.17, 0.11, 0.07);
    else if (k == t.z)
    {
        // something against the back wall: a door, a cabinet
        float2 q = hit.xy - float2(lerp(0.0, pane.x, id.y), lo.y);
        float door = step(abs(q.x), 0.45) * step(q.y, 2.05), shelf = step(abs(q.x + 1.3), 0.55) * step(q.y, 1.7);
        wall = lerp(wall, float3(0.20, 0.13, 0.08), door);
        wall = lerp(wall, float3(0.13, 0.10, 0.08) + 0.12 * Hash(floor(q * float2(9.0, 3.2)) + id), shelf);
    }
    float3 lamp = float3((lo.x + hi.x) * 0.5, hi.y - 0.15, deep * 0.5);
    float glow = 1.0 / (0.55 + dot(hit - lamp, hit - lamp) * 0.42);
    float3 warm = lerp(float3(1.0, 0.63, 0.30), float3(0.85, 0.94, 1.0), step(0.72, Hash(id + 0.91)));
    float3 inside = wall * lerp(SkyLight * 0.16 * exp(-hit.z * 0.7), warm * (glow * 1.7 + 0.10), lit);
    inside += warm * (lit * smoothstep(0.20, 0.10, length((hit - lamp) * float3(1, 2, 1))) * 1.5);

    // ---- blinds or curtains just behind the glass
    float kind = Hash(id + 0.43), cover = 0.0;
    float3 cloth = float3(0.62, 0.58, 0.50);
    if (shop < 0.5 && kind < 0.42)
    {
        cover = step(pane.y - uv.y, pane.y * lerp(0.15, 1.0, Hash(id + 0.21)));
        cloth *= lerp(0.55 + 0.6 * frac(uv.y / 0.05), 0.82, saturate(fwidth(uv.y) / 0.03));
    }
    else if (shop < 0.5 && kind < 0.72)
    {
        cover = step(min(uv.x, pane.x - uv.x), pane.x * lerp(0.12, 0.5, Hash(id + 0.66)));
        cloth = lerp(cloth, float3(0.35, 0.16, 0.13), step(0.6, Hash(id + 0.36)));
        cloth *= 0.75 + 0.25 * sin(uv.x * 52.0 + sin(uv.y * 1.3) * 1.5);
    }
    float3 cells = Cells(at, n, eye, room);
    float3 daylight = LightOf(cells, n, room);
    inside = lerp(inside, cloth * (daylight * 0.55 + warm * (0.42 * lit)), cover);

    // ---- the frame, painted on once the real one is too far away to be drawn
    float2 e = min(uv, pane - uv);
    // Integrate thin mullions across a pixel as the camera moves.
    float2 halfPixel = max(.5 * fwidth(uv), .0001);
    float2 rim = 1.0 - smoothstep(.06 - halfPixel, .06 + halfPixel, e);
    float center = uv.y - pane.y * .5;
    float crossbar = smoothstep(-.03-halfPixel.y,-.03+halfPixel.y,center)
                   - smoothstep( .03-halfPixel.y, .03+halfPixel.y,center);
    float bar = max(max(rim.x,rim.y),crossbar);
    bar *= smoothstep(52.0, 60.0, length(at - eye)) * (1.0 - shop);

    // ---- what the glass reflects: the sky, and a dark skyline under it
    float3 wob = (float3(Hash(id), Hash(id + 5.0), Hash(id + 9.0)) - 0.5) * 0.022;          // no pane hangs quite straight
    wob += sin(uv.yxy * float3(2.3, 1.7, 3.1) + id.xyx * 40.0) * 0.004;
    float3 r = reflect(dir, normalize(n + wob));
    float angle = atan2(r.x, -r.z);
    float3 heaven = SkyLight * (0.35 + 2.6 * dot(SkyPicture(r, 2.5), float3(0.3, 0.5, 0.2)));
    float skyline = 0.30 + 0.22 * Hash(float2(floor(angle * 9.0), floor(at.x / 40.0) + floor(at.z / 40.0) * 3.0)) - at.y * 0.012;
    mirror = lerp(SkyLight * 0.10 + float3(0.012, 0.008, 0.004), heaven, smoothstep(-0.02, 0.02, r.y - skyline));

    Surf s = (Surf)0;
    float dusty = 0.05 + 0.10 * smoothstep(0.5, 0.0, min(e.x, e.y) * 5.0);
    s.color = lerp(float3(0.10, 0.098, 0.09) * dusty * 3.0, float3(0.30, 0.29, 0.27), bar);
    s.glow = inside * ((1.0 - bar) * 0.92);
    s.normal = n;
    s.light = daylight;
    s.rough = lerp(0.07, 0.6, bar);
    s.metal = 0.0;
    s.sky = cells.r;
    s.alpha = 1.0;
    float graze = 1.0 - saturate(-dot(dir, n));
    mirror *= lerp(0.056 + 0.944 * graze * graze * graze * graze * graze, 0.02, bar);
    return s;
}

/// The canal: shallow dark water that hardly moves.
float Wave(float2 p, float time)
{
    return Blotch(p * 0.11 + time * 0.006).r + Blotch(p * 0.23 - time * 0.009).g * 0.6 + Blotch(p * 0.61 + float2(time * 0.02, 0.0)).b * 0.25;
}

Surf Water(float3 at, int room, float3 eye, float time, out float3 mirror)
{
    float c = Wave(at.xz, time);
    Surf s = (Surf)0;
    s.normal = normalize(float3((c - Wave(at.xz + float2(0.12, 0), time)) * 0.55, 1.0, (c - Wave(at.xz + float2(0, 0.12), time)) * 0.55));
    s.color = float3(0.012, 0.018, 0.016);
    s.glow = 0;
    s.rough = 0.05;
    s.metal = 0.0;
    float3 up = float3(0, 1, 0), dir = normalize(at - eye);
    float3 cells = Cells(at, up, eye, room);
    s.light = LightOf(cells, up, room);
    s.sky = cells.r;
    float3 r = reflect(dir, s.normal);
    float graze = 1.0 - saturate(-dot(dir, s.normal));
    mirror = SkyLight * (0.3 + 2.0 * dot(SkyPicture(r, 3.0), float3(0.3, 0.5, 0.2))) * smoothstep(0.15, 0.55, r.y) * cells.r + 0.004;
    mirror *= 0.048 + 0.952 * graze * graze * graze * graze * graze;
    s.alpha = lerp(0.80, 0.97, graze * graze);
    return s;
}

// ================================================================= the sky
float Noise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
}

/// Around eight in the evening: the clouds and distant town of a real sky (Poly Haven "Winter lake 01", CC0), turned
/// midnight blue, with the last light on the horizon, the first stars and the moon.
float3 Heaven(float3 v, float3 moon)
{
    const float3 high = float3(0.045, 0.085, 0.235), low = float3(0.16, 0.24, 0.46);
    float y = max(v.y, 0.0);
    float3 picture = SkyPicture(float3(v.x, y, v.z), 0.0), calm = SkyPicture(float3(v.x, y, v.z), 7.0);
    float l = dot(picture, float3(0.3, 0.55, 0.15)), lc = dot(calm, float3(0.3, 0.55, 0.15));
    float cloud = saturate((picture.r - picture.b * 0.62) * 1.6);            // clouds are the parts that aren't blue
    float3 c = lerp(low, high, pow(smoothstep(0.0, 0.75, y), 0.6));
    c *= clamp(l / max(lc, 0.02), 0.25, 1.9);
    float west = saturate(-normalize(float3(v.x, 0.0, v.z) + 1e-5).x);
    c += float3(0.62, 0.40, 0.36) * (west * west * west * exp(-y * 7.0) * (0.35 + l * 0.7));
    float mu = saturate(dot(v, moon));
    c += float3(0.10, 0.13, 0.20) * (cloud * (0.25 + pow(mu, 8.0) * 1.4));
    c += float3(0.30, 0.38, 0.55) * ((pow(mu, 90.0) * 0.22 + pow(mu, 900.0) * 0.5) * (0.5 + cloud));
    float3 g = v * 210.0, cell = floor(g);              // stars, only where it's dark and clear
    float star = step(0.9972, Hash(cell.xy + cell.z * 17.3)) * smoothstep(0.5, 0.1, length(frac(g) - 0.5));
    c += float3(0.75, 0.83, 1.0) * (star * (0.25 + 0.75 * Hash(cell.yz + cell.x * 7.1)) * smoothstep(0.12, 0.5, y) * (1.0 - cloud) * 0.8);
    float3 mx = normalize(cross(float3(0, 1, 0), moon)), my = cross(moon, mx);              // the moon, not quite full, with its seas
    float2 q = float2(dot(v, mx), dot(v, my)) / 0.030;
    float r = length(q);
    if (dot(v, moon) > 0.0 && r < 1.05)
    {
        float3 mn = float3(q, sqrt(max(0.0, 1.0 - r * r)));
        float seas = smoothstep(0.42, 0.66, Noise(q * 1.9 + 3.7) * 0.6 + Noise(q * 4.3 + 1.1) * 0.28 + Noise(q * 11.0) * 0.12);
        float3 face = lerp(float3(0.98, 0.96, 0.90), float3(0.55, 0.57, 0.60), seas) + Noise(q * 24.0) * 0.12;
        float lit = smoothstep(-0.05, 0.28, dot(mn, normalize(float3(0.45, 0.15, 0.62))));
        c = lerp(c, face * (lit * 1.75) + c * 0.35, smoothstep(1.02, 0.97, r) * (1.0 - cloud * 0.35));
    }
    return lerp(c, low * 0.42, smoothstep(0.0, -0.06, v.y));
}
#endif
