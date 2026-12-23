"""Oyunun adını yıpranmış 3D metal harflerle çizer. Ad değişince yeniden çalıştır.
Kullanım: blender -b --factory-startup --python logo.py -- <png> <yazı> <ttf>"""
import sys, os
argv = sys.argv[sys.argv.index("--")+1:]; PNG, TEXT, TTF = argv[:3]; sys.argv = sys.argv[:sys.argv.index("--")+1]+["-", "-", "crown"]
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "icons.py"), encoding="utf-8").read())
for l in bpy.context.view_layer.layer_collection.children: l.exclude = True
FACE = mat("Harf", [(150, 146, 134), (92, 87, 78)], .8, .4, 2.2, .16, .35, 26, .7, .8); SIDE = mat("HarfYan", [(92, 38, 26), (58, 30, 22)], .5, .6, 4, wear=.5)
c = bpy.data.curves.new("Ad", "FONT"); c.body = TEXT; c.font = bpy.data.fonts.load(TTF); c.extrude = .11; c.bevel_depth = .022; c.bevel_resolution = 3; c.space_character = 1.06; c.align_x = "CENTER"; c.align_y = "CENTER"
o = bpy.data.objects.new("Ad", c); scene.collection.objects.link(o); o.rotation_euler = (pi/2, 0, 0); c.materials.append(FACE)
bpy.context.view_layer.update(); W_, H_ = o.dimensions.x, o.dimensions.y
dg = bpy.context.evaluated_depsgraph_get(); me = bpy.data.meshes.new_from_object(o.evaluated_get(dg)); q = bpy.data.objects.new("Harfler", me); q.matrix_world = o.matrix_world; scene.collection.objects.link(q); bpy.data.objects.remove(o); me.materials.append(SIDE)
for p in me.polygons: p.material_index = 1 if abs(p.normal.z) < .3 else 0
cd.type = "PERSP"; cd.lens = 85; cam.location = (0, -W_*2.75, -H_*1.1); cam.rotation_euler = (-cam.location).to_track_quat("-Z", "Y").to_euler()
def area(at, e, col_, size): l = bpy.data.lights.new("a", "AREA"); l.energy = e; l.color = col_; l.size = size; k = bpy.data.objects.new("a", l); k.location = at; k.rotation_euler = (-Vector(at)).to_track_quat("-Z", "Y").to_euler(); scene.collection.objects.link(k)
area((-W_*.5, -3, 4), 500, (1, .82, .6), 3); area((W_*.6, -2.5, -1.5), 260, (1, .36, .14), 2); area((0, -5, .5), 160, (.7, .82, 1), 6)
scene.render.resolution_x = 2048; scene.render.resolution_y = int(2048*(H_/W_)*1.35); scene.cycles.samples = 96; scene.view_settings.exposure = -.45; scene.render.filepath = os.path.abspath(PNG); bpy.ops.render.render(write_still=True)
