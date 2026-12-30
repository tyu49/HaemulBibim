import bpy, math, sys, os
import numpy as np
from mathutils import Vector, Matrix, noise
SRC="C:/Users/USER/Documents/GitHub/HaemulBibim/Assets/_Base/BoardPlayer/Source~/"
HERE=os.path.dirname(os.path.abspath(__file__)); a=sys.argv[sys.argv.index('--')+1:]
which=a[0].split(','); S=float(a[1])
def lin(c): return tuple(x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4 for x in c)
def mat(m,c,rough=.5,sss=0):
    m.use_nodes=True; nt=m.node_tree; nt.nodes.clear()
    b=nt.nodes.new('ShaderNodeBsdfPrincipled'); o=nt.nodes.new('ShaderNodeOutputMaterial'); nt.links.new(b.outputs[0],o.inputs[0])
    l=lin(c); b.inputs['Base Color'].default_value=(*l,1); b.inputs['Roughness'].default_value=rough
    b.inputs['Emission Color'].default_value=(*l,1); b.inputs['Emission Strength'].default_value=.1
    return m
def light(sc,name,loc,tgt,size,power,col=(1,1,1)):
    d=bpy.data.lights.new(name,'AREA'); d.size=size; d.energy=power; d.color=col
    o=bpy.data.objects.new(name,d); sc.collection.objects.link(o); o.location=loc
    o.rotation_euler=(Vector(tgt)-Vector(loc)).to_track_quat('-Z','Y').to_euler()
def setup(sc,tgt,w,h,scale,camz):
    r=sc.render
    for e in ('BLENDER_EEVEE','BLENDER_EEVEE_NEXT'):
        try: r.engine=e; break
        except TypeError: pass
    r.film_transparent=True; r.resolution_x=int(w*S); r.resolution_y=int(h*S); r.resolution_percentage=100
    r.image_settings.file_format='PNG'; r.image_settings.color_mode='RGBA'
    sc.view_settings.view_transform='Standard'; sc.view_settings.look='None'
    sc.eevee.taa_render_samples=64 if S==1 else 16
    try: sc.eevee.use_shadow_jitter_viewport=True
    except Exception: pass
    wd=bpy.data.worlds.new('W'); sc.world=wd; wd.use_nodes=True
    bg=next(n for n in wd.node_tree.nodes if n.type=='BACKGROUND'); bg.inputs[0].default_value=(.85,.9,1,1); bg.inputs[1].default_value=.55
    t=Vector(tgt)
    light(sc,'key',t+Vector((-1.5,-2.6,1.9)),t,1.5,60,(1,.96,.9)); light(sc,'fill',t+Vector((2.4,-2.2,.3)),t,2.2,17,(.9,.95,1))
    light(sc,'rimL',t+Vector((-1.6,1.8,1.3)),t,1,40); light(sc,'rimR',t+Vector((1.7,1.7,1.2)),t,1,42,(1,.95,.88))
    cd=bpy.data.cameras.new('C'); cam=bpy.data.objects.new('C',cd); sc.collection.objects.link(cam); sc.camera=cam
    cd.sensor_fit='VERTICAL'; cd.lens=85; cd.sensor_height=24
    dist=scale/(2*math.tan(cd.angle_y/2)); cam.location=t+Vector((0,-dist,camz)); cam.rotation_euler=(t-cam.location).to_track_quat('-Z','Y').to_euler()
def dil(al,r):
    H,W=al.shape; p=np.pad(al,r); out=np.zeros_like(al)
    for dy in range(-r,r+1):
        for dx in range(-r,r+1):
            k=math.hypot(dx,dy)
            if k<=r+.5: np.maximum(out,p[r+dy:r+dy+H,r+dx:r+dx+W],out=out)
    return out
def finish(sc,name,px):
    raw=HERE+'/raw_'+name; sc.render.filepath=raw; bpy.ops.render.render(write_still=True)
    im=bpy.data.images.load(raw,check_existing=False); W,H=im.size; p=np.empty(W*H*4,np.float32); im.pixels.foreach_get(p); p=p.reshape(H,W,4)
    al=p[...,3]; ys,xs=np.where(al>.02); print('BOUNDS',name,xs.min()/W,xs.max()/W,ys.min()/H,ys.max()/H)
    r=max(1,round(px*S)); o=al
    while r>0: q=min(r,5); o=dil(o,q); r-=q
    o=np.maximum(o,al)
    rgb=(p[...,:3]*al[...,None]+(1-al[...,None])*o[...,None])/np.maximum(o,1e-4)[...,None]
    out=np.dstack([np.clip(np.where(o[...,None]>0,rgb,1),0,1),o]).astype(np.float32)
    n=bpy.data.images.new('o',W,H,alpha=True); n.alpha_mode='STRAIGHT'; n.pixels.foreach_set(out.ravel()); n.filepath_raw=(HERE+'/out/' if S==1 else HERE+'/prev_')+name; n.file_format='PNG'; n.save()
