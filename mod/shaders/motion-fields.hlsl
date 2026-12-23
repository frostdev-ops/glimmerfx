// SPDX-License-Identifier: MIT
// The motions of four effects that fill a place: threads of silk round somebody's legs, a wall of dust, a fall of dusk and a downpour. Beside shaders/motion.hlsl and with
// its habits: the block's "shader".constants are user0 = (motion + flags, a, b, c) and user1 = (d, e, f, g). Metres and seconds, +y up, +z ahead. The play's "size" scales
// a piece, its "speed" the whole of its time.
//
// A block that plays once throws all its sprites in one burst and has no "delay", "duration" or "rate": what comes later waits here, in the play's own time. So a play at
// another speed keeps its order. The sprites of such a block share one clock, their age, and what belongs together (the front of a wave, a gust) is a function of it.
//
// Flags, added to the motion's number: 0.25 dust (two fifths of the play's tint), 0.5 pale (half of it), 0.125 breath: begins BREATH seconds late.
#include "kiln_hooks.hlsl"

static const float PI = 3.14159265f, TAU = 6.28318531f, BREATH = 0.17f, PICTURE = 100.0f, HOLD = 1000.0f;
static const float2 DOWN = float2(0.927f, 0.375f), LEVEL = float2(0.978f, 0.208f);      // cos and sin of how far the camera looks down, which a hook can't ask
static const float THREAD = 0.0f, SHEET = 1.0f, GLINT = 2.0f, WALL = 3.0f, TONGUE = 4.0f, CREST = 5.0f, HANG = 6.0f, FOLD = 7.0f, HEM = 8.0f, STAR = 9.0f,
    DROP = 10.0f, CURTAIN = 11.0f, SPLASH = 12.0f, MIST = 13.0f, WET = 14.0f, NET = 15.0f;

struct Part { float mode, u, v, w, x, y, age, life, t, size, place; float4 p, q; bool dust, pale, late; };

float soft(float f) { f = saturate(f); return f * f * (3.0f - 2.0f * f); }
float quick(KilnContext c) { return max(c.play.speed, 0.05f); }
float hash1(float n) { return frac(sin(n * 12.9898f + 4.1414f) * 43758.547f); }
bool clings(float mode) { return mode == THREAD || mode == SHEET || mode == NET; }
// what lies on the ground hangs a little above it, out of the grass: that gap stays the same at every "size"
float gap(Part k, float metres) { return metres / max(k.size, 0.001f); }

// SILK: this many places for a thread, and no more: so a glint runs along a thread that is most likely there
static const float SLOTS = 17.0f;

Part read(KilnSprite s, KilnContext c)
{
    Part k;
    k.p = c.user0; k.q = c.user1;
    k.mode = floor(k.p.x);
    uint bits = (uint)((k.p.x - k.mode) * 8.0f + 0.1f);
    k.pale = (bits & 4u) != 0u; k.dust = (bits & 2u) != 0u; k.late = (bits & 1u) != 0u;
    k.u = k.mode < 2.5f ? (floor(s.aux * SLOTS) + 0.5f) / SLOTS : s.aux;
    k.v = k.mode < 2.5f ? hash1(k.u * SLOTS + 1.0f) : frac(k.u * 127.63f);
    k.w = k.mode < 2.5f ? hash1(k.u * SLOTS + 37.0f) : frac(k.u * 2309.43f);
    k.x = k.mode < 2.5f ? hash1(k.u * SLOTS + 71.0f) : frac(k.u * 41.17f + k.v * 3.1f);
    k.y = k.mode < 2.5f ? frac(s.aux * 6151.7f) : frac(k.v * 53.71f + k.w * 11.3f);            // of a thread: its own, whatever its place
    k.size = c.scale * c.play.size;
    if (clings(k.mode)) { k.age = s.roll; k.life = max(s.life - HOLD, 0.01f); }
    else {
        float head = k.mode == SPLASH || k.mode == MIST ? k.w * k.p.z : k.mode == WALL ? 0.6f * k.w : k.mode == CURTAIN || k.mode == FOLD ? (floor(k.w * abs(k.q.w)) + 0.5f) * PICTURE : 0.0f;
        k.age = max(s.age - head - (k.late ? BREATH : 0.0f), 0.0f);
        k.life = max(s.life - head - (k.late ? BREATH : 0.0f), 0.01f);
    }
    k.t = saturate(k.age / k.life);
    k.place = 40.0f * hash1(floor(c.origin.x * 3.0f) * 0.37f + floor(c.origin.z * 3.0f) * 0.73f);      // no two places tear alike
    return k;
}
float headstart(Part k) { return k.mode == SPLASH || k.mode == MIST ? k.w * k.p.z : k.mode == WALL ? 0.6f * k.w : k.mode == CURTAIN || k.mode == FOLD ? (floor(k.w * abs(k.q.w)) + 0.5f) * PICTURE : 0.0f; }

