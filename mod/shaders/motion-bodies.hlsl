// SPDX-License-Identifier: MIT
// Fire and embers that make a body and take it away, beside shaders/motion.hlsl and with its habits: the block's "shader".constants are
// user0 = (motion + flags, a, b, c) and user1 = (d, e, f, g). Metres and seconds from the feet, +y up, +z ahead. "size" scales a piece, "speed" the
// whole of its time.
//
// A body is a person of 1.8 m with arms and legs. With 16 added to the motion's number it is an animal on four legs, 2.1 m high at the back.
//
// Everything is born in the first moment and waits, unseen, for its turn: so the order of things follows the play's "speed", which a layer's "delay" and
// "rate" do not. The longest wait of a layer is part of the block's "lifetime": what is over it is how long each piece is seen, and "size", "alpha", "color"
// and a flipbook without "fps" run over that.
//
// Flags, added to the motion's number: 0.125 the flipbook starts anywhere (then "size", "alpha" and "color" are plain numbers and the fade comes from
// here), 0.0625 real: a picture with the colours of real fire in it, which lives only where the tint is warm, 0.03125 cold: its twin in grey for all other
// tints, 0.25 dust: a fifth of the play's tint, 0.5 pale: half of it.
#include "kiln_hooks.hlsl"

static const float TAU = 6.28318531f, HEAD = 8.0f;
static const float GATHER = 0.0f, SCATTER = 1.0f, BURN = 2.0f, SHED = 3.0f, ARMS = 4.0f, WIND = 5.0f, RUN = 6.0f, BED = 7.0f;
static const float3 FIRE = float3(1.0f, 0.195f, 0.027f);       // the tint "fire" (#ff7a2e): a real picture stays as it is under it
static const float2 LEVEL = float2(0.990f, 0.139f);            // cos and sin of how far the camera looks down at a body, which a hook can't ask

struct Part
{
    float  mode;
    float4 r, j;                       // eight random numbers out of one
    float  head, age, life, t;         // the piece's own time: below 0 it still waits
    float4 p, q;
    bool   beast, loop, real, cold, dust, pale;
};
struct Spot { float3 at, off; float thick, high; };        // on the body: where, which way is off it, how large a picture suits it there, 0 the feet to 1 the top

float soft(float f) { f = saturate(f); return f * f * (3.0f - 2.0f * f); }
float thrown(float age, float k) { return (1.0f - exp(-k * age)) / k; }
bool warm(KilnContext c) { return c.play.tint.r > c.play.tint.g && c.play.tint.g > c.play.tint.b && c.play.tint.r > 2.5f * c.play.tint.b; }
float quick(KilnContext c) { return max(c.play.speed, 0.05f); }
// Kiln counts a sprite's age and turns it in real seconds. Here both run with the play's speed: a sprite whose play gets slower or faster goes on from where it is. At speed 1 this adds nothing
void pace(inout KilnSprite s, KilnContext c) { float more = c.dt * (quick(c) - 1.0f); s.age += more; s.roll += s.spin * more; }

// Hashed, not multiplied: products of one number hang together, and flames that ought to cover a body stand in columns
float4 own(float aux, uint salt)
{
    uint4 h = asuint(aux) + salt + uint4(0x9e3779b9u, 0x3c6ef372u, 0xdaa66d2bu, 0x78dde6e4u);
    h ^= h >> 16; h *= 0x7feb352du;
    h ^= h >> 15; h *= 0x846ca68bu;
    h ^= h >> 16;
    return float4(h >> 8) / 16777216.0f;
}

Part read(KilnSprite s, KilnContext c)
{
    Part k;
    k.p = c.user0; k.q = c.user1;
    float number = floor(k.p.x);
    uint bits = (uint)((k.p.x - number) * 32.0f + 0.1f);
    k.pale = (bits & 16u) != 0u; k.dust = (bits & 8u) != 0u; k.loop = (bits & 4u) != 0u; k.real = (bits & 2u) != 0u; k.cold = (bits & 1u) != 0u;
    k.beast = number > 15.5f;
    k.mode = k.beast ? number - 16.0f : number;
    k.r = own(s.aux, 0u); k.j = own(s.aux, 0x51ed270bu);
    if (k.beast && k.mode == SCATTER) k.r.z = pow(k.r.z, 0.62f);      // more of a husk goes into its four legs, or they hang in the air as beads
    k.head = k.loop ? 2.0f + HEAD * k.j.w : 0.0f;          // 2: what waits must not count below 0 there, or its flipbook does
    k.age = s.age - k.head;
    k.life = max(s.life - k.head, 0.001f);
    k.t = saturate(k.age / k.life);
    return k;
}

