# Checks how the cut people pieces fit together: py check_people.py <customer-kit.json> [--broken]
# Ends in PEOPLE OK, or lists what is wrong. --broken moves pieces on purpose: every one must be noticed.
import sys, json, functools
from PIL import Image, ImageChops
W, H = 422, 705
j = json.load(open(sys.argv[1], encoding='utf-8')); sheet = Image.open(sys.argv[1].replace('.json', '.png')).convert('RGBA')
@functools.lru_cache(None)
def layer(key, dx, dy):
    q = parts_by[key]; m = Image.new('L', (W, H)); a = sheet.crop((q['sx'], q['sy'], q['sx']+q['w'], q['sy']+q['h'])).getchannel('A').point(lambda v: 255 if v > 127 else 0)
    m.paste(a, (q['x']+dx, q['y']+dy)); return m
parts_by = {(p['kind'], p['id'], q['name']): q for p in j['pieces'] for q in p['parts']}
area = lambda m: m.histogram()[255]
both = ImageChops.darker
kinds = {}
for p in j['pieces']: kinds.setdefault(p['kind'], {})[p['id']] = {q['name']: q for q in p['parts']}
tags = j['settings'].get('pieces', {}); BAD = {}
def off(kind, part=''): return BAD.get((kind, part), BAD.get((kind, ''), (0, 0)))
def L(kind, pid, part): 
    q = kinds.get(kind, {}).get(pid, {}).get(part); return layer((kind, pid, part), *off(kind, part)) if q else None
def together(a, b):    # could one person have both pieces
    a, b = tags.get(a, {}), tags.get(b, {})
    return not (a.get('lean') and b.get('lean') and a['lean'] != b['lean']) and not (a.get('looks') and b.get('looks') and not set(a['looks']) & set(b['looks']))
def run():
    bad = []
    for hid in kinds['head']:
        head = L('head', hid, 'head'); hb = head.getbbox()
        for kind in ('eyes', 'mouth'):
            for pid, parts in kinds[kind].items():
                if not together(hid, pid): continue
                for mood in parts:
                    m = L(kind, pid, mood); inside = area(both(m, head))/max(1, area(m))
                    if inside < .93: bad.append(f'{pid} {mood} on {hid}: only {inside:.0%} on the face')
        for pid in kinds['nose']:
            if not together(hid, pid): continue
            n = L('nose', pid, 'nose'); out = 1-area(both(n, head))/area(n)
            if not .04 < out < .75: bad.append(f'{pid} on {hid}: {out:.0%} past the face (wants 4 to 75%)')
        for pid in kinds['body']:
            b = L('body', pid, 'body').getbbox(); gap = b[1]-hb[3]
            if not 6 <= gap <= 34: bad.append(f'{pid} under {hid}: neck gap {gap} px')
    for hat in kinds.get('hat', {}):
        h = L('hat', hat, 'hat'); hb = h.getbbox(); above = Image.new('L', (W, H)); above.paste(255, (0, 0, W, hb[3]-int((hb[3]-hb[1])*.35)))
        for hair in kinds['hair']:
            if tags.get(hair, {}).get('noHat') or not together(hat, hair): continue
            m = both(L('hair', hair, 'front'), above); out = area(m)-area(both(m, h))
            if out > 260: bad.append(f'{hair} shows {out} px over the top of {hat}')
    for pid in kinds['body']:
        body = L('body', pid, 'body'); legs = L('body', pid, 'legs'); solid = ImageChops.lighter(body, legs) if legs else body
        for hand in ('nearHand', 'farHand'):
            m = L('body', pid, hand)
            if m and area(both(m, solid)) > .97*area(m) and hand == 'farHand': bad.append(f'{pid}: the far hand is hidden behind the body')
        for foot in ('nearFoot', 'farFoot'):
            f = L('body', pid, foot).getbbox(); gap = f[1]-solid.getbbox()[3]
            if not -30 <= gap <= 34 or f[3] > 694: bad.append(f'{pid}: {foot} at {f}, {gap} px under the legs')
    return bad
if '--broken' in sys.argv:
    missed, sound = 0, len(run())    # a fault counts as noticed only beyond what is wrong already
    for name, b in {'eyes off the face': {('eyes', ''): (30, 0)}, 'mouth under the chin': {('mouth', ''): (0, 34)}, 'nose sunk in the face': {('nose', ''): (-26, 0)}, 'nose loose': {('nose', ''): (34, 0)},
                    'head on the shoulders': {('head', ''): (0, 26)}, 'hat too low': {('hat', ''): (0, 26)}, 'feet through the floor': {('body', 'nearFoot'): (0, 14)}, 'far hand behind the body': {('body', 'farHand'): (-90, -60)}}.items():
        BAD = b; n = len(run()); missed += n <= sound; print(f'{name}: {"noticed" if n > sound else "MISSED"}')
    print('BROKEN CHECK OK' if not missed else f'BROKEN CHECK FAILED ({missed} missed)')
else:
    bad = run(); print(*bad, sep='\n'); print(f'PEOPLE OK ({sum(map(len, kinds.values()))} pieces)' if not bad else f'PEOPLE NOT OK: {len(bad)}'); sys.exit(bool(bad))
