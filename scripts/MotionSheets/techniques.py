"""Author the 20 in-place mainline techniques from the current landmark library.
Usage: py techniques.py CombatSheets.json DuelTechniques.json
No character assets, old motion assemblies or Unity installation are required.
"""

import json
import math
import sys
from pathlib import Path

src, dst = (Path(arg) for arg in sys.argv[1:])
sheets = {m["id"]: m for m in json.loads(src.read_text(encoding="utf-8-sig"))["sheets"]}
tracks = []


def raw(id, f=1):
    return next(k["a"][:] for k in sheets[id]["keys"] if k["frame"] == f)


def read3(p, i):
    return p[i * 3 : i * 3 + 3]


def set3(p, i, v):
    p[i * 3 : i * 3 + 3] = v


def off(p, i, x, y=0, z=0):
    v = read3(p, i)
    set3(p, i, [v[0] + x, v[1] + y, v[2] + z])


def axes(yaw, lean):
    a, b = math.radians(yaw), math.radians(lean)
    return (math.cos(a) * math.cos(b), -math.cos(a) * math.sin(b), math.sin(a)), (
        math.sin(b),
        math.cos(b),
        0,
    )


# Landmarks 0–7 describe pelvis, chest and body axes. Blocks 8–16
# and 17–25 describe the left and right limbs. Side +1 is left.
def base(x=0, y=0.819, lean=9, twist=30, look=None, hip=None):
    p = raw("M01")
    # Positions and basis vectors are authored in the same three.js space as the primary sheets.
    set3(p, 0, (x, y, 0))
    cx = x + 0.522 * math.sin(math.radians(lean))
    cy = y + 0.522 * math.cos(math.radians(lean))
    set3(p, 1, (cx, cy, 0))
    a, b = axes(twist, lean)
    set3(p, 2, a)
    set3(p, 3, b)
    a, b = axes(twist * 0.16, lean * 0.53 if look is None else look)
    set3(p, 4, b)
    set3(p, 5, a)
    h = hip if hip is not None else 11 + 0.44 * twist
    a, b = axes(h, lean * 0.42)
    set3(p, 6, a)
    set3(p, 7, b)
    for side, i in [(1, 8), (-1, 17)]:
        a = math.radians(twist)
        d = 0.182 * math.sin(a) * side
        set3(p, i, (cx + d, cy - d * math.sin(math.radians(lean)), -side * 0.182 * math.cos(a)))
        a = math.radians(h)
        set3(p, i + 3, (x + side * 0.104 * math.sin(a), y - 0.01, -side * 0.104 * math.cos(a)))
        set3(p, i + 1, (cx + 0.19 + d, cy - 0.21, -side * 0.265))
        set3(p, i + 2, (cx + 0.235 + d * 0.55, cy + 0.077, -side * 0.15))
        off(p, i + 4, x * 0.6 + (0.819 - y) * 0.42, (y - 0.819) * 0.48)
    return p


# Elbow pole, wrist target, finger direction. A zero vector closes the hand.
def arm(p, side, e, w, v=(0, 0, 0)):
    i = 8 if side == 1 else 17
    set3(p, i + 1, e)
    set3(p, i + 2, w)
    set3(p, i + 8, v)
    return p


# Ankle target, knee pole, sole pitch and yaw (degrees).
def foot(p, side, f, k=None, angle=0, yaw=None):
    i = 8 if side == 1 else 17
    if k is not None:
        set3(p, i + 4, k)
    if f is not None:
        set3(p, i + 5, f)
    if angle or yaw is not None:
        a, b = axes(yaw if yaw is not None else (-9 if side == 1 else 22), angle)
        set3(p, i + 6, a)
        set3(p, i + 7, b)
    return p


def mix(a, b, t):
    return [x + (y - x) * t for x, y in zip(a, b)]


def key(f, title, p, stop=0):
    return dict(
        frame=f,
        label=title,
        stop=stop,
        note="",
        a=[round(t, 5) if abs(t) > 0.000005 else 0 for t in p],
        b=[],
    )


def move(id, title, *keys):
    tracks.append(dict(id=id, title=title, keys=[key(*k) for k in keys]))


idle = raw("M01")


