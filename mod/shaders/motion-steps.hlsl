// SPDX-License-Identifier: MIT
// Five motions for what a foot, a fall or a blow throws off the ground, and for breath, beside shaders/motion.hlsl and with its habits: the block's "shader".constants are
// user0 = (motion + flags, a, b, c) and user1 = (d, e, f, g). Metres, seconds and degrees, +y up, +z ahead. "size" scales a piece, "speed" its time.
//
// Unlike the other motions, nothing here goes along with what carries the effect: dust stays where it was thrown while the runner runs on. So a tick adds only the
// step from the last place to this one. A block gives no "speed", "gravity", "drag" or "spin" of its own.
//
// "how far round" says where it goes: 1 all round, 0.3 a fan ahead, 0.3 of a half circle to each side; below 0 the same fan behind.
// Flags, added to the motion's number: 0.25 dust (a fifth of the play's tint), 0.5 pale (half of it), 0.125 film: "size", "alpha" and "color" are plain numbers, and how it opens and
// fades comes from here. A stone's film starts anywhere. Dust's and breath's starts at LATE of its length: the first pictures of a film are still a solid body, the later ones are dust.
// 0.0625 slide: the foot slides ahead and throws one after another. Where the others have the radius of the patch, or where a bank starts, it is how far the foot slides, at SLIDING m/s.
#include "kiln_hooks.hlsl"

static const float PI = 3.14159265f, TAU = 6.28318531f, HEAD = 8.0f, SLIDING = 2.8f, FALL = 9.8f, LATE = 0.38f;
static const float PUFF = 0.0f, CLOD = 1.0f, BANK = 2.0f, STAND = 3.0f, BREATH = 4.0f;

struct Part { float mode, u, v, w, x, y, head, age, life, t; float4 p, q; bool pale, dust, film, slide; };

float soft(float f) { f = saturate(f); return f * f * (3.0f - 2.0f * f); }
float quick(KilnContext c) { return max(c.play.speed, 0.05f); }
// Dust in the colour of the earth: thick and dark where it is fresh, low or away from the sun, paler as it thins and rises. lit_: 0 the darkest, 1 as the block says
float3 earthy(float lit_) { return lerp(float3(0.46f, 0.38f, 0.30f), 1.0f, saturate(lit_)); }
// how far something thrown at speed 1 against a drag k has come
float thrown(float age, float k) { return (1.0f - exp(-k * age)) / k; }

Part read(KilnSprite s, KilnContext c)
{
    Part k;
    k.p = c.user0; k.q = c.user1;
    k.mode = floor(k.p.x);
    uint bits = (uint)((k.p.x - k.mode) * 16.0f + 0.1f);
    k.pale = (bits & 8u) != 0u; k.dust = (bits & 4u) != 0u; k.film = (bits & 2u) != 0u; k.slide = (bits & 1u) != 0u;
    k.u = s.aux; k.v = frac(k.u * 127.63f); k.w = frac(k.u * 2309.43f); k.x = frac(k.u * 41.17f + k.v * 3.1f); k.y = frac(k.v * 53.71f + k.w * 11.3f);
    k.head = !k.film || s.spin > 0.0f ? 0.0f : k.mode == CLOD ? HEAD * k.w : LATE * s.life;
    k.age = max(s.age - k.head, 0.0f);
    k.life = max(s.life - k.head, 0.001f);
    k.t = saturate(k.age / k.life);
    return k;
}

// Which way along the ground: a turn from ahead (+z) to the right (+x).
float2 out_(float turn_, float round_) { float a = PI * (turn_ * abs(round_) + (round_ < 0.0f ? 1.0f : 0.0f)); return float2(sin(a), cos(a)); }

