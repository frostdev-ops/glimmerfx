// SPDX-License-Identifier: MIT
// Keyframes: every sprite of a layer goes its way, rolls, grows, fades and changes colour over its life as up to 16 keys a track say, on top of
// what the block does with speed, gravity, drag and shape. The keys are constants in this module. The Effect Builder writes a mod's own into a
// copy of the built file: every number from 7300000 on is a slot it looks for, 307 of them, so no two are alike and none is worked with
// before it is read.
//   7300000: curved (the way goes through its keys in a curve), around (the sprites of a burst go their way turned evenly round the up axis),
//   vary (0 to 1: how much one differs from the next). Then 16 keys of each track: place (time, x, y, z, ease), roll (time, radians, ease), size
//   and alpha (time, factor, ease), colour (time, r, g, b in linear light, ease). Times are shares of a sprite's life, eases 0 straight, 1 soft,
//   2 in, 3 out, 4 hold. Slots past a track's last key hold its value at a time nobody reaches.
// The block's "shader".constants[0] is the burst's count, which "around" shares the circle by (0: the golden angle spreads them). constants[1]
// above 0.5: a sprite's velocity is that of its way, for a layer with "align": "velocity" and without speed and gravity of its own.
// Needs Kiln 0.2.0-dev.33.28: it reads the particle's index.
#include "kiln_hooks.hlsl"

static const float TAU = 6.28318531f, GOLDEN = 2.39996323f, FAR = 1.0e30f;

// The key the moment is at or after (here), the one behind that (next) and the times of both; the way also the key on either side of the two
struct Way { float3 before, here, next, after; float from, until, ease; };
struct One { float here, next, from, until, ease; };
struct Hue { float3 here, next; float from, until, ease; };
// what one sprite has for itself: six numbers out of one
struct Own { float far, side, lean, turn, size, roll; };

void pass(inout Way w, float t, float at, float ease, float until, float3 before, float3 here, float3 next, float3 after)
{
    if (t >= at) { w.before = before; w.here = here; w.next = next; w.after = after; w.from = at; w.until = until; w.ease = ease; }
}
void pass(inout One w, float t, float at, float ease, float until, float here, float next)
{
    if (t >= at) { w.here = here; w.next = next; w.from = at; w.until = until; w.ease = ease; }
}
void pass(inout Hue w, float t, float at, float ease, float until, float3 here, float3 next)
{
    if (t >= at) { w.here = here; w.next = next; w.from = at; w.until = until; w.ease = ease; }
}

// How far the next key's value has come at t
float come(float t, float from, float until, float ease)
{
    float u = saturate((t - from) / (until - from));
    if (ease > 3.5f) return 0.0f;                          // hold
    if (ease > 2.5f) return 1.0f - (1.0f - u) * (1.0f - u); // out
    if (ease > 1.5f) return u * u;                         // in
    if (ease > 0.5f) return u * u * (3.0f - 2.0f * u);     // soft
    return u;
}
float value(float t, One w) { float e = come(t, w.from, w.until, w.ease); return w.here + (w.next - w.here) * e; }

