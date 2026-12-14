"""Using the paper the teacher gave us : Distractor layouts after Blanch & Ortega,
2D layout of the appendix, adapted to angles on the VR wall (degrees seen from the head, planar approximation).

A layout is fully determined by three numbers:
    ID  index of difficulty of the target   (W = A / (2^ID - 1))
    A   amplitude home -> target, in degrees
    rho distractor density (0..~0.9)        (index of sparseness IS = log2(1/rho))
Every distractor has the same ID as the target (self-similar layout: bigger and sparser far from the home).

On top of the paper we add the two attributes needed for speech: each distractor gets one of the 15 color/shape
combinations that differ from the target's, spread evenly. So saying the target's color OR its shape keeps 3/15 = 20 %
of the distractors, whatever the density (the filter multiplies the density by about 0.2).

Output: layouts.json for Unity (see README)
"""
import json, math, random, sys

COLORS = ["red", "blue", "green", "yellow"]
SHAPES = ["sphere", "cube", "pyramid", "torus"]

# ---- default parameters (placeholders to tune in the pilot) ----
ID = 4
A = 24.0               # degrees
RHO = {"sparse": 0.15, "crowded": 0.6}   # values used in the paper: 0.6, 0.3, 0.15, 0.075
MIN_SIZE = 0.5         # degrees: smaller distractors are not drawn (the paper stops at 1 pixel)
HOME = (-14.0, 0.0)    # az, el of the home position
HOME_SIZE = 2.0
DIR_DEG = 0.0          # movement direction on the wall (0 = to the right)
AZ_MAX, EL_MAX = 40.0, 25.0   # wall extent: objects outside are dropped
A_MAX = 45.0           # farthest distractor from the home


def geometry(ID, A, rho):
    """Equations (3), (13)-(15) of the paper. Returns W, r (scale between rays' distractors), beta (angle between rays)."""
    W = A / (2 ** ID - 1)
    k = math.pi / 4 * math.sin(math.pi / 3)
    rho_t = math.sqrt(rho / k)
    rho_r = math.sqrt(rho * k)
    alpha = math.asin(W / 2 / A)
    beta = 2 * alpha / rho_t
    r = math.sqrt(math.pi / (alpha - math.pi / 2 + rho_r / math.tan(alpha))) + 1
    return W, r, beta


def distractor_cells(ID, A, rho, min_size=MIN_SIZE, a_max=A_MAX):
    """Positions (x along the movement, y across) and sizes of all distractors, home at the origin. Target excluded."""
    W, r, beta = geometry(ID, A, rho)
    cells = []
    jmax = int((math.pi / 2) / beta)
    for j in range(-jmax, jmax + 1):
        shift = 0.0 if j % 2 == 0 else 0.5
        i = -200
        while True:
            a = A * r ** (i + shift)
            if a > a_max:
                break
            w = a / (2 ** ID - 1)
            if w >= min_size and not (j == 0 and i == 0):    # (i=0, j=0) is the target itself
                cells.append((a * math.cos(j * beta), a * math.sin(j * beta), w))
            i += 1
    return cells


def balanced_attributes(rng, n, target_color, target_shape):
    """n (color, shape) pairs, never identical to the target, every one of the 15 combos used equally often."""
    combos = [(c, s) for c in COLORS for s in SHAPES if not (c == target_color and s == target_shape)]
    out = []
    while len(out) < n:
        block = combos[:]
        rng.shuffle(block)
        out += block
    out = out[:n]
    rng.shuffle(out)
    return out


def make_layout(cond, idx, rng, ID=ID, A=A, rho=None):
    rho = RHO[cond] if rho is None else rho
    W = A / (2 ** ID - 1)
    th = math.radians(DIR_DEG)

    def to_wall(x, y):
        return (HOME[0] + x * math.cos(th) - y * math.sin(th), HOME[1] + x * math.sin(th) + y * math.cos(th))

    tc, ts = rng.choice(COLORS), rng.choice(SHAPES)
    az, el = to_wall(A, 0.0)
    objs = [dict(shape=ts, color=tc, az=round(az, 4), el=round(el, 4), size=round(W, 4))]
    cells = [c for c in distractor_cells(ID, A, rho) if abs(to_wall(c[0], c[1])[0]) <= AZ_MAX
             and abs(to_wall(c[0], c[1])[1]) <= EL_MAX]
    attrs = balanced_attributes(rng, len(cells), tc, ts)
    for (x, y, w), (c, s) in zip(cells, attrs):
        az, el = to_wall(x, y)
        objs.append(dict(shape=s, color=c, az=round(az, 4), el=round(el, 4), size=round(w, 4)))
    return dict(id=f"{cond}_{idx}", condition=cond, rho=rho, ID=ID, A=A, target=0,
                home=dict(az=HOME[0], el=HOME[1], size=HOME_SIZE), objects=objs)


