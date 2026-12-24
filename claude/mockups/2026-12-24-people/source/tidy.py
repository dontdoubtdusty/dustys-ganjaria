import re,sys,json,os
sys.path.insert(0,'.'); import make_people as m
k=sys.argv[1]
for b in ('average','slim','heavy'):
    p=f'{k}/body-{b}.svg'; s=open(p,encoding='utf-8').read(); n=0
    for lab,old,new in (('arm-l','#367e7a','#2a625f'),('thigh-l','#9a948a','#78736b'),('calf-l','#9a948a','#78736b')):
        def one(t):
            global n
            if f'inkscape:label="{lab}"' in t[0]: n+=1; return t[0].replace(old,new)
            return t[0]
        s=re.sub(r'<(?:path|rect)\b[^>]*>',one,s)
    print(b,n,'shaded'); open(p,'w',encoding='utf-8').write(s)
P=m.pieces()
def put(name,layers):
    with open(f'{k}/{name}.svg','w',encoding='utf-8') as f:
        f.write(m.HEAD%name)
        for l,sh in layers.items(): f.write(f'<g inkscape:groupmode="layer" inkscape:label="{l}">'+''.join(f'<path style="fill:{c}" d="{m.d(x)}"/>' for _,c,*x in sh)+'</g>\n')
        f.write('</svg>')
for n in ('brows-bars','brows-thin','mouth-plain','mouth-lips'): put(n,P[n])
os.remove(f'{k}/mouth-basic.svg'); put('eyes-dots',P['eyes-dots'])
j=json.load(open(f'{k}/kit.json')); j['slots']|={'shirtshade':'#2A625F','trousersshade':'#78736B'}; j['shades']|={'shirtshade':'shirt','trousersshade':'trousers'}
del j['pieces']['mouth-basic']; j['pieces']|={'mouth-plain':{'lean':'m'},'brows-thin':{'lean':'f'},'brows-bars':{'lean':'m'}}
json.dump(j,open(f'{k}/kit.json','w'),indent=1)