Way place(float t)
{
    float t00 = 7300003.0f, e00 = 7300007.0f;
    float3 p00 = float3(7300004.0f, 7300005.0f, 7300006.0f);
    float t01 = 7300008.0f, e01 = 7300012.0f;
    float3 p01 = float3(7300009.0f, 7300010.0f, 7300011.0f);
    float t02 = 7300013.0f, e02 = 7300017.0f;
    float3 p02 = float3(7300014.0f, 7300015.0f, 7300016.0f);
    float t03 = 7300018.0f, e03 = 7300022.0f;
    float3 p03 = float3(7300019.0f, 7300020.0f, 7300021.0f);
    float t04 = 7300023.0f, e04 = 7300027.0f;
    float3 p04 = float3(7300024.0f, 7300025.0f, 7300026.0f);
    float t05 = 7300028.0f, e05 = 7300032.0f;
    float3 p05 = float3(7300029.0f, 7300030.0f, 7300031.0f);
    float t06 = 7300033.0f, e06 = 7300037.0f;
    float3 p06 = float3(7300034.0f, 7300035.0f, 7300036.0f);
    float t07 = 7300038.0f, e07 = 7300042.0f;
    float3 p07 = float3(7300039.0f, 7300040.0f, 7300041.0f);
    float t08 = 7300043.0f, e08 = 7300047.0f;
    float3 p08 = float3(7300044.0f, 7300045.0f, 7300046.0f);
    float t09 = 7300048.0f, e09 = 7300052.0f;
    float3 p09 = float3(7300049.0f, 7300050.0f, 7300051.0f);
    float t10 = 7300053.0f, e10 = 7300057.0f;
    float3 p10 = float3(7300054.0f, 7300055.0f, 7300056.0f);
    float t11 = 7300058.0f, e11 = 7300062.0f;
    float3 p11 = float3(7300059.0f, 7300060.0f, 7300061.0f);
    float t12 = 7300063.0f, e12 = 7300067.0f;
    float3 p12 = float3(7300064.0f, 7300065.0f, 7300066.0f);
    float t13 = 7300068.0f, e13 = 7300072.0f;
    float3 p13 = float3(7300069.0f, 7300070.0f, 7300071.0f);
    float t14 = 7300073.0f, e14 = 7300077.0f;
    float3 p14 = float3(7300074.0f, 7300075.0f, 7300076.0f);
    float t15 = 7300078.0f, e15 = 7300082.0f;
    float3 p15 = float3(7300079.0f, 7300080.0f, 7300081.0f);
    Way w;
    w.before = p00; w.here = p00; w.next = p01; w.after = p02;
    w.from = t00; w.until = t01; w.ease = e00;
    pass(w, t, t01, e01, t02, p00, p01, p02, p03);
    pass(w, t, t02, e02, t03, p01, p02, p03, p04);
    pass(w, t, t03, e03, t04, p02, p03, p04, p05);
    pass(w, t, t04, e04, t05, p03, p04, p05, p06);
    pass(w, t, t05, e05, t06, p04, p05, p06, p07);
    pass(w, t, t06, e06, t07, p05, p06, p07, p08);
    pass(w, t, t07, e07, t08, p06, p07, p08, p09);
    pass(w, t, t08, e08, t09, p07, p08, p09, p10);
    pass(w, t, t09, e09, t10, p08, p09, p10, p11);
    pass(w, t, t10, e10, t11, p09, p10, p11, p12);
    pass(w, t, t11, e11, t12, p10, p11, p12, p13);
    pass(w, t, t12, e12, t13, p11, p12, p13, p14);
    pass(w, t, t13, e13, t14, p12, p13, p14, p15);
    pass(w, t, t14, e14, t15, p13, p14, p15, p15);
    pass(w, t, t15, e15, FAR, p14, p15, p15, p15);
    return w;
}

One rolls(float t)
{
    float t00 = 7300083.0f, e00 = 7300085.0f;
    float v00 = 7300084.0f;
    float t01 = 7300086.0f, e01 = 7300088.0f;
    float v01 = 7300087.0f;
    float t02 = 7300089.0f, e02 = 7300091.0f;
    float v02 = 7300090.0f;
    float t03 = 7300092.0f, e03 = 7300094.0f;
    float v03 = 7300093.0f;
    float t04 = 7300095.0f, e04 = 7300097.0f;
    float v04 = 7300096.0f;
    float t05 = 7300098.0f, e05 = 7300100.0f;
    float v05 = 7300099.0f;
    float t06 = 7300101.0f, e06 = 7300103.0f;
    float v06 = 7300102.0f;
    float t07 = 7300104.0f, e07 = 7300106.0f;
    float v07 = 7300105.0f;
    float t08 = 7300107.0f, e08 = 7300109.0f;
    float v08 = 7300108.0f;
    float t09 = 7300110.0f, e09 = 7300112.0f;
    float v09 = 7300111.0f;
    float t10 = 7300113.0f, e10 = 7300115.0f;
    float v10 = 7300114.0f;
    float t11 = 7300116.0f, e11 = 7300118.0f;
    float v11 = 7300117.0f;
    float t12 = 7300119.0f, e12 = 7300121.0f;
    float v12 = 7300120.0f;
    float t13 = 7300122.0f, e13 = 7300124.0f;
    float v13 = 7300123.0f;
    float t14 = 7300125.0f, e14 = 7300127.0f;
    float v14 = 7300126.0f;
    float t15 = 7300128.0f, e15 = 7300130.0f;
    float v15 = 7300129.0f;
    One w;
    w.here = v00; w.next = v01;
    w.from = t00; w.until = t01; w.ease = e00;
    pass(w, t, t01, e01, t02, v01, v02);
    pass(w, t, t02, e02, t03, v02, v03);
    pass(w, t, t03, e03, t04, v03, v04);
    pass(w, t, t04, e04, t05, v04, v05);
    pass(w, t, t05, e05, t06, v05, v06);
    pass(w, t, t06, e06, t07, v06, v07);
    pass(w, t, t07, e07, t08, v07, v08);
    pass(w, t, t08, e08, t09, v08, v09);
    pass(w, t, t09, e09, t10, v09, v10);
    pass(w, t, t10, e10, t11, v10, v11);
    pass(w, t, t11, e11, t12, v11, v12);
    pass(w, t, t12, e12, t13, v12, v13);
    pass(w, t, t13, e13, t14, v13, v14);
    pass(w, t, t14, e14, t15, v14, v15);
    pass(w, t, t15, e15, FAR, v15, v15);
    return w;
}

