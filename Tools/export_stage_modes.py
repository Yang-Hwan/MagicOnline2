"""Bundle local single-shot replays as portable stage missions (never modifies originals)."""
import argparse, hashlib, json, math, re, struct, uuid
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]

def read_replay(path):
    data = path.read_bytes()
    magic, version, balls, cue, step, count = struct.unpack_from('<4ifi', data)
    assert magic == 0x4D525031 and version in (1, 2, 3, 6), (path, version)
    offset = 24
    if version >= 2:
        stroke = data[offset]; offset += 1 + (32 if stroke else 0)
    if version == 6:
        length = struct.unpack_from('<i', data, offset+12)[0]
        offset += 16 + length + 28
        ability = data[offset]; offset += 1
        if ability:
            levels = struct.unpack_from('<i', data, offset+5)[0]
            offset += 9 + levels*8
    stride = 4 + balls*52 + (54 if version >= 3 else 0)
    assert len(data) == offset + stride*count
    frames = []
    for f in range(count):
        row = [struct.unpack_from('<13f', data, offset+f*stride+4+b*52) for b in range(balls)]
        frames.append(row)
    return data, balls, cue, step, frames

def position(ball): return (ball[0], ball[2])
def normalized(p): return {'x':(p[0]+1.304)/2.606, 'y':(.473-p[1])/1.265}

def contacts(frames, balls, cue, step=.01):
    events=[]; last={}
    def add(f, contact, ident):
        if f-last.get(ident,-100)>3:
            events.append((f,contact,ident));last[ident]=f
    for f in range(1,len(frames)):
        before, after=frames[f-1],frames[f]
        a,b=before[cue],after[cue]
        for axis,vi,low,high,lo,hi in [(0,7,-1.304,1.302,'L','R'),(2,9,-.792,.473,'B','T')]:
            if a[vi]*b[vi]<0 and abs(a[vi]-b[vi])>.025:
                predicted=a[axis]+a[vi]*step
                if a[vi]<0 and min(a[axis],b[axis],predicted)<low+.006:add(f,lo,lo)
                elif a[vi]>0 and max(a[axis],b[axis],predicted)>high-.006:add(f,hi,hi)
        for target in range(balls):
            if target==cue:continue
            c,d=before[target],after[target]
            # Both balls must show a collision impulse. Sweep relative positions so
            # fast shots are not missed between recorded physics samples.
            dv=math.hypot(d[7]-c[7],d[9]-c[9])
            cue_dv=math.hypot(b[7]-a[7],b[9]-a[9])
            starts_moving=math.hypot(c[7],c[9])<.00001 and dv>.00001 and cue_dv>.001
            if not starts_moving and (dv<.012 or cue_dv<.012):continue
            r=(a[0]-c[0],a[2]-c[2]);s=(b[0]-d[0],b[2]-d[2])
            delta=(s[0]-r[0],s[1]-r[1]);norm=sum(v*v for v in delta)
            t=max(0,min(1,-sum(x*y for x,y in zip(r,delta))/norm)) if norm else 0
            distance=math.hypot(r[0]+t*delta[0],r[1]+t*delta[1])
            travel=((a[7]-c[7])*step,(a[9]-c[9])*step)
            norm=sum(v*v for v in travel)
            t=max(0,min(1.2,-sum(x*y for x,y in zip(r,travel))/norm)) if norm else 0
            predicted=math.hypot(r[0]+t*travel[0],r[1]+t*travel[1])
            # Diameter is about .057 world units. A wide proximity threshold
            # confuses an already rolling nearby ball's friction with another hit.
            if min(distance,predicted)<.0595:add(f,'O',target)
    return sorted(events,key=lambda e:e[0])

def mission(path, identity, reference, resource):
    data,balls,cue,step,frames=read_replay(path)
    events=contacts(frames,balls,cue,step); sequence=[];objects=[];first=None;rails=0
    for f,contact,target in events:
        sequence.append((f,contact))
        if contact!='O':rails+=1;continue
        if balls==4 and target<2:raise ValueError('opponent cue before score')
        objects.append(target)
        if first is None:first=target;continue
        if target==first:continue
        if balls==3 and rails<3:raise ValueError('second object before three cushions')
        order=''.join(c for _,c in sequence)
        return data,dict(id=identity,reference=reference,source=resource,balls=balls,cue=cue,first=0,
            scoreFrame=f,order=order,layout=[normalized(position(b)) for b in frames[0]],
            route=[normalized(position(frames[0][cue]))]+[normalized(position(frames[i][cue])) for i,_ in sequence],
            contactFrames=[i for i,_ in sequence],objectBalls=objects)
    raise ValueError('no confirmed scoring contact')

def meta(path,folder=False):
    target=Path(str(path)+'.meta')
    if target.exists():return
    text='fileFormatVersion: 2\nguid: '+uuid.uuid4().hex+'\n'
    text+='folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n' if folder else 'TextScriptImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
    target.write_text(text,encoding='utf8')

if __name__ == '__main__':
    p=argparse.ArgumentParser();p.add_argument('folder',type=Path);args=p.parse_args()
    sources=[]
    for folder in args.folder.iterdir():
        name=(folder/'name.txt').read_text(encoding='utf-8-sig').strip() if (folder/'name.txt').exists() else folder.name
        if not re.search('[뽠빤]주',name) and folder.name!='stage-reference':continue
        episode=int(re.search(r'(\d+)\s*화',name).group(1)) if folder.name!='stage-reference' else 0
        sources.append((episode,name,folder))
    output=ROOT/'Assets/Resources/StageCourses';output.mkdir(exist_ok=True);meta(output,True)
    report=[]
    for course in ['training','normal']:
        destination=output/course;destination.mkdir(exist_ok=True);meta(destination,True);missions=[]
        for episode,name,folder in sorted(sources):
            if (course=='training') != (episode>0):continue
            for path in sorted(folder.glob('slot*.bin'),key=lambda p:int(re.search(r'\d+',p.stem).group())):
                slot=int(re.search(r'\d+',path.stem).group());identity=folder.name+'-'+path.stem
                resource='StageCourses/'+course+'/'+identity
                try:data,m=mission(path,identity,name if episode else '',resource)
                except ValueError as e:
                    report.append(dict(course=course,folder=name,slot=slot,error=str(e)));continue
                m['episode']=episode;m['originalSlot']=slot
                asset=destination/(identity+'.bytes');asset.write_bytes(data);meta(asset);missions.append(m)
        catalog=output/(course+'.json');catalog.write_text(json.dumps(dict(missions=missions),ensure_ascii=False,separators=(',',':')),encoding='utf8');meta(catalog)
        print(course,len(missions))
    (ROOT/'Logs/stage-export-report.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf8')
    print('Excluded',len(report))