// Round a limb from a to b: up along it, how far round
float3 limb(float3 a, float3 b, float ra, float rb, float up, float2 turn, out float3 off)
{
    float3 way = normalize(b - a), side = normalize(cross(way, float3(0.0f, 0.0f, 1.0f))), other = cross(side, way);
    off = side * turn.x + other * turn.y;
    return lerp(a, b, up) + off * lerp(ra, rb, up);
}

Spot person(Part k)
{
    Spot o;
    float a = TAU * k.r.y, up = k.r.x, side = k.j.x < 0.5f ? -1.0f : 1.0f;
    float2 turn = float2(cos(a), sin(a));
    if (k.r.z < 0.35f) {                // trunk, wider at the shoulders
        o.off = float3(turn.x, 0.0f, turn.y);
        o.at = float3(turn.x * lerp(0.165f, 0.225f, soft(up * 1.4f)), lerp(0.84f, 1.49f, up), turn.y * 0.19f);
        o.thick = 1.0f;
    } else if (k.r.z < 0.50f) {         // head
        float z = 2.0f * up - 1.0f, w = sqrt(1.0f - z * z);
        o.off = float3(w * turn.x, z, w * turn.y);
        o.at = float3(0.0f, 1.66f, 0.0f) + o.off * float3(0.12f, 0.15f, 0.17f);
        o.thick = 0.70f;
    } else if (k.r.z < 0.70f) {         // arms, a hand's breadth off the body
        o.at = limb(float3(side * 0.40f, 0.78f, 0.02f), float3(side * 0.245f, 1.43f, 0.0f), 0.08f, 0.10f, up, turn, o.off);
        o.thick = 0.62f;
    } else {                            // legs
        o.at = limb(float3(side * 0.165f, 0.03f, 0.02f), float3(side * 0.10f, 0.88f, 0.0f), 0.085f, 0.13f, up, turn, o.off);
        o.thick = 0.74f;
    }
    o.high = saturate(o.at.y / 1.8f);
    return o;
}

Spot beast(Part k)
{
    const float back = 2.10f, reach = 1.25f, wide = 0.60f;          // height of the back, half the length of the body, half its width
    Spot o;
    float a = TAU * k.r.y, up = k.r.x;
    float2 turn = float2(cos(a), sin(a));
    if (k.r.z < 0.41f) {                // barrel and quarters: an egg lying down, fuller behind
        float along = up * 2.0f - 1.0f, thick = sqrt(saturate(1.0f - along * along * 0.86f)) * (1.04f - 0.10f * along);
        o.off = normalize(float3(turn.x, turn.y, along * 0.8f));
        o.at = float3(wide * 1.10f * thick * turn.x, back * (0.79f + 0.20f * thick * turn.y), along * reach * 0.95f);
        o.thick = 0.86f;                // lower flames than on the neck, or the head goes under in them
    } else if (k.r.z < 0.57f) {         // neck: deep at the breast, narrow at the poll
        o.at = limb(float3(0.0f, back * 0.84f, reach * 0.80f), float3(0.0f, back * 1.26f, reach * 1.22f), 0.38f, 0.16f, up, turn, o.off);
        o.at.x *= 0.85f;
        o.thick = lerp(0.95f, 0.80f, up);
    } else if (k.r.z < 0.65f) {         // head
        o.at = limb(float3(0.0f, back * 1.10f, reach * 1.68f), float3(0.0f, back * 1.29f, reach * 1.22f), 0.09f, 0.15f, up, turn, o.off);
        o.thick = 0.68f;
    } else if (k.r.z < 0.69f) {         // tail
        o.off = float3(turn.x, 0.0f, turn.y);
        o.at = float3(0.06f * turn.x, back * lerp(0.92f, 0.38f, up), -reach * lerp(0.92f, 1.16f, up * (2.0f - up)) + 0.06f * turn.y);
        o.thick = 0.42f;
    } else {                            // legs, thick where they join; the hind ones bend back at the hock
        float side = k.j.x < 0.5f ? -1.0f : 1.0f, fore = k.j.y < 0.5f ? 1.0f : 0.0f;
        o.at = limb(float3(side * wide * 0.55f, 0.04f, lerp(-0.74f, 0.62f, fore) * reach), float3(side * wide * 0.55f, back * 0.66f, lerp(-0.62f, 0.60f, fore) * reach), 0.11f, 0.21f, up, turn, o.off);
        o.at.z -= (1.0f - fore) * 0.12f * sin(3.14159f * up);
        o.thick = lerp(0.46f, 0.64f, up);
    }
    o.high = saturate(o.at.y / (back * 1.29f));
    return o;
}

