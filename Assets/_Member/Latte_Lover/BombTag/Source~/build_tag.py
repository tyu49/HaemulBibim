"""From the repository root run Blender -b Assets/_Base/BoardPlayer/Source~/BoardPlayer.blend -P this_file.
Use the existing rig's IK helper and export only the two new actions."""
import bpy, sys, runpy
from pathlib import Path
source = Path(bpy.data.filepath).parent
ik = runpy.run_path(str(source / "build_dances.py"))
P, mir, bake = [ik[k] for k in ("P", "mir", "bake")]
ik["LAG"].update(nr=.6, al=0, ar=0)
rig = bpy.data.objects["Rig"]
bpy.context.scene.render.fps = 30
# Left foot touches, loads, pushes and lifts. Right arm leads on that stride.
half = [
 (0,P(h=(.006,0,-.028),hr=(0,8,1),cr=(14,-22,-4),nr=(-9,12,3),
      fl=(.084,.133,.067),fr=(.082,-.198,.159),tl=(-9,4,0),tr=(63,4,0),
      al=(.071,-.186,-.218),ar=(.047,.232,-.018),el=(.5,-1,-.3),er=(.45,-.4,-1))),
 (2,P(h=(.018,0,-.071),hr=(0,1,4),cr=(16,-6,-7),nr=(-9,5,1),
      fl=(.085,.001,.054),fr=(.081,-.182,.211),tl=(0,5,0),tr=(73,4,0),
      al=(.074,-.05,-.223),ar=(.067,.158,-.138),el=(.4,-1,-.45),er=(.5,-1,-.6))),
 (4,P(h=(.011,0,-.022),hr=(0,-6,2),cr=(13,14,-2),nr=(-10,-7,-1),
      fl=(.087,-.132,.086),fr=(.093,-.006,.188),tl=(26,6,0),tr=(48,5,0),
      al=(.072,.172,-.106),ar=(.079,-.115,-.211),el=(.4,-1,-.7),er=(.5,-1,-.2))),
 (6,P(h=(0,0,.012),hr=(0,-11,-2),cr=(12,28,6),nr=(-9,-14,-3),
      fl=(.092,-.223,.154),fr=(.095,.148,.148),tl=(53,5,0),tr=(5,4,0),
      al=(.028,.237,.02),ar=(.084,-.215,-.205),el=(.35,-.4,-1),er=(.6,-1,-.32)))]
run = half + [(t+8,mir(q)) for t,q in half]
# Broad arc at head height. Brief impact hold, then an overshoot and staggered return.
def slap_pose(h,y,c,r,l,e,s=(0,0,0)):
    return P(h=h,hr=(0,y,0),cr=c,nr=(-3,-(y+c[1])*.78,-c[2]*.6),
             fr=(.128,-.096,.055),fl=(.129,.096,.055),tr=(0,25,0),tl=(0,6,0),
             ar=r,al=l,er=e,el=(.65,-.8,-.5),sr=s)
rest=slap_pose((0,0,-.028),0,(3,0,0),(.071,.062,-.28),(.071,.062,-.28),(.55,-.8,-.45))
load=slap_pose((-.058,-.042,-.075),-18,(5,-25,-11),(.30,.012,.101),(.015,.207,-.097),(.8,-.6,-.7))
hit=slap_pose((.042,.09,-.041),21,(14,22,6),(-.045,.205,.248),(.13,-.14,-.197),(.8,-.4,-1),(.027,.052,.046))
slap=[(0,rest),(3,slap_pose((-.025,-.012,-.051),-10,(4,-12,-6),(.226,.064,-.123),(.047,.17,-.195),(.75,-.8,-.55))),
      (6,load),(7,load),
      (9,slap_pose((.008,.032,-.06),7,(9,-6,1),(.238,.142,.168),(.075,.057,-.222),(.9,-.45,-1),(.02,.02,.01))),
      (10,hit),(11,hit),
      (13,slap_pose((.058,.082,-.069),26,(17,33,11),(-.248,.194,.127),(.128,-.209,-.19),(.6,.2,-1))),
      (16,slap_pose((.035,.045,-.05),18,(13,19,6),(-.114,.211,-.086),(.11,-.095,-.239),(.7,.3,-1))),
      (21,rest)]
acts=[]
for name,n,keys in [('Run',16,run),('Slap',23,slap)]:
    a=bake(rig,name,n,keys)
    z=ik['ground_report']([a])[name][:-1]
    lift=[-v if name=='Slap' or t%8<=3 else max(0,-v) for t,v in enumerate(z)]
    bpy.data.actions.remove(a)
    def foot_shift(q,t):
        for leg in ('fl','fr'):
            ik['add'](q,leg,(0,0,lift[t]))
        return q
    a=bake(rig,name,n,keys,mod=foot_shift,lift=lift)
    print(name,'foot mm:',[round(x*1000) for x in ik['ground_report']([a])[name]])
    acts.append(a)
ik['export'](str(Path(__file__).resolve().parents[1]/'BoardPlayer_Tag.fbx'),acts)



