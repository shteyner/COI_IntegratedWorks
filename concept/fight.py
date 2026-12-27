# blender -b -P fight.py -- ../unity/MillExport/mill.bin 0.015; copper: mill_copper.bin 0.015 mill.bin. The last line must say: places 0
# faces that look the same way, overlap, and lie less than LIM apart: the graphics card cannot tell which one is in front
import struct,sys,collections,math
import numpy as np
A=sys.argv[sys.argv.index('--')+1:]; f=open(A[0],'rb').read(); p=0
from mathutils import Vector
from mathutils.bvhtree import BVHTree
def i():
    global p; v=struct.unpack_from('<i',f,p)[0]; p+=4; return v
def text():
    global p; n=i(); s=f[p:p+n].decode(); p+=n; return s
def mesh():
    global p; out=[]
    for _ in range(i()):
        k=text(); n=i(); v=np.frombuffer(f,'<f4',n*8,p).reshape(n,8); p+=n*32; m=i(); x=np.frombuffer(f,'<i4',m,p).reshape(-1,3); p+=m*4
        out.append((k,v[:,:3].astype(float),x))
    return out
groups={}
def load(skip=()):
  for _ in range(i()):
    g=text(); m=mesh()
    if g not in skip: groups[g]=m
    for _ in range(i()):
        text(); n=i(); globals().__setitem__('p',p+n*(12+3*64)); mesh()
load()
if len(A)>2:
    f=open(A[2],'rb').read(); p=0; load(('base','stock','opt_storage'))
LIM=float(A[1])
T=[];N=[];K=[]
for g,ms in groups.items():
    for k,v,x in ms: T.append(v[x]); K+= [(g,k)]*len(x)
T=np.concatenate(T); n=np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0]); a=np.linalg.norm(n,axis=1)/2; ok=a>0.02; T=T[ok];K=[k for k,o in zip(K,ok) if o]; n=n[ok]/(2*a[ok])[:,None]; a=a[ok]
d=(T[:,0]*n).sum(1)
b=collections.defaultdict(list)
for j,(q,e) in enumerate(zip(np.round(n,2),d)): b[tuple(q+0.0)].append(j)
def clip(P,Q):                                   # area common to two convex polygons
    out=P
    for s in range(len(Q)):
        A,B=Q[s],Q[(s+1)%len(Q)]; r=[]
        for t in range(len(out)):
            C,D=out[t],out[(t+1)%len(out)]
            c=(B[0]-A[0])*(C[1]-A[1])-(B[1]-A[1])*(C[0]-A[0]); e=(B[0]-A[0])*(D[1]-A[1])-(B[1]-A[1])*(D[0]-A[0])
            if c>=0: r.append(C)
            if (c>=0)!=(e>=0): w=c/(c-e); r.append(C+(D-C)*w)
        out=r
        if len(out)<3: return 0
    out=np.array(out); return abs(np.dot(out[:,0],np.roll(out[:,1],-1))-np.dot(out[:,1],np.roll(out[:,0],-1)))/2
def ccw(P): return P if (P[1,0]-P[0,0])*(P[2,1]-P[0,1])-(P[1,1]-P[0,1])*(P[2,0]-P[0,0])>0 else P[::-1]
SETS=[{'filter','yard_sulfur','arc','opt_power','opt_crush','opt_heat','opt_electrode','opt_cool','opt_server','control','opt_storage','opt_acid'},{'bypass','blast','stock','yard_acid'}]
trees=[]
for gone in SETS:
    V=np.concatenate([v[x].reshape(-1,3) for g,ms in groups.items() if g not in gone for k,v,x in ms]); trees.append((gone,BVHTree.FromPolygons([tuple(q) for q in V],[(3*t,3*t+1,3*t+2) for t in range(len(V)//3)])))
RAYS=[Vector((math.sin(h)*math.cos(e),math.sin(e),math.cos(h)*math.cos(e))).normalized() for e in (0.2,0.6,1.1) for h in [k*math.pi/6 for k in range(12)]]
def seen(at,m,gs):
    m=Vector(m)
    for gone,tree in trees:
        if gs&gone: continue
        if any(r.dot(m)>0.1 and tree.ray_cast(Vector(at)+m*0.05,r)[0] is None for r in RAYS): return True
    return False
found=collections.defaultdict(lambda:[0,0,None,9])
alt={('stock','opt_storage'),('blast','arc'),('bypass','filter'),('control','opt_server'),('yard_acid','opt_acid')}
for q,js in b.items():
    js=np.array(js); m=np.array(q)/np.linalg.norm(q); u=np.cross(m,[0,1,0] if abs(m[1])<0.9 else [1,0,0]); u/=np.linalg.norm(u); w=np.cross(m,u)
    P=np.stack([T[js]@u,T[js]@w],2); lo=P.min(1); hi=P.max(1); D=T[js].mean(1)@m
    o=np.argsort(D); 
    for s in range(len(o)):
        A=o[s]
        e=s+1
        while e<len(o) and D[o[e]]-D[A]<LIM: e+=1
        C=o[s+1:e]
        if not len(C): continue
        C=C[(lo[C,0]<hi[A,0]-.02)&(hi[C,0]>lo[A,0]+.02)&(lo[C,1]<hi[A,1]-.02)&(hi[C,1]>lo[A,1]+.02)]
        for c in C:
            ka,kc=K[js[A]],K[js[c]]
            if ka[1]==kc[1] or (ka[0],kc[0]) in alt or (kc[0],ka[0]) in alt: continue      # the same material: nothing to be seen
            x=clip(ccw(P[A]),ccw(P[c]))
            if x<0.05: continue
            small=js[A] if a[js[A]]<a[js[c]] else js[c]
            if not any(seen(np.array(w0)@T[small]+m*LIM,m,{ka[0],kc[0]}) for w0 in ((1/3,1/3,1/3),(.8,.1,.1),(.1,.8,.1),(.1,.1,.8))): continue
            r=found[(tuple(sorted((ka,kc))),tuple(np.round(m).astype(int)),round(D[A],1))]; r[0]+=x; r[1]+=1; r[3]=min(r[3],D[c]-D[A])
            if r[2] is None: z=T[js[A]].mean(0); r[2]='%.1f %.1f %.1f'%(z[0]+116,z[2]+38,z[1])
for (k,m,_),r in sorted(found.items(),key=lambda x:-x[1][0])[:60]: print("F %7.1f m2 %4d gap %.3f  %-22s %-22s x%+d z%+d y%+d  at %s"%(r[0],r[1],r[3],"/".join(k[0]),"/".join(k[1]),*m,r[2]))
print("F places",len(found),"triangles",len(T))
