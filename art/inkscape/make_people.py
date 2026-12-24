# Draws the people kit from measurements: every piece is a few flat shapes given as points, written as an Inkscape
# file in the kit's own format (art/inkscape/GUIDE.md), so it can still be opened and changed by hand.
#   py art/inkscape/make_people.py kit art/inkscape/kit   writes the pieces and kit.json (overwrites hand edits there)
#   py art/inkscape/make_people.py sheet <file.svg>       draws a cast large, in color, as plain shapes and small
import sys, os, math, json
C = dict(skin='#e8c3a0', skinshade='#a86b3c', shirt='#367e7a', shirtshade='#2a625f', trousers='#9a948a', trousersshade='#78736b',
         hair='#4d2c17', hairshade='#3a2111', accent='#cf9f25', accentshade='#a17c1d',
         ink='#2a2a25', charcoal='#383e40', cream='#e9e2b6', white='#edebe0', brick='#9e3b2e', pink='#c48075')

# ---- shapes ----
def poly(col, *pts):
    """A shape from corner points (x, y) or (x, y, r): r rounds that corner by up to r px."""
    n, out = len(pts), []
    for i, p in enumerate(pts):
        x, y, r = (*p, 0)[:3]
        if not r: out.append(('L', x, y)); continue
        (ax, ay), (bx, by) = pts[i-1][:2], pts[(i+1) % n][:2]
        la, lb = math.dist((x, y), (ax, ay)), math.dist((x, y), (bx, by))
        ra, rb = min(r, la*.5), min(r, lb*.5)
        out.append(('Q', x+(ax-x)*ra/la, y+(ay-y)*ra/la, x, y, x+(bx-x)*rb/lb, y+(by-y)*rb/lb))
    return ('path', col, out)
def limb(col, *j):
    """A sleeve or leg along joints (x, y, width): straight edges with one kink per joint."""
    L, R = [], []
    for i, (x, y, w) in enumerate(j):
        d = [(j[k+1][0]-j[k][0], j[k+1][1]-j[k][1]) for k in (i-1, i) if 0 <= k < len(j)-1]
        d = [(a/math.hypot(a, b), b/math.hypot(a, b)) for a, b in d]
        tx, ty = sum(a for a, _ in d), sum(b for _, b in d); m = math.hypot(tx, ty); tx, ty = tx/m, ty/m
        k = w/2/max(.6, tx*d[0][0]+ty*d[0][1])
        L.append((x-ty*k, y+tx*k)); R.append((x+ty*k, y-tx*k))
    return poly(col, *L, *R[::-1])
def sleeve(col, *j):
    """An arm: a limb with a round shoulder."""
    pts = [c[1:3] for c in limb(col, *j)[2]]; w = j[0][2]*.48
    return poly(col, (*pts[0], w), *pts[1:-1], (*pts[-1], w))
def oval(col, x, y, rx, ry, turn=0):
    a, k, c, s = [], .5523, math.cos(math.radians(turn)), math.sin(math.radians(turn))
    def T(u, v): return (x+u*rx*c-v*ry*s, y+u*rx*s+v*ry*c)
    out = [('M', *T(1, 0))]
    for (p, q, r) in (((1, k), (k, 1), (0, 1)), ((-k, 1), (-1, k), (-1, 0)), ((-1, -k), (-k, -1), (0, -1)), ((k, -1), (1, -k), (1, 0))):
        out.append(('C', *T(*p), *T(*q), *T(*r)))
    return ('path', col, out)
def line(col, w, *pts):
    """A tapered detail line: thin at both ends."""
    return limb(col, *[(x, y, w if 0 < i < len(pts)-1 else w*.55) for i, (x, y) in enumerate(pts)])
def move(shapes, f):
    return [(kind, col, *[[(c[0], *[v for i in range(1, len(c), 2) for v in f(c[i], c[i+1])]) for c in cmds] for cmds in paths]) for kind, col, *paths in shapes]
def d(cmds): return " ".join(d1(c) for c in cmds)
def d1(cmds):
    s = []
    for i, c in enumerate(cmds):
        n = [f'{v:.2f}' for v in c[1:]]
        if c[0] == 'Q' : s.append(('M' if i == 0 else 'L')+' '.join(n[:2])+' Q'+' '.join(n[2:]))
        else: s.append(('M' if i == 0 else c[0])+' '.join(n))
    return ' '.join(s)+' Z'

# ---- hands and feet ----
def hand(x, y, turn=0, flip=1, s=1.0):
    """A mitten: a soft palm and a thumb."""
    a = math.radians(turn)
    def at(u, v): return (x+(u*math.cos(a)*flip-v*math.sin(a))*s, y+(u*math.sin(a)*flip+v*math.cos(a))*s)
    return [oval(C['skin'], *at(0, 8), 13*s, 23*s, turn), oval(C['skin'], *at(12, 0), 6*s, 13*s, turn-28*flip)]