One sizes(float t)
{
    float t00 = 7300131.0f, e00 = 7300133.0f;
    float v00 = 7300132.0f;
    float t01 = 7300134.0f, e01 = 7300136.0f;
    float v01 = 7300135.0f;
    float t02 = 7300137.0f, e02 = 7300139.0f;
    float v02 = 7300138.0f;
    float t03 = 7300140.0f, e03 = 7300142.0f;
    float v03 = 7300141.0f;
    float t04 = 7300143.0f, e04 = 7300145.0f;
    float v04 = 7300144.0f;
    float t05 = 7300146.0f, e05 = 7300148.0f;
    float v05 = 7300147.0f;
    float t06 = 7300149.0f, e06 = 7300151.0f;
    float v06 = 7300150.0f;
    float t07 = 7300152.0f, e07 = 7300154.0f;
    float v07 = 7300153.0f;
    float t08 = 7300155.0f, e08 = 7300157.0f;
    float v08 = 7300156.0f;
    float t09 = 7300158.0f, e09 = 7300160.0f;
    float v09 = 7300159.0f;
    float t10 = 7300161.0f, e10 = 7300163.0f;
    float v10 = 7300162.0f;
    float t11 = 7300164.0f, e11 = 7300166.0f;
    float v11 = 7300165.0f;
    float t12 = 7300167.0f, e12 = 7300169.0f;
    float v12 = 7300168.0f;
    float t13 = 7300170.0f, e13 = 7300172.0f;
    float v13 = 7300171.0f;
    float t14 = 7300173.0f, e14 = 7300175.0f;
    float v14 = 7300174.0f;
    float t15 = 7300176.0f, e15 = 7300178.0f;
    float v15 = 7300177.0f;
    One w;
    w.here = v00; w.next = v01;
    w.from = t00; w.until = t01; w.ease = e00;
    pass(w, t, t01, e01, t02, v01, v02);
    pass(w, t, t02, e02, t03, v02, v03);
    pass(w, t, t03, e03, t04, v03, v04);
    pass(w, t, t04, e04, t05, v04, v05);
    pass(w, t, t05, e05, t06, v05, v06);
    pass(w, t, t06, e06, t07, v06, v07);
    pass(w, t, t07, e07, t08, v07, v08);
    pass(w, t, t08, e08, t09, v08, v09);
    pass(w, t, t09, e09, t10, v09, v10);
    pass(w, t, t10, e10, t11, v10, v11);
    pass(w, t, t11, e11, t12, v11, v12);
    pass(w, t, t12, e12, t13, v12, v13);
    pass(w, t, t13, e13, t14, v13, v14);
    pass(w, t, t14, e14, t15, v14, v15);
    pass(w, t, t15, e15, FAR, v15, v15);
    return w;
}

One alphas(float t)
{
    float t00 = 7300179.0f, e00 = 7300181.0f;
    float v00 = 7300180.0f;
    float t01 = 7300182.0f, e01 = 7300184.0f;
    float v01 = 7300183.0f;
    float t02 = 7300185.0f, e02 = 7300187.0f;
    float v02 = 7300186.0f;
    float t03 = 7300188.0f, e03 = 7300190.0f;
    float v03 = 7300189.0f;
    float t04 = 7300191.0f, e04 = 7300193.0f;
    float v04 = 7300192.0f;
    float t05 = 7300194.0f, e05 = 7300196.0f;
    float v05 = 7300195.0f;
    float t06 = 7300197.0f, e06 = 7300199.0f;
    float v06 = 7300198.0f;
    float t07 = 7300200.0f, e07 = 7300202.0f;
    float v07 = 7300201.0f;
    float t08 = 7300203.0f, e08 = 7300205.0f;
    float v08 = 7300204.0f;
    float t09 = 7300206.0f, e09 = 7300208.0f;
    float v09 = 7300207.0f;
    float t10 = 7300209.0f, e10 = 7300211.0f;
    float v10 = 7300210.0f;
    float t11 = 7300212.0f, e11 = 7300214.0f;
    float v11 = 7300213.0f;
    float t12 = 7300215.0f, e12 = 7300217.0f;
    float v12 = 7300216.0f;
    float t13 = 7300218.0f, e13 = 7300220.0f;
    float v13 = 7300219.0f;
    float t14 = 7300221.0f, e14 = 7300223.0f;
    float v14 = 7300222.0f;
    float t15 = 7300224.0f, e15 = 7300226.0f;
    float v15 = 7300225.0f;
    One w;
    w.here = v00; w.next = v01;
    w.from = t00; w.until = t01; w.ease = e00;
    pass(w, t, t01, e01, t02, v01, v02);
    pass(w, t, t02, e02, t03, v02, v03);
    pass(w, t, t03, e03, t04, v03, v04);
    pass(w, t, t04, e04, t05, v04, v05);
    pass(w, t, t05, e05, t06, v05, v06);
    pass(w, t, t06, e06, t07, v06, v07);
    pass(w, t, t07, e07, t08, v07, v08);
    pass(w, t, t08, e08, t09, v08, v09);
    pass(w, t, t09, e09, t10, v09, v10);
    pass(w, t, t10, e10, t11, v10, v11);
    pass(w, t, t11, e11, t12, v11, v12);
    pass(w, t, t12, e12, t13, v12, v13);
    pass(w, t, t13, e13, t14, v13, v14);
    pass(w, t, t14, e14, t15, v14, v15);
    pass(w, t, t15, e15, FAR, v15, v15);
    return w;
}