# Lunge and elbow are built on the newly authored right cross and A03.
def lunge(t, reach=0):
    p = raw("A01R", t)
    for j in (0, 1, 8, 9, 10, 11, 17, 18, 19, 20):
        off(p, j, reach * (1 if j in (0, 11, 20) else 1.23), -reach * (0.58 if j == 19 else 0.45))
    off(p, 12, reach * 0.84, -reach * 0.2)
    off(p, 21, reach * 0.52, -reach * 0.12)
    off(p, 13, reach * 0.66)
    off(p, 22, reach * 0.43, 0.1 * reach)
    return p


coil = base(-0.05, 0.743, 14, 41)
arm(coil, -1, (0.012, 1.002, 0.27), (0.151, 1.28, 0.16))
p = lunge(6, 0.125)
q = lunge(8, 0.145)
foot(p, 1, (0.386, 0.085, -0.145), (0.473, 0.475, -0.16))
foot(q, 1, (0.386, 0.085, -0.145), (0.49, 0.455, -0.16))
lead = lunge(3, 0.054)
foot(lead, 1, (0.34, 0.17, -0.153), (0.45, 0.524, -0.166), -6)
move(
    "D_Lunge",
    "克劳德 · 跨步冲拳",
    (1, "架势", idle),
    (3, "沉肩蹬地", coil),
    (6, "前脚迈出", lead),
    (9, "右直拳 · 抢入", p, 4),
    (11, "压前脚", q),
    (15, "抽回肘尖", lunge(11, 0.095)),
    (19, "后脚跟进", base(0.033, 0.761, 14, 7)),
    (25, "回架", idle),
)


# A horizontal folded right arm, pitched forward from the A03 windup.
def elbow(x, y, lean, yaw, e, w):
    p = base(x, y, lean, yaw)
    arm(p, -1, e, w)
    arm(p, 1, (x + 0.27, y + 0.31, -0.264), (x + 0.42, y + 0.56, -0.133))
    foot(p, -1, (-0.24, 0.139, 0.156), (0.061, 0.407, 0.164), 19)
    return p


t = elbow(0.13, 0.732, 26, -44, (0.757, 1.115, 0.012), (0.494, 1.302, -0.088))
u = elbow(0.147, 0.708, 27, -49, (0.754, 1.073, -0.033), (0.511, 1.275, -0.117))
move(
    "D_Elbow",
    "克劳德 · 前送肘",
    (1, "贴身举手", raw("A03")),
    (4, "拧肩藏肘", mix(raw("A03", 8), base(-0.046, 0.729, 16, 31), 0.56)),
    (6, "前臂折叠", elbow(0.051, 0.763, 20, -14, (0.55, 1.258, 0.199), (0.371, 1.454, 0.041))),
    (8, "肘尖先触", t, 4),
    (10, "前脚承重", u),
    (14, "收肩", elbow(0.056, 0.738, 16, -9, (0.436, 1.089, 0.17), (0.354, 1.339, 0.104))),
    (20, "回架", idle),
)


def sweep(f, dx):
    p = raw("B05", f)
    for j in (0, 1, 8, 9, 10, 11, 12, 17, 18, 19, 20, 21, 22):
        off(p, j, dx)
    off(p, 22, 0, dx * 0.32)
    off(p, 21, 0, dx * 0.22)
    off(p, 9, dx * 0.27)
    off(p, 10, dx * 0.35)
    return p


move(
    "D_Sweep",
    "克劳德 · 贴踝扫腿",
    *[
        (k["frame"], k["label"], sweep(k["frame"], dx), 5 if k["frame"] == 13 else 0)
        for k, dx in zip(sheets["B05"]["keys"], [0, 0, 0.026, 0.105, 0.158, 0.158, 0.109, 0.036, 0])
    ],
)


# Compress into the planted left foot, keep the striking shoulder ahead of the tucked wrists.
def rush(v):
    x = -0.034 + 0.204 * v
    y = 0.752 - 0.143 * v
    p = base(x, y, 16 + 29 * v, 22 + 44 * v, 10 + 15 * v, 25 + 12 * v)
    arm(p, 1, (0.24 + 0.24 * v, 1 - 0.225 * v, -0.275), (0.319 + 0.184 * v, 1.28 - 0.209 * v, -0.216))
    arm(
        p,
        -1,
        (0.018 + 0.225 * v, 0.977 - 0.13 * v, 0.25),
        (0.229 + 0.25 * v, 1.214 - 0.114 * v, 0.126),
    )
    foot(p, 1, (0.295 + 0.121 * v, 0.085, -0.161), (0.369 + 0.171 * v, 0.482 - 0.089 * v, -0.172))
    foot(
        p,
        -1,
        (-0.302 + 0.112 * v, 0.085 + 0.09 * v, 0.174),
        (-0.07 + 0.117 * v, 0.369 - 0.036 * v, 0.153),
        v * 26,
    )
    return p