def hand_on(elbow, wrist, flip=1, s=1.0, gap=13):
    """The hand a sleeve ends in: along the forearm, floating gap px past the cuff."""
    dx, dy = wrist[0]-elbow[0], wrist[1]-elbow[1]; m = math.hypot(dx, dy); dx, dy = dx/m, dy/m; k = gap+15*s
    return hand(wrist[0]+dx*k, wrist[1]+dy*k, math.degrees(math.atan2(-dx, dy)), flip, s)
def shoe(x, y, long=74, col='ink', sole=None, heel=0):
    """A shoe pointing right, its heel at x and its sole at y."""
    out = [poly(C[col], (x, y-30, 6), (x+30, y-33, 4), (x+44, y-20, 12), (x+long, y-11, 10), (x+long, y, 3), (x, y, 3))]
    if sole: out.append(poly(C[sole], (x-1, y-7), (x+long+1, y-7, 3), (x+long, y, 2), (x, y, 2)))
    if heel: out = [poly(C[col], (x, y-26, 5), (x+22, y-28, 4), (x+long-6, y-10, 8), (x+long, y, 3), (x+24, y-3), (x+12, y-9), (x+10, y), (x, y))]
    return out
S = lambda n: C[n]

# ---- bodies: layers far hand, far foot, legs, near foot, body, arms, near hand ----
def body_hoodie():
    return {'Far hand': hand_on((316, 344), (304, 402), -1), 'Far foot': shoe(222, 684, 72, sole='white'),
     'Legs': [limb(S('trousersshade'), (240, 430, 84), (244, 540, 60), (238, 640, 48)), limb(S('trousers'), (165, 430, 100), (166, 540, 70), (158, 640, 54))],
     'Near foot': shoe(134, 692, 76, sole='white'),
     'Body': [sleeve(S('shirtshade'), (254, 246, 58), (316, 344, 54), (304, 402, 42)),
      poly(S('shirt'), (142, 222, 18), (196, 208, 10), (250, 218, 26), (290, 312, 60), (300, 410, 40), (288, 458, 12), (112, 462, 12), (100, 410, 40), (112, 310, 50)),
      poly(S('shirtshade'), (112, 444), (292, 440), (288, 460, 8), (113, 464, 8)),
      poly(S('shirtshade'), (150, 372, 4), (262, 368, 4), (280, 428, 6), (136, 432, 6)),
      poly(S('shirtshade'), (130, 232, 12), (142, 210, 12), (244, 208, 12), (262, 230, 12), (206, 256, 12)),
      line(S('white'), 5, (190, 238), (188, 262), (191, 284)), line(S('white'), 5, (216, 236), (219, 256), (216, 274))],
     'Arms': [sleeve(S('shirt'), (136, 248, 62), (92, 352, 62), (128, 402, 46)), line(S('shirtshade'), 5, (128, 292), (118, 330), (122, 362))],
     'Near hand': hand_on((92, 352), (128, 402))}
def body_jacket():
    return {'Far hand': hand_on((276, 326), (274, 386), -1, .92), 'Far foot': shoe(232, 685, 62, 'brick', heel=1),
     'Legs': [limb(S('trousersshade'), (222, 366, 46), (238, 500, 52), (256, 644, 84)), limb(S('trousers'), (190, 366, 60), (178, 500, 58), (164, 646, 92)),
      poly(S('trousersshade'), (163, 342), (238, 340), (242, 362), (160, 364))],
     'Near foot': shoe(140, 692, 64, 'brick', heel=1),
     'Body': [sleeve(S('shirtshade'), (242, 234, 34), (276, 326, 32), (274, 386, 25)),
      poly(S('white'), (168, 214, 8), (232, 212, 8), (234, 344), (168, 346)),
      poly(S('shirt'), (150, 222, 12), (184, 208, 6), (200, 262), (190, 336, 3), (152, 340, 3)),
      poly(S('shirt'), (222, 208, 6), (250, 220, 12), (250, 330, 3), (222, 334, 3), (212, 262)),
      poly(S('shirtshade'), (180, 208), (192, 208), (207, 262), (198, 270), (178, 236)), poly(S('shirtshade'), (228, 208), (220, 207), (208, 262), (216, 266), (234, 232))],
     'Arms': [sleeve(S('shirt'), (156, 238, 40), (108, 334, 36), (142, 382, 28)), poly(S('shirtshade'), (124, 372), (142, 356), (158, 374), (138, 392))],
     'Near hand': hand_on((108, 334), (142, 382), 1, .92)}
