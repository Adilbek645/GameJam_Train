import sys, random
from PIL import Image

sheet = Image.open(sys.argv[1]).convert("RGBA")
OUT = sys.argv[2]
T = 16
W, H = 20, 11


def tile(cx, cy):
    return sheet.crop((cx * T, cy * T, cx * T + T, cy * T + T))


img = Image.new("RGBA", (W * T, H * T), (20, 18, 26, 255))
r = random.Random(3)


def put(cx, cy, x, y):
    t = tile(cx, cy)
    img.alpha_composite(t, (x * T, y * T))


# floor
for y in range(2, 10):
    for x in range(W):
        put(r.choice([(0, 0), (0, 0), (1, 0)])[0], 0, x, y)
# ice patch
for x, y in ((6, 4), (7, 4), (6, 5), (7, 5), (8, 5)):
    put(3 if (x + y) % 3 else 4, 0, x, y)
put(2, 0, 5, 5); put(2, 0, 9, 5); put(2, 0, 8, 4)
# snow drift at door
put(7, 0, 1, 7)
# upper wall row
upper = [0, 1, 0, 3, 0, 2, 4, 0, 1, 0, 5, 0, 1, 0, 3, 0, 2, 0, 1, 0]
lower = [0, 0, 1, 0, 0, 2, 0, 0, 1, 0, 3, 0, 0, 4, 0, 1, 0, 5, 0, 0]
for x in range(W):
    put(upper[x], 1, x, 0)
    put(lower[x], 2, x, 1)
put(6, 1, 0, 0); put(6, 2, 0, 1); put(7, 1, W - 1, 0); put(7, 2, W - 1, 1)
# end walls + doors
for y in range(2, 10):
    put(0, 3, 0, y); put(1, 3, W - 1, y)
put(2, 3, 0, 5); put(3, 3, 0, 6)
put(4, 3, W - 1, 5); put(5, 3, W - 1, 6)
# bottom wall
for x in range(W):
    put(6, 3, x, 10)
# props
put(0, 4, 12, 7); put(0, 4, 13, 7); put(1, 4, 12, 8)
put(2, 4, 15, 3)
put(3, 4, 4, 8)
put(4, 4, 3, 2); put(4, 4, 4, 2); put(4, 4, 16, 2)
put(2, 5, 10, 2)
put(6, 4, 9, 7); put(7, 4, 15, 6)
put(3, 5, 3, 3)

img.save(OUT)
img.resize((W * T * 3, H * T * 3), Image.NEAREST).save(OUT.replace(".png", "_x3.png"))
