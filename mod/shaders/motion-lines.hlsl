// SPDX-License-Identifier: MIT
// Things that hang together, beside shaders/motion.hlsl: torn earth that streams back along a line, a vine along a line, a drop of venom that flies, chains out of the ground. The block's
// "shader".constants are user0 = (motion + flags, a, b, c) and user1 = (d, e, f, g). Metres and seconds, +y up, +z ahead. A line is 10 m long at scale 1.
//
// A layer starts with the effect and has all of its length as "lifetime": when a piece shows, and where it is, comes from here, out of one clock that runs with the play's speed. "size",
// "alpha" and "color" are plain numbers. Kiln's own fields say other things here: "roll" is the clock, "age" the picture (a block with a film has "fps": 100, so that 0.01 is one picture),
// "spin" a note. A block gives no "speed", "gravity", "drag", "roll" or "spin".
//
// The pieces of one body (the vine, a chain) need a number each. Kiln gives none, but it adds a sprite's place in the layer's list to its random state on every tick: a state that is the same
// for all at birth tells the place one tick later. Every play has lists of its own, so plays never mix. A layer has at least as many sprites as places; what it has over is not shown. Not
// more than 64 sprites to such a layer: more are born over several ticks, and the first of them have to fill the places.
//
// Flags, added to the motion's number: 0.5 pale (half of the play's tint), 0.25 dust (a fifth of it), 0.125 own: it has a colour of its own, and a play with a tint gives it another.
#include "kiln_hooks.hlsl"

static const float PI = 3.14159265f, TAU = 6.28318531f, FALL = 9.8f, FILM = 0.01f;
static const float2 DOWN = float2(0.927f, 0.375f);           // as in motion.hlsl: cos and sin of how far the camera looks down
static const uint KEY = 0x3A5C0000u;
static const float STREAM = 0.0f, SHED = 1.0f, HEAP = 2.0f, VINE = 3.0f, LEAF = 4.0f, BODY = 5.0f, DRIP = 6.0f, LINK = 7.0f, HOLE = 8.0f, THROWN = 9.0f, GLINT = 10.0f;
static const float NEW = 2.0f, BORN = 1.0f, WAITS = 0.10f;   // notes: not numbered yet, asked for its number, waits for the flight to move

struct Part { float mode, n, u, v, w, x, y, grow; float4 p, q; bool pale, dust, own; };

float soft(float f) { f = saturate(f); return f * f * (3.0f - 2.0f * f); }
float quick(KilnContext c) { return max(c.play.speed, 0.05f); }
float3 unit(float3 v) { return v / max(length(v), 0.00001f); }

Part read(KilnSprite s, KilnContext c)
{
    Part k;
    k.p = c.user0; k.q = c.user1;
    k.mode = floor(k.p.x);
    uint bits = (uint)((k.p.x - k.mode) * 8.0f + 0.1f);
    k.pale = (bits & 4u) != 0u; k.dust = (bits & 2u) != 0u; k.own = (bits & 1u) != 0u;
    k.grow = 1.0f;
    if (k.mode == VINE || k.mode == LINK) { float all_ = k.p.z; k.p.z = max(floor(all_ * min(c.play.count, 1.0f) + 0.01f), 4.0f); k.grow = all_ / k.p.z; }
    k.n = floor(s.aux); k.u = frac(s.aux);
    k.v = frac(k.u * 127.63f); k.w = frac(k.u * 2309.43f); k.x = frac(k.u * 41.17f + k.v * 3.1f); k.y = frac(k.v * 53.71f + k.w * 11.3f);
    return k;
}
// Which of the places a piece has: "places" is the third number in the block. A play with fewer sprites has fewer and longer pieces, or the end would be missing
float place(Part k) { return k.n - k.p.z * floor(k.n / k.p.z); }