def body_shirt():
    return {'Far hand': hand_on((286, 324), (288, 396), -1), 'Far foot': shoe(222, 684, 76),
     'Legs': [limb(S('trousersshade'), (226, 404, 48), (236, 530, 38), (234, 636, 32)), limb(S('trousers'), (182, 404, 58), (176, 532, 42), (162, 640, 36)), line(S('trousersshade'), 6, (156, 442), (172, 432), (184, 422))],
     'Near foot': shoe(144, 692, 78),
     'Body': [sleeve(S('shirtshade'), (248, 236, 40), (286, 324, 36), (288, 396, 28)),
      poly(S('shirt'), (142, 226, 20), (178, 208, 6), (228, 206, 6), (264, 222, 20), (252, 322, 10), (250, 412, 3), (152, 416, 3), (150, 322, 10)),
      poly(S('ink'), (152, 406), (250, 402), (250, 416), (152, 420)), poly(S('cream'), (208, 404), (224, 403), (224, 417), (208, 418)),
      line(S('shirtshade'), 4, (212, 236), (215, 320), (214, 402)), poly(S('shirtshade'), (224, 276), (246, 274), (245, 300), (224, 302)),
      poly(S('white'), (190, 206), (226, 205), (211, 238)),
      poly(S('shirt'), (172, 208), (194, 200), (211, 236), (190, 250)), poly(S('shirtshade'), (223, 199), (242, 208), (228, 248), (211, 236))],
     'Arms': [sleeve(S('shirt'), (152, 242, 44), (104, 336, 40), (142, 402, 32)), line(S('shirtshade'), 4, (152, 276), (144, 306), (146, 330))],
     'Near hand': []}
def body_cardigan():
    return {'Far hand': hand_on((296, 336), (280, 372), -1, .92), 'Far foot': shoe(222, 684, 58, 'charcoal', heel=1),
     'Legs': [limb(S('skin'), (232, 560, 28), (236, 646, 20)), limb(S('skin'), (176, 560, 30), (168, 650, 22)),
              poly(S('trousers'), (128, 410), (268, 404), (284, 584, 5), (124, 590, 5)), line(S('trousersshade'), 5, (226, 440), (236, 510), (240, 584))],
     'Near foot': shoe(152, 692, 60, 'charcoal', heel=1),
     'Body': [sleeve(S('shirtshade'), (252, 252, 44), (296, 336, 40), (280, 372, 30)),
      poly(S('white'), (178, 214, 6), (240, 212, 8), (252, 300), (252, 424), (196, 426)),
      poly(S('shirt'), (120, 250, 40), (166, 206, 24), (196, 210, 6), (214, 300), (210, 446, 4), (108, 452, 8), (100, 340, 50)),
      poly(S('shirt'), (234, 208, 6), (268, 236, 22), (276, 330, 20), (276, 440, 4), (244, 442, 4), (232, 300)),
      oval(S('accent'), 218, 332, 4, 4), oval(S('accent'), 219, 364, 4, 4), oval(S('accent'), 219, 396, 4, 4)],
     'Arms': [sleeve(S('shirt'), (138, 258, 54), (104, 350, 50), (170, 394, 34)), line(S('shirtshade'), 5, (148, 300), (136, 330), (148, 352))],
     'Near hand': hand_on((104, 350), (170, 394), 1, .92)}
def body_blazer():
    cane = [limb(S('charcoal'), (296, 416, 8), (300, 690, 7)), limb(S('charcoal'), (276, 416, 9), (312, 416, 9))]
    return {'Far hand': cane+hand_on((300, 330), (296, 372), -1), 'Far foot': shoe(216, 684, 72),
     'Legs': [limb(S('trousersshade'), (224, 430, 42), (244, 536, 34), (228, 640, 30)), limb(S('trousers'), (178, 430, 50), (186, 536, 38), (156, 640, 32))],
     'Near foot': shoe(136, 692, 74),
     'Body': [sleeve(S('shirtshade'), (250, 244, 42), (300, 330, 38), (296, 372, 30)),
      poly(S('white'), (182, 210, 5), (236, 208, 5), (232, 440), (196, 442)),
      poly(S('shirt'), (126, 240, 32), (172, 206, 14), (190, 206), (212, 330), (206, 462, 5), (118, 468, 5), (112, 340, 24)),
      poly(S('shirt'), (232, 204), (262, 222, 20), (268, 330, 10), (272, 456, 5), (228, 460, 5), (222, 330)),
      poly(S('shirtshade'), (168, 206), (190, 204), (213, 328), (196, 300), (166, 262), (178, 250)), poly(S('shirtshade'), (232, 203), (250, 212), (252, 256), (236, 296), (222, 328)),
      poly(S('shirtshade'), (136, 392), (176, 390), (176, 400), (136, 402))],
     'Arms': [sleeve(S('shirt'), (142, 254, 50), (108, 354, 44), (120, 424, 32)), line(S('shirtshade'), 4, (150, 300), (138, 336), (140, 366))],
     'Near hand': hand_on((108, 354), (120, 424))}