Spot body(Part k)
{
    if (k.beast) return beast(k);
    return person(k);
}

// A flame's own size, a share of the block's: it leaps up, and is drawn out and gone at the end. Its foot stays where it is, so where it stands depends on this
float full(Part k) { return (0.70f + 0.6f * k.j.z) * lerp(0.60f, 1.0f, soft(k.age * 9.0f)) * lerp(1.0f, 0.55f, soft(k.t * 2.0f - 1.0f)); }

// The arms of embers and fire that run in to a body or away from it: how far from the middle (0 there, 1 at the ring), which arm -> the place on the ground.
// Both GATHER and ARMS ask here, so the embers run where the ground burns
float2 arm(float out_, float which, float turn, float ring) { float a = TAU * which + turn * out_; return float2(cos(a), sin(a)) * ring * out_; }
float lane(Part k, float arms, float wide) { return arms < 0.5f ? k.r.w : (floor(k.r.w * arms) + 0.5f + wide * (k.j.y - 0.5f)) / arms; }

// SCATTER: when a piece lets go of the body
float loose(Part k, float high) { return lerp(k.q.y, k.q.x, high) + 0.10f * k.j.w; }

// ARMS: how far a flame has come on its way into the body. All of them are there at 1.65 times the seconds the fire took
float after(Part k, float age) { return saturate(age / max(k.q.x * (1.65f + 0.25f * k.j.w - k.r.x), 0.05f)); }

// BED: a number that belongs to a place
float place(float i, float m) { return frac(sin(i * 12.9898f + 4.1f * m) * 437.585f); }

// how long a piece waits
float wait(Part k, Spot o)
{
    float4 p = k.p, q = k.q;
    if (k.mode == BURN) return p.z + p.w * o.high + min(0.07f, 2.0f * p.w) * k.j.w;
    if (k.mode == SHED) return lerp(q.y, q.z, k.j.w);
    if (k.mode == ARMS) return q.x * k.r.x + 0.03f * k.j.w;
    if (k.mode == WIND) return q.x * k.r.x;
    if (k.mode == RUN) return q.z * k.r.x;
    return 0.0f;
}

// ... and the longest any of its layer does
float longest(Part k)
{
    if (k.mode == BURN) return k.p.z + k.p.w + min(0.07f, 2.0f * k.p.w);
    if (k.mode == SHED) return k.q.z;
    if (k.mode == ARMS) return k.q.x + 0.03f;
    return k.mode == WIND ? k.q.x : k.mode == RUN ? k.q.z : 0.0f;
}

