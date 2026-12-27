"""Build CombatSheets.json from keys.json extracted from the supplied 3D reference.
Usage: py compile.py [keys.json] [CombatSheets.json]. Requires only Python 3.9+.
Frames are one-based and exclude hit pause. No Unity assets or old tracks are read.
"""
import json
import math
import sys
from pathlib import Path

base = Path(__file__).resolve().parent
src = Path(sys.argv[1]) if len(sys.argv) > 1 else base / "keys.json"
dst = Path(sys.argv[2]) if len(sys.argv) > 2 else base / "CombatSheets.json"
routes = {r['id']:r for r in json.loads(src.read_text(encoding='utf-8'))['routes']}
sheets = []
zero = [0., 0., 0.]

# Relative-event and illustrative times only. Do not change the rules of gameplay.
timing = {
    'J01':[1,2,3,4,5,6], 'J02':[1,2,3,4,7,11], 'J03':[1,2,3,4,7,11],
    'J04':[1,2,3,4,7,11], 'J05':[1,4,7,10,14,18], 'J06':[1,2,3,4,5,6],
    'J07':[1,4,8,12,16,19], 'J08':[1,2,3,4,5,6], 'J08_C':[1,9,18,29,37,43],
    'J09':[1,2,4,6,8,10], 'J10':[1,2,4,7,10,12], 'J11':[1,2,8,15,24,30],
    'J12':[1,2,6,11,16,20], 'J13':[1,2,3,6,9,10], 'J14':[1,2,4,6,9,12],
    'G01':[1,2,3,4,5,6], 'G10':[1,2,3,4,6,8], 'G11':[1,2,3,4,6,8],
    'G11_E':[1,2,3,4,7,12], 'G11_P':[1,2,3,4,8,13], 'G11_S':[1,2,3,4,7,10],
    'H08_C':[1,4,5,6,10,16], 'H09':[1,2,5,9,13,14], 'H13':[1,2,4,6,9,12],
    'E02_H':[1,2,3,5,8,12], 'E04_T':[1,3,5,7,9,11], 'E06':[1,2,5,8,12,16],
    'E07':[1,3,5,7,9,12], 'E07_H':[1,2,3,5,8,12], 'E08':[1,3,4,6,9,12],
    'R01':[1,4,8,10,13,20], 'R02':[1,4,8,10,13,20],
    'V04':[1,2,3,4,5,6], 'V06':[1,2,3,4,5,6], 'V07':[1,3,4,5,6,7],
    'X01_K':[1,2,3,4,9,17], 'X01_P':[1,2,3,4,7,12], 'X02':[1,2,3,6,9,13],
    'X03':[1,7,14,22,31,45], 'X04':[1,6,12,19,28,40],
}
# Match the specific viewer when it supplies a stop. G11_P's example says 4;
# the separate general K03 requirement lists 5, so keep the sample scoped here.
pause = {'G10':2, 'G11':2, 'G11_E':4, 'G11_P':4, 'G11_S':5,
         'X01_P':4, 'X01_K':6, 'K03_D':8, 'V04':3, 'V06':4}
positions = (0,1,8,9,10,11,12,13,17,18,19,20,21,22)

def pack(a):
    vectors = [a[k] for k in ('P','C','F','up','top','look','H','hu')]
    for side in ('LimbL','LimbR'):
        vectors += [a[side][k] or zero for k in ('t','e','g','h','knee','ank','fx','fy','open')]
    values = [v for xyz in vectors for v in xyz] + [a['dx'],a['dz'],a['turn']]
    assert len(values) == 81 and all(map(math.isfinite,values))
    return values

def offset(v,x=0.,y=0.,z=0.):
    for i in positions:
        v[3*i] += x
        v[3*i+1] += y
        v[3*i+2] += z

def record(r,row,n,solo=None):
    rid = r['id']
    label = row['label']
    note = row['note']
    # Rebase shared captions that mention the timing of their original route.
    if 'F55 完成收招' in note:
        note=note.replace('F55',f'F{n}')
    if 'F21–22 留住拳路' in note:
        note=note.replace('F21–22',f'F{n-2}–{n-1}')
    if 'F37 才恢复自由' in note:
        note=note.replace('F37',f'F{n+1}')
    if rid in timing:
        label = row['f'] + ' · ' + label
        if 'S' in ''.join(x['f'] for x in r['rows']) or '试摆' in str(r.get('spec','')) or rid in ('J06','J08_C','X02'):
            note = '试摆 · '+note
    if solo is None and row['extra']:
        note += ' / ' + row['extra']
    stop = row['stop'] or (pause.get(rid,0) if row['hit'] else 0)
    key = dict(frame=n,stop=stop,label=label,note=note)
    who = row['actors'] if solo is None else [row['actors'][solo]]
    assert 1 <= len(who) <= 2
    for tag,a in zip(('a','b'),who):
        key[tag] = pack(a)
    return key