def body_overalls():
    return {'Far hand': hand_on((278, 306), (296, 396), -1), 'Far foot': shoe(228, 684, 72, 'brick', 'cream'),
     'Legs': [limb(S('skin'), (278, 306, 26), (296, 396, 20)), limb(S('skin'), (118, 316, 30), (110, 400, 22)), limb(S('trousersshade'), (240, 420, 76), (250, 530, 62), (244, 636, 58)), limb(S('trousers'), (172, 420, 90), (166, 530, 72), (158, 638, 66)),
      poly(S('trousersshade'), (124, 620), (192, 622), (191, 642), (125, 640))],
     'Near foot': shoe(134, 692, 74, 'brick', 'cream'),
     'Body': [sleeve(S('shirtshade'), (254, 236, 50), (282, 318, 44)),
      poly(S('shirt'), (142, 224, 20), (182, 210, 6), (230, 208, 6), (262, 222, 20), (270, 330, 20), (270, 400), (138, 404), (136, 330, 20)),
      poly(S('trousers'), (164, 288, 4), (252, 284, 4), (258, 344), (280, 418, 14), (216, 470), (127, 458), (124, 424, 20), (156, 346)),
      limb(S('trousers'), (166, 210, 15), (174, 294, 15)), limb(S('trousers'), (236, 208, 15), (242, 290, 15)),
      poly(S('white'), (188, 306, 3), (232, 304, 3), (232, 338, 8), (189, 340, 8)), oval(S('cream'), 174, 296, 5, 5), oval(S('cream'), 242, 293, 5, 5)],
     'Arms': [sleeve(S('shirt'), (146, 246, 50), (114, 330, 50))],
     'Near hand': hand_on((118, 316), (110, 400))}
def body_tee():
    return {'Far hand': hand_on((276, 306), (292, 398), -1), 'Far foot': shoe(226, 684, 78, 'white', 'brick'),
     'Legs': [limb(S('skin'), (276, 306, 28), (292, 398, 21)), limb(S('skin'), (116, 320, 30), (112, 402, 22)), limb(S('trousersshade'), (226, 410, 50), (244, 530, 42), (238, 636, 40)), limb(S('trousers'), (182, 410, 62), (174, 532, 48), (160, 640, 44)),
              poly(S('trousersshade'), (138, 628), (184, 632), (182, 646), (139, 642))],
     'Near foot': shoe(138, 692, 80, 'white', 'brick'),
     'Body': [sleeve(S('shirtshade'), (244, 236, 48), (274, 322, 46)),
      poly(S('shirt'), (144, 224, 18), (182, 208, 6), (230, 206, 6), (258, 220, 18), (252, 320, 10), (260, 426, 4), (148, 430, 4), (150, 320, 10)),
      poly(S('white'), (150, 292), (253, 288), (253, 312), (150, 316)), poly(S('shirtshade'), (180, 208), (232, 206), (212, 224, 12))],
     'Arms': [sleeve(S('shirt'), (150, 242, 50), (112, 332, 50))],
     'Near hand': hand_on((116, 320), (112, 402))}
BODIES = dict(hoodie=body_hoodie, jacket=body_jacket, shirt=body_shirt, cardigan=body_cardigan, blazer=body_blazer, overalls=body_overalls, tee=body_tee)

# ---- heads (chin near y 188, face toward the right, the ear at the back) ----
def ear(x=160, y=134): return [oval(S('skin'), x, y, 10, 15, -8), line(S('skinshade'), 3, (x-3, y-6), (x+2, y), (x-2, y+7))]
HEADS = {
 'oval': [oval(S('skin'), 191, 132, 35, 56)]+ear(),
 'square': [poly(S('skin'), (158, 84, 22), (224, 82, 20), (227, 140, 6), (222, 182, 14), (186, 190, 12), (160, 168, 14))]+ear(),
 'round': [oval(S('skin'), 188, 134, 39, 52)]+ear(152, 136),
 'long': [poly(S('skin'), (162, 80, 26), (220, 78, 24), (225, 134, 10), (218, 176, 10), (208, 191, 10), (190, 190, 14), (164, 160, 20))]+ear(161, 132),
 'heart': [poly(S('skin'), (156, 88, 30), (226, 86, 28), (228, 132, 16), (210, 184, 14), (198, 190, 8), (166, 164, 26))]+ear(158, 134),
}
E1, E2, EY = 190, 213, 128
def eyes(rx, ry, lash=False):
    dot = lambda dx=0, dy=0: [oval(S('ink'), E1+dx, EY+dy, rx, ry), oval(S('ink'), E2+dx, EY+dy, rx, ry)]
    L = lambda: [line(S('ink'), 3.2, (E1-9, EY-3), (E1-5, EY-7), (E1+2, EY-7)), line(S('ink'), 3.2, (E2-7, EY-5), (E2-3, EY-7), (E2+4, EY-6))] if lash else []
    arc = lambda x: line(S('ink'), 4.2, (x-7, EY+3), (x-3, EY-3), (x+3, EY-3), (x+7, EY+3))
    lid = lambda x, a: poly(S('ink'), (x-rx-1.5, EY-1-a), (x+rx+1.5, EY-1+a), (x+rx, EY+ry*.7, 3), (x-rx, EY+ry*.7, 3))
    return {'Calm': dot()+L(), 'Happy': [arc(E1), arc(E2)], 'Cross': [lid(E1, 2.5), lid(E2, -2.5)], 'Hmm': dot(3, 2)+L()}