def tube(bm_pts,radii,flat=.8,seg=20):
    vs=[];fs=[];n=len(bm_pts)
    for i,p in enumerate(bm_pts):
        t=(bm_pts[min(i+1,n-1)]-bm_pts[max(i-1,0)]).normalized(); x=t.cross(Vector((0,1,0))).normalized(); y=x.cross(t)
        for j in range(seg):
            k=j*math.tau/seg; vs.append(p+(x*math.cos(k)+y*math.sin(k)*flat)*radii[i])
    for i in range(n-1):
        for j in range(seg):
            q=(j+1)%seg; fs.append((i*seg+j,i*seg+q,(i+1)*seg+q,(i+1)*seg+j))
    fs+= [tuple(range(seg))[::-1],tuple((n-1)*seg+j for j in range(seg))]
    return vs,fs
def merged(parts,name,m,vox=.005,sm=3):
    V=[];F=[]
    for vs,fs in parts:
        b=len(V); V+=vs; F+=[tuple(b+i for i in f) for f in fs]
    me=bpy.data.meshes.new(name); me.from_pydata([tuple(v) for v in V],[],F); me.materials.append(m)
    o=bpy.data.objects.new(name,me); bpy.context.scene.collection.objects.link(o)
    r=o.modifiers.new('r','REMESH'); r.mode='VOXEL'; r.voxel_size=vox; r.use_smooth_shade=True
    s=o.modifiers.new('s','SMOOTH'); s.iterations=sm; s.factor=.5
    return o
def surf(x,z,off):  # 머리 타원체 앞면
    q=max(.02,1-(x/.2205)**2-((z-.91)/.216)**2); return -.0126-.192*math.sqrt(q)-off
def strand(x0,z0,x1,z1,r0,wave,y1,ph=0):
    P=[];R=[]; N=26
    for i in range(N):
        t=i/(N-1); x=x0+(x1-x0)*t+wave*math.sin(t*math.pi*2+ph)*t; z=z0+(z1-z0)*t
        yh=surf(x,max(z,.75),0) if z>.75 else surf(x,.75,0)
        y=yh*(1-t)+y1*t; 
        prof=(.62+.6*math.sin(min(1,t*1.4)*math.pi*.75))*(1-max(0,(t-.55)/.45)**2)**.5*min(1,(1-(1-min(1,t/.12))**2)**.5+.05)
        P.append(Vector((x,y,z))); R.append(max(.004,r0*prof))
    return tube(P,R)
def beard(m):
    A=[]
    A.append(strand(0,.790,.012,.43,.062,.02,-.225))
    for s in (1,-1):
        A.append(strand(s*.066,.792,s*.066,.49,.050,s*.018,-.200,.5))
        A.append(strand(s*.118,.785,s*.112,.565,.043,s*.016,-.170,.9))
    return merged(A,'Beard',m)
