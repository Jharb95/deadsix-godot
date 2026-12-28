"""Rank the grid produced by LabBench. Run with Python 3 from the Unity project."""
import csv
import gzip
import itertools
import sys
from collections import namedtuple

def candidates(path):
    read=gzip.open if str(path).endswith(".gz") else open
    with read(path, mode="rt", encoding="utf-8-sig") as stream:
        reader = csv.reader(stream)
        Run = namedtuple("Run",next(reader)[:21])
        for key, rows in itertools.groupby(reader, key=lambda x:tuple(x[:7])):
            trials=[Run(*r[:2],*map(float,r[2:7]),r[7],*map(float,r[8:21])) for r in rows]
            if len(trials)!=6:
                raise ValueError("Expected six tests per setup. Supply the complete grid.csv.")
            yield key, trials

def grade(trials, baseline):
    p,b,s,f,h,l=trials
    P,B,S,F,H,L=baseline
    # Keep steering response, braking, pace, and the ability to slide close to Browser.
    if (any(r.lost for r in trials) or not 3<=p.peak<=5 or
        b.launch>B.launch+.1 or b.metres>B.metres+.5 or
        abs(p.yaw/P.yaw-1)>.04 or abs(p.turn/P.turn-1)>.05 or
        abs(l.offset/L.offset-1)>.10 or abs(h.slip/H.slip-1)>.1 or
        f.slip>F.slip+.1 or h.recovery>H.recovery+.1):
        return None
    # Lower is better. Allow visible weight transfer, reward a quick, calm recovery.
    target={"falke":3.8, "kaze":3.3, "hoshi":3.4}[p.car]
    return (2*abs(p.peak-target) + 4*p.rebound + 1.5*p.recovery +
            .2*s.slip + .6*f.slip + f.recovery + .25*f.peak +
            .4*abs(l.heading) + .7*l.recovery + abs(l.offset/L.offset-1) +
            .7*h.recovery + 2*abs(h.slip/H.slip-1) +
            2*(b.launch-B.launch) + .12*(b.metres-B.metres) +
            4*abs(p.yaw/P.yaw-1) + 2*abs(p.turn/P.turn-1))

def summarize(trials):
    p,b,s,f,h,l=trials
    return [p.peak,p.rebound,p.yaw,p.turn,p.recovery,b.launch,b.metres,s.slip,f.slip,f.recovery,h.slip,h.recovery,l.offset,l.heading]
def main(path):
    for car, group in itertools.groupby(candidates(path),key=lambda x:x[0][0]):
        ranked=[]
        count=0
        for setup, runs in group:
            if setup[1]=="Browser":
                reference=runs
            if setup[1]=="Grid":
                count+=1
                score=grade(runs,reference)
                if score is not None:
                    ranked.append((round(score,6),setup[2:],summarize(runs)))
        if count!=1280:
            raise ValueError("Incomplete search for "+car)
        print(car,len(ranked),"eligible of",count)
        print("Roll, rebound, early yaw, turn, settle, 0-100, stop, slow slip, fast slip, fast settle, slide, settle, lane offset, heading")
        print("Browser",summarize(reference))
        for row in sorted(ranked)[:3]:
            print(*row)
if __name__=="__main__":
    main(sys.argv[1] if len(sys.argv)>1 else "Measurements/grid.csv.gz")