EYES = {'dots': eyes(3.6, 5.4), 'big': eyes(4.8, 7), 'lash': eyes(3.8, 5.8, True)}
def brows(w, l):
    b = lambda y1, y2, y3, y4: [limb(S('hair'), (E1-l, y1, w*.8), (E1+l*.8, y2, w)), limb(S('hair'), (E2-l*.7, y3, w), (E2+l*.7, y4, w*.8))]
    return {'Calm': b(112, 110, 110, 112), 'Happy': b(107, 103, 103, 107), 'Cross': b(108, 116, 116, 108), 'Hmm': b(114, 114, 104, 101)}
BROWS = {'bars': brows(6, 10), 'thin': brows(3.6, 9), 'bushy': brows(9, 11)}
MOUTHS = {
 'plain': {'Calm': [line(S('ink'), 4.6, (190, 166), (202, 168), (213, 164))],
           'Happy': [poly(S('ink'), (184, 159), (216, 156), (212, 172, 9), (198, 178, 10), (187, 171, 8)), poly(S('brick'), (191, 171, 4), (208, 168, 4), (204, 175, 4), (195, 176, 4))],
           'Cross': [limb(S('ink'), (189, 172, 4.4), (202, 165, 5), (215, 170, 4.4))], 'Hmm': [line(S('ink'), 5, (199, 167), (208, 163), (217, 164))]},
 'lips': {'Calm': [poly(S('brick'), (190, 166), (198, 161), (203, 163), (208, 160), (215, 164), (204, 172, 6))],
          'Happy': [poly(S('brick'), (184, 158), (217, 155), (212, 173, 9), (199, 179, 10), (187, 171, 8)), poly(S('white'), (190, 161), (211, 159), (208, 165, 3), (193, 167, 3))],
          'Cross': [poly(S('brick'), (188, 172), (196, 163), (207, 162), (215, 169), (205, 169), (198, 170))], 'Hmm': [poly(S('brick'), (200, 167), (206, 162), (212, 163), (217, 161), (212, 170, 4))]},
}
NOSES = {'wedge': [poly(S('skinshade'), (212, 134), (238, 151, 3), (211, 156, 2))],
 'hook': [poly(S('skinshade'), (212, 126), (230, 134, 8), (238, 154, 3), (222, 151, 3), (211, 156, 2))],
 'button': [oval(S('skinshade'), 223, 148, 10, 8)],
 'long': [poly(S('skinshade'), (213, 128), (246, 158, 4), (236, 162, 4), (212, 157, 2))],
 'broad': [poly(S('skinshade'), (212, 132), (232, 142, 8), (236, 156, 6), (206, 159, 5))]}
HAIR = {
 'part': ([], [poly(S('hair'), (150, 134), (148, 96, 20), (172, 66, 18), (216, 64, 16), (232, 86, 8), (226, 100), (196, 92), (174, 104), (170, 132))]),
 'crop': ([], [poly(S('hair'), (152, 128), (150, 92, 18), (168, 72, 12), (222, 70, 12), (229, 98), (172, 100), (168, 128))]),
 'afro': ([oval(S('hair'), 186, 112, 66, 62)], [poly(S('hair'), (134, 134, 26), (124, 92, 30), (160, 52, 30), (214, 50, 30), (246, 92, 20), (228, 106), (176, 100), (170, 138))]),
 'bun': ([oval(S('hair'), 134, 104, 23, 21), oval(S('hairshade'), 146, 108, 6, 14)], [poly(S('hair'), (150, 128), (146, 92, 24), (178, 66, 20), (218, 68, 18), (230, 100), (200, 86, 12), (172, 116))]),
 'long': ([poly(S('hairshade'), (146, 84, 24), (222, 82), (214, 200), (150, 246), (122, 228, 8), (134, 150))], [poly(S('hair'), (140, 196, 8), (142, 96, 30), (178, 62, 24), (222, 68, 20), (234, 108), (206, 86, 14), (176, 112), (170, 176, 10))]),
 'set': ([], [poly(S('hair'), (138, 156, 14), (128, 122, 16), (134, 90, 16), (158, 66, 18), (188, 58, 16), (216, 66, 16), (232, 92, 10), (212, 100, 8), (190, 92, 8), (174, 112, 8), (172, 148, 10)), line(S('hairshade'), 5, (148, 134), (142, 112), (152, 92)), line(S('hairshade'), 5, (176, 92), (184, 76), (204, 74))]),
 'bald': ([], [poly(S('hair'), (148, 146, 6), (146, 108, 8), (164, 104), (170, 120), (166, 148, 4))]),
 'swoop': ([poly(S('hairshade'), (146, 90, 20), (200, 84), (170, 196), (140, 186, 10))], [poly(S('hair'), (142, 172, 8), (144, 92, 28), (184, 60, 20), (232, 72, 22), (240, 126, 10), (224, 108), (200, 94), (172, 118), (166, 166, 8))]),
}
BEARDS = {
 'full': [poly(S('hair'), (164, 130), (172, 152), (188, 156), (218, 153), (225, 148), (224, 184, 14), (204, 206, 14), (180, 202, 14), (164, 172, 10)), poly(S('skin'), (190, 162, 3), (214, 160, 3), (211, 175, 6), (194, 176, 6))],
 'goatee': [poly(S('hair'), (190, 180), (216, 176), (212, 200, 8), (200, 206, 4))],
 'tache': [poly(S('hair'), (184, 168), (198, 155, 4), (212, 154, 4), (224, 164), (208, 163), (196, 165))]}
