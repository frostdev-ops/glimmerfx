# SPDX-License-Identifier: MIT
"""venom.py OUT : venom.png, 4 x 4 pictures of 128 pixels, grey, so that a tint gives the colour.

A heavy drop of thick liquid that flies up the picture, its round head in front. Lumps slide back along it and round it, its tail sways. Eight moments of a loop, lit from the
left; then the same eight as in a mirror, lit from the right. A sprite that lies along a flight is turned with it: to the right the left side of the picture is on top, to the
left the right side. So whoever draws it takes the half whose light then comes from above.

NumPy and Pillow, under a second."""
import sys
from pathlib import Path

import numpy as np
from PIL import Image

N, MOMENTS, TAU = 224, 8, 2 * np.pi


def union(d, e, k):
    h = np.clip(.5 + .5 * (d - e) / k, 0, 1)
    return d * (1 - h) + e * h - k * h * (1 - h)


def drop(q, ph):
    """How far a point is from the skin: +y is the way of the flight."""
    x, y, z = q[..., 0], q[..., 1], q[..., 2]
    back = np.clip((.40 - y) / 1.30, 0, 1)                                   # 0 the head, 1 the end of the tail
    x = x - (.11 * np.sin(3.6 * y + TAU * ph) + .03 * np.sin(8 * y + 2 * TAU * ph + 1)) * back ** 1.2
    z = z - .09 * np.cos(3.1 * y + TAU * ph + .7) * back ** 1.6
    round_ = .37 * np.sqrt(np.clip(1 - ((y - .40) / .46) ** 2, 0, 1))
    r = np.where(y > .40, round_, .37 * (1 - back ** 1.6) ** 1.9 + .06 * back ** 2 * (1 - back)) * (1 + .15 * np.sin(8.5 * y + TAU * ph) * np.clip(back * 3, 0, 1) ** 2)
    wide = 1 + .09 * np.sin(TAU * ph + .8)
    d = np.maximum(np.hypot(x * wide, z / wide) - r, np.abs(y + .04) - .90) * .72
    for at, reach, turns, start, size, slide in ((.12, .27, 1, 0., .150, .22), (.52, .25, -1, 2.2, .165, .10), (-.12, .15, 1, 3.9, .105, .40), (.70, .17, 1, 5.0, .130, .05)):
        a, f = TAU * turns * ph + start, .5 + .5 * np.sin(TAU * ph + start)
        c = np.array([np.cos(a) * reach, at - slide * f, np.sin(a) * reach])
        d = union(d, np.sqrt((x - c[0]) ** 2 + ((y - c[1]) * .82) ** 2 + (z - c[2]) ** 2) - size * (.80 + .35 * f), .13)
    return d + .006 * np.sin(19 * y + 7 * x + TAU * ph) * np.sin(13 * z + 3)


def moment(i):
    ph, g = i / MOMENTS, (np.arange(N) + .5) / N * 2 - 1
    x, y = np.meshgrid(g, -g)
    p, z = np.stack([x, y, np.zeros_like(x)], -1), np.full((N, N), .8)
    live, near = np.abs(x) < .72, np.full((N, N), 9.)
    for _ in range(30):
        q = p[live]
        q[:, 2] = z[live]
        d = drop(q, ph)
        near[live] = np.minimum(near[live], d)
        z[live] -= np.maximum(d * .85, .002)
        live &= (z > -.8) & (near > .004)
        if not live.any():
            break
    edge = np.clip(1 - (near - .0045) / .012, 0, 1)
    m = edge > 0
    q = np.concatenate([p[m][:, :2], z[m][:, None]], -1)
    n = np.stack([drop(q + np.eye(3)[k] * .008, ph) - drop(q - np.eye(3)[k] * .008, ph) for k in range(3)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True) + 1e-9
    # the light comes from the left of the picture and a little from the front of the flight
    up, face = -n[:, 0], np.clip(n[:, 2], 0, 1)
    fresnel, seen = (1 - face) ** 3, 2 * face[:, None] * n - np.array([0, 0, 1])
    sky = np.clip(.5 - .62 * seen[:, 0], 0, 1) ** 2

    def sun(v, strength, sharp):
        v = np.array(v, float)
        return strength * np.clip(seen @ (v / np.linalg.norm(v)), 0, 1) ** sharp
    through = np.clip(n @ np.array([.80, -.35, .15]), 0, 1) ** 1.6           # what shines through a thick liquid gathers on its far side
    thin = np.clip(1 - np.abs(z[m] + .1) * 1.5, 0, 1)
    lum = .19 + .10 * up + .22 * sky * (.3 + .7 * fresnel) + .30 * through + .16 * fresnel * (.4 + sky) + .05 * thin
    lum = lum + sun([-.78, .30, .52], 1.3, 60) + sun([-.90, .10, .30], .35, 12) + sun([-.35, .80, .50], .55, 110) + sun([.70, -.2, .55], .22, 40)
    light, alpha = np.full((N, N), .3), np.zeros((N, N))
    light[m] = np.clip(lum, .05, 1)
    alpha[m] = np.clip(.90 + .1 * fresnel, 0, 1) * edge[m]
    # smaller, with the colour weighed by how much of a pixel the drop covers
    back = Image.fromarray(np.round(alpha * 255).astype(np.uint8)).resize((128, 128), Image.BOX)
    a = np.asarray(back, float) / 255
    c = np.asarray(Image.fromarray((light * alpha).astype(np.float32)).resize((128, 128), Image.BOX), float)
    c = np.where(a > .004, c / np.maximum(a, .004), .3)
    return np.concatenate([np.repeat(np.round(np.clip(c, 0, 1) * 255)[..., None], 3, -1), np.round(a * 255)[..., None]], -1).astype(np.uint8)


def main(out):
    sheet = np.zeros((512, 512, 4), np.uint8)
    for i in range(MOMENTS):
        cell = moment(i)
        for k, picture in ((i, cell), (i + MOMENTS, cell[:, ::-1])):
            sheet[k // 4 * 128:(k // 4 + 1) * 128, k % 4 * 128:(k % 4 + 1) * 128] = picture
    Image.fromarray(sheet).save(Path(out) / "venom.png", optimize=True)


if __name__ == "__main__":
    main(sys.argv[1])