// Where the foot was, or how far from the middle of the patch it left the ground
float3 from(Part k, float2 way)
{
    if (k.slide) return float3(0.10f * (k.w - 0.5f), 0.0f, (k.mode == BANK ? k.q.y : k.q.z) * k.y);
    return float3(way.x, 0.0f, way.y) * k.q.z * sqrt(0.12f + 0.88f * k.x);
}
// ... and how long after the start
float wait(Part k) { return k.mode == BREATH ? k.q.y * k.y : k.slide ? abs(k.mode == BANK ? k.q.y : k.q.z) / SLIDING * k.y : 0.0f; }

// CLOD: thrown, it lands on the ground it came from, hops twice and lies. rest: when that is
float3 clod(Part k, KilnContext c, float age, out float rest)
{
    // speed, lowest and highest throw | how far round, bounce (below 0: there is no ground, it falls past), radius of the patch
    float2 way = out_(2.0f * k.u - 1.0f, k.q.x);
    float up = radians(lerp(k.p.z, k.p.w, k.v));
    float3 v = kiln_rotate(c.rotation, float3(way.x * cos(up), sin(up), way.y * cos(up))) * k.p.y * (0.5f + 0.5f * k.w);
    float3 at = kiln_rotate(c.rotation, from(k, way));
    float hop = max(v.y, 0.0f), first = 2.0f * hop / FALL, b = max(k.q.y, 0.0f);
    rest = first * (1.0f + b + b * b);
    if (k.q.y < 0.0f) { rest = 100.0f; return at + v * age - float3(0.0f, 0.5f * FALL * age * age, 0.0f); }
    if (age < first) return at + float3(v.x * age, hop * age - 0.5f * FALL * age * age, v.z * age);
    // the two hops written out: Kiln gives a hook a few turns of its loops for the whole call, and travel() asks for the place twice
    float far = first, now = age - first, lasts = 2.0f * (hop *= b) / FALL;
    if (now < lasts) return at + float3(v.x * (far + 0.55f * now), hop * now - 0.5f * FALL * now * now, v.z * (far + 0.55f * now));
    far += 0.55f * lasts; now -= lasts; lasts = 2.0f * (hop *= b) / FALL;
    if (now < lasts) return at + float3(v.x * (far + 0.3025f * now), hop * now - 0.5f * FALL * now * now, v.z * (far + 0.3025f * now));
    far += 0.3025f * lasts;
    return at + float3(v.x * far, 0.0f, v.z * far);
}

float tall(Part k) { return abs(k.p.w) * (0.65f + 0.7f * k.x) * lerp(k.q.z, 1.0f, sqrt(k.t)); }