move(
    "D_Rush",
    "大肥鱼 · 沉肩撞",
    (1, "护住下巴", idle),
    (4, "蓄腿", rush(0)),
    (7, "后脚蹬地", rush(0.37)),
    (10, "肩峰碰撞", rush(1), 4),
    (12, "贯穿", rush(1.05)),
    (15, "肘部向外缓冲", rush(0.77)),
    (19, "脚跟归位", base(0.052, 0.733, 21, 37)),
    (25, "回架", idle),
)


def hammer(x, y, lean, hx, hy, ex, ey):
    p = base(x, y, lean, 5)
    for s in (1, -1):
        arm(p, s, (ex, ey, -s * 0.217), (hx + 0.009 * s, hy + 0.014 * s, -s * 0.058))
    foot(p, 1, (0.318, 0.085, -0.154), (0.38 + x * 0.61, 0.462 + (0.765 - y) * -0.55, -0.169))
    foot(p, -1, (-0.278, 0.123, 0.17), (0.052, 0.34, 0.172), 12)
    return p


move(
    "D_Hammer",
    "大肥鱼 · 双手合砸",
    (1, "收臂", idle),
    (4, "指节合起", hammer(-0.05, 0.708, 11, 0.33, 1.24, 0.24, 1)),
    (9, "双臂举过头", hammer(-0.022, 0.848, -9, 0.11, 1.943, 0.32, 1.63)),
    (12, "肩膀前带", hammer(0.058, 0.795, 15, 0.618, 1.678, 0.445, 1.53)),
    (15, "合砸", hammer(0.11, 0.581, 33, 0.822, 0.881, 0.629, 0.867), 5),
    (17, "坠腕", hammer(0.114, 0.528, 36, 0.763, 0.713, 0.576, 0.799)),
    (21, "松开", hammer(0.089, 0.547, 29, 0.577, 0.719, 0.379, 0.712)),
    (26, "先抬眼", base(0.056, 0.674, 25, 13, 5)),
    (33, "护住身体", idle),
)


def tap(f, k, deg, v):
    p = base(-v * 0.069, 0.775 - 0.04 * v, 11 - v * 21, 21 + v * 13, 3)
    foot(p, -1, (-0.23, 0.085, 0.141), (0.053, 0.394, 0.186), 0, 31)
    foot(p, 1, f, k, deg)
    arm(p, 1, (0.24 - 0.158 * v, 1.02, -0.272), (0.371 - 0.124 * v, 1.32, -0.154))
    return p


move(
    "D_Tap",
    "大肥鱼 · 短截腿",
    (1, "抱架", idle),
    (3, "膝先行", tap((0.18, 0.281, -0.18), (0.39, 0.657, -0.162), 19, 0.34)),
    (6, "截胫", tap((0.704, 0.389, -0.137), (0.338, 0.615, -0.146), -26, 1), 2),
    (8, "短促点出", tap((0.727, 0.365, -0.16), (0.342, 0.594, -0.161), -23, 1)),
    (11, "勾回", tap((0.211, 0.305, -0.202), (0.392, 0.62, -0.175), 16, 0.55)),
    (14, "落前脚", base(-0.036, 0.756, 9, 35)),
    (18, "回架", idle),
)


# Air poses have no root translation. A chased opponent and an unlinked jump share the same landmarks.
def flight(id, f):
    p = raw(id, f)
    x, y = read3(p, 0)[:2]
    for j in (0, 1, 8, 9, 10, 11, 12, 13, 17, 18, 19, 20, 21, 22):
        off(p, j, -x, 0.796 - y)
    set3(p, 26, (0, 0, 0))
    return p