def emit(rid,title,keys):
    assert not any(s['id']==rid for s in sheets)
    assert keys and all('b' in k for k in keys)==any('b' in k for k in keys),rid
    assert keys[0]['frame']>=1 and all(a['frame']<b['frame'] for a,b in zip(keys,keys[1:])),rid
    for k in keys:
        for actor in ['a','b']:
            if actor in k:
                k[actor] = [round(u,5) if abs(u)>=.000005 else 0 for u in k[actor]]
    sheets.append(dict(id=rid,title=title,keys=keys))

# Preserve all source rows, including partial tail segments (e.g. P02 starts at F17).
for rid in ['C01','C07']+[k for k in routes if k not in ('C01','C07')]:
    r=routes[rid]
    frames=timing.get(rid, [x['n'] for x in r['rows']])
    assert len(frames)==len(r['rows']) and all(frames),rid
    title=r['title']
    if '试摆' in str(r.get('spec','')) or (rid in timing and any(x['f'].startswith('S') for x in r['rows'])):
        title += '（试摆）'
    emit(rid,title,[record(r,x,n) for x,n in zip(r['rows'],frames)])

# Start, first active frame, last frame, and hit pause. B06 uses the illustrated
# descent until first landing. Landing recovery is a separate J10 / J11 / J12.
attacks = {
 'A01L':('P01-1 左刺拳',5,17,3), 'A01R':('P01-2 右直拳',6,18,3),
 'A01T':('P01-3 第三刺拳',7,23,5), 'A02':('P02 上勾拳',12,36,5),
 'A03':('P03 下砸肘',19,41,6), 'A04':('P04 跳跃冲拳',6,23,4),
 'A05':('P05 低位勾拳',7,21,3), 'A06':('P06 升龙拳',10,43,7),
 'B01':('K01 正踢',9,26,5), 'B02':('K02 旋踢',15,41,6),
 'B03':('K03 斧踢',23,52,8), 'B04':('K04 飞踢',8,30,6),
 'B05':('K05 扫堂腿',13,36,5), 'B06':('K06 空中下砸 · 至落地（试摆）',10,18,8)
}

def pick(rid,mapping,actor=0):
    r = routes[rid]
    rows={x['n']:x for x in r['rows']}
    keys=[]
    for i,n in mapping.items():
        key=record(r,rows[i],n,actor)
        key['stop']=0
        keys.append(key)
    return keys

def segment(rid,first,last,delta=0,actor=0):
    return pick(rid,{x['n']:x['n']+delta for x in routes[rid]['rows'] if first<=x['n']<=last},actor)

# Shift the combination's fighter into the narrower solo stance. Keep the new
# pelvis/chest timing, fit each ankle to the shared support, and recover knee
# bends using the original pole. Limb lengths are never rescaled.
def sub(a,b):
    return [i-j for i,j in zip(a,b)]
def dot(a,b):
    return sum(i*j for i,j in zip(a,b))
def unit(a):
    m=max(1e-10,math.sqrt(dot(a,a)))
    return [x/m for x in a]
def knee_fit(v,start,dx,dz):
    i=3*start
    hip,knee,foot=v[i:i+3],v[i+3:i+6],v[i+6:i+9]
    foot[0]+=dx
    foot[2]+=dz
    axis=unit(sub(foot,hip))
    d=min(.8619,math.dist(foot,hip))
    pole=sub(knee,hip)
    perpendicular=unit([p-a*dot(axis,pole) for p,a in zip(pole,axis)])
    run=(.432**2-.430**2+d*d)/(2*d)
    rise=math.sqrt(max(.432**2-run*run,0.))
    v[i+3:i+6]=[h+a*run+p*rise for h,a,p in zip(hip,axis,perpendicular)]
    v[i+6:i+9]=[h+a*d for h,a in zip(hip,axis)]