// ---- silk -------------------------------------------------------------------------------------------------------------------------------------
// art/strand.py: how deep the thread of each picture sags, as a share of its length; the seventh is drawn half as wide as it is shown, the eighth has let go
static const float FLY = 0.34f, LET = 0.60f;               // seconds it floats out until it sticks, and hangs loose before it is gone

// Both ends of a thread, round the body, and how long it is between them. radius of the legs, lowest and highest hold | nearest and farthest foot, how loose, of a sheet: the side of the
// leg it goes to on the screen (1 right, -1 left)
void ends(Part k, out float3 top, out float3 foot, out bool swag)
{
    float a = TAU * k.u, b = a + 1.5f * (k.w - 0.5f), far = lerp(k.q.x, k.q.y, k.x);
    swag = k.mode != SHEET && frac(k.v * 7.3f) < 0.18f;     // from shin to shin, not to the ground
    top = float3(k.p.y * cos(a), lerp(k.p.z, k.p.w, k.v), 0.7f * k.p.y * sin(a));
    foot = float3(far * cos(b), gap(k, 0.03f), far * sin(b));
    if (swag) foot = float3(-1.35f * k.p.y * cos(b), top.y * (0.45f + 0.5f * k.x), k.p.y * (k.w < 0.5f ? -1.3f : 1.3f));
}
float loose(Part k, float apart) { return apart * (1.06f + k.q.z * (0.25f + 0.75f * frac(k.y * 3.7f))); }
// how deep a thread of this length hangs between two points so far apart; it hangs less where it stands steep, and one that ends on the ground lies down on it and goes no deeper
float slack(float length_, float3 chord, bool swag)
{
    float c = length(chord), low = 0.433f * sqrt(max(length_ * length_ - c * c, 0.0f)) * lerp(0.45f, 1.0f, length(chord.xz) / max(c, 0.001f));
    return swag ? low : min(low, 0.08f * c + 0.45f * abs(chord.y));
}
float sagging(Part k, float length_, float3 chord, bool swag)
{
    return slack(length_, chord, swag) * (1.0f + 0.22f * sin(1.9f * k.age + 40.0f * k.y) + 0.12f * sin(4.3f * k.age + 17.0f * k.y));      // it sways
}
float deep(float i) { return i < 0.5f ? 0.0f : i < 1.5f ? 0.03f : i < 2.5f ? 0.07f : i < 3.5f ? 0.12f : i < 4.5f ? 0.17f : i < 5.5f ? 0.21f : 0.42f; }
float picture(float share) { return share < 0.016f ? 0.0f : share < 0.05f ? 1.0f : share < 0.095f ? 2.0f : share < 0.145f ? 3.0f : share < 0.19f ? 4.0f : share < 0.30f ? 5.0f : 6.0f; }

