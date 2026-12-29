# 감옥 철창. blender --background --python build_cage.py -- <Cage.fbx>
import bpy, math, sys
bpy.ops.wm.read_factory_settings(use_empty=True)
def mat(name, color):
    m = bpy.data.materials.new(name); m.diffuse_color = (*color, 1); return m
iron, dark = mat("Cage_Iron", (0.62, 0.68, 0.8)), mat("Cage_Dark", (0.13, 0.15, 0.25))
R, H, BARS = 0.62, 1.75, 10
def cyl(r, h, z, m, verts=10, x=0, y=0, r2=None):
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r, radius2=r if r2 is None else r2, depth=h, location=(x, y, z + h / 2))
    bpy.context.object.data.materials.append(m)
def ring(z, tube, m, r=R):
    bpy.ops.mesh.primitive_torus_add(major_segments=BARS * 2, minor_segments=6, major_radius=r, minor_radius=tube, location=(0, 0, z))
    bpy.context.object.data.materials.append(m)
for i in range(BARS):
    a = math.tau * (i + 0.5) / BARS
    cyl(0.038, H, 0.02, iron, 6, R * math.cos(a), R * math.sin(a))
ring(0.06, 0.075, dark); ring(H * 0.5, 0.04, dark); ring(H, 0.08, dark)
cyl(R + 0.05, 0.3, H, dark, BARS * 2, r2=0.16)
ring(H + 0.42, 0.045, iron, 0.13); bpy.context.object.rotation_euler = (math.pi / 2, 0, 0)
bpy.ops.object.select_all(action="SELECT"); bpy.context.view_layer.objects.active = bpy.context.selected_objects[0]
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True); bpy.ops.object.join()
bpy.context.object.name = "Cage"
bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
bpy.ops.export_scene.fbx(filepath=sys.argv[-1], use_selection=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE")