def stance(keys):
    for k in keys:
        v=k['a']
        offset(v,.087)
        for start,dx,dz in [(11,-.037,-.006),(20,.045,.006)]:
            # Foot corrections vanish as the foot leaves the floor.
            w=max(0.,min(1.,(.45-v[3*(start+2)+1])/.365))
            if w: knee_fit(v,start,dx*w,dz*w)
    return keys

def tail(rid):
    return segment(rid,1,999)

def action(rid,keys):
    title,contact,end,stop=attacks[rid]
    assert keys[0]['frame']==1 and keys[-1]['frame']==end,(rid,end)
    impact=next(k for k in keys if k['frame']==contact)
    impact['stop']=stop
    impact['note']='首个有效帧 · '+impact['note']
    if rid=='B03':
        impact['note']='F23 起仅下落段有效，双人示例 F26 触肩。'
    if rid=='A01T':
        keys[-3]['label']='撤拳'
        keys[-1]['note']='第三段完整收招，F24 恢复自由。'
    emit(rid,title,keys)

action('A01L',stance(segment('C01',1,5))+tail('P01-1'))
action('A01R',stance(segment('C01',7,12,-6))+tail('P01-2'))
action('A01T',stance(segment('C01',14,36,-13)))
upper=stance(segment('C05',1,15))
# Start unloading the rear leg while folding the elbow before the solo recovery.
v=upper[-1]['a']
offset(v,-.062)
for hip in (11,20): knee_fit(v,hip,.062,0.)
upper[-1]['note']='沿原臂折回，前脚保持支撑。'
action('A02',upper+tail('P02'))
action('A03',stance(segment('C09',1,21))+tail('P03'))
# C23 lands almost immediately. For P04's independent airborne tail, translate
# the lead-in along the extended ballistic arc of P04, without changing the pose.
punch=segment('C23',1,6)
for k,h in zip(punch,[1.24,1.38,1.54]):
    v=k['a']
    offset(v, -.35+.025*k['frame']-v[0],h-v[1])
action('A04',punch+tail('P04'))
action('A05',stance(segment('C04',1,7))+tail('P05'))
dragon=stance(segment('C12',1,17))
for k in dragon:
    v=k['a']
    if k['frame']>10:
        offset(v,.155-v[0],.065 if k['frame']==13 else .185)
recovery=tail('P06')
for k in recovery: offset(k['a'],.155)
action('A06',dragon+recovery)
front=stance(segment('C02',7,32,-6))
front[0]['frame']=2
front[1]['frame']=5
ready=segment('M01',1,1)[0]
ready['label']='正踢预备'
ready['note']='屈膝，准备将重心交给前脚。'
action('B01',[ready]+front)
spin=stance(segment('C18',1,15))
arc=tail('K02')
# Keep the grounded support fixed while the other leg rises. Preserve the arm
# counterweight for two more keys to avoid snapping into the high guard.
for k,amount in zip(arc,[.65,.32,.12,0.,0.,0.]):
    v=k['a']
    knee_fit(v,11,.288-v[39],-.158-v[41])
    if amount:
        original=v.copy()
        for t in [8,17]:
            # Blend directions, then reconstruct elbow and fist at bone length.
            for j,length in [(t,.307),(t+1,.330)]:
                def vector(a):
                    return sub(a[3*j+3:3*j+6],a[3*j:3*j+3])
                hand=spin[-1]['a']
                d=unit([(1-amount)*x+amount*y for x,y in zip(vector(original),vector(hand))])
                v[3*j+3:3*j+6]=[x+length*di for x,di in zip(v[3*j:3*j+3],d)]
action('B02',spin+arc)
axe=tail('K03')+tail('K03_D')
for k in axe: k['stop']=0
action('B03',axe)
kick=segment('C13',19,26,-18)
for k in kick: offset(k['a'],-k['a'][0])
action('B04',kick+tail('K04'))
sweep=stance(segment('C04',9,41,-5))
sweep.insert(0,segment('M06',1,1)[0])
sweep[0]['label']='蹲姿起手'
sweep[0]['note']='稳住低位，准备把重量交给前脚。'
for k in sweep:
    if k['frame'] in [7,10,13,16,20]:
        knee_fit(k['a'],11,.288-k['a'][39],-.158-k['a'][41])
    if k['frame']==16: k['label']='横扫随动'
    if k['frame']==20: k['label']='屈膝撤腿'
    if k['frame']==25: k['label']='后脚复位'