// THREAD, SHEET. What it holds to on the ground stays where it is while the legs walk on: it pulls taut, then drags behind until it lets go. The velocity is the way from its
// foot to its upper end and the position the middle, so the foot is known again in the next tick. The age only picks the picture ("fps": 0.01); the roll counts the seconds
void cling(inout KilnSprite s, KilnContext c)
{
    float dt = c.dt * quick(c);
    float3 foot = s.position - s.velocity * (c.dt + 0.5f), top, stick;
    s.spin = 0.0f;
    s.roll += dt;
    Part k = read(s, c);
    if (k.mode == NET) {
        // a web flat on the ground: it stays where it was laid, and goes sooner when its feet have left it. "size" is its width | which picture
        float2 left_ = s.position.xz - c.origin.xz;
        if (dot(left_, left_) > 0.16f * k.size * k.size) s.life -= 1.2f * dt;
        if (k.age >= k.life) s.alive = false;
        s.age = (k.q.x + 0.5f) * PICTURE;
        return;
    }
    bool swag;
    ends(k, top, stick, swag);
    float length_ = loose(k, length(top - stick)) * k.size;
    top = c.origin + kiln_rotate(c.rotation, top) * k.size;
    stick = c.origin + kiln_rotate(c.rotation, stick) * k.size;
    float ground = c.origin.y + 0.02f, left = k.life - k.age;
    bool torn = left < LET && !swag;
    if (left <= 0.0f) { s.alive = false; return; }
    if (k.age < FLY) {
        float f = soft(k.age / FLY);
        foot = lerp(top, stick, f) + float3(0.0f, 0.22f * sin(PI * f) * length_, 0.0f);
    } else if (left > LET) {
        if (swag) foot = stick;
        float3 way = foot - top;
        float far = length(way);
        if (far > length_) { foot = top + way * (length_ / far); s.life -= 1.6f * dt; torn = true; }          // it came off the ground, trails behind and won't hold for long
        foot.y = max(foot.y, ground);
    } else {
        // it lets go: the foot swings in under the hold and hangs
        float3 rest = lerp(top, stick, 0.45f + 0.35f * sin(5.0f * (LET - left)) * (k.y - 0.5f)) - float3(0.0f, 0.30f * length_, 0.0f);
        foot = lerp(foot, rest, 1.0f - exp(-7.0f * dt));
        foot.y = max(foot.y, ground);
    }
    float3 chord = top - foot;
    s.position = 0.5f * (top + foot);
    s.velocity = chord;
    float i = k.mode == SHEET ? (k.q.w > 0.0f ? 0.0f : 3.0f) + (k.y < 0.5f ? 0.0f : 4.0f) : torn ? 7.0f : picture(sagging(k, length_, chord, swag) / max(length(chord), 0.001f));
    s.age = (i + 0.5f) * PICTURE;
}

// ---- a wave -----------------------------------------------------------------------------------------------------------------------------------
// WALL, TONGUE, CREST, HANG, FOLD, HEM, STAR: speed at the start, reach, height | ..., radius it starts at
float front(Part k, float age) { return k.q.y + k.p.z * (1.0f - exp(-age * k.p.y / k.p.z)); }
// when the front comes past r metres
float passes(Part k, float r) { return -k.p.z / k.p.y * log(max(1.0f - (r - k.q.y) / k.p.z, 0.02f)); }
// lobes and clefts all round: about -1 to 1
float lobes(float a, float n) { return 0.42f * sin(3.0f * a + n) + 0.30f * sin(5.0f * a + 2.3f * n) + 0.22f * sin(8.0f * a - 1.7f * n) + 0.16f * sin(13.0f * a + 3.1f * n); }

// ---- rain -------------------------------------------------------------------------------------------------------------------------------------
// It falls from the first moment, swells in gusts that move across the place along +x, and ends with single drops: how much of it falls, 0 to 1
static const float WIND = 11.0f;                           // m/s a gust crosses the place at
float swell(float t) { return 0.5f - 0.5f * cos(TAU * (t - 0.45f) / 1.75f); }
float gust(Part k, float t, float x) { return t < 0.45f + x / WIND ? 0.0f : swell(t - x / WIND); }
float pours(Part k, float t, float x)
{
    float end = k.life - 1.35f;
    return (0.35f + 0.65f * soft(t / 0.55f)) * (1.0f - soft((t - end) / 1.15f)) * (0.55f + 0.45f * gust(k, t, x));
}

