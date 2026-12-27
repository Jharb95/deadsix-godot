"""How the left hand holds the perk injector (assets/perks/stim.gltf): bends the fingers until they touch it, and the thumb
under the cap, off it, over the button and pushing it in. Writes assets/characters/stim_grips.json, which
tools/unity/pack.py then puts in the game's list of grips (job: data). Needs numpy, scipy and Pillow.

    python tools/soldier/fit_stim.py [folder for pictures of the result]

The numbers at the bottom (which way the palm faces, how far back and how high it sits) were tried out until it looked like the
hand in Modern Warfare (2019), see unity/Assets/Scripts/Player/StimMoves.cs. All in the injector's own axes, y up, needle at 0.
"""
import json,os,sys,tempfile
import numpy as np
from PIL import Image
from scipy.optimize import minimize
from scipy.spatial.transform import Rotation as R
ROOT=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','..')
P=os.path.join(ROOT,'unity/Assets/Resources/Characters/arms.gltf')
g=json.load(open(P)); buf=open(P.replace('.gltf','.bin'),'rb').read()
T={5126:('f4',4),5123:('u2',2),5121:('u1',1),5125:('u4',4),5122:('i2',2),5120:('i1',1)}; N={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16}
def acc(i):
    a=g['accessors'][i]; v=g['bufferViews'][a['bufferView']]; t,sz=T[a['componentType']]; n=N[a['type']]
    o=v.get('byteOffset',0)+a.get('byteOffset',0); st=v.get('byteStride',n*sz)
    r=np.ndarray((a['count'],n),dtype='<'+t,buffer=buf,offset=o,strides=(st,sz)).copy()
    if a.get('normalized'): r=r/np.iinfo(t).max
    return r
nodes=g['nodes']; idx={n.get('name'):i for i,n in enumerate(nodes)}
par={c:i for i,n in enumerate(nodes) for c in n.get('children',[])}
def loc(i):
    n=nodes[i]; m=np.eye(4)
    if 'matrix' in n: return np.array(n['matrix']).reshape(4,4).T
    m[:3,:3]=R.from_quat(n.get('rotation',[0,0,0,1])).as_matrix()*np.array(n.get('scale',[1,1,1])); m[:3,3]=n.get('translation',[0,0,0]); return m
def world(i): return (world(par[i]) if i in par else np.eye(4))@loc(i)
skin=g['skins'][0]; J=skin['joints']; IB=acc(skin['inverseBindMatrices']).reshape(-1,4,4).transpose(0,2,1)
prim=g['meshes'][0]['primitives'][0]['attributes']
if 'KHR_mesh_quantization' in str(g.get('extensionsUsed')): print('quantized')
V=acc(prim['POSITION']).astype(float); JO=acc(prim['JOINTS_0']).astype(int); W=acc(prim['WEIGHTS_0']).astype(float); W/=W.sum(1,keepdims=True)
F=acc(g['meshes'][0]['primitives'][0]['indices']).reshape(-1,3).astype(int)
side='L'
names=[f'wrist.{side}']+[f'metacarpal{i}.{side}' for i in range(1,5)]+[f'finger{f}-{j}.{side}' for f in range(1,6) for j in range(1,4)]
jn=[nodes[j]['name'] for j in J]
hj=[jn.index(n) for n in names]
own=np.isin(JO,hj)@np.ones(4)  # joints of this hand
hw=(W*np.isin(JO,hj)).sum(1)
keep=hw>.5
hv=V[keep]; hJ=JO[keep]; hW=W[keep]
remap=-np.ones(len(V),int); remap[keep]=np.arange(keep.sum()); hF=remap[F]; hF=hF[(hF>=0).all(1)]
rest={n:world(idx[n]) for n in names}
wr0=rest[names[0]]
def pose(wrist,fing):
    """wrist: 4x4; fing: 15 Rotations or quats xyzw -> world matrices per name"""
    m={names[0]:wrist}
    for i in range(1,5): n=f'metacarpal{i}.{side}'; m[n]=wrist@loc(idx[n])
    for f in range(1,6):
        for j in range(1,4):
            n=f'finger{f}-{j}.{side}'; p=nodes[par[idx[n]]]['name']
            q=np.eye(4); q[:3,:3]=R.from_quat(fing[(f-1)*3+j-1]).as_matrix()
            m[n]=m[p]@loc(idx[n])@q
    return m