// Where a particle is, from where the effect stood when it was thrown, before the play's size
float3 spot(Part k, KilnContext c, float age)
{
    float4 p = k.p, q = k.q;
    age = max(age, 0.0f);
    k.age = age; k.t = saturate(age / k.life);
    float rest;
    if (k.mode == CLOD) return clod(k, c, age, rest);
    if (k.mode == STAND) {
        // one picture that stands where it was thrown up: height of its middle, m/s it drifts ahead, seconds to open
        return kiln_rotate(c.rotation, float3(0.0f, p.y + 0.01f * k.u, p.z * thrown(age, 1.5f)));
    }
    if (k.mode == BREATH) {
        // out of a mouth: speed, half its angle, drag | metres before the mouth, seconds the breath takes, how it rises (m/s2). It comes strong and ends weak: fast and slow puffs
        // draw it out, and if they all stopped at one place they would pile up there
        float a = TAU * k.u, b = radians(p.z) * sqrt(k.v), d = q.x + p.y * (0.35f + 0.65f * k.w) * (1.0f - 0.5f * k.y) * thrown(age, p.w);
        return kiln_rotate(c.rotation, float3(sin(b) * cos(a), sin(b) * sin(a), cos(b)) * d) + float3(0.0f, q.z * age * age, 0.0f);
    }
    if (k.mode == BANK) {
        // a picture of dust that runs over the ground, twice as wide as high: speed, reach, height at the end | how far round, start, height at birth (share), drift (m/s). The
        // block's "size" is 1, and the flat foot of the picture is under the ground. The picture runs to the right, or to the left if the height is below 0: a block has both, and draw() shows the one that goes the way the dust goes
        float turn_ = 2.0f * k.u - 1.0f, side = abs(q.x) < 1.0f ? 1.0f - 0.45f * turn_ * turn_ : 1.0f;
        float2 way = out_(turn_ + 0.03f * sin(41.0f * k.v), q.x);
        float r = p.z * side * (1.0f - exp(-age * p.y / p.z)) * (1.0f - 0.75f * k.w * k.w) + q.w * age;
        float3 at = k.slide ? from(k, way) : float3(way.x, 0.0f, way.y) * q.y;
        return kiln_rotate(c.rotation, at + float3(way.x * r, 0.36f * tall(k), way.y * r));
    }
    // PUFF: speed (below 0: all about as fast, a ring that runs out), lowest and highest throw | how far round, drag, radius of the patch, half the height it has at the end: its middle rises so that it opens over the ground
    // and not half in it
    float turn_ = 2.0f * k.u - 1.0f, side = abs(q.x) < 1.0f ? 1.0f - 0.45f * turn_ * turn_ : 1.0f;
    float2 way = out_(turn_, q.x);
    float up = radians(lerp(p.z, p.w, p.z < 0.0f ? k.v : k.v * k.v)), d = abs(p.y) * side * (p.y < 0.0f ? 0.74f + 0.26f * k.w : 0.35f + 0.65f * k.w) * thrown(age, q.y);
    return kiln_rotate(c.rotation, from(k, way) + float3(way.x * cos(up) * d, sin(up) * d + q.w * (0.25f + 0.75f * sqrt(k.t)) + 0.05f * age, way.y * cos(up) * d));
}

// It is thrown now: its film gets its head start
void start(inout KilnSprite s, KilnContext c)
{
    Part k = read(s, c);
    if (!k.film) return;
    if (k.mode == CLOD) { s.age += HEAD * k.w; s.life += HEAD * k.w; }
    else { s.life /= 1.0f - LATE; s.age += LATE * s.life; }
}

void seed(inout KilnSprite s, KilnContext c)
{
    s.aux = kiln_random(s);
    s.spin = 0.0f;
    Part k = read(s, c);
    s.spin = wait(k);                  // seconds until it is thrown: above 0 it isn't there yet
    if (s.spin <= 0.0f) start(s, c);
    k = read(s, c);
    s.velocity = 0.0f;
    s.position = c.origin + spot(k, c, 0.0f) * c.scale * c.play.size;
}

void travel(inout KilnSprite s, KilnContext c)
{
    // Kiln counts a sprite's age in real seconds and moves it by its velocity: here its age runs with the play's speed, and its velocity only says which way it lies
    float dt = c.dt * quick(c), size = c.scale * c.play.size;
    s.position -= s.velocity * c.dt;
    s.age += dt - c.dt;
    Part k = read(s, c);
    if (s.spin > 0.0f) {
        s.velocity = 0.0f;
        s.position = c.origin + spot(k, c, 0.0f) * size;
        if (k.age < s.spin) return;
        s.age -= s.spin; s.life = max(s.life - s.spin, 0.05f); s.spin = 0.0f;       // its life in the block has the wait in it, so that Kiln knows when all is over
        start(s, c);
        k = read(s, c); dt = k.age;
    }
    float3 here = spot(k, c, k.age), before = spot(k, c, k.age - dt);
    s.position += (here - before) * size;
    if (k.mode == PUFF || k.mode == BREATH) {
        // neighbours turn together, and the wind takes them
        float loose = soft(k.t * 2.0f) * (k.mode == PUFF ? 1.0f : 0.45f);
        s.position += (kiln_curl(s.position / size * (k.mode == PUFF ? 0.9f : 2.6f), k.age) * 0.22f + c.wind * 0.12f) * loose * size * dt;
    }
    s.velocity = 0.0f;
    if (k.mode == BANK) {
        float2 way = out_(2.0f * k.u - 1.0f + 0.03f * sin(41.0f * k.v), k.q.x);
        s.velocity = kiln_rotate(c.rotation, float3(way.x, 0.0f, way.y)) * size;
    }
}