Hue colours(float t)
{
    float t00 = 7300227.0f, e00 = 7300231.0f;
    float3 c00 = float3(7300228.0f, 7300229.0f, 7300230.0f);
    float t01 = 7300232.0f, e01 = 7300236.0f;
    float3 c01 = float3(7300233.0f, 7300234.0f, 7300235.0f);
    float t02 = 7300237.0f, e02 = 7300241.0f;
    float3 c02 = float3(7300238.0f, 7300239.0f, 7300240.0f);
    float t03 = 7300242.0f, e03 = 7300246.0f;
    float3 c03 = float3(7300243.0f, 7300244.0f, 7300245.0f);
    float t04 = 7300247.0f, e04 = 7300251.0f;
    float3 c04 = float3(7300248.0f, 7300249.0f, 7300250.0f);
    float t05 = 7300252.0f, e05 = 7300256.0f;
    float3 c05 = float3(7300253.0f, 7300254.0f, 7300255.0f);
    float t06 = 7300257.0f, e06 = 7300261.0f;
    float3 c06 = float3(7300258.0f, 7300259.0f, 7300260.0f);
    float t07 = 7300262.0f, e07 = 7300266.0f;
    float3 c07 = float3(7300263.0f, 7300264.0f, 7300265.0f);
    float t08 = 7300267.0f, e08 = 7300271.0f;
    float3 c08 = float3(7300268.0f, 7300269.0f, 7300270.0f);
    float t09 = 7300272.0f, e09 = 7300276.0f;
    float3 c09 = float3(7300273.0f, 7300274.0f, 7300275.0f);
    float t10 = 7300277.0f, e10 = 7300281.0f;
    float3 c10 = float3(7300278.0f, 7300279.0f, 7300280.0f);
    float t11 = 7300282.0f, e11 = 7300286.0f;
    float3 c11 = float3(7300283.0f, 7300284.0f, 7300285.0f);
    float t12 = 7300287.0f, e12 = 7300291.0f;
    float3 c12 = float3(7300288.0f, 7300289.0f, 7300290.0f);
    float t13 = 7300292.0f, e13 = 7300296.0f;
    float3 c13 = float3(7300293.0f, 7300294.0f, 7300295.0f);
    float t14 = 7300297.0f, e14 = 7300301.0f;
    float3 c14 = float3(7300298.0f, 7300299.0f, 7300300.0f);
    float t15 = 7300302.0f, e15 = 7300306.0f;
    float3 c15 = float3(7300303.0f, 7300304.0f, 7300305.0f);
    Hue w;
    w.here = c00; w.next = c01;
    w.from = t00; w.until = t01; w.ease = e00;
    pass(w, t, t01, e01, t02, c01, c02);
    pass(w, t, t02, e02, t03, c02, c03);
    pass(w, t, t03, e03, t04, c03, c04);
    pass(w, t, t04, e04, t05, c04, c05);
    pass(w, t, t05, e05, t06, c05, c06);
    pass(w, t, t06, e06, t07, c06, c07);
    pass(w, t, t07, e07, t08, c07, c08);
    pass(w, t, t08, e08, t09, c08, c09);
    pass(w, t, t09, e09, t10, c09, c10);
    pass(w, t, t10, e10, t11, c10, c11);
    pass(w, t, t11, e11, t12, c11, c12);
    pass(w, t, t12, e12, t13, c12, c13);
    pass(w, t, t13, e13, t14, c13, c14);
    pass(w, t, t14, e14, t15, c14, c15);
    pass(w, t, t15, e15, FAR, c15, c15);
    return w;
}