// where a piece is, later seconds on
float3 spot(Part k, Spot o, float later)
{
    float4 p = k.p, q = k.q;
    float age = max(k.age + later, 0.0f), t = saturate(age / k.life);
    if (k.mode == GATHER) {
        // from a ring low over the ground to the body and up it: radius of the ring, how far the way winds (rad), height it runs at | when the first are there
        // (the feet), when the last are (the head), how much it swirls (m), arms (0: from everywhere)
        float f = age / max(lerp(q.x, q.y, o.high) * (0.86f + 0.24f * k.j.w), 0.01f), over = max(f - 1.0f, 0.0f);
        f = saturate(f);
        float run = saturate(f / 0.66f), in_ = run * run * (1.7f - 0.7f * run), climb = soft((f - 0.50f) / 0.50f);
        float2 far = arm((1.0f - in_) * (0.62f + 0.38f * k.r.x), lane(k, q.w, 0.45f), p.z, p.y);
        float low = p.w * (0.25f + 1.2f * k.j.z) * (1.0f + 0.6f * sin(f * 9.0f + TAU * k.j.x));
        float3 at = float3(far.x + o.at.x * in_, lerp(max(low, 0.03f), o.at.y, climb), far.y + o.at.z * in_);
        // there it clings to the body, and at last lets go of it upwards
        return at + (o.off * 0.10f + float3(0.0f, 0.30f, 0.0f)) * over * over;
    }
    if (k.mode == SCATTER) {
        // the body's embers let go, fall and run off over the ground: how far, how far the way winds (rad), height it runs at (below 0: what crumbles as it falls) | when
        // the first let go (the head), when the last do (the feet), how much it swirls (m), arms (0: to everywhere)
        float since = max(age - loose(k, o.high), 0.0f), left = max(k.life - loose(k, o.high), 0.2f);
        float fall = 0.5f * 8.5f * since * since, low = abs(p.w) * (0.3f + 1.2f * k.j.z);
        float down = sqrt(2.0f * max(o.at.y - low, 0.0f) / 8.5f), run = saturate(max(since - 0.55f * down, 0.0f) / max(left - 0.55f * down, 0.1f));
        float out_ = run * run * (2.0f - run) * (0.45f + 0.55f * k.r.x);
        float2 far = arm(out_, lane(k, q.w, 0.6f), p.z, p.y);
        float3 at = float3(o.at.x * (1.0f - 0.7f * run) + far.x, max(o.at.y - fall, min(o.at.y, low) * (1.0f + 0.5f * sin(5.0f * since + TAU * k.j.x))), o.at.z * (1.0f - 0.7f * run) + far.y);
        at += o.off * 0.18f * thrown(since, 3.0f);
        return at;
    }
    if (k.mode == BURN) {
        // what burns on the body: size of the picture (the block's "size" again), when the feet catch fire, how much later the head does | how fast it lifts off
        // at last (m/s), how fast it is pushed off the body (m/s), how far under the skin it sits (m), how high its middle is over its foot (share of its size)
        float3 at = o.at + o.off * (q.y * (0.6f + 0.8f * k.j.x) * thrown(age, 3.0f) - q.z * o.thick);
        // above the shoulders what lifts off draws together, or a person ends with horns of fire. What stays on the body keeps its shoulders
        float2 in_ = 1.0f - 0.75f * saturate((q.x - 0.22f) * 5.5f) * soft(t * 1.4f) * soft((o.high - 0.62f) * 4.0f) * float2(1.0f, k.beast ? 0.0f : 1.0f);
        at.xz *= in_;
        at.y += q.x * age * soft(t * 1.5f) + q.w * p.y * o.thick * full(k);
        return at;
    }
    if (k.mode == SHED) {
        // sparks off the body: speed outwards, speed upwards, gravity | drag, when the first fly, when the last do, how far the air carries them about (m)
        float z = 2.0f * k.j.y - 1.0f, w = sqrt(1.0f - z * z), s_ = 0.35f + 0.9f * k.j.x * k.j.x + 0.2f * k.j.z, d = max(q.x, 0.05f);
        float3 way = (o.off * 0.7f + 0.6f * float3(w * cos(TAU * k.j.z), z, w * sin(TAU * k.j.z))) * p.y * s_ + float3(0.0f, p.z * (0.5f + 0.7f * k.j.z), 0.0f);
        float3 at = o.at + way * thrown(age, d);
        at.y -= p.w * (age - thrown(age, d)) / d;
        return at;
    }
    if (k.mode == ARMS) {
        // small flames that a fire lights on its way in over the ground: size of the picture, radius of the ring, how far the way winds (rad) | seconds until
        // it is in the middle, arms, where it ends (share of the ring), loose. Each flares up where it was lit and then runs after the rest: none is left lying
        float run = after(k, age);
        float out_ = lerp(1.0f, q.z, k.r.x) * (1.0f - run * run);
        float2 at = arm(out_, lane(k, q.y, q.w), p.w, p.z) + (k.j.xz - 0.5f) * 0.10f * p.z * q.w;
        return float3(at.x, 0.42f * p.y * full(k), at.y);
    }
    if (k.mode == RUN) {
        // tongues of fire that run over the ground with a tail behind them: size of the picture, radius of the ring, how far the way winds (rad) | seconds they run, how many, how
        // long the tail is (s), radius where they end (share). With "align": "velocity"; the way of ARMS
        float out_ = 1.0f - saturate(age / max(q.x, 0.01f));
        // licks beside and over each other, or a tongue is a burning log
        float side = (k.j.z - 0.5f) * 0.30f * p.y * (0.3f + k.r.x) + 0.10f * p.y * sin(11.0f * age + TAU * (k.r.w * q.y + 0.6f * k.r.x));
        float a = TAU * lane(k, q.y, 0.04f) + p.w * out_, r = p.z * lerp(q.w, 1.0f, out_) + side;
        return float3(cos(a) * r, (0.13f + 0.16f * k.j.x * k.r.x) * p.y, sin(a) * r);
    }
    if (k.mode == BED) {
        // small fires on a patch of ground that burn on where they are: size of the picture, radius, how many places | how loose they are (m), how high the picture's middle is
        // over the ground (share of its size; 0: it lies there), the picture's own size does not follow the place's (1)
        float i = floor(k.r.w * p.w), a = 2.4f * i + 0.8f * place(i, 0.37f), r = p.z * sqrt((i + 0.35f) / p.w) * (0.85f + 0.25f * place(i, 0.71f)), loose_ = q.x * sqrt(k.r.x);
        return float3(cos(a) * r + cos(TAU * k.r.y) * loose_, 0.03f + 0.01f * k.r.x + q.y * p.y * full(k) * lerp(0.60f + 0.75f * place(i, 0.53f), 1.0f, q.z), sin(a) * r + sin(TAU * k.r.y) * loose_);
    }
    // WIND, round the body: size of the picture, radius, turns | seconds a front takes for its way, radius at its end (share), fronts, how fast it climbs (m/s; 0: a flame that
    // stands where it was lit). What climbs goes on round the body for a while
    float n = max(q.z, 1.0f), a = TAU * ((floor(k.r.w * n) + 0.5f) / n + p.w * k.r.x + 0.05f * (k.j.y - 0.5f));
    float r = p.z * lerp(1.0f, q.y, k.r.x) * (0.88f + 0.24f * k.j.x);
    if (q.w <= 0.0f) return float3(cos(a) * r, 0.42f * p.y * full(k), sin(a) * r);
    a += sign(p.w) * 2.6f * thrown(age, 1.4f) * (0.6f + 0.8f * k.j.z);
    r *= lerp(1.0f, 0.55f, soft(t * 1.3f));
    return float3(cos(a) * r, 0.05f + 0.25f * k.j.w + q.w * (0.5f + 0.9f * k.j.y) * age * (0.55f + 0.45f * soft(t * 2.0f)), sin(a) * r);
}