def skinned(m):
    M=np.zeros((len(J),4,4)); 
    for k in range(len(J)):
        n=jn[k]; M[k]=(m[n] if n in m else m[names[0]]@np.linalg.inv(wr0)@world(idx[n]))@IB[k]
    h=np.c_[hv,np.ones(len(hv))]
    return np.einsum('vk,vkij,vj->vi',hW,M[hJ],h)[:,:3]
domin=np.array([jn[a] for a in hJ[np.arange(len(hJ)),hW.argmax(1)]])
def sdf(p,cap=False,button=179.4,top=168):
    """rounded box 40x28 r9, y 30..168 mm; button r7.4 to 179; ribs 1 mm. p in metres"""
    q=p*1000; x,y,z=q.T
    def rb(hx,hz,r,y0,y1):
        dx=np.abs(x)-(hx-r); dz=np.abs(z)-(hz-r)
        d=np.hypot(np.maximum(dx,0),np.maximum(dz,0))+np.minimum(np.maximum(dx,dz),0)-r
        dy=np.maximum(y0-y,y-y1); return np.where((d>0)&(dy>0),np.hypot(np.maximum(d,0),np.maximum(dy,0)),np.maximum(d,dy))
    o=rb(20.3,14.3,9,28,top)
    if cap: o=np.minimum(o,rb(21.6,15.3,10,163.5,187))
    else:
        d=np.hypot(x,z)-7.4; dy=np.maximum(150-y,y-button); o=np.minimum(o,np.maximum(d,dy))
    return o
h=lambda n:rest[f'{n}.{side}'][:3,3]
kn=(h('finger2-1')+h('finger5-1'))/2; Fv=kn-h('wrist'); Fv/=np.linalg.norm(Fv)
K=h('finger2-1')-h('finger5-1'); K/=np.linalg.norm(K); Pv=np.cross(-K,Fv); Pv-=Fv*(Pv@Fv); Pv/=np.linalg.norm(Pv); K-=Fv*(K@Fv); K-=Pv*(K@Pv); K/=np.linalg.norm(K)
RF=np.c_[Fv,K,Pv]; palm=h('wrist')*.34+kn*.66
def wristat(yaw,pitch,roll,at):
    """hand frame in the device: F forward(-z) K up P right(+x), then turned (deg)"""
    T=np.c_[[0,0,-1],[0,1,0],[1,0,0]].astype(float)
    r=R.from_euler('yxz',[yaw,pitch,roll],degrees=True).as_matrix()
    M=r@T@RF.T; m=np.eye(4); m[:3,:3]=M@wr0[:3,:3]; m[:3,3]=np.array(at)/1000+M@(h('wrist')-palm); return m
groups={n:np.where(domin==n)[0] for n in names}
palmv=np.where(np.char.startswith(domin.astype(str),'metacarpal')|(domin==names[0]))[0]
def rot(x=0,y=0,z=0): return R.from_euler('xyz',[x,y,z],degrees=True).as_quat()
def fit(yaw=-25,pitch=0,roll=0,y=112,z=0,splay=(4,0,-3,-6),soft=-1.0,maxb=((88,95,60),)*4,verbose=True):
    fing=[rot()]*15
    # palm: push along its own normal until it touches
    n=R.from_euler('yxz',[yaw,pitch,roll],degrees=True).as_matrix()@np.array([1,0,0])
    lo,hi=-80,40
    for _ in range(24):
        mid=(lo+hi)/2; s=skinned(pose(wristat(yaw,pitch,roll,np.array([0,y,z])+n*mid),fing))
        if sdf(s[palmv]).min()<soft: hi=mid
        else: lo=mid
    w=wristat(yaw,pitch,roll,np.array([0,y,z])+n*lo)
    for f in range(2,6):
        def mk(b):
            t=list(fing)
            for j in range(3): t[(f-1)*3+j]=rot(z=-b[j],x=splay[f-2]+b[3] if j==0 else 0)
            return t
        gs=[groups[f'finger{f}-{k}.{side}'] for k in (1,2,3)]
        def cost(b):
            s=skinned(pose(w,mk(b))); d=np.array([sdf(s[q]).min() for q in gs])+.6
            e=(np.maximum(d,0)**2*np.array([.5,1,1.5])).sum()+(np.minimum(d,0)**2).sum()*40
            b=np.array(b); e+=((b[1]-b[0])**2+(b[2]-.55*b[1])**2)*.012+b[3]**2*.1
            return e+(np.maximum(b[:3]-[85,100,65],0)**2).sum()+(np.minimum(b[:3]-[5,5,2],0)**2).sum()
        best=None
        for st in ([40,45,25,0],[60,40,20,0],[50,70,40,0]):
            q=minimize(cost,st,method='Powell',options=dict(maxiter=6,xtol=.5,ftol=1e-2))
            if best is None or q.fun<best.fun: best=q
        fing=mk(best.x); s=skinned(pose(w,fing))
        if verbose: print(f,best.x.round(),best.fun.round(1),[sdf(s[q]).min().round(1) for q in gs])
    if verbose: print()
    return w,fing