Own own(float u)
{
    Own k;
    float v = frac(u * 127.63f), w = frac(u * 2309.43f), x = frac(u * 41.17f + v * 3.1f), y = frac(v * 53.71f + w * 11.3f);
    k.far = v; k.side = w; k.lean = x; k.turn = y;
    k.size = frac(y * 17.31f + x * 5.7f);
    k.roll = frac(x * 29.87f + w * 3.3f);
    return k;
}

// The turn round the up axis that gives each sprite of a burst its own direction. The play's "count" makes a burst bigger, as Kiln counts it
float spread(KilnContext c)
{
    float n = min(floor(c.user0.x * c.play.count + 0.5f), 1048576.0f);
    if (n >= 1.0f) return TAU * (float)(c.index % (uint)n) / n;
    return GOLDEN * (float)c.index;
}

// Where the keys have a sprite at t, from where it was born, in the effect's space
float3 offset(float t, float aux, KilnContext c)
{
    Way w = place(t);
    float e = come(t, w.from, w.until, w.ease);
    float3 at = w.here + (w.next - w.here) * e;
    float curved = 7300000.0f, around = 7300001.0f, vary = 7300002.0f;
    if (curved > 0.5f) {       // Catmull-Rom, the ends doubled
        float3 a = 2.0f * w.here, b = w.next - w.before, d = 2.0f * w.before - 5.0f * w.here + 4.0f * w.next - w.after, g = 3.0f * (w.here - w.next) + w.after - w.before;
        at = 0.5f * (a + e * (b + e * (d + e * g)));
    }
    Own k = own(aux);
    // varied, a way is longer or shorter, leans a little to a side and is turned a little
    at *= 1.0f + vary * (k.far - 0.5f);
    float lean = 0.3f * vary * k.lean, b = TAU * k.side;
    float up = at.y * lean;
    at.x += up * sin(b);
    at.z += up * cos(b);
    float turn = 1.57079633f * vary * (k.turn - 0.5f);
    if (around > 0.5f) turn += spread(c);
    float sn = sin(turn), cs = cos(turn);
    return float3(at.x * cs + at.z * sn, at.y, at.z * cs - at.x * sn);
}

void seed(inout KilnSprite s, KilnContext c)
{
    s.aux = kiln_random(s);
    float size = c.scale * c.play.size;
    s.position += kiln_rotate(c.rotation, offset(0.0f, s.aux, c)) * size;
}

// A sprite's age runs with the play's speed, so its keys do. Its way is added to where Kiln has it, a tick's step at a time, so nothing drifts
void travel(inout KilnSprite s, KilnContext c)
{
    float more = c.dt * (max(c.play.speed, 0.05f) - 1.0f), before = s.age - c.dt;
    s.age += more;
    s.roll += s.spin * more;
    float life = max(s.life, 0.001f), size = c.scale * c.play.size;
    float3 moved = offset(saturate(s.age / life), s.aux, c) - offset(saturate(before / life), s.aux, c);
    moved = kiln_rotate(c.rotation, moved) * size;
    if (c.user0.y > 0.5f && c.dt > 0.0f) {
        // The velocity set here only says which way it lies, so what Kiln moved it by is taken back. A jump, after a key that holds, is no streak
        // across the world, and what stands still goes on looking where it went
        s.position -= s.velocity * c.dt;
        float3 way = moved / c.dt;
        float fast = length(way), was = length(s.velocity);
        s.velocity = fast > 0.001f ? way * (min(fast, 100.0f) / fast) : s.velocity * (0.001f / max(was, 0.001f));
    }
    s.position += moved;
}

void draw(inout KilnLook l, KilnSprite s, KilnContext c)
{
    float t = saturate(s.age / max(s.life, 0.001f)), vary = 7300002.0f;
    Own k = own(s.aux);
    One r = rolls(t), z = sizes(t), a = alphas(t);
    Hue h = colours(t);
    float e = come(t, h.from, h.until, h.ease);
    l.scale *= value(t, z) * (1.0f + vary * (k.size - 0.5f));
    l.alpha *= value(t, a);
    l.color *= h.here + (h.next - h.here) * e;
    l.roll += value(t, r) + vary * (k.roll - 0.5f) * TAU;
}

#define KILN_SPAWN seed
#define KILN_UPDATE travel
#define KILN_DRAW draw
#include "kiln_hooks_main.hlsl"
