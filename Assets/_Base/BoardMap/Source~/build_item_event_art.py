"""아이템을 얻는 ? 카드 그림 3장(보물찾기, 뽑기 기계, 잘못 온 택배)을 렌더링한다.

실행: blender -b --python build_item_event_art.py -- [그림 폴더] [Treasure,Capsule,Parcel]
"""
import bpy, math, os, sys, random
from mathutils import Vector, Matrix
HERE = os.path.dirname(os.path.abspath(__file__))
PLAYER = os.path.join(HERE, '..', '..', 'BoardPlayer', 'Source~')
a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
OUT = a[0] if a else os.path.join(HERE, '..', 'EventArt')
WHICH = a[1].split(',') if len(a) > 1 else ['Treasure', 'Capsule', 'Parcel']

lin = lambda c: tuple(x / 12.92 if x <= .04045 else ((x + .055) / 1.055) ** 2.4 for x in c)
hexc = lambda h: tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))


def mat(h, rough=.45, glow=.12, alpha=1, m=None):
    m = m or bpy.data.materials.new(h); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
    b = nt.nodes.new('ShaderNodeBsdfPrincipled'); o = nt.nodes.new('ShaderNodeOutputMaterial'); nt.links.new(b.outputs[0], o.inputs[0])
    c = (*lin(hexc(h)), 1); b.inputs['Base Color'].default_value = c; b.inputs['Roughness'].default_value = rough
    b.inputs['Emission Color'].default_value = c; b.inputs['Emission Strength'].default_value = glow
    if alpha < 1: b.inputs['Alpha'].default_value = alpha; m.surface_render_method = 'BLENDED'
    return m


def done(m, bevel=0, loc=None, rot=None):
    o = bpy.context.object; o.data.materials.append(m)
    if bevel: b = o.modifiers.new('b', 'BEVEL'); b.width = bevel; b.segments = 3
    return o


def box(p, s, m, bevel=.015, r=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1, location=p, rotation=[math.radians(x) for x in r]); o = bpy.context.object; o.scale = s
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True); return done(m, bevel)


def cyl(p, r, h, m, rot=(0, 0, 0), n=28, bevel=.01):
    bpy.ops.mesh.primitive_cylinder_add(radius=r, depth=h, vertices=n, location=p, rotation=[math.radians(x) for x in rot]); return done(m, bevel)


def ball(p, r, m, sub=2, smooth=False, s=(1, 1, 1)):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=sub, radius=r, location=p); o = bpy.context.object; o.scale = s
    if smooth: bpy.ops.object.shade_smooth()
    return done(m)


def star(p, r, m):
    v = []
    for i in range(8):
        k = r if i % 2 == 0 else r * .2; t = i * math.pi / 4; v.append((k * math.sin(t), 0, k * math.cos(t)))
    v += [(0, -r * .16, 0), (0, r * .16, 0)]
    f = [(i, (i + 1) % 8, 8) for i in range(8)] + [((i + 1) % 8, i, 9) for i in range(8)]
    me = bpy.data.meshes.new('star'); me.from_pydata(v, [], f); me.materials.append(m)
    o = bpy.data.objects.new('star', me); bpy.context.scene.collection.objects.link(o); o.location = p


def scenery():
    random.seed(4)
    box((0, 3, -.05), (14, 12, .1), mat('A6E22E', .8), 0)
    hill, bush, leaf, lime, trunk = mat('1FA37A', .8), mat('2BD18E', .7), mat('22C383', .7), mat('9BDB1E', .7), mat('9A5230', .8)
    for x, y, r in ((-2.6, 5, 1.45), (-.9, 5.6, 1.3), (.9, 5.2, 1.6), (2.9, 5.4, 1.5)): ball((x, y, 0), r, hill, 2, s=(1.25, .8, .85))
    for x, y, r in ((-1.22, 1.2, .27), (-.82, 1.3, .27), (1.02, 1.5, .25), (1.36, 1.3, .29)): ball((x, y, .08), r, bush, 2)
    for x, l in ((-1.62, leaf), (1.66, lime)):
        cyl((x, 1.6, .7), .09, 1.8, trunk)
        ball((x, 1.6, 1.62), .45, l, 2); ball((x + (-.3 if x > 0 else .32), 1.4, 1.42), .26, bush if x < 0 else leaf, 2)