// where a sprite is, metres from the effect's place, before "size" and turning. way: where it goes, for "align": "velocity"
float3 spot(Part k, KilnContext c, out float3 way)
{
    float4 p = k.p, q = k.q;
    float a = TAU * k.u, age = k.age;
    float2 out_ = float2(cos(a), sin(a));
    way = float3(out_.x, 0.0f, out_.y);
    if (k.mode == GLINT) {
        float3 top, foot;
        bool swag;
        ends(k, top, foot, swag);
        float far = length(top - foot), len = loose(k, far), g = lerp(0.04f, 0.97f, k.t), low = slack(len, top - foot, swag);
        return lerp(top, foot, g) - float3(0.0f, 4.0f * g * (1.0f - g) * low * 0.85f, 0.0f);
    }
    if (k.mode == WALL) {
        // the head of a wave that rolls: what lies at its foot runs ahead, goes up at the front and back over the top. | how far it rolls (rad), start, depth (share of the
        // height), seconds until it breaks up
        float n = lobes(a, k.place), stands = soft(age / 0.55f + 0.12f) * lerp(1.0f, 0.62f, soft((age - q.w) / 1.1f)), high = p.w * stands * (1.0f + 0.42f * lobes(a, k.place + 9.0f));
        float b = TAU * k.v + q.x * (1.0f - exp(-1.2f * age)), rr = 0.45f + 0.55f * k.w;
        float r = front(k, age) * (1.0f + 0.10f * n) + rr * cos(b) * 0.5f * q.z * high;
        float up = high * (0.13f + 0.38f * (1.0f + rr * sin(b)));
        return float3(out_.x * r, up, out_.y * r);
    }
    if (k.mode == TONGUE) {
        // a picture of dust that runs low over the ground at its foot, twice as wide as high. The block's "size" is 1. The picture runs to the right, or to the left if the height is
        // below 0: a block has both, and draw() shows the one that goes the way the dust goes | how far they lie apart, start, height at birth (share), drift (m/s)
        float r = front(k, age) * (1.0f + 0.10f * lobes(a, k.place)) - q.x * k.w * k.w + q.w * age;
        return float3(out_.x * r, 0.36f * abs(p.w) * (0.65f + 0.7f * k.x) * lerp(q.z, 1.0f, sqrt(k.t)), out_.y * r);
    }
    if (k.mode == CREST) {
        // torn off the top of the wall and left behind | how much it lags (m/s), start, how it rises (m/s), seconds over which they come off
        float from = q.w * k.v, since = max(age - from, 0.0f), r = front(k, from + since * 0.6f) * (1.0f + 0.10f * lobes(a, k.place)) - q.x * since * 0.5f;
        float high = p.w * soft((from + since) / 0.55f + 0.12f) * (1.0f + 0.42f * lobes(a, k.place + 9.0f));
        return float3(out_.x * r, high * (0.80f + 0.30f * k.w) + q.z * since * exp(-0.6f * since), out_.y * r);
    }
    if (k.mode == HANG) {
        // what stays in the air behind the front, each from when that came past | how it rises (m/s, below 0 it sinks), start, how far it drifts on (m), how flat (share of the
        // height at the rim). A height below 0.25 is only a gap over the ground, for a flat picture
        float r = q.y + p.z * 0.94f * sqrt(k.v), since = max(age - passes(k, r), 0.0f), f = 1.0f - exp(-1.6f * since);
        r += q.z * f;
        if (p.w < 0.25f) return float3(out_.x * r, gap(k, p.w * (0.4f + 0.6f * k.w)), out_.y * r);           // it lies on the ground
        return float3(out_.x * r, p.w * (0.15f + 0.85f * k.w) * lerp(1.0f, q.w, r / (q.y + p.z)) * (0.6f + 0.4f * f) + q.x * since, out_.y * r);
    }
    if (k.mode == FOLD) {
        // a curtain that is swept outwards, its folds | how far they sway, start, seconds until it lifts, pictures
        float r = front(k, age) * (1.0f + 0.035f * lobes(a, k.place)) - 0.5f * k.v + q.x * sin(3.1f * age + 9.0f * a), high = p.w * (0.7f + 0.6f * k.x) * soft(age / 0.5f + 0.15f);
        return float3(out_.x * r, 0.5f * high + 1.1f * pow(saturate((age - q.z) / 1.2f), 2.0f), out_.y * r);
    }
    if (k.mode == HEM) {
        // the light at the foot of it: pieces along the ring that go up and down with the folds | how far, start, how thick the band is, seconds until it is gone
        float r = front(k, age) * (1.0f + 0.035f * lobes(a, k.place));
        way = float3(-out_.y, 0.0f, out_.x);
        return float3(out_.x * r, p.w + q.x * (0.6f * sin(9.0f * a + 3.1f * age) + 0.4f * sin(17.0f * a - 2.3f * age + k.place)) + q.z * (k.w - 0.5f), out_.y * r);
    }
    if (k.mode == STAR) {
        // each lights up when the front has come past, hangs there and sinks | how fast (m/s2), start, how high the lowest is, seconds they stay
        float r = q.y + p.z * 0.95f * sqrt(k.v), since = max(age - passes(k, r) - 0.25f * k.y, 0.0f), dome = sqrt(saturate(1.0f - 0.8f * pow(r / (q.y + p.z), 2.0f)));
        float y = q.z + (p.w - q.z) * k.w * dome - 0.5f * q.x * (0.5f + k.x) * since * since;
        float2 sway = 0.12f * float2(sin(1.3f * since + 40.0f * k.x), cos(1.1f * since + 30.0f * k.y));
        return float3(out_.x * r + sway.x, max(y, 0.05f), out_.y * r + sway.y);
    }
    if (k.mode == DROP || k.mode == CURTAIN) {
        // falls again and again, every time somewhere else: radius, height, speed | slant in a lull and in a gust (metres aside a metre of height), how bright it is against the
        // sky, pictures. Its way is straight: the wind is that of the moment it left
        float round_ = p.z / p.w, n = floor(k.w * 7.0f + k.age / round_ + k.v), f = frac(k.w * 7.0f + k.age / round_ + k.v), left = age - f * round_;
        float b = TAU * hash1(k.u * 91.0f + n), r = p.y * pow(hash1(k.v * 57.0f + n * 1.7f), 0.60f), x = r * cos(b), slant = lerp(q.x, q.y, gust(k, max(left, 0.0f), x + p.y));
        way = float3(slant, -1.0f, 0.25f * slant) * p.w;
        float y = p.z * (1.0f - f);
        return float3(x, y, r * sin(b)) - float3(slant, 0.0f, 0.25f * slant) * y;
    }
    if (k.mode == SPLASH || k.mode == MIST) {
        // SPLASH where a drop lands, again and again in another place: radius, seconds of one (the film's length), its middle over the ground (m) | 1 it lies flat: a ring
        // MIST, spray that the gusts drive over the ground: radius, seconds of one, height | how fast it is driven (m/s)
        float n = floor(k.age / p.z + k.w), f = frac(k.age / p.z + k.w);
        float b = TAU * hash1(k.u * 91.0f + n), r = p.y * pow(hash1(k.v * 57.0f + n * 1.7f), 0.55f), x = r * cos(b);
        if (k.mode == SPLASH) return float3(x, q.x > 0.5f ? gap(k, 0.05f) : p.w * (0.6f + 0.8f * hash1(k.x * 71.0f + n)), r * sin(b));
        return float3(x + q.x * p.z * (f - 0.5f) * (0.4f + 0.6f * gust(k, age, x + p.y)), p.w * (0.35f + 0.65f * k.x) * (0.7f + 0.6f * f), r * sin(b) + 0.25f * q.x * p.z * (f - 0.5f));
    }
    // WET, a dark patch on the ground: radius
    float r = p.y * sqrt(k.v);
    return float3(out_.x * r, gap(k, 0.05f + 0.02f * k.w), out_.y * r);
}