// how far the air carries a piece off its way now (m)
float carried(Part k, Spot o)
{
    if (k.mode == GATHER) { float f = saturate(k.age / max(lerp(k.q.x, k.q.y, o.high), 0.01f)); return k.q.z * saturate(f * 5.0f) * (1.0f - soft((f - 0.5f) * 2.0f)); }
    if (k.mode == SCATTER) return k.q.z * soft((k.age - loose(k, o.high)) * 3.0f);
    if (k.mode == SHED) return k.q.w * k.t;
    return k.mode == WIND && k.q.w > 0.0f ? 0.10f * k.t : 0.0f;
}

void seed(inout KilnSprite s, KilnContext c)
{
    s.aux = kiln_random(s);
    Part k = read(s, c);
    if (k.real && !warm(c) || k.cold && warm(c)) { s.alive = false; return; }
    s.life = max(s.life - longest(k), 0.1f) + k.head;
    s.age = k.head - wait(k, body(k));
    s.velocity = 0.0f;
}

void travel(inout KilnSprite s, KilnContext c)
{
    pace(s, c);
    Part k = read(s, c);
    float size = c.scale * c.play.size;
    Spot o = body(k);
    float3 here = spot(k, o, 0.0f), way = float3(0.0f, 0.0f, 0.0f);
    if (k.mode != BURN && k.mode != ARMS && k.mode != BED) way = (spot(k, o, 0.008f) - here) * 125.0f;
    here += kiln_curl(here * 0.9f + 5.0f * k.j.w, max(k.age, 0.0f) * 1.6f) * carried(k, o);
    if (k.mode == GATHER || k.mode == SHED || k.mode == SCATTER) here.y = max(here.y, 0.03f);
    s.position = c.origin + kiln_rotate(c.rotation, here) * size;
    s.velocity = kiln_rotate(c.rotation, way) * size;
}