// ---- torn earth ----
// The way the earth takes to the start: s = 1 at the far end, 0 at the start. It hangs a little and snakes, and the bends run along with it
float3 course(float s, float t)
{
    float a = TAU * (1.25f * s + 1.5f * t), hang = s * (1.0f - s);
    return float3(1.1f * hang * sin(a), hang * (0.75f * cos(a + 0.6f) - 0.7f), 0.0f);
}
float done(Part k, float t) { return (t - k.p.y * k.u) / (k.p.z * (0.82f + 0.36f * k.v)); }
// STREAM: seconds over which the pieces leave, seconds a piece needs, how wide they spread round the course | metres it is drawn out along its way (0 a round piece), pictures of its film
// (below 0: once on its way, above 0: round and round), how high it hangs over the course. A piece comes loose slowly and then hurries
float3 stream(Part k, float t, float size, float len)
{
    float gone = pow(saturate(done(k, t)), 1.75f), s = 1.0f - gone, s2 = s * s;
    float r = k.p.w * lerp(0.16f, 1.0f, pow(s, 0.8f)) * sqrt(0.08f + 0.92f * k.w), a = TAU * (k.x + 0.9f * gone * (0.6f + 0.8f * k.y));
    float3 at = course(s, t) + float3(cos(a) * r, sin(a) * r * 0.85f + k.q.z - 0.6f * k.y * s2 * s2 * s2, (k.w - 0.5f) * 0.9f * s2 * s2);
    return at * size + float3(0.0f, 0.0f, s * len);
}
float letGo(Part k) { return lerp(k.p.y, k.p.z, k.u) + k.p.w * pow(0.94f - 0.86f * k.v, 0.57f); }
// SHED: seconds from when to when a clod lets go after the first earth went by, seconds that needs for the whole way | how wide the stream is there. It comes along with the others, loses
// its way, and falls
float3 shed(Part k, float t, float size, float len)
{
    float go = letGo(k), s = 0.06f + 0.86f * k.v, a = TAU * k.x, f = max(t - go, 0.0f), run = 7.0f * (0.35f + 0.65f * k.w);
    float3 at = course(s, go) + float3(cos(a), 0.7f * sin(a), 0.0f) * k.q.x * sqrt(k.y);
    at += float3(cos(a) * 0.7f * f, (0.5f + 0.9f * k.w) * f - 0.5f * FALL * f * f, 0.0f);
    return at * size + float3(0.0f, 0.0f, s * len - run * (min(t - go, 0.0f) + (1.0f - exp(-1.6f * f)) / 1.6f));
}

// ---- the vine ----
static const float THROW = 0.30f, TAUT = 0.46f, DRY = 0.95f, BREAK = 1.12f;
float tip(float t) { return 1.08f * (1.0f - pow(1.0f - saturate(t / THROW), 2.2f)); }
// Where the vine is at g (0 the hand, 1 the end). strand: 0 the stem, 1 and 2 thin ones that wind round it
float3 vine(float g, float t, float strand, float size, float len)
{
    float m = g * len, loose = 1.0f - soft((t - THROW * 0.8f) / (TAUT - THROW * 0.8f)), held = sqrt(saturate(4.0f * g * (1.0f - g))), late = max(t - TAUT, 0.0f);
    float hum = t > TAUT ? exp(-7.0f * late) * cos(46.0f * late) : 0.0f, a = TAU * (m / max(4.2f * size, len / 3.2f) - 2.3f * t);
    // wide coils while it is thrown, widest behind the tip; pulled taut only a slight twist is left, and it hums; dry, it hangs
    float wide = held * (0.30f * loose + 0.045f) + 0.22f * loose * exp(-9.0f * abs(tip(t) - 0.06f - g)) * saturate(g * 6.0f);
    float3 at = float3(cos(a) * wide + 0.06f * held * hum, sin(a) * wide * 0.9f + held * held * (0.28f * loose - 0.24f * soft((t - DRY) / 0.25f)) - 0.10f * held * hum, 0.0f);
    if (strand > 0.5f) {
        float b = TAU * (m / max(1.55f * size, len / 7.0f) * (strand > 1.5f ? -1.0f : 1.0f) + 0.5f * strand + 0.2f);
        at += float3(cos(b), sin(b), 0.0f) * 0.125f * lerp(1.8f, 1.0f, soft(t / TAUT)) * saturate(g * 8.0f) * saturate((1.03f - g) * 9.0f);
    }
    return float3(at.xy * size, m);
}
// It breaks in four. Each length falls as it is and turns a little
float3 broken(float3 at, float g, float t, float size, float len, inout float3 way)
{
    float f = t - BREAK;
    if (f <= 0.0f) return at;
    float n = floor(g * 3.98f), a = (frac(n * 0.5f) > 0.25f ? -1.0f : 1.0f) * (1.0f + 0.3f * n) * f, ca = cos(a), sa = sin(a);
    float3 hub = vine((n + 0.5f) * 0.25f, BREAK, 0.0f, size, len), off = (at - hub) * float3(1.0f, 1.0f, 1.0f - 0.08f * saturate(f * 12.0f));
    way = float3(way.x, way.y * ca - way.z * sa, way.y * sa + way.z * ca);
    return hub + float3(off.x, off.y * ca - off.z * sa, off.y * sa + off.z * ca) + float3((n - 1.5f) * 0.3f, -0.3f - 0.5f * FALL * f * (0.85f + 0.1f * n), 0.0f) * f;
}