// ---- hooks ------------------------------------------------------------------------------------------------------------------------------------
void seed(inout KilnSprite s, KilnContext c)
{
    s.aux = kiln_random(s);
    s.spin = 0.0f;
    if (clings(floor(c.user0.x))) {
        s.life += HOLD; s.roll = 0.0f; s.velocity = 0.0f; s.position = c.origin + float3(0.0f, floor(c.user0.x) == NET ? 0.03f : 0.0f, 0.0f);
        return;
    }
    Part k = read(s, c);
    s.age += headstart(k);
    s.life += headstart(k);
}

void travel(inout KilnSprite s, KilnContext c)
{
    if (clings(floor(c.user0.x))) { cling(s, c); return; }
    s.age += c.dt * (quick(c) - 1.0f);        // Kiln counts a sprite's age in real seconds: here it runs with the play's speed. At speed 1 this adds nothing
    Part k = read(s, c);
    float3 way, at = spot(k, c, way);
    s.position = c.origin + kiln_rotate(c.rotation, at) * k.size;
    s.velocity = kiln_rotate(c.rotation, way) * k.size;
    if (k.mode == HANG || k.mode == CREST) {
        float loose_ = soft(k.age - 0.4f) * 0.35f;
        s.position += kiln_curl(at * 0.45f + k.place, k.age * 0.8f) * loose_ * k.size;
    }
}