HATS = {
 'cap': [poly(S('accent'), (142, 104), (144, 78, 24), (178, 56, 24), (220, 62, 20), (234, 94), (190, 98)), poly(S('accentshade'), (214, 88), (268, 92, 8), (268, 101, 4), (212, 101))],
 'beanie': [poly(S('accent'), (146, 92), (148, 62, 24), (184, 42, 20), (218, 54, 20), (232, 90)), poly(S('accentshade'), (142, 88, 5), (234, 84, 5), (236, 104, 5), (143, 108, 5))],
 'flat': [poly(S('accent'), (138, 106, 8), (138, 80, 20), (184, 58, 16), (244, 78, 14), (252, 96, 5), (200, 92)), line(S('accentshade'), 4, (160, 82), (200, 76), (240, 86))]}
def frame(col, r):
    f = lambda x: [oval(col, x, EY+1, r, r)]
    return f
GLASSES = {'round': [], 'square': []}
LINES = {'crow': [line(S('skinshade'), 3, (176, 124), (170, 121), (166, 118)), line(S('skinshade'), 3, (176, 130), (170, 131), (165, 132)),
                  line(S('skinshade'), 3, (184, 160), (181, 167), (184, 174)), line(S('skinshade'), 3, (188, 102), (200, 100), (214, 102))]}

BIG = 1.24                          # head pieces are drawn this much larger, grown from the chin (owner's pick, version C; "smallhead" leaves it out)
def grown(shapes, big): return move(shapes, lambda x, y: (196+(x-196)*BIG, 190+(y-190)*BIG)) if big else shapes
def ring(x, r, square):             # glasses: a frame drawn as a line round each eye, see-through inside
    n = [(-r, -r), (r, -r), (r, r), (-r, r)] if square else [(r*math.cos(a*math.pi/6), r*math.sin(a*math.pi/6)) for a in range(12)]
    return [limb(S('ink'), (x+a[0], EY+2+a[1], 3.4), (x+b[0], EY+2+b[1], 3.4)) for a, b in zip(n, n[1:]+n[:1])]
for n, sq in (('round', False), ('square', True)):
    GLASSES[n] = ring(E1-1, 10.5 if not sq else 9.5, sq)+ring(E2+1, 10.5 if not sq else 9.5, sq)+[line(S('ink'), 3.4, (E1+8, EY), (201, EY-2), (E2-8, EY)), limb(S('ink'), (E1-11, EY, 3.4), (164, EY-3, 3.4))]

def pieces(big=False):
    """Every piece: name -> layers (bottom to top)."""
    out = {f'body-{n}': f() for n, f in BODIES.items()}
    g = lambda s: grown(s, big)
    out |= {f'head-{n}': {'Head': g(s)} for n, s in HEADS.items()}
    for kind, table in (('eyes', EYES), ('brows', BROWS), ('mouth', MOUTHS)):
        out |= {f'{kind}-{n}': {m: g(s) for m, s in t.items()} for n, t in table.items()}
    out |= {f'hair-{n}': {'Hair back': g(b), 'Hair': g(f)} for n, (b, f) in HAIR.items()}
    for kind, layer, table in (('nose', 'Nose', NOSES), ('beard', 'Beard', BEARDS), ('hat', 'Hat', HATS), ('glasses', 'Glasses', GLASSES), ('lines', 'Lines', LINES)):
        out |= {f'{kind}-{n}': {layer: g(s)} for n, s in table.items()}
    return out