def tipof(m): return (m[f'finger1-3.{side}']@np.array([0,.030,0,1]))[:3]*1000
def thumb(w,fing,tip,dirn=None,cap=False,start=None,button=179.4):
    vs=np.concatenate([groups[f'finger1-{k}.{side}'] for k in (1,2,3)])
    def build(p):
        t=list(fing); t[0]=rot(p[0],p[1],p[2]); t[1]=rot(p[3],0,p[4]); t[2]=rot(p[5]*0,0,p[5]); return t
    def cost(p):
        t=build(p); m=pose(w,t); s=skinned(m)[vs]; d=sdf(s,cap,button)
        e=((tipof(m)-tip)**2).sum()/14+ (np.minimum(d+1,0)**2).sum()*.15 + (np.array(p)**2/np.array([250,120,250,40,900,900])).sum()
        e+=np.maximum(p[4]-12,0)**2+np.maximum(p[5]-20,0)**2+np.maximum(-p[4]-70,0)**2+np.maximum(-p[5]-75,0)**2+np.maximum(np.abs(p[1])-35,0)**2
        if dirn is not None: y=m[f'finger1-3.{side}'][:3,1]; e+=60*(1-y@np.array(dirn)/np.linalg.norm(dirn))
        return e
    best=None
    for st in ([0]*6,[10,0,-20,0,-20,-20],[-20,0,20,0,-20,-30],[25,10,10,0,-10,-10],[-25,-10,-10,0,-30,-30]):
        r=minimize(cost,st,method='Powell',options=dict(maxiter=12,xtol=.2,ftol=1e-3))
        if best is None or r.fun<best.fun: best=r
    m=pose(w,build(best.x)); print('thumb',best.fun.round(1),best.x.round(0),'tip',tipof(m).round(0),'deep',sdf(skinned(m)[vs],cap,button).min().round(1))
    return build(best.x)
def draw(items,file,eye,to,up=(0,1,0),size=520,fov=35):
    """items: (verts,faces,color)"""
    eye,to=np.array(eye,float),np.array(to,float); f=to-eye; f/=np.linalg.norm(f); r=np.cross(f,up); r/=np.linalg.norm(r); u=np.cross(r,f)
    img=np.full((size,size,3),200,np.uint8); zb=np.full((size,size),1e9); k=size/2/np.tan(np.radians(fov/2)); L=np.array([.4,.8,.5]); L/=np.linalg.norm(L)
    for v,fc,c in items:
        q=v-eye; X,Y,Z=q@r,q@u,q@f; px=size/2+k*X/Z; py=size/2-k*Y/Z
        nn=np.cross(v[fc[:,1]]-v[fc[:,0]],v[fc[:,2]]-v[fc[:,0]]); nn/=np.linalg.norm(nn,axis=1,keepdims=True)+1e-12; sh=.35+.65*np.abs(nn@L)
        for t,(a,b,d) in enumerate(fc):
            xs,ys=px[[a,b,d]],py[[a,b,d]]; x0,x1=max(int(xs.min()),0),min(int(xs.max())+1,size-1); y0,y1=max(int(ys.min()),0),min(int(ys.max())+1,size-1)
            if x1<x0 or y1<y0: continue
            gx,gy=np.meshgrid(np.arange(x0,x1+1),np.arange(y0,y1+1)); den=(ys[1]-ys[2])*(xs[0]-xs[2])+(xs[2]-xs[1])*(ys[0]-ys[2])
            if abs(den)<1e-9: continue
            l0=((ys[1]-ys[2])*(gx-xs[2])+(xs[2]-xs[1])*(gy-ys[2]))/den; l1=((ys[2]-ys[0])*(gx-xs[2])+(xs[0]-xs[2])*(gy-ys[2]))/den; l2=1-l0-l1
            ins=(l0>=-.01)&(l1>=-.01)&(l2>=-.01); zz=l0*Z[a]+l1*Z[b]+l2*Z[d]; sub=zb[y0:y1+1,x0:x1+1]; ins&=zz<sub
            sub[ins]=zz[ins]; img[y0:y1+1,x0:x1+1][ins]=np.clip(np.array(c)*sh[t],0,255)
    Image.fromarray(img).save(file)