for fish in (True, False):

    def dive(f, w, fish):
        p = flight("A04", f)
        # Shoulder and ribcage rotate first, then wrist reaches across the front of the knee.
        a = base(0.059, 0.776, 37 if fish else 29, 31 if fish else 46, 23)
        arm(
            a,
            1,
            (0.626, 0.994, -0.237) if fish else (0.645, 0.988, -0.246),
            (0.83, 0.735, -0.118) if fish else (0.81, 0.77, -0.136),
            (0, 0, 0) if fish else (0.77, -0.59, 0.045),
        )
        arm(
            a,
            -1,
            (-0.06, 1.03, 0.32) if fish else (0.067, 0.963, 0.26),
            (-0.344, 1.104, 0.291) if fish else (0.291, 1.16, 0.15),
            (0, 0, 0) if fish else (0.2, 0.64, -0.1),
        )
        foot(a, 1, (0.092, 0.259, -0.182), (0.403, 0.643, -0.13), 39)
        foot(a, -1, (-0.536, 0.388, 0.149), (-0.141, 0.41, 0.14), 57)
        return mix(p, a, w)

    move(
        "D_Dive" if fish else "D_Palm",
        "大肥鱼 · 空中俯冲拳" if fish else "克劳德 · 空中压掌",
        (1, "收腹", dive(1, 0, fish)),
        (3, "肩先行", dive(3, 0.45, fish)),
        (6, "拳峰砸落" if fish else "掌根前压", dive(6, 1, fish), 3),
        (9, "掌腕延伸", dive(11, 0.93, fish)),
        (12, "带回护手", dive(12, 0.46, fish)),
        (16, "收膝", dive(17, 0.17, fish)),
        (21, "脚尖找地", dive(23, 0, fish)),
    )


def sidekick(f, angle):
    p = flight("B04", f)
    # Rotate the boot's striking edge down into the aerial hitbox.
    off(p, 13, -0.034 * angle, -0.287 * angle, 0.029 * angle)
    off(p, 12, 0, -0.092 * angle)
    if angle > 0:
        q = p[:]
        foot(q, 1, None, None, -51, -6)
        p = mix(p, q, angle)
    return p


move(
    "D_Side",
    "克劳德 · 空中侧踹",
    (1, "提膝", sidekick(1, 0)),
    (4, "拧腰", sidekick(4, 0.1)),
    (7, "髋先出", sidekick(7, 0.54)),
    (8, "亮脚底", sidekick(8, 1), 6),
    (13, "击穿", sidekick(15, 0.87)),
    (16, "反屈", sidekick(16, 0.66)),
    (20, "收回", sidekick(20, 0.28)),
    (23, "两脚下探", sidekick(23, 0.08)),
    (30, "准备触地", sidekick(30, 0)),
)


# Two soles travel on parallel arcs, one heel slightly ahead of the other.
def dbl(lean, footx, footy, kx, ky, ankle, hand):
    p = base(0, 0.774, lean, 4, 5, 7)
    for s in (1, -1):
        foot(
            p,
            s,
            (footx + s * 0.029, footy + s * 0.049, -s * 0.144),
            (kx + s * 0.006, ky + s * 0.03, -s * 0.171),
            ankle,
            -s * 7,
        )
        arm(
            p,
            s,
            (p[3] + 0.053 - hand * 0.204, p[4] - 0.229, -s * 0.263),
            (p[3] + 0.271 - hand * 0.662, p[4] - 0.02 - hand * 0.341, -s * 0.286),
            (-0.7 * hand, -0.3 * hand, 0),
        )
    return p


move(
    "D_DoubleKick",
    "大肥鱼 · 空中双蹬",
    (1, "提腿", flight("B04", 1)),
    (4, "并膝蓄力", dbl(-14, 0.132, 0.519, 0.352, 0.887, 12, 0.05)),
    (7, "先伸髋", dbl(-36, 0.526, 0.692, 0.389, 0.931, -23, 0.65)),
    (9, "双跟同击", dbl(-48, 0.804, 0.586, 0.414, 0.737, -62, 1), 6),
    (12, "脚跟压下", dbl(-45, 0.784, 0.533, 0.409, 0.704, -53, 0.91)),
    (16, "抱膝回收", dbl(-21, 0.295, 0.427, 0.403, 0.814, 5, 0.38)),
    (20, "分腿找平衡", flight("B04", 23)),
    (25, "找地", flight("B04", 30)),
)
for fish in (True, False):

    def punch(w, fish):
        p = base(0.102, 0.765, 19, 6 if fish else -32)
        for s in (1, -1):
            if fish or s < 0:
                arm(
                    p,
                    s,
                    (0.54, 1.152, -0.182 * s),
                    (0.824, 1.292 + s * 0.036, -0.096 * s),
                    (0.293, 0.863, -0.036 * s),
                )
            else:
                arm(p, 1, (0.15, 1.04, -0.286), (0.353, 1.354, -0.18))
        foot(p, -1, (-0.227, 0.159, 0.138), (0.052, 0.357, 0.135), 23)
        return mix(base(-0.017, 0.714, 14, 31), p, w)

    move(
        "D_Push" if fish else "D_Finish",
        "大肥鱼 · 双掌收尾" if fish else "克劳德 · 右掌收尾",
        (1, "接第三拳", raw("A01T", 7)),
        (4, "肘归肋下", punch(0, fish)),
        (6, "重心前移", punch(0.45, fish)),
        (8, "掌根推出", punch(1, fish), 6),
        (10, "送肩", punch(0.96, fish)),
        (15, "打开双臂", punch(0.45, fish)),
        (22, "回架", idle),
    )