# Who each piece suits; noHat: hair too big for a hat.
SUITS = {'body-hoodie': dict(looks=['young', 'unclear']), 'body-jacket': dict(lean='f', looks=['young', 'unclear']), 'body-cardigan': dict(lean='f', looks=['old']),
 'body-blazer': dict(lean='m', looks=['old']), 'body-overalls': dict(looks=['young', 'unclear']), 'body-tee': dict(looks=['young']), 'body-shirt': dict(looks=['unclear', 'old'], lean='m'),
 'head-heart': dict(lean='f'), 'head-square': dict(lean='m'), 'head-long': dict(lean='m'),
 'eyes-dots': dict(lean='m', looks=['unclear', 'old']), 'eyes-big': dict(looks=['young']), 'eyes-lash': dict(lean='f'),
 'brows-thin': dict(lean='f'), 'brows-bars': dict(lean='m'), 'brows-bushy': dict(lean='m', looks=['old', 'unclear']),
 'mouth-plain': dict(lean='m'), 'mouth-lips': dict(lean='f'), 'nose-hook': dict(lean='m'), 'nose-long': dict(lean='m'),
 'hair-part': dict(lean='m'), 'hair-crop': dict(lean='m'), 'hair-afro': dict(looks=['young', 'unclear'], noHat=True), 'hair-bun': dict(lean='f', noHat=True), 'hair-long': dict(lean='f', looks=['young', 'unclear']),
 'hair-set': dict(lean='f', looks=['old'], noHat=True), 'hair-bald': dict(lean='m', looks=['old', 'unclear']), 'hair-swoop': dict(lean='f', looks=['young', 'unclear'], noHat=True),
 'beard-full': dict(lean='m', looks=['unclear', 'old']), 'beard-goatee': dict(lean='m', looks=['unclear', 'old']), 'beard-tache': dict(lean='m', looks=['unclear', 'old']),
 'hat-beanie': dict(looks=['young', 'unclear']), 'hat-flat': dict(looks=['old']), 'lines-crow': dict(looks=['old'])}

HEAD = '''<?xml version="1.0" encoding="UTF-8" standalone="no"?>
<!-- Ganjaria kit piece: %s. Drawn by make_people.py on the kit's page (422 x 705, feet on y 692). -->
<svg width="422" height="705" viewBox="0 0 422 705" version="1.1" xmlns:inkscape="http://www.inkscape.org/namespaces/inkscape" xmlns:sodipodi="http://sodipodi.sourceforge.net/DTD/sodipodi-0.dtd" xmlns="http://www.w3.org/2000/svg">
'''
def check_slots(kit):
    slot = {C[n] for n in C if n.replace('shade', '') in ('skin', 'shirt', 'trousers', 'hair', 'accent')}
    for name, layers in kit.items():
        for part in (['Legs'], ['Body', 'Arms']) if name.startswith('body') else [[l] for l in layers]:
            used = {s[1] for l in part for s in layers.get(l, [])} & slot
            if len(used) > 3: sys.exit(f'{name} {part}: {len(used)} recolored colors, at most 3 fit in a part')
def write_kit(folder, big):
    os.makedirs(folder, exist_ok=True)
    check_slots(pieces(big))
    pal = lambda *n: [n_ if n_[0] == '#' else C[n_] for n_ in n]
    k = {'slots': {n: C[n].upper() for n in ('skin', 'shirt', 'trousers', 'hair', 'accent', 'skinshade', 'shirtshade', 'trousersshade', 'hairshade', 'accentshade')},
         'shades': {n+'shade': n for n in ('skin', 'shirt', 'trousers', 'hair', 'accent')}, 'colours': {
         'skin': SK, 'shirt': ['#367E7A', '#C25628', '#CF9F25', '#C48075', '#4F6D8F', '#6E3B55', '#9E3B2E', '#A8923B', '#EDEBE0'],
         'trousers': ['#9A948A', '#383E40', '#4F6D8F', '#A8923B', '#2A2A25', '#E9E2B6'], 'accent': ['#CF9F25', '#C25628', '#367E7A', '#4F6D8F', '#9E3B2E', '#6E3B55']},
         'hair': {'young': ['#4D2C17', '#86582C', '#2A2A25', '#CF9F25', '#9E3B2E'], 'unclear': ['#4D2C17', '#86582C', '#2A2A25', '#9E3B2E'], 'old': ['#9A948A', '#EDEBE0', '#EDEBE0']},
         'looks': {'young': [18, 24], 'unclear': [22, 40], 'old': [62, 84]},
         'chances': {'hat': .3, 'glasses': .15, 'glasses-old': .5, 'lines': 0, 'lines-old': 1, 'beard': .4, 'beard-old': .6, 'beard-young': 0},
         'base': ['body-shirt', 'head-oval', 'eyes-dots', 'brows-bars', 'nose-wedge', 'mouth-plain', 'hair-part'], 'pieces': SUITS}
    json.dump(k, open(f'{folder}/kit.json', 'w'), indent=1)
    for name, layers in pieces(big).items():
        with open(f'{folder}/{name}.svg', 'w', encoding='utf-8', newline='\n') as f:
            f.write(HEAD % name)
            for i, (label, shapes) in enumerate(layers.items()):
                f.write(f'  <g inkscape:groupmode="layer" inkscape:label="{label}" id="layer-{i+1}">\n')
                for _, col, *cmds in shapes: f.write(f'    <path style="fill:{col}" d="{d(cmds)}" />\n')
                f.write('  </g>\n')
            f.write('</svg>\n')