// ---- chains ----
static const float LET_GO = 3.45f, GRIP = 0.37f, ROUNDS = 1.36f, CAUGHT = 0.54f;
struct Chain { float turn_, far, start, height, side; };
Chain chain(float n)
{
    Chain h;
    h.turn_ = n < 0.5f ? 0.07f : n < 1.5f ? 0.41f : 0.73f;   h.far = n < 0.5f ? 1.95f : n < 1.5f ? 2.10f : 1.85f;   h.start = n < 0.5f ? 0.0f : n < 1.5f ? 0.18f : 0.40f;
    h.height = n < 0.5f ? 1.24f : n < 1.5f ? 0.66f : 0.95f;  h.side = n < 1.5f ? 1.0f : -1.0f;
    return h;
}
float3 hole(Chain h) { return float3(sin(TAU * h.turn_), 0.0f, cos(TAU * h.turn_)) * h.far; }
float straight(Chain h) { return sqrt(h.far * h.far - GRIP * GRIP + h.height * h.height); }
float whole(Chain h) { return straight(h) + TAU * GRIP * ROUNDS; }
float tug(float t) { return t > 0.0f ? 0.8f * exp(-7.0f * t) * sin(34.0f * t) : 0.0f; }
// Where a chain is, m metres along it from its hole, t seconds after it broke out
float3 links(Chain h, float m, float t)
{
    float reach = straight(h), close = soft((t - 0.34f) / 0.20f), a = TAU * h.turn_ + h.side * acos(GRIP / h.far), f = m / reach, over = t - (LET_GO - h.start);
    float3 at, touch = float3(sin(a) * GRIP, h.height, cos(a) * GRIP);
    if (m > reach) {
        // round the body, one round and a bit, climbing; wide at first, then it closes
        float grip = lerp(0.74f, GRIP, close) + 0.30f * soft(over * 2.5f), b = a + h.side * (m - reach) / grip;
        at = float3(sin(b) * grip, h.height + 0.17f * (m - reach) / (TAU * GRIP) + 0.05f * sin(b + 2.0f * h.turn_), cos(b) * grip) + float3(sin(a), 0.0f, cos(a)) * (GRIP - grip);
    } else {
        // thrown out it swings wide, up and to the side; caught, it is pulled taut and rings; the body tugs at it three times
        float slack = 1.0f - soft((t - 0.10f) / 0.46f), ring = t > CAUGHT ? exp(-6.5f * (t - CAUGHT)) * cos(40.0f * (t - CAUGHT)) : 0.0f, bow = f > 0.0f ? 4.0f * f * (1.0f - f) : 0.0f;
        ring += tug(t - 1.15f - 0.6f * h.turn_) + tug(t - 2.00f - 0.6f * h.turn_) + tug(t - 2.85f - 0.6f * h.turn_);
        float3 aside = float3(cos(TAU * h.turn_), 0.0f, -sin(TAU * h.turn_)) * h.side;
        at = lerp(hole(h), touch, f) + bow * (aside * (0.05f * ring - 0.65f * slack) + float3(0.0f, 0.75f * slack + 0.13f * ring - 0.05f * close, 0.0f));
    }
    if (over > 0.0f) {
        // it lets go, falls down and is dragged home
        at.y = min(at.y, max(at.y - 0.5f * FALL * over * over, 0.05f + 0.02f * sin(9.0f * m)));
    }
    return at;
}
float thrownOut(Chain h, float t) { return whole(h) * (1.0f - pow(1.0f - saturate(t / 0.50f), 1.8f)); }
float home(Chain h, float t) { float g = max(t - (LET_GO - h.start) - 0.10f, 0.0f); return (9.0f * g + 1.2f) * g; }
float metre(Part k, Chain h, float t) { return (place(k) + 0.5f) * whole(h) / k.p.z - 0.10f - home(h, t - h.start); }