# Dashes follow Fighter.DashStep's displacement, including its first tick.
# Late toe-off and early forefoot contact give the two feet separate jobs
# without pinning either ankle at a maximum reach through the whole glide.
def step(f, front):
    sign = 1 if front else -1
    duration = 17 if front else 19
    t = f / duration
    distance = 1.32 if front else 1.04

    def ease(u):
        return u * u * (3 - 2 * u)

    def pulse(center, width):
        return ease(max(0, 1 - abs(t - center) / width))

    push = pulse(0.23, 0.23)
    brake = pulse(0.82, 0.18)
    glide = 16 * t * t * (1 - t) * (1 - t)
    x = sign * (0.026 * glide - 0.023 * push - 0.014 * brake)
    y = 0.819 - 0.052 * push - 0.019 * glide - 0.045 * brake
    lean = 9 + (9 if front else -5) * glide + 2 * push
    p = base(x, y, lean, 30 - sign * 5 * glide, look=9, hip=22 + sign * 4 * glide)
    cx, cy, _ = read3(p, 1)
    # Slide the lead elbow in along the ribs. Even on a retreat both
    # fists stay in front of the chest, with the rear hand at the jaw.
    arm(p, 1, (cx + 0.221 - 0.039 * glide, cy - 0.208, -0.246),
        (cx + 0.284 - 0.031 * glide, cy + 0.078, -0.156))
    arm(p, -1, (cx + 0.111, cy - 0.192, 0.222),
        (cx + 0.168, cy + 0.119 + 0.01 * glide, 0.136))
    p = mix(idle, p, ease(min(1, t / 0.22, (1 - t) / 0.19)))
    for s in (1, -1):
        first = s == sign
        start, end = (0.11, 0.85) if first else (0.145, 0.90)
        u = min(1, max(0, (t - start) / (end - start)))
        lift = math.sin(math.pi * u) ** 2
        shoe = 0.288 if s == 1 else -0.311
        dx = sign * distance * (ease(u) - ease(t))
        pitch = (14 - 22 * u if front and first else 15 - 6 * u) * lift
        foot(
            p,
            s,
            (shoe + dx, 0.085 + (0.083 if first else 0.066) * lift, -s * 0.158),
            (
                (0.341 if s == 1 else -0.009) + 0.52 * dx + 0.042 * lift,
                (0.511 if s == 1 else 0.390) - 0.024 * (push + brake) + 0.078 * lift,
                -s * 0.183,
            ),
            pitch,
            -8 if s == 1 else 25,
        )
    return p


for front in (True, False):
    end = 17 if front else 19
    move(
        "D_Dash" if front else "D_Back",
        "前冲 · 越步制动" if front else "后撤 · 护头回架",
        *[
            (f, label, step(f, front))
            for f, label in [
                (1, "压步"),
                (2, "蹬地"),
                (3, "提跟"),
                (5, "移重心"),
                (8, "屈膝掠步"),
                (11, "收髋"),
                (end - 4, "探地"),
                (end - 3, "接地缓冲"),
                (end - 2, "落稳"),
                (end - 1, "回架"),
            ]
        ],
        (end, "稳住", idle),
    )