// Turns a stretched sprite the way the eye sees its line, and returns how much of the line's length the eye gets: shaders/motion.hlsl explains it.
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
    float4 p = k.p, q = k.q;
    float mode = k.mode, age = k.age, a = TAU * k.u, out_ = -sin(l.roll);       // out_: with "align": "velocity", how much of its way goes to the right on the screen
    if (k.late) l.visible = l.visible && age > 0.0f;
    if (k.dust || k.pale) { float3 tint = max(c.play.tint, 0.02f); l.color *= lerp(1.0f, tint, k.dust ? 0.4f : 0.5f) / tint; }
    if (clings(mode)) {
        float3 top, foot;
        bool swag;
        ends(k, top, foot, swag);
        float far = length(s.velocity), left = k.life - age, there = saturate(age * 9.0f) * soft(left / 0.42f);
        if (mode == NET) {
            l.roll = 0.0f;
            l.alpha *= soft(age / 0.9f) * soft(left / 0.9f);
            l.scale *= 0.75f + 0.25f * soft(age / 0.6f);
            return;
        }
        if (mode == SHEET) {
            // a web that hangs from the leg out to the ground: its high corner is at the leg, so there is a picture for each side, and only the one that fits is shown. One that comes
            // towards the eye would be a bundle of lines: it is not there
            float sideways = sin(l.roll), wide = min(abs(sideways) / max(abs(cos(l.roll)), 0.05f) * abs(s.velocity.y), length(s.velocity.xz)), open_ = soft(age / 0.6f + 0.1f);
            l.visible = l.visible && sideways * q.w > 0.0f;
            l.scale.x = 1.43f * wide * open_ * (1.0f + 0.04f * sin(2.2f * age + 30.0f * k.y));
            l.scale.y = 1.27f * max(abs(s.velocity.y), 0.12f * k.size) * open_;
            l.roll = 0.05f * sin(1.7f * age + 20.0f * k.y);
            l.alpha *= there * soft((wide / max(length(s.velocity.xz), 0.01f) - 0.30f) / 0.45f);
            return;
        }
        float len = loose(k, length(top - foot)) * k.size, sag = sagging(k, len, s.velocity, swag), i = floor(s.age / PICTURE), part = max(seen(s, c, LEVEL, l.roll), 0.12f);
        l.scale.y = far * part * 1.064f;
        if (i > 6.5f) { l.scale.x = 0.5f * len * (1.0f + 0.5f * sin(9.0f * age + 30.0f * k.y)); l.roll += 0.09f * sin(7.0f * age + 20.0f * k.y); }
        else {
            // one that leads towards the eye hangs down along itself: no bow to the side is seen of that
            l.scale.x = i < 0.5f ? 0.53f * far : sag / (deep(i) * (i > 5.5f ? 0.94f : 1.88f)) * lerp(0.40f, 1.0f, abs(sin(l.roll)));
            if (sin(l.roll) > 0.0f) l.roll += PI;                         // it always sags downwards
        }
        l.alpha *= there * (0.65f + 0.35f * k.x) * lerp(0.12f, 1.0f, soft(abs(sin(l.roll)) * 1.2f));       // seen end on, threads are a bundle: those step back
        return;
    }
    if (mode == GLINT) {
        l.scale *= 0.6f + 0.8f * k.y;
        l.alpha *= saturate(k.t * 8.0f) * saturate((1.0f - k.t) * 6.0f) * (0.65f + 0.35f * sin(37.0f * k.t + 20.0f * k.y));
        return;
    }
    if (mode == WALL) {
        float n = lobes(a, k.place), stands = soft(age / 0.55f + 0.12f) * lerp(1.0f, 0.62f, soft((age - q.w) / 1.1f)), high = p.w * stands * (1.0f + 0.42f * lobes(a, k.place + 9.0f));
        float y = (s.position.y - c.origin.y) / max(high * k.size, 0.01f), torn = age - q.w - 0.30f * n - 0.55f * (k.x - 0.35f), gone = saturate(torn / 1.15f);
        l.scale *= high * (0.62f + 0.42f * k.x) * (1.0f + 0.70f * gone);
        // light from above and from the sun's side; its foot lies in its own shade
        float sun_ = dot(normalize(c.sun.xz + 0.001f), normalize(s.position.xz - c.origin.xz + 0.001f));
        l.color *= lerp(lerp(0.40f, 1.12f, soft(y * 1.05f)), 1.10f, soft(1.6f * gone)) * (1.0f + 0.20f * sun_) * (0.88f + 0.24f * k.w);
        l.color *= 1.0f + 0.15f * gone;
        l.alpha *= saturate(age * 12.0f) * pow(1.0f - gone, 1.6f) * saturate((k.life - age) * 4.0f);
        l.roll = 1.3f * (k.y - 0.5f) + out_ * 1.0f * (1.0f - exp(-1.2f * age));
        return;
    }
    if (mode == TONGUE) {
        l.visible = l.visible && (out_ >= 0.0f) == (p.w > 0.0f);
        l.roll = 0.55f * cos(l.roll) * out_;
        l.scale *= abs(p.w) * (0.65f + 0.7f * k.x) * lerp(q.z, 1.0f, sqrt(k.t));
        l.scale.x *= (2.0f + 0.8f * k.v) * (0.55f + 0.45f * abs(out_));
        l.color *= 0.80f + 0.3f * k.x;
        return;
    }
    if (mode == CREST) {
        float since = age - q.w * k.v, f = saturate(since / max(k.life - q.w, 0.1f));
        l.visible = l.visible && since > 0.0f && since < k.life - q.w;
        l.scale *= (0.6f + 0.8f * k.x) * (0.45f + 0.9f * sqrt(f));
        l.alpha *= saturate(since * 7.0f) * pow(1.0f - f, 1.3f);
        l.roll = PI * 0.5f * (out_ > 0.0f ? 1.0f : -1.0f) + 1.1f * (k.y - 0.5f) + out_ * 0.8f * f;       // the film is a tall one: torn dust lies along its way
        return;
    }
    if (mode == HANG) {
        float r = q.y + p.z * 0.94f * sqrt(k.v), since = age - passes(k, r);
        l.visible = l.visible && since > 0.0f;
        l.scale *= (0.65f + 0.7f * k.x) * (0.5f + 0.5f * soft(since / 0.8f) + 0.12f * max(since, 0.0f));
        l.alpha *= soft(since / 0.45f) * (1.0f - soft((age - k.life * (0.42f + 0.22f * k.y)) / (0.36f * k.life)));
        l.color *= 0.75f + 0.4f * k.w;
        l.roll = p.w < 0.25f ? 0.0f : TAU * k.y + (k.x - 0.5f) * 0.9f * age;
        return;
    }
    if (mode == FOLD) {
        float up = pow(saturate((age - q.z) / 1.2f), 2.0f);
        l.scale.y = p.w * (0.7f + 0.6f * k.x) * soft(age / 0.5f + 0.15f) * k.size * (1.0f + 0.5f * up);
        l.scale.x *= (0.6f + 0.8f * k.v) * (0.35f + 0.65f * soft(age / 0.6f)) * (1.0f + 0.25f * sin(3.1f * age + 9.0f * a));
        l.alpha *= saturate(age * 9.0f) * (1.0f - soft((age - q.z - 0.35f * k.y) / 0.85f));
        l.roll = out_ * (0.30f * exp(-1.4f * age) + 0.08f * sin(3.1f * age + 9.0f * a));       // its top hangs back
        return;
    }
    if (mode == HEM) {
        float f = saturate(age / q.w), glow = saturate(age * 14.0f) * pow(1.0f - f, 1.1f);
        if (l.scale.y > l.scale.x * 1.001f) {
            float r = length(s.position.xz - c.origin.xz), part = seen(s, c, DOWN, l.roll);
            l.scale.x *= (0.6f + 0.8f * k.x) * (0.45f + 0.55f * soft(age / 0.4f));
            l.scale.y = max(r * (0.10f + 0.16f * k.y) * part, l.scale.x);
        } else l.scale *= (0.6f + 0.8f * k.x) * (0.35f + 0.65f * soft(age / 0.5f));
        l.alpha *= glow * (0.45f + 0.55f * k.x) * (0.75f + 0.25f * sin(11.0f * a + 7.0f * age));
        return;
    }
    if (mode == STAR) {
        float r = q.y + p.z * 0.95f * sqrt(k.v), since = age - passes(k, r) - 0.25f * k.y, left = k.life * (0.72f + 0.28f * k.x) - age;
        l.visible = l.visible && since > 0.0f && left > 0.0f;
        l.scale *= (0.35f + 1.25f * k.x * k.x * k.x) * (1.0f + 1.6f * exp(-9.0f * max(since, 0.0f)));
        l.alpha *= saturate(since * 16.0f) * soft(left / 0.7f) * (0.62f + 0.38f * sin((3.0f + 3.0f * k.w) * age + 40.0f * k.y));
        l.roll = 0.0f;
        return;
    }
    if (mode == DROP || mode == CURTAIN) {
        float round_ = p.z / p.w, f = frac(k.w * 7.0f + k.age / round_ + k.v), left = age - f * round_, y = s.position.y - c.origin.y;
        float3 from = s.position - c.origin;
        float n = floor(k.w * 7.0f + k.age / round_ + k.v), rank = hash1(k.u * 33.0f + n * 2.9f), x = p.y * pow(hash1(k.v * 57.0f + n * 1.7f), 0.60f) * cos(TAU * hash1(k.u * 91.0f + n));
        l.visible = l.visible && rank < pours(k, max(left, 0.0f), x + p.y);       // some are on their way down when it starts
        l.alpha *= saturate(age * 7.0f);
        // Above the eye it stands against the sky, and has to be darker than that; below against the ground, and has to be lighter
        l.color *= lerp(1.0f, q.z, soft((y - 1.8f) / 3.2f));
        if (mode == DROP) {
            l.scale.x *= 0.55f + 0.9f * k.x * k.x;
            l.scale.y *= 0.65f + 0.7f * k.y;
            l.alpha *= saturate(f * 9.0f) * saturate((1.0f - f) * 24.0f) * (0.6f + 0.4f * k.y);
        } else {
            l.scale *= 0.7f + 0.6f * k.x;
            l.scale.y *= 2.3f;
            l.alpha *= sin(PI * saturate(f * 1.04f)) * (0.55f + 0.45f * k.y);
        }
        return;
    }
    if (mode == SPLASH || mode == MIST) {
        float n = floor(k.age / p.z + k.w), f = frac(k.age / p.z + k.w), began = age - f * p.z, rank = hash1(k.u * 33.0f + n * 2.9f), big = 0.6f + 0.8f * hash1(k.x * 71.0f + n);
        float x = p.y * pow(hash1(k.v * 57.0f + n * 1.7f), 0.55f) * cos(TAU * hash1(k.u * 91.0f + n));
        l.visible = l.visible && (mode == MIST || began > -0.02f) && rank < pours(k, max(began, 0.0f), x + p.y);
        l.scale *= big;
        if (mode == MIST) {
            // the film is a tall one: laid down and drawn out it is spray that is driven along, not a puff
            l.scale *= 0.55f + 0.75f * sqrt(f);
            l.scale.xy *= float2(0.55f, 1.55f);
            l.alpha *= pow(sin(PI * saturate(f * 1.02f)), 0.8f) * (0.6f + 0.4f * k.y) * saturate(age * 2.5f);
            l.roll = (k.y < 0.5f ? 0.5f : -0.5f) * PI + 0.35f * (k.x - 0.5f);
        } else if (q.x > 0.5f) {
            l.scale *= 0.22f + 0.78f * sqrt(f);
            l.alpha *= pow(1.0f - f, 1.4f);
        } else l.roll = 0.35f * (k.y - 0.5f);
        return;
    }
    if (mode == WET) {
        l.scale *= (0.6f + 0.8f * k.x) * (0.75f + 0.25f * soft(age / 1.4f));
        l.alpha *= soft((age - 0.35f - 0.7f * k.y) / 0.9f) * soft((k.life - age) / 1.1f);
    }
}

#define KILN_SPAWN seed
#define KILN_UPDATE travel
#define KILN_DRAW draw
#include "kiln_hooks_main.hlsl"