void draw(inout KilnLook l, KilnSprite s, KilnContext c)
{
    Part k = read(s, c);
    l.visible = l.visible && s.spin <= 0.0f;
    if (k.dust || k.pale) { float3 tint = max(c.play.tint, 0.02f); l.color *= lerp(1.0f, tint, k.dust ? 0.2f : 0.5f) / tint; }
    if (k.mode == CLOD) {
        float rest;
        clod(k, c, k.age, rest);
        l.scale *= (0.55f + 0.9f * k.x * k.x) * saturate((rest + 0.30f - k.age) * 5.0f) * saturate((1.0f - k.t) * 6.0f);
        l.color *= 0.75f + 0.5f * k.w;
        l.roll += (k.x < 0.5f ? -7.0f : 7.0f) * (0.4f + k.w) * min(k.age, rest);
    } else if (k.mode == BANK) {
        float side = -sin(l.roll);                                   // with "align": "velocity" the roll says where it goes on the screen
        l.visible = l.visible && (side >= 0.0f) == (k.p.w > 0.0f);
        l.roll = 0.55f * cos(l.roll) * side;                         // it lies along its way over the ground, as far as that runs across
        l.scale = tall(k) * l.scale.x;
        l.scale.x *= (2.0f + 0.8f * k.v) * (0.55f + 0.45f * abs(side));      // shorter where it comes towards the eye
        l.color *= k.dust ? earthy(0.42f + 0.38f * k.x + 0.40f * soft(k.t * 1.5f)) : 0.80f + 0.3f * k.x;
        if (k.film) l.alpha *= saturate(k.t * 9.0f + 0.1f) * pow(1.0f - k.t, 0.8f);
    } else if (k.mode == STAND) {
        l.scale *= lerp(0.45f, 1.0f, soft(k.age / max(k.p.w, 0.01f) + 0.2f));
        if (k.dust) l.color *= earthy(0.35f + 0.65f * soft(k.t * 1.6f));
    } else {
        l.scale *= k.mode == BREATH ? 0.55f + 0.75f * k.w : 0.62f + 0.76f * k.x;      // no two alike; the breath that goes far is wide there
        l.alpha *= 0.70f + 0.30f * k.x;
        if (k.mode == BREATH) l.color *= k.film ? lerp(0.62f, 1.15f, k.y) : 1.0f;                // bright and shaded wisps side by side: seen before the sky and before a wall
        else {
            // what is thrown up high or towards the sun has the light, what stays low or lies behind is in the shade of the rest
            float3 off = s.position - c.origin;
            float side = dot(off, c.sun) / max(length(off), 0.05f);
            l.color *= earthy(0.18f + 0.38f * k.v + 0.24f * side + 0.42f * soft(k.t * 1.5f)) * (0.92f + 0.16f * k.w);
        }
        if (k.film) {
            l.scale *= lerp(0.17f, 1.0f, (1.0f - exp(-4.0f * k.t)) * 1.0187f);
            l.alpha *= saturate(k.t * 9.0f + 0.3f) * pow(1.0f - k.t, 0.8f);
        }
        // the film of torn dust is twice as high as wide: over the ground it lies along it, or every puff is a little tower
        if (k.film && k.mode == PUFF && k.p.z >= 0.0f) l.roll = (k.x < 0.5f ? 0.5f : -0.5f) * PI + 1.5f * (frac(k.y * 17.0f) - 0.5f);
        l.roll += (k.u - 0.5f) * 1.1f * k.age;
    }
}

#define KILN_SPAWN seed
#define KILN_UPDATE travel
#define KILN_DRAW draw
#include "kiln_hooks_main.hlsl"
