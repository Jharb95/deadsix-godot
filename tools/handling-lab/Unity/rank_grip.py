"""Score the second Unity sweep against the first Tuned build. Python 3."""
import csv
import itertools
import sys
from types import SimpleNamespace

def profiles(path):
    with open(path, encoding='utf-8-sig') as stream:
        rows=(r for r in csv.DictReader(stream) if r['preset'] in ('Previous','Grip'))
        for key, group in itertools.groupby(rows,lambda r:(r['car'],r['preset'],float(r['frontPeak']),float(r['rearPeak']),float(r['rearBonus']))):
            tests=[SimpleNamespace(**{k:float(v) for k,v in r.items() if k not in ('car','preset','scenario')}) for r in group]
            if len(tests)==7:
                yield key,tests

def score(previous,current):
    p,b,s,f,h,l,t=current
    P,B,S,F,H,L,T=previous
    v=p.slip/P.slip
    fast=f.slip/F.slip
    power=t.slip/T.slip
    slow=s.slip/S.slip
    tap=h.slip/H.slip
    if (any(x.lost for x in current) or not 3<=p.peak<=5 or
        p.rebound>.2 or abs(p.turn/P.turn-1)>.11 or abs(p.yaw/P.yaw-1)>.15 or
        abs(l.offset/L.offset-1)>.15 or abs(tap-1)>.1 or p.recovery>=P.recovery or
        fast>1 or slow>1 or power>1 or h.recovery>H.recovery+.12):
        return None
    return round(10*abs(v-.60) + 4*abs(fast-.60) + 2*abs(slow-.60) +
           2*abs(power-.60) + 2*abs(tap-1) + 3*abs(p.turn/P.turn-1) +
           3*abs(p.yaw/P.yaw-1) + abs(l.offset/L.offset-1) +
           .15*abs(l.heading) + .1*abs(f.heading) + p.recovery + .4*f.recovery + .5*h.recovery,5)

def show(runs):
    p,b,s,f,h,l,t=runs
    return [p.slip,p.recovery,p.yaw,p.turn,p.peak,s.slip,f.slip,f.recovery,f.heading,h.slip,h.recovery,l.offset,t.slip]
def main(path):
    print("Front peak, rear peak, rear reserve. Results in order of slip, recovery, yaw, turn, lean, slow and fast slip, fast recovery and heading, handbrake slip and recovery, lane offset, power slip")
    for car,g in itertools.groupby(profiles(path),lambda a:a[0][0]):
        ranked=[]
        for key,runs in g:
            if key[1]=='Previous':
                baseline=runs
            else:
                grade=score(baseline,runs)
                if grade is not None: ranked.append((grade,key[2:],show(runs)))
        print(car,len(ranked),'eligible. Previous',show(baseline))
        for r in sorted(ranked)[:4]: print(*r)
if __name__=='__main__':
    main(sys.argv[1] if len(sys.argv)>1 else 'Measurements/grip.csv')