def player(color, pose, x, turn):
    src = open(os.path.join(PLAYER, 'build_dances.py'), encoding='utf8').read(); ns = {}
    exec(compile(src[:src.index('def bake(')], 'dances', 'exec'), ns)
    rig = bpy.data.objects['Rig']; pl = bpy.data.objects['Player']
    if rig.animation_data: rig.animation_data_clear()
    mat(color, .45, .1, m=pl.data.materials[0]); mat('16181F', .3, 0, m=pl.data.materials[1])
    q = {c: (v if isinstance(v, tuple) else (v,)) for c, v in ns['D'].items()}; q.update(pose)
    s = pl.modifiers.new('ss', 'SUBSURF'); s.levels = s.render_levels = 1
    rig.data.pose_position = 'POSE'
    for bn, mx in ns['solve'](rig, q).items():
        pb = rig.pose.bones[bn]; pb.rotation_mode = 'QUATERNION'; pb.rotation_quaternion = mx.to_quaternion(); pb.location = mx.translation
    top = pl if pl.parent is None else rig
    for o in {rig, top}:
        if o.parent is None: o.matrix_world = Matrix.Translation((x, 0, 0)) @ Matrix.Rotation(math.radians(turn), 4, 'Z') @ o.matrix_world


def treasure():
    wood, gold, coin, dark = mat('B5622F'), mat('FFC22E', .3), mat('FFE24A', .3), mat('6B3417')
    dirt = mat('8A5A33', .9)
    ball((.42, -.02, .0), .46, dirt, 2, s=(1.15, .7, .16))
    box((.42, 0, .2), (.62, .4, .3), wood, .03); box((.42, -.01, .33), (.65, .43, .05), gold)
    for dx in (-.23, .23): box((.42 + dx, -.005, .19), (.06, .43, .3), gold)
    box((.42, -.22, .29), (.11, .04, .13), gold)
    lid = box((.42, .3, .5), (.62, .12, .4), wood, .05, (-18, 0, 0))
    for dx in (-.23, .23): box((.42 + dx, .285, .5), (.06, .14, .42), gold, .02, (-18, 0, 0))
    ball((.42, .02, .34), .24, coin, 2, s=(1.1, .7, .5))
    # 상자에서 튀어나온 물건: 황금 주사위와 선물
    d = box((.3, -.05, .74), (.21, .21, .21), gold, .035, (18, 14, 28)); pips(d, dark, .105)
    gift((.62, 0, .72), .17, mat('F0465C'), mat('FFF2D0'), (10, -14, -24))
    for p, r in (((.03, -.1, .92), .09), ((.86, -.1, .93), .1), ((.47, -.1, 1.05), .07)): star(p, r, mat('FFE766', .4, .8))


def pips(d, m, h):
    k = h * .5; P = {'z': [(-k, -k), (k, k), (0, 0), (k, -k), (-k, k)], 'y': [(-k, -k), (k, k), (-k, k), (k, -k), (-k, 0), (k, 0)], 'x': [(0, 0)]}
    for ax, ps in P.items():
        for u, v in ps:
            p = {'z': (u, v, h), 'y': (u, -h, v), 'x': (h, u, v)}[ax]
            o = ball((0, 0, 0), .021, m, 2, True); o.matrix_world = d.matrix_world @ Matrix.Translation(p)


def gift(p, s, m, ribbon, r):
    b = box(p, (s, s, s), m, .015, r)
    for sz in ((s * 1.04, s * .22, s * 1.04), (s * .22, s * 1.04, s * 1.04)):
        o = box((0, 0, 0), sz, ribbon, .005); o.matrix_world = b.matrix_world.copy()
    for k in (-1, 1):
        o = ball((0, 0, 0), s * .24, ribbon, 2, True); o.matrix_world = b.matrix_world @ Matrix.Translation((k * s * .2, 0, s * .62)) @ Matrix.Diagonal((1, .6, .7, 1))


def capsule():
    red, cream, dark, gold = mat('F0465C'), mat('FFF2D0'), mat('2B3050'), mat('FFC22E', .3)
    box((.48, .1, .27), (.56, .46, .54), red, .05); box((.48, .1, .56), (.62, .52, .07), cream, .02)
    cols = ['FFD23E', '4FA8FF', 'FF7BAC', '54D86A', 'B07CFF', 'FF8F3A']
    random.seed(11); placed = []
    for _ in range(4000):
        p = Vector((random.uniform(-.2, .2), random.uniform(-.2, .2), random.uniform(-.2, .06)))
        if p.length < .205 and all((p - k).length > .118 for k in placed): placed.append(p)
        if len(placed) > 30: break
    for i, p in enumerate(placed):
        q = p + Vector((.48, .1, .86)); r = .06; m = mat(cols[i % 6]); ball(q, r, m, 3, True)
    ball((.48, .1, .86), .29, mat('DDF4FF', .05, .03, .16), 4, True)
    cyl((.48, .1, 1.16), .15, .06, red); ball((.48, .1, 1.21), .05, gold, 3, True)
    cyl((.48, -.15, .4), .105, .05, cream, (90, 0, 0)); box((.48, -.19, .4), (.17, .04, .045), gold, .012, (0, 30, 0))
    box((.48, -.14, .16), (.24, .05, .16), dark, .02); ball((.48, -.18, .14), .07, mat('FFD23E'), 3, True)
    # 막 뽑은 캡슐
    ball((.06, -.32, .1), .1, mat('4FA8FF'), 3, True)
    cyl((.06, -.32, .1), .103, .02, cream, (12, 14, 0), 36, .004)
    for p, r in (((.1, -.2, 1.0), .08), ((.9, -.2, 1.05), .1), ((.9, -.2, .55), .06)): star(p, r, mat('FFE766', .4, .8))