action('B05',sweep)
stomp=segment('C14',19,36,-18)
for k in stomp: offset(k['a'],-.46)
action('B06',stomp)

# Add single-actor branches that in the original are part of a pair.
normal=pick('C01',{20:1,23:4,28:9,36:18},1)
for k,lab in zip(normal,['胸口受力','肩背后摆','后脚承重','回正']):
    offset(k['a'],-.96)
    k['label']=lab
    k['note']=next(x['extra'] for x in routes['C01']['rows'] if x['n']=={1:20,4:23,9:28,18:36}[k['frame']])
emit('H02','普通受击 · 站姿',normal)
for rid,source,first,last,title in [('H10','C14',28,34,'强制下坠 · 高空'),('H10_L','C07',33,43,'强制下坠 · 低空')]:
    keys=segment(source,first,last,1-first,1)
    root_x=keys[0]['a'][0]
    for k in keys:
        offset(k['a'],-root_x)
        k['label']='受击 · '+k['label']
        k['note']='试摆 · '+next(x['extra'] for x in routes[source]['rows'] if x['n']==k['frame']+first-1)
    emit(rid,title+'（试摆）',keys)

# Keep all 12 comparisons separate. Carry the approach, and for a miss-landing
# carry its own miss-contact row too. No attack is added after a terminal miss.
for rid,r in routes.items():
    for i,alt in enumerate(r['alts']):
        previous=[x for x in r['rows'] if x['n']<r['alts'][0]['n']]
        compare=previous+r['alts'][:i+1]
        emit(rid+('_alt' if not i else '_alt_L'),rid+' '+alt['label'],
             [record(r,x,x['n']) for x in compare])

assert len(routes)==116 and len(sheets)==116+14+3+12
# Left hook out of the right straight. Keep the front foot, head and guarding
# hand on their own tracks rather than reflecting the entire right-handed pose.
hook=stance(pick('C07',{14:1,17:4,20:7,22:9,25:12}))
hook[3]['stop']=5
for k in hook: k['note']='V01 · 直二换左手上勾'
for n,ratio,name in [(16,.18,'折腕收肘'),(22,.54,'回肩'),(29,.88,'回稳'),(33,1,'复架')]:
    v=[(1-ratio)*a+ratio*b for a,b in zip(hook[4]['a'],ready['a'])]
    if n<29:
        v[30]-=.13
        v[32]-=.075
    hook.append(dict(frame=n,label=name,note='未接肘时回收左臂',stop=0,a=v))
emit('A02L','V01 · 左上勾（未接肘）',hook)

# The demo's existing ranged pulse has no equivalent in the new move table.
# Author a low load, open palms and staggered release on the new neutral pose.
pulse=[]
for n,name,load,reach,opened in [
    (1,'复架',0,0,0),(5,'收掌沉髋',.75,0,.55),(8,'右足蓄力',1,0,1),
    (10,'双掌前推',.16,1,1),(13,'脉冲释放',0,.97,1),(17,'卸力',.21,.65,.78),
    (23,'收掌',.14,.18,.28),(31,'复架',0,0,0)]:
    v=ready['a'].copy()
    dx=.105*reach-.060*load
    dy=-.126*load-.036*reach
    offset(v,dx,dy)
    for base,side in [(8,-1),(17,1)]:
        p=3*base
        for idx in (p+12,p+15):
            v[idx]-=dx
            v[idx+1]-=dy
        for idx,target in [(p+3,[.43+dx,1.165+dy,.225*side]),(p+6,[.758+dx,1.26+dy-.069*side,.102*side])]:
            for j in range(3):
                a=idx+j
                rest = [.155,1.092+dy,.24*side] if idx == p+3 else [.28,1.32+dy,.16*side]
                v[a]+=(rest[j]-v[a])*load*.81
                v[a]+=(target[j]-v[a])*reach
        v[p+24:p+27]=[.27*opened,.96*opened,.05*side*opened]
    pulse.append(dict(frame=n,label=name,note='项目专用 · 双掌脉冲',stop=3 if n==10 else 0,a=v))
emit('Pulse','双掌脉冲 · 工程专用',pulse)
dst.write_text(json.dumps({'sheets':sheets},ensure_ascii=False,allow_nan=False,separators=(',',':')),encoding='utf-8')
print(len(sheets),'sheets',sum(len(s['keys']) for s in sheets),'keys',dst.stat().st_size,'bytes')