// ---- where a piece is and which way it lies ----
void put(Part k, float t, KilnContext c, out float3 at, out float3 way)
{
    float size = c.play.size, len = 10.0f * c.scale;
    at = 0.0f; way = float3(0, 0, 1);
    if (k.mode == STREAM) { at = stream(k, t, size, len); way = stream(k, t + 0.02f, size, len) - at; if (dot(way, way) < 0.000001f) way = float3(0, 0, -1); return; }
    if (k.mode == SHED) { at = shed(k, t, size, len); way = float3(0, 0, -1); return; }
    if (k.mode == HEAP) {
        // a puff at one end: which end (1 the far one), when, seconds it lasts | how fast it goes out, rise (m/s), pictures of its film
        float f = max(t - k.p.z - 0.10f * k.y, 0.0f), g = (1.0f - exp(-3.0f * f)) / 3.0f, a = TAU * k.u;
        at = float3(cos(a) * k.q.x, sin(a) * 0.5f * k.q.x + k.q.y, (k.p.y > 0.5f ? -1.0f : 1.0f) * k.q.x * (0.4f + k.w)) * g * size + float3(0.0f, 0.0f, k.p.y * len);
        return;
    }
    if (k.mode == VINE) {
        // which strand, places, how many places a piece covers | 1 a shine that runs along it, pictures of its film, the first of them
        float g = (place(k) + 0.5f) / k.p.z, half_ = 0.5f / k.p.z;
        way = vine(g + half_, t, k.p.y, size, len) - vine(g - half_, t, k.p.y, size, len);
        at = broken(vine(g, t, k.p.y, size, len), g, t, size, len, way);
        return;
    }
    if (k.mode == LEAF) {
        // seconds after the tip that it comes out, metres its middle stands off. When the vine breaks it flutters down
        float g = 0.03f + 0.93f * k.u, a = TAU * k.v, f = max(t - BREAK - 0.12f * k.w, 0.0f);
        way = unit(float3(cos(a) + (0.12f + 1.6f * f) * sin(TAU * k.x + 9.0f * t), sin(a) + (0.10f + 1.2f * f) * cos(TAU * k.y + 7.0f * t), 0.55f));
        at = vine(g, min(t, BREAK), 0.0f, size, len) + (way * k.p.z + float3(0.4f * sin(TAU * k.x + 7.0f * f), -1.6f - 1.4f * f, 0.3f * cos(TAU * k.y + 5.0f * f)) * f) * size;
        return;
    }
    if (k.mode == LINK) {
        // which chain, links on it, metres a link is long | 1 only its shine
        Chain h = chain(k.p.y);
        float m = metre(k, h, t), d = 0.45f * whole(h) / k.p.z;
        at = links(h, m, t - h.start); way = links(h, m + d, t - h.start) - links(h, m - d, t - h.start);
    } else if (k.mode == HOLE) {
        // what lies round a hole: 0 a picture flat on the ground, 1 clods on its rim, 2 a film that stands on it; which hole (rim: by chance), height | radius, pictures of the film, seconds it lasts (0: to the end)
        Chain h = chain(k.p.y == 1.0f ? floor(3.0f * k.x) : k.p.z);
        at = hole(h) + float3(0.0f, k.p.w, 0.0f);
        if (k.p.y == 1.0f) {
            float a = TAU * k.u, f = saturate((t - h.start) / 0.24f), r = k.q.x * (0.85f + 0.45f * k.v) * lerp(0.4f, 1.0f, f);
            at += float3(cos(a) * r, 1.3f * f * (1.0f - f) * k.w - 0.25f * soft((t - LET_GO - 0.35f) / 0.5f), sin(a) * r);
        }
    } else if (k.mode == THROWN) {
        // earth thrown out of the holes: 0 clods that land, hop and lie, 1 dust; speed | pictures of the film, seconds of the dust, height of its middle
        Chain h = chain(floor(3.0f * k.x));
        float f = max(t - h.start - 0.05f * k.y, 0.0f), a = TAU * k.u;
        float3 v = float3(cos(a), 0.0f, sin(a));
        if (k.p.y < 0.5f) {
            float up = k.p.z * (0.45f + 0.55f * k.w), rest = 2.0f * up / FALL, g = min(f, rest), hop = 0.28f * up, b = clamp(f - rest, 0.0f, 2.0f * hop / FALL);
            at = hole(h) + (v * k.p.z * (0.10f + 0.30f * k.v) - unit(hole(h)) * 0.7f) * (g + 0.5f * b);
            at.y = up * g - 0.5f * FALL * g * g + hop * b - 0.5f * FALL * b * b + 0.03f;
        } else {
            float d = k.p.z * (1.0f - exp(-2.6f * f)) / 2.6f;
            at = hole(h) + v * d + float3(0.0f, k.q.z + 0.35f * d * k.w + 0.12f * f, 0.0f);
        }
    } else {
        // GLINT: where a chain closes round the body
        Chain h = chain(floor(3.0f * k.x));
        float a = TAU * k.u;
        at = float3(sin(a) * GRIP * 1.15f, h.height + 0.05f + 0.15f * k.v, cos(a) * GRIP * 1.15f);
    }
    at *= size * c.scale; way *= size * c.scale;
}