def boxmesh(hx,hz,y0,y1,r):
    a=np.linspace(0,2*np.pi,40,endpoint=False); cx,sx=np.cos(a),np.sin(a); x=np.sign(cx)*(hx-r)+r*cx; z=np.sign(sx)*(hz-r)+r*sx
    v=np.r_[np.c_[x,x*0+y0,z],np.c_[x,x*0+y1,z],[[0,y0,0],[0,y1,0]]]/1000; f=[]
    for i in range(40): j=(i+1)%40; f+=[[i,j,40+i],[j,40+j,40+i],[i,j,80],[40+i,40+j,81]]
    return v,np.array(f)
def show(w,fing,file,cap=False):
    s=skinned(pose(w,fing)); it=[(s,hF,(150,130,100)),(*boxmesh(20,14,30,168,9),(110,150,110)),(*boxmesh(7.4,7.4,168,179,7.39),(220,220,210)),(*boxmesh(10,7,2,30,6),(230,110,40)),(*boxmesh(11,14.3,78,150,3),(60,60,200))]
    if cap: it.append((*boxmesh(21.3,15.3,163.5,187,10),(230,160,60)))
    c=(0,.12,0); ims=[]
    for i,e in enumerate([(-.1,.35,.5),(0.05,.18,.6),(.5,.15,.1),(-.1,.2,-.55)]):
        draw(it,f'{tempfile.gettempdir()}/_d{os.getpid()}_{i}.png',e,c); ims.append(Image.open(f'{tempfile.gettempdir()}/_d{os.getpid()}_{i}.png'))
    o=Image.new('RGB',(2080,520)); [o.paste(m,(520*i,0)) for i,m in enumerate(ims)]; o.save(file)
def pushing(w,fing,button):
    """The thumb with its pad on the button, pushed in this far (its top, in mm)."""
    vs=np.concatenate([groups[f'finger1-{k}.{side}'] for k in (1,2,3)]); g3=groups[f'finger1-3.{side}']
    tip=np.array([4,button+6,1.]); dirn=np.array([1,-.25,-.1]); dirn/=np.linalg.norm(dirn)
    def build(p):
        t=list(fing); t[0]=rot(p[0],p[1],p[2]); t[1]=rot(p[3],0,p[4]); t[2]=rot(0,0,p[5]); return t
    def cost(p):
        m=pose(w,build(p)); s=skinned(m); d=sdf(s[vs],False,button)
        e=((tipof(m)-tip)**2).sum()/5+(np.minimum(d+1,0)**2).sum()*.3+(np.array(p)**2/np.array([400,200,400,60,1500,1500])).sum()
        e+=np.maximum(p[4]-12,0)**2+np.maximum(p[5]-20,0)**2+np.maximum(-p[4]-70,0)**2+np.maximum(-p[5]-80,0)**2+np.maximum(np.abs(p[1])-35,0)**2
        q=s[g3]*1000; h=np.hypot(q[:,0],q[:,2]); top=q[h<6.5,1]
        e+=(max(top.min()-button,0)**2*1.5 if len(top)>3 else 60)+30*(1-m[f'finger1-3.{side}'][:3,1]@dirn)
        return e
    tries=[minimize(cost,st,method='Powell',options=dict(maxiter=10,xtol=.2,ftol=1e-3)) for st in ([0]*6,[10,0,-20,0,-20,-20],[25,10,10,0,-10,-10],[-10,-10,-30,0,-30,-30])]
    return build(min(tries,key=lambda r:r.fun).x)
if __name__=='__main__':
    w,fg=fit(yaw=-22,z=23,y=104)
    poses=dict(under=thumb(w,fg,np.array([-14,172,20]),(.8,.3,.1),cap=True), up=thumb(w,fg,np.array([-26,214,0]),(.1,1,-.1)),
               over=thumb(w,fg,np.array([2,184,2]),(1,-.2,-.1)), press=pushing(w,fg,173.4))
    if len(sys.argv)>1:
        for k,p in poses.items(): show(w,p,os.path.join(sys.argv[1],k+'.png'),k=='under')
    joints=[f'finger{f}-{j}.{side}' for f in range(1,6) for j in range(1,4)]
    json.dump({'stim':{k:{'fingers':{n:[round(float(x),4) for x in q] for n,q in zip(joints,p)},'wrist':[round(float(x),5) for x in w[:3].ravel()]} for k,p in poses.items()}},
              open(os.path.join(ROOT,'assets/characters/stim_grips.json'),'w'),indent=1)