# ---- the sheet: a fixed cast, in color, as one dark shape each, and at shop size ----
SK = ['#E8C3A0', '#D1995C', '#A86B3C', '#6B3F22']
CAST = [('hoodie', 'round', 'dots', 'bars', 'broad', 'plain', 'crop', dict(beard='full'), SK[1], '#C25628', '#383E40', '#2A2A25', '#CF9F25', 'Happy'),
 ('jacket', 'heart', 'lash', 'thin', 'wedge', 'lips', 'swoop', {}, SK[1], '#C48075', '#CF9F25', '#2A2A25', '#CF9F25', 'Calm'),
 ('cardigan', 'round', 'lash', 'thin', 'button', 'lips', 'set', dict(glasses='round', lines='crow'), SK[0], '#367E7A', '#C48075', '#EDEBE0', '#CF9F25', 'Hmm'),
 ('shirt', 'long', 'dots', 'bars', 'long', 'plain', 'part', dict(hat='cap'), SK[0], '#4F6D8F', '#383E40', '#9E3B2E', '#367E7A', 'Calm'),
 ('blazer', 'square', 'dots', 'bushy', 'hook', 'plain', 'bald', dict(hat='flat', beard='goatee', lines='crow'), SK[3], '#C25628', '#2A2A25', '#EDEBE0', '#4F6D8F', 'Happy'),
 ('overalls', 'oval', 'lash', 'thin', 'button', 'lips', 'afro', {}, SK[3], '#CF9F25', '#4F6D8F', '#2A2A25', '#9E3B2E', 'Happy'),
 ('tee', 'oval', 'big', 'bars', 'wedge', 'plain', 'crop', dict(hat='beanie'), SK[2], '#A8923B', '#4F6D8F', '#4D2C17', '#9E3B2E', 'Cross')]
def recolor(col, slots):
    for k in ('skin', 'shirt', 'trousers', 'hair', 'accent'):
        if col == C[k]: return slots[k]
        if col == C.get(k+'shade'):
            rgb = lambda h: [int(h[i:i+2], 16) for i in (1, 3, 5)]
            return '#%02x%02x%02x' % tuple(min(255, int(w*a/max(1, b))) for w, a, b in zip(rgb(slots[k]), rgb(C[k+'shade']), rgb(C[k])))
    return col
def person(p, big, c, dark=None):
    b, h, e, br, n, m, hr, opt, skin, shirt, trousers, hair, accent, mood = c
    slots = dict(skin=skin, shirt=shirt, trousers=trousers, hair=hair, accent=accent); B = p['body-'+b]
    order = [p['hair-'+hr]['Hair back'], B['Far hand'], B['Far foot'], B['Legs'], B['Body'], B['Arms'], B['Near foot'], B['Near hand'], p['head-'+h]['Head']]
    if 'lines' in opt: order.append(p['lines-'+opt['lines']]['Lines'])
    order.append(p['eyes-'+e][mood])
    if 'beard' in opt: order.append(p['beard-'+opt['beard']]['Beard'])
    order += [p['nose-'+n]['Nose'], p['mouth-'+m][mood], p['hair-'+hr]['Hair'], p['brows-'+br][mood]]
    if 'hat' in opt: order.append(p['hat-'+opt['hat']]['Hat'])
    if 'glasses' in opt: order.append(p['glasses-'+opt['glasses']]['Glasses'])
    return ''.join(f'<path fill="{dark or recolor(col, slots)}" d="{d(cm)}"/>' for layer in order for _, col, *cm in layer)
def sheet(path, big):
    p = pieces(big); W, top = 330, 40 if big else 60
    s = f'<svg xmlns="http://www.w3.org/2000/svg" width="{W*7}" height="1160" viewBox="0 0 {W*7} 1160"><rect width="100%" height="100%" fill="#6a6474"/><rect y="720" width="100%" height="300" fill="#b9b2a0"/>'
    for i, c in enumerate(CAST):
        s += f'<g transform="translate({i*W-40},0)">{person(p, big, c)}</g><g transform="translate({i*W+20},735) scale(.38)">{person(p, big, c, "#2a2a25")}</g><g transform="translate({i*W+90},1035) scale(.166)">{person(p, big, c)}</g>'
    open(path, 'w', encoding='utf-8').write(s+'</svg>')
if __name__ == '__main__':
    big = 'smallhead' not in sys.argv
    (write_kit if sys.argv[1] == 'kit' else sheet)(sys.argv[2], big)