// Which picture of its film a piece shows now
float film(Part k, float t)
{
    if (k.mode == STREAM) return k.q.y > 0.0f ? 64.0f * k.y + 50.0f * t : -k.q.y * 0.999f * saturate(done(k, t));
    if (k.mode == SHED) return 64.0f * k.y + 40.0f * t;
    if (k.mode == HEAP) return k.q.z * 0.999f * saturate((t - k.p.z - 0.10f * k.y) / k.p.w);
    if (k.mode == VINE) {
        // four strips side by side and one tile of the bark after the other: neighbours take the first and the second strip, so that both go on along the vine
        float n = place(k), side = frac(n * 0.5f) > 0.25f ? 1.0f : 0.0f, along = floor(n * 0.5f);
        return k.q.y > 8.5f ? 4.0f * (3.0f - (along - 4.0f * floor(along * 0.25f))) + side + k.q.z : 7.0f - (n - 8.0f * floor(n * 0.125f));
    }
    if (k.mode == LEAF) { float f = floor(5.0f * k.y); return f > 2.5f ? f + 11.0f : f; }
    if (k.mode == LINK) return frac(place(k) * 0.5f) > 0.25f ? 1.0f : 0.0f;
    if (k.mode == HOLE) return k.p.y == 1.0f ? 64.0f * k.y : k.q.y * 0.999f * saturate((t - chain(k.p.z).start) / max(k.q.z, 0.01f));
    if (k.mode == THROWN) return k.p.y < 0.5f ? 64.0f * k.y + 45.0f * min(t, 0.9f) : k.q.x * 0.999f * saturate((t - chain(floor(3.0f * k.x)).start) / k.q.y);
    if (k.mode == BODY) { float f = k.p.w * t; return k.p.z + f - k.q.x * floor(f / k.q.x); }
    return k.q.w < 0.0f ? -k.q.w * 0.999f * saturate(t) : floor(k.q.w * k.y);
}

// Blue and violet are dark for the eye: a light in such a colour needs more of it. 1 for white
float lift(float3 tint) { return pow(clamp(dot(tint, float3(0.35f, 0.55f, 0.10f)) / max(tint.r, max(tint.g, tint.b)), 0.08f, 1.0f), -0.38f); }

void seed(inout KilnSprite s, KilnContext c)
{
    s.aux = kiln_random(s) * 0.998f + 0.001f;
    Part k = read(s, c);
    s.roll = 0.0f; s.age = 0.0f; s.position = c.origin; s.velocity = 0.0f;
    s.spin = k.mode == VINE || k.mode == LINK ? NEW : k.mode == BODY || k.mode == DRIP ? WAITS : 0.0f;
    if (s.spin == NEW) s.rng = KEY;
    if (s.spin == WAITS) s.velocity = kiln_rotate(c.rotation, float3(0, 0, 1));
}

// BODY: one picture that always lies along the flight: metres its middle is behind the head, first picture, pictures a second | how many there are, metres it is long, 1 lit from the left and
// shown when it flies to the right, -1 the other way, 0 always, metres it swings.
// DRIP: what comes off: how much of the flight's speed it keeps, how fast the air slows it, gravity | metres behind the head, how far it scatters (m/s), metres it is long (0 a round puff),
// pictures (below 0: a film, once)
// How much of it is out, 0 to 1: it comes out of one point and reaches no further back than it has flown, or the tail would go through whoever threw it
float out_(Part k, KilnSprite s, KilnContext c, float t) { return saturate(length(s.velocity) * t / (quick(c) * (k.p.y + 0.5f * k.q.y) * c.scale * c.play.size)); }
// The effect moves; a sprite sees that only from where it was
void fly(Part k, inout KilnSprite s, KilnContext c)
{
    float size = c.scale * c.play.size, dt = c.dt * quick(c);
    if (c.dt <= 0.0f) return;
    if (k.mode == BODY) {
        float3 dir = unit(s.velocity), went = c.origin - (s.position - s.velocity * c.dt + (s.spin == WAITS ? 0.0f : dir * k.p.y * out_(k, s, c, s.roll - dt) * size));
        if (s.spin == WAITS) s.roll = 0.0f;
        float far = length(went);
        if (far > 0.005f) { dir = s.spin == WAITS ? went / far : unit(lerp(dir, went / far, 0.5f)); s.spin = 0.0f; }
        else if (s.spin != WAITS) { s.spin -= c.dt; if (s.spin < -0.07f) s.alive = false; }       // the flight is over
        s.velocity = dir * (far > 0.005f ? far / c.dt : max(length(s.velocity), 0.01f));
        s.position = c.origin - (s.spin == WAITS ? 0.0f : dir * k.p.y * out_(k, s, c, s.roll) * size);
        return;
    }
    if (s.spin == WAITS) {
        s.roll = 0.0f;
        s.position -= s.velocity * c.dt;
        float3 went = c.origin - s.position, v = went / c.dt;
        float far = length(went), a = TAU * k.v;
        if (far < 0.01f) return;
        float3 dir = went / far, side = unit(cross(dir, float3(0.01f, 1.0f, 0.02f)));
        s.position = c.origin - went * k.u - dir * k.q.x * size;
        s.velocity = v * k.p.y * (0.8f + 0.4f * k.w) + (side * cos(a) + cross(side, dir) * sin(a)) * k.q.y * size * sqrt(k.x);
        s.spin = 0.0f;
        return;
    }
    s.velocity *= exp(-k.p.z * dt);
    // what is ahead of the drop has hit what the drop hit: it stops there and runs down
    if (dot(s.position + unit(s.velocity) * 0.5f * k.q.z * size - c.origin, s.velocity) > 0.0f) s.velocity.xz *= exp(-25.0f * dt);
    s.velocity.y -= k.p.w * dt;
}