# A short outward parry leaves a free rear hand for the counter.
guard = raw("G02")
parry = base(0.028, 0.741, 12, 49)
arm(parry, 1, (0.396, 1.108, -0.199), (0.537, 1.415, 0.006), (0.15, 0.94, 0.2))
arm(parry, -1, (0.18, 0.97, 0.216), (0.284, 1.34, 0.116))
flick = base(0.045, 0.786, 11, 57)
arm(flick, 1, (0.505, 1.209, -0.218), (0.58, 1.489, -0.416), (0.125, 0.794, -0.541))
arm(flick, -1, (0.165, 1.04, 0.21), (0.275, 1.387, 0.129))
move(
    "D_Parry",
    "精准格挡 · 外拨",
    (1, "接腕", guard),
    (2, "迎击", parry),
    (5, "向外拨开", flick),
    (8, "收肘备反击", mix(flick, guard, 0.58)),
    (12, "回收", guard),
    (16, "回架", idle),
)
low = base(-0.091, 0.623, 25, 38, 22)
foot(low, 1, (0.167, 0.23, -0.143), (0.365, 0.458, -0.191), 37)
arm(low, 1, (0.282, 0.796, -0.283), (0.453, 1.035, -0.151))
move(
    "H_Shin",
    "小腿受击 · 撤步",
    (1, "失衡", idle),
    (3, "膝盖让位", low),
    (6, "支撑腿吸收", mix(low, base(-0.092, 0.638, 22, 27), 0.7)),
    (10, "脚掌找地", base(-0.062, 0.711, 18, 16)),
    (15, "复位", idle),
)
# Neither motion translates the fighter or dictates a cinematic start.
for fish in (True, False):
    start = base(-0.018, 0.689, 16, 8 if fish else 32)
    gather = base(-0.091, 0.673, 12, 0 if fish else 54)
    full = base(-0.03, 0.795, 2, -7 if fish else 52, -3)
    recoil = base(-0.049, 0.625, 22, 21 if fish else 43, 20)
    if fish:
        for s in [1, -1]:
            arm(
                start,
                s,
                (0.039, 0.918, -s * 0.296),
                (0.291, 0.894, -s * 0.189),
                (0.81, -0.18, 0.16 * s),
            )
            arm(
                gather,
                s,
                (0.088, 0.807, -s * 0.344),
                (0.403, 0.886, -s * 0.207),
                (0.32, 0.83, s * 0.306),
            )
            arm(
                full,
                s,
                (0.192, 1.021, -s * 0.283),
                (0.441, 1.233, -s * 0.102),
                (0.082, 0.819, 0.413 * s),
            )
            arm(
                recoil,
                s,
                (0.129, 0.929, -s * 0.27),
                (0.444, 0.826, -s * 0.208),
                (0.502, -0.631, 0.23 * s),
            )
    else:
        arm(start, 1, (0.269, 0.991, -0.244), (0.446, 1.092, -0.087), (0.704, 0.069, 0.148))
        arm(start, -1, (0.043, 1.026, 0.219), (0.292, 1.157, 0.054), (0.697, -0.201, -0.298))
        arm(gather, 1, (0.283, 0.971, -0.265), (0.5, 1.074, -0.099), (0.693, 0.089, 0.313))
        arm(gather, -1, (0.121, 1.129, 0.186), (0.362, 1.346, 0.019), (0.543, 0.292, -0.386))
        arm(full, 1, (0.376, 1.199, -0.204), (0.673, 1.304, -0.082), (0.853, 0.247, 0.17))
        arm(full, -1, (0.034, 1.123, 0.29), (0.184, 1.419, 0.155), (0.086, 0.722, -0.499))
        arm(recoil, 1, (0.283, 0.855, -0.15), (0.502, 0.949, -0.133), (0.531, -0.463, 0.19))
        arm(recoil, -1, (0.14, 0.972, 0.285), (0.278, 1.164, 0.139), (0.14, 0.581, -0.149))
    move(
        "D_Tide" if fish else "D_Ink",
        "无量白饭 · 捧水" if fish else "恕不续写 · 起笔",
        (1, "锁定", idle),
        (4, "引手", start),
        (7, "蓄势", gather),
        (11, "定势", full),
        (16, "对拼支撑", mix(full, gather, 0.17)),
        (23, "对拼保持", full),
    )
    move(
        "D_TideOut" if fish else "D_InkOut",
        "无量白饭 · 散力" if fish else "恕不续写 · 收笔",
        (1, "余势", full),
        (4, "失去支撑", recoil),
        (9, "护住中线", mix(recoil, guard, 0.57)),
        (14, "撤步", base(-0.065, 0.777, 10, 17)),
        (21, "回架", idle),
    )


def serial(s):
    return json.dumps(s, ensure_ascii=False, separators=(",", ":"))


text = (
    '{"sheets":[\n'
    + ",\n".join(
        '  {"id":'
        + serial(m["id"])
        + ',"title":'
        + serial(m["title"])
        + ',"keys":[\n    '
        + ",\n    ".join(map(serial, m["keys"]))
        + "\n  ]}"
        for m in tracks
    )
    + "\n]}\n"
)
with dst.open("w", encoding="utf-8", newline="\n") as output:
    output.write(text)