def P(**k): return {n:(v if isinstance(v,tuple) else (v,)) for n,v in k.items()}
POSE={
 'Think':P(heading=20,h=(0,0,-.012),hr=(0,0,3),cr=(2,4,-3),nr=(3,6,-11),ar=(-.095,.245,.045),er=(.45,.05,-1),al=(.075,.07,-.18),el=(1,-.35,-.1),fl=(.11,.03,.055),fr=(.1,0,.055),tl=(0,20,0)),
 'Talk':P(heading=16,h=(0,0,-.012),hr=(0,0,-2),cr=(0,6,2),nr=(0,6,5),al=(.285,.12,.06),el=(.2,-.2,-1),ar=(.07,.09,-.175),er=(1,-.35,-.1),fl=(.11,.02,.055),fr=(.1,0,.055),tl=(0,20,0)),
 'Cheer':P(heading=8,h=(0,0,.0),hr=(-3,0,0),cr=(-4,0,0),nr=(-5,3,5),al=(.225,.03,.235),ar=(.225,.03,.235),el=(1,0,-.4),er=(1,0,-.4),fl=(.12,0,.055),fr=(.12,0,.055),tl=(0,22,0),tr=(0,22,0)),
}
txt=open(SRC+'build_dances.py',encoding='utf8').read(); txt=txt[:txt.index('def bake(')]
ns={}; exec(compile(txt,'dances','exec'),ns)
for name in which:
    if name=='Question':
        bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene
        m=mat(bpy.data.materials.new('Q'),(1,.231,.231),.35)
        pts=[]; c=Vector((0,0,.80)); R=.235
        for i in range(40):
            t=math.radians(200-250*i/39); pts.append(c+Vector((R*math.cos(t),0,R*math.sin(t))))
        # 고리 끝에서 줄기로 부드럽게
        p0=pts[-1]; d=(pts[-1]-pts[-2]).normalized(); p3=Vector((0,0,.36)); p1=p0+d*.13; p2=p3+Vector((0,0,.15))
        for i in range(1,21):
            t=i/20; pts.append(p0*(1-t)**3+p1*3*t*(1-t)**2+p2*3*t*t*(1-t)+p3*t**3)
        n=len(pts); rr=[.098]*n
        def ball(c,r):
            V=[];F=[];A,B=16,24
            for i in range(A+1):
                for j in range(B):
                    u=math.pi*(i*.98+.01*A)/A; v=j*math.tau/B; V.append(Vector(c)+Vector((math.sin(u)*math.cos(v),math.sin(u)*math.sin(v),math.cos(u)))*r)
            for i in range(A):
                for j in range(B): F.append((i*B+j,i*B+(j+1)%B,(i+1)*B+(j+1)%B,(i+1)*B+j))
            F+= [tuple(range(B))[::-1],tuple(A*B+j for j in range(B))]
            return V,F
        o=merged([tube(pts,rr,1,28),ball(pts[0],.099),ball(pts[-1],.099),ball((0,0,.105),.115)],'Q',m,.012,4)
        o.matrix_world=Matrix.Translation((0,0,.57))@Matrix.Rotation(math.radians(10),4,'Y')@Matrix.Rotation(math.radians(18),4,'Z')@Matrix.Translation((0,0,-.57))
        setup(sc,(0,0,.57),512,640,1.36,.25); finish(sc,'Question.png',12); continue
    bpy.ops.wm.open_mainfile(filepath=SRC+'BoardPlayer.blend'); sc=bpy.context.scene
    for o in list(bpy.data.objects):
        if o.name not in('Player','Rig'): bpy.data.objects.remove(o)
    rig=bpy.data.objects['Rig']; pl=bpy.data.objects['Player']
    if rig.animation_data: rig.animation_data_clear()
    mat(pl.data.materials[0],(1,.38039,.32941)); mat(pl.data.materials[1],(.16078,.16863,.23922),.3)
    ev=[pl.data.vertices[i].co for p in pl.data.polygons if p.material_index==1 for i in p.vertices]
    print('EYES',[(round(min(v[k] for v in ev),3),round(max(v[k] for v in ev),3)) for k in range(3)])
    q={c:(v if isinstance(v,tuple) else (v,)) for c,v in ns['D'].items()}; q.update(POSE[name])
    ss=pl.modifiers.new('ss','SUBSURF'); ss.levels=ss.render_levels=2
    rig.data.pose_position='POSE'
    for bn,mx in ns['solve'](rig,q).items():
        pb=rig.pose.bones[bn]; pb.rotation_mode='QUATERNION'; pb.rotation_quaternion=mx.to_quaternion(); pb.location=mx.translation
    bpy.context.view_layer.update()
    for bn in('Hand.R','Hand.L','Forearm.R','Forearm.L','Head'): print(bn,[round(x,3) for x in rig.pose.bones[bn].head],[round(x,3) for x in rig.pose.bones[bn].tail])
    b=beard(mat(bpy.data.materials.new('B'),(.96,.93,.88),.6))
    pb=rig.pose.bones['Head']; b.matrix_world=rig.matrix_world@pb.matrix@rig.data.bones['Head'].matrix_local.inverted()
    setup(sc,{'Think':(0,0,.565),'Talk':(.075,0,.565),'Cheer':(0,0,.575)}[name],1200,1500,1.32,.16); finish(sc,'Steve_%s.png'%name,10)