def parcel():
    card, tape, white, ink = mat('D79A57', .8), mat('F3D9A4', .5), mat('FFF8EA', .8), mat('2B3050')
    box((.47, .06, .24), (.66, .5, .46), card, .015)
    box((.47, .06, .245), (.12, .508, .465), tape, .004)
    for x, r in ((.13, -52), (.81, 52)): box((x + (.0 if r > 0 else 0), .06, .54), (.27, .5, .018), card, .004, (0, -r, 0))
    box((.65, -.196, .25), (.2, .012, .14), white, .003)
    for z, w in ((.285, .14), (.25, .14), (.215, .09)): box((.65 - (.14 - w) / 2, -.204, z), (w, .006, .014), ink, 0)
    # 상자 안에서 솟는 아이템
    gift((.47, .03, .68), .24, mat('4FA8FF'), mat('FFD23E'), (8, 8, 24))
    box((.3, .16, .52), (.14, .14, .14), mat('F0465C'), .02, (20, 10, 10)); ball((.68, .1, .54), .08, mat('54D86A'), 3, True)
    for p, r in (((.13, -.1, .84), .08), ((.82, -.1, .92), .1), ((.5, -.1, 1.02), .07)): star(p, r, mat('FFE766', .4, .8))


def render(name):
    sc = bpy.context.scene; r = sc.render
    for e in ('BLENDER_EEVEE', 'BLENDER_EEVEE_NEXT'):
        try: r.engine = e; break
        except TypeError: pass
    r.resolution_x, r.resolution_y, r.resolution_percentage = 960, 540, 100; r.film_transparent = False
    r.image_settings.file_format = 'PNG'; r.image_settings.color_mode = 'RGB'
    sc.view_settings.view_transform = 'Standard'; sc.view_settings.look = 'None'; sc.eevee.taa_render_samples = 64
    w = bpy.data.worlds.new('W'); sc.world = w; w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND'); bg.inputs[0].default_value = (*lin(hexc('5C8F94')), 1); bg.inputs[1].default_value = .75
    for loc, tgt, size, power, col in (((-2, -3, 3.2), (0, 0, .4), 1.6, 190, (1, .96, .88)), ((2.6, -2.4, 1.6), (.3, 0, .5), 2.4, 40, (.88, .95, 1)), ((0, 2.2, 3.4), (0, 4, 0), 4, 260, (.95, 1, .95))):
        d = bpy.data.lights.new('L', 'AREA'); d.size = size; d.energy = power; d.color = col
        o = bpy.data.objects.new('L', d); sc.collection.objects.link(o); o.location = loc; o.rotation_euler = (Vector(tgt) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    cd = bpy.data.cameras.new('C'); cam = bpy.data.objects.new('C', cd); sc.collection.objects.link(cam); sc.camera = cam
    cd.lens = 50; cd.sensor_width = 36; t = Vector((0, 0, .6)); cam.location = t + Vector((0, -3.45, .32)); cam.rotation_euler = (t - cam.location).to_track_quat('-Z', 'Y').to_euler()
    r.filepath = os.path.join(OUT, f'Event_Special_{name}.png'); bpy.ops.render.render(write_still=True)


P = lambda **k: {n: (v if isinstance(v, tuple) else (v,)) for n, v in k.items()}
CARDS = {
    'Treasure': ('FF8A3D', P(nr=(8, -14, 6), cr=(3, 0, 0), al=(.2, .06, .22), ar=(.2, .06, .22), el=(1, 0, -.4), er=(1, 0, -.4), fl=(.12, 0, .055), fr=(.12, .04, .055)), treasure),
    'Capsule': ('54C8F0', P(nr=(4, -16, 0), al=(.13, .22, .02), el=(.6, -.2, -1), ar=(.17, .1, .2), er=(1, 0, -.4), fl=(.11, .03, .055), fr=(.11, 0, .055)), capsule),
    'Parcel': ('A56BF0', P(nr=(4, -14, -8), cr=(0, 0, 3), ar=(-.02, .15, .1), er=(.7, .1, -1), al=(.16, .12, -.14), el=(1, -.4, -.1), fl=(.11, .02, .055), fr=(.11, 0, .055)), parcel),
}
for name in WHICH:
    bpy.ops.wm.open_mainfile(filepath=os.path.join(PLAYER, 'BoardPlayer.blend'))
    for o in list(bpy.data.objects):
        if o.name not in ('Player', 'Rig'): bpy.data.objects.remove(o)
    color, pose, props = CARDS[name]; player(color, pose, -.45, 14); scenery(); props(); render(name)