// shaders/motion.hlsl's: how much of a line is left on the screen for an eye that isn't endlessly far away, and how the sprite has to lie
float seen(KilnSprite s, KilnContext c, float2 tilt, inout float roll)
{
    float3 way = s.velocity / max(length(s.velocity), 0.0001f);
    float cr = cos(roll), sr = sin(roll), b = way.y * tilt.x, level = 1.0f - way.y * way.y;
    float a = tilt.y * tilt.y * sr * sr + cr * cr;
    float part = (cr * b + sqrt(max(cr * cr * b * b - a * (b * b - level * tilt.y * tilt.y), 0.0f))) / a;
    if (level < 0.02f || part < 0.0001f) return saturate(part);
    float2 look = float2(-sr, cr) * part;
    float on = (look.y - b) / tilt.y;
    float2 right = float2(look.x * way.x + on * way.z, look.x * way.z - on * way.x) / level;
    float3 at = s.position - c.origin;
    float f = dot(at.xz, float2(-right.y, right.x)), far = max(6.0f + 1.2f * length(at) + f * tilt.x - at.y * tilt.y, 1.0f);
    look -= float2(dot(at.xz, right), f * tilt.y + at.y * tilt.x) / far * (on * tilt.x - way.y * tilt.y);
    roll = atan2(-look.x, look.y);
    return min(length(look), 1.0f);
}

void draw(inout KilnLook l, KilnSprite s, KilnContext c)
{
    Part k = read(s, c);
    Spot o = body(k);
    l.visible = l.visible && k.age >= 0.0f;
    if (l.scale.y > l.scale.x * 1.001f) l.scale.y = l.scale.x + (l.scale.y - l.scale.x) * seen(s, c, LEVEL, l.roll);
    if (k.dust || k.pale) { float3 tint = max(c.play.tint, 0.02f); l.color *= lerp(1.0f, tint, k.dust ? 0.2f : 0.5f) / tint; }
    if (k.real) l.color *= pow(max(c.play.tint, 0.002f) / FIRE, 0.6f) / max(c.play.tint, 0.002f);
    if (k.loop) l.alpha *= saturate(k.age * 22.0f + 0.35f) * saturate((1.0f - k.t) * 2.6f);
    if (k.mode == BURN || k.mode == ARMS || k.mode == BED || k.mode == WIND && k.q.w <= 0.0f) {
        float i = floor(k.r.w * k.p.w);
        l.scale *= full(k) * (k.mode == BURN ? o.thick : k.mode == BED ? lerp(0.60f + 0.75f * place(i, 0.53f), 1.0f, k.q.z) : 1.0f);
        // bright flames beside dull ones, and each cools as it goes: a fire has depth, or it is one yellow blot
        l.color *= lerp(0.45f, 1.35f, k.j.y) * lerp(1.15f, 0.40f, soft(k.t * 1.25f - 0.2f));
        if (k.mode == ARMS) l.alpha *= 1.0f - soft((after(k, k.age) - 0.80f) * 5.0f);
        return;
    }
    if (k.mode == RUN) {
        l.roll += 0.5f * TAU;                      // its foot goes ahead, its tip is blown back
        l.scale *= lerp(1.0f, 0.38f, k.r.x) * (0.65f + 0.6f * k.j.y);
        l.color *= lerp(1.15f, 0.55f, k.r.x);
        l.alpha *= 1.0f - soft((k.age / max(k.q.x, 0.01f) - 0.92f) * 10.0f);
        return;
    }
    // embers breathe: bright and dull by turns, each in its own time
    l.scale *= 0.55f + 0.9f * k.j.y * k.j.y;
    l.color *= 0.75f + 0.25f * sin(k.age * (9.0f + 13.0f * k.j.x) + TAU * k.j.w);
    if (k.mode == SCATTER) {
        float since = max(k.age - loose(k, o.high), 0.0f);
        l.color *= lerp(1.0f, 0.55f, soft(since * 1.2f));           // it cools as it runs
        if (k.p.w < 0.0f) { l.scale *= o.thick * (1.0f + 0.5f * since); l.alpha *= 1.0f - soft(since * 3.4f); }     // the husk goes to dust where it breaks
    }
}

#define KILN_SPAWN seed
#define KILN_UPDATE travel
#define KILN_DRAW draw
#include "kiln_hooks_main.hlsl"