void travel(inout KilnSprite s, KilnContext c)
{
    float t = s.roll - s.spin * c.dt + c.dt * quick(c);
    if (s.spin == NEW) { s.roll = t; s.spin = BORN; s.age = 0.0f; return; }
    if (s.spin == BORN) {
        uint n = s.rng - KEY;
        s.aux += n < 4096u ? (float)n : floor(kiln_random(s) * 4096.0f);
        s.spin = 0.0f;
    }
    Part k = read(s, c);
    s.roll = t;
    if (k.mode == BODY || k.mode == DRIP) fly(k, s, c);
    else {
        if (t >= s.life) s.alive = false;
        float3 at, way;
        put(k, t, c, at, way);
        s.position = c.origin + kiln_rotate(c.rotation, at);
        s.velocity = kiln_rotate(c.rotation, way);
    }
    if (k.mode == DRIP && s.roll >= s.life) s.alive = false;
    s.age = min((film(k, k.mode == DRIP && k.q.w < 0.0f ? s.roll / s.life : s.roll) + 0.5f * (k.mode == VINE || k.mode == LINK || k.mode == LEAF ? 1.0f : 0.0f)) * FILM, 0.99f * s.life);
}

// How much of a line's length is seen, and which way it lies on the screen: copied from motion.hlsl. Kiln turns such a sprite as if the eye were endlessly far away
float seen(KilnSprite s, KilnContext c, float2 tilt, inout float roll)
{
    float3 way = unit(s.velocity);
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
    float t = s.roll, size = c.play.size, part = 1.0f, turn_ = TAU * k.u + (k.x - 0.5f) * 5.0f * t;
    if (s.spin > 0.05f) { l.visible = false; return; }
    float3 tint = max(c.play.tint, 0.02f);
    if (k.dust || k.pale) l.color *= lerp(1.0f, tint, k.dust ? 0.2f : 0.5f) / tint;
    if (k.own) {
        float most = max(tint.r, max(tint.g, tint.b)), full = saturate(3.0f * (1.0f - min(tint.r, min(tint.g, tint.b)) / most));
        float3 self = l.color / tint;
        l.color = lerp(self, dot(self, float3(0.35f, 0.55f, 0.10f)) * 1.3f * lift(tint) * tint / most, full);
    }
    if (k.mode <= LEAF) l.scale /= max(c.scale, 0.001f);      // along a line only its length grows with the scale
    if (k.mode == VINE || k.mode == LINK || k.mode == LEAF || k.mode == STREAM && k.q.x > 0.0f || k.mode == BODY || k.mode == DRIP && k.q.z > 0.0f) part = seen(s, c, DOWN, l.roll);
    else l.roll = turn_;

    if (k.mode == STREAM) {
        float f = done(k, t), s_ = 1.0f - pow(saturate(f), 1.75f);
        l.visible = f > 0.0f && f < 1.0f;
        l.scale *= (0.70f + 0.60f * k.x) * lerp(0.35f, 1.0f, saturate(f * 7.0f)) * lerp(0.40f, 1.0f, sqrt(s_));
        if (k.q.x > 0.0f) l.scale.y = lerp(l.scale.x * 1.2f, k.q.x * size * (0.7f + 0.6f * k.y) * lerp(0.5f, 1.0f, sqrt(s_)), part);
        l.alpha *= saturate(f * 9.0f) * saturate((1.0f - f) * 7.0f);
        if (k.q.y < 0.0f) l.alpha *= 1.0f - 0.75f * k.u * k.u * k.u;                 // the last of the dust is thin, or one puff would hang there alone
        l.color *= lerp(0.72f, 1.18f, k.v);
    } else if (k.mode == SHED) {
        float f = t - letGo(k);
        l.visible = f > -0.12f;
        l.scale *= (0.55f + 0.9f * k.x * k.x) * saturate((f + 0.12f) * 9.0f) * saturate((s.life - t) * 8.0f);
        l.color *= 0.75f + 0.5f * k.w;
    } else if (k.mode == HEAP) {
        float f = (t - k.p.z - 0.10f * k.y) / k.p.w;
        l.visible = f > 0.0f && f < 1.0f;
        l.scale *= (0.65f + 0.7f * k.x) * lerp(0.35f, 1.0f, 1.0f - pow(1.0f - saturate(f), 3.0f));
        l.alpha *= saturate(f * 8.0f) * (1.0f - f);
        l.color *= lerp(0.75f, 1.1f, k.v);
    } else if (k.mode == VINE) {
        float n = place(k), g = (n + 0.5f) / k.p.z, near = saturate((tip(t) - g) * (k.p.y > 0.5f ? 6.0f : 12.0f)), end = 1.0f - soft((t - BREAK - 0.14f) / 0.20f), dry = soft((t - DRY + 0.05f * g) / 0.20f);
        l.visible = tip(t) > g && k.n < k.p.z;
        l.scale.x *= lerp(1.0f, 0.60f, g) * lerp(0.45f, 1.0f, soft(g * 14.0f + 0.1f)) * lerp(0.35f, 1.0f, near) * lerp(1.0f, 0.82f, dry);
        l.scale.y = max(k.p.w * 10.0f * c.scale / k.p.z * part * 1.04f, 0.3f * l.scale.x);
        l.alpha *= end;
        if (k.q.x > 0.5f) {
            // light in the sap: it goes with the tip to the end and comes back when the vine is pulled taut
            float back = 1.0f - (t - THROW) / 0.42f, at = t < THROW ? tip(t) : back, d = (g - at) * (t < THROW ? 5.0f : 4.0f);
            l.alpha *= min((0.42f + 1.0f * exp(-d * d)) * lift(tint), 1.8f) * (1.0f - dry);
        } else l.color = lerp(l.color, dot(l.color, 0.4f) * float3(0.95f, 0.72f, 0.48f), 0.85f * dry);
    } else if (k.mode == LEAF) {
        float g = 0.03f + 0.93f * k.u, from = THROW * (1.0f - pow(1.0f - min(g / 1.08f, 0.999f), 1.0f / 2.2f)) + k.p.y * (0.5f + k.w), f = saturate((t - from) / 0.16f), dry = soft((t - DRY - 0.08f * k.x) / 0.22f);
        l.visible = f > 0.0f;
        l.scale *= (0.65f + 0.7f * k.x) * f * (1.0f + 0.9f * (1.0f - f) * f) * lerp(1.0f, 0.75f, dry) * saturate((s.life - t) * 7.0f);
        l.scale.y *= lerp(0.55f, 1.0f, part);
        l.color *= lerp(float3(0.70f, 0.85f, 0.7f), float3(1.25f, 1.12f, 0.9f), k.y);
        l.color = lerp(l.color, dot(l.color, 0.4f) * float3(1.35f, 0.85f, 0.35f), 0.85f * dry);
    } else if (k.mode == LINK) {
        Chain h = chain(k.p.y);
        float t_ = t - h.start, m = metre(k, h, t);
        l.visible = t_ > 0.0f && m < thrownOut(h, t_) && m > -0.30f && k.n < k.p.z;
        float long_ = k.p.w * k.grow * size * c.scale, drawn = clamp(1.65f * length(s.velocity) / 0.9f, long_, 1.6f * long_);    // links never part, however wide the chain swings
        l.scale.y = drawn * lerp(0.45f, 1.0f, part);
        l.scale.x = 0.5f * long_;
        if (k.q.x > 0.5f) {
            // a gleam runs along it when it closes, and again now and then
            float d = (m / whole(h) - (1.0f - (t_ - CAUGHT) / 0.45f)) * 5.0f, d2 = (m / whole(h) - frac(t * 0.45f + h.turn_) * 1.6f + 0.3f) * 5.0f;
            l.alpha *= min((0.40f + (t_ > CAUGHT ? 1.0f * exp(-d * d) + 0.45f * exp(-d2 * d2) : 0.4f)) * lift(tint), 2.2f);
        } else l.color *= 0.85f + 0.3f * frac(place(k) * 0.618f);
    } else if (k.mode == HOLE) {
        Chain h = chain(k.p.y == 1.0f ? floor(3.0f * k.x) : k.p.z);
        float t_ = t - h.start, end = saturate((s.life - t) * 2.5f);
        l.visible = t_ > 0.0f;
        if (k.p.y == 0.0f) { l.roll = 0.0f; l.scale *= lerp(0.3f, 1.0f, 1.0f - pow(1.0f - saturate(t_ / 0.18f), 3.0f)); l.alpha *= saturate(t_ * 14.0f) * end; }
        else if (k.p.y == 1.0f) { l.roll = TAU * k.u; l.scale *= (0.55f + 0.9f * k.y) * saturate(t_ * 12.0f) * saturate((s.life - t) * 5.0f); l.color *= 0.7f + 0.55f * k.w; }
        else { float f = t_ / k.q.z; l.visible = f > 0.0f && f < 1.0f; l.roll = 0.0f; l.alpha *= saturate((1.0f - f) * 2.5f); }
    } else if (k.mode == THROWN) {
        float t_ = t - chain(floor(3.0f * k.x)).start;
        l.visible = t_ > 0.0f;
        if (k.p.y < 0.5f) { l.scale *= (0.5f + 1.0f * k.y * k.y) * saturate((1.7f + 0.5f * k.w - t_) * 4.0f); l.color *= 0.75f + 0.5f * k.v; l.roll = TAU * k.u + (k.v - 0.5f) * 16.0f * min(t_, 0.8f); }
        else { float f = t_ / k.q.y; l.visible = f > 0.0f && f < 1.0f; l.scale *= (0.65f + 0.7f * k.y) * lerp(0.3f, 1.0f, 1.0f - pow(1.0f - saturate(f), 3.0f)); l.alpha *= saturate(f * 9.0f) * (1.0f - f); l.roll = (k.v < 0.5f ? 0.5f : -0.5f) * PI + 1.2f * (k.w - 0.5f); }
    } else if (k.mode == GLINT) {
        float f = (t - chain(floor(3.0f * k.x)).start - CAUGHT + 0.04f - 0.10f * k.y) / 0.20f;
        l.visible = f > 0.0f && f < 1.0f;
        l.scale *= (0.6f + 0.8f * k.v) * (1.0f - 0.5f * f);
        l.alpha *= saturate(f * 8.0f) * (1.0f - f) * (1.0f - f);
    } else if (k.mode == BODY) {
        // it wobbles: long and thin, short and thick by turns
        float beat = sin(TAU * k.p.w * t / k.q.x * 2.0f), open = soft(t / 0.10f + 0.15f), far = out_(k, s, c, t);
        l.visible = k.q.z == 0.0f || sin(l.roll) * k.q.z <= 0.0f;
        l.roll += k.q.w * sin(9.0f * t);
        l.scale.x *= (1.0f - 0.10f * beat) * min(open, sqrt(far));
        l.scale.y = lerp(l.scale.x * 1.15f, k.q.y * size * c.scale * (1.0f + 0.13f * beat) * min(open, far), part);
    } else {
        float f = saturate(t / s.life);
        l.scale *= 0.65f + 0.7f * k.x;
        if (k.q.z > 0.0f) {
            // drawn out, thinner and thinner, until it is gone; it whips as it comes off
            l.roll += 0.42f * sin(TAU * k.w + 11.0f * t) * (1.0f - 0.6f * f);
            l.scale.y = k.q.z * size * c.scale * (0.65f + 0.7f * k.y) * lerp(0.45f, 1.25f, sqrt(f)) * lerp(0.3f, 1.0f, part);
            l.scale.x *= lerp(1.0f, 0.35f, f);
            l.alpha *= saturate(t * 25.0f) * saturate((1.0f - f) * 4.0f);
        } else { l.scale *= lerp(0.35f, 1.0f, 1.0f - (1.0f - f) * (1.0f - f)); l.alpha *= saturate(f * 6.0f) * (1.0f - f); }
    }
}

#define KILN_SPAWN seed
#define KILN_UPDATE travel
#define KILN_DRAW draw
#include "kiln_hooks_main.hlsl"