# ------------------------------------------------------------------ checks
def ang(a, b):
    return math.hypot(a[0] - b[0], a[1] - b[1])   # planar approximation, fine for a few tens of degrees


def check(layout):
    """Returns a list of problems (empty = OK) and some numbers."""
    objs = layout["objects"]
    t = objs[0]
    problems = []
    if abs(t["size"] - layout["A"] / (2 ** layout["ID"] - 1)) > 1e-3:
        problems.append("target size does not match ID and A")
    d_home = ang((t["az"], t["el"]), (layout["home"]["az"], layout["home"]["el"]))
    if abs(d_home - layout["A"]) > 1e-2:
        problems.append(f"home-target distance {d_home:.2f} != A")
    overlaps, worst = 0, 9.0
    for i in range(len(objs)):
        o = objs[i]
        if i and o["color"] == t["color"] and o["shape"] == t["shape"]:
            problems.append(f"object {i} identical to the target")
        for j in range(i):
            p = objs[j]
            gap = ang((o["az"], o["el"]), (p["az"], p["el"])) / ((o["size"] + p["size"]) / 2)
            worst = min(worst, gap)
            if gap < 1.0 - 1e-6:
                overlaps += 1
    dist = objs[1:]
    kept_color = sum(1 for o in dist if o["color"] == t["color"]) / max(1, len(dist))
    kept_shape = sum(1 for o in dist if o["shape"] == t["shape"]) / max(1, len(dist))
    info = dict(n=len(objs), overlaps=overlaps, min_center_gap_over_mean_size=round(worst, 2),
                kept_by_color=round(kept_color, 3), kept_by_shape=round(kept_shape, 3))
    if overlaps:
        problems.append(f"{overlaps} overlapping pairs")
    return problems, info


def preview(layouts, path):
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    from matplotlib.patches import Circle
    col = dict(red="#dc2626", blue="#1f55d9", green="#1fa640", yellow="#f9d91a")
    fig, axes = plt.subplots(1, len(layouts), figsize=(7 * len(layouts), 4.6))
    for ax, lay in zip(axes, layouts):
        for o in lay["objects"][1:]:
            ax.add_patch(Circle((o["az"], o["el"]), o["size"] / 2, color=col[o["color"]], lw=0))
        t = lay["objects"][0]
        ax.add_patch(Circle((t["az"], t["el"]), t["size"] / 2, color=col[t["color"]], lw=0))
        ax.add_patch(Circle((t["az"], t["el"]), t["size"] * 0.9, fill=False, ec="black", lw=1.4))
        h = lay["home"]
        ax.add_patch(Circle((h["az"], h["el"]), h["size"] / 2, fc="white", ec="black", lw=1))
        ax.set_xlim(-AZ_MAX, AZ_MAX); ax.set_ylim(-EL_MAX, EL_MAX); ax.set_aspect("equal")
        ax.set_facecolor("#9e9e9e")
        ax.set_title(f"{lay['condition']}: rho = {lay['rho']}, ID = {lay['ID']}, A = {lay['A']} deg, "
                     f"{len(lay['objects'])} objects", fontsize=10)
        ax.set_xlabel("azimuth (deg)"); ax.set_ylabel("elevation (deg)")
    fig.tight_layout()
    fig.savefig(path, dpi=130)


if __name__ == "__main__":
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    out = args[0] if args else "layouts.json"
    rng = random.Random(7)
    layouts = []
    for i in range(10):                           # we said 10 ex for each condition
        layouts.append(make_layout("crowded", i, rng))
        layouts.append(make_layout("sparse", i, rng))
    bad = False
    for lay in layouts[:4]:
        problems, info = check(lay)
        print(lay["id"], info, "OK" if not problems else problems)
        bad = bad or bool(problems)
    json.dump(dict(radius=2.0, sizeDeg=1.0, layouts=layouts), open(out, "w"), separators=(",", ":"))
    print(len(layouts), "layouts ->", out)
    if "--preview" in sys.argv:
        preview([layouts[1], layouts[0]], sys.argv[sys.argv.index("--preview") + 1])
