"""İsyan simgesindeki maskeli isyancı. Kullanım: blender -b --factory-startup --python rebel.py -- <çıkış.png>, sonra revoltpack.py"""
import bpy,sys,math,random,os
A=sys.argv[sys.argv.index("--")+1:]; OUT=A[0]; Q=512
bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene; sc.render.engine='CYCLES'; sc.cycles.samples=28; sc.cycles.use_denoising=True
sc.render.film_transparent=True; sc.render.resolution_x=sc.render.resolution_y=Q; sc.render.threads_mode='FIXED'; sc.render.threads=max(2,os.cpu_count()-3); sc.view_settings.view_transform='Standard'
w=bpy.data.worlds.new("w"); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.32,.4,.52,1); w.node_tree.nodes['Background'].inputs[1].default_value=.35
def mat(n,c,c2=None,rough=.6,scale=6,bump=.2,sss=0,metal=0,detail=8):
    m=bpy.data.materials.new(n); m.use_nodes=True; t=m.node_tree; b=t.nodes['Principled BSDF']; b.inputs['Roughness'].default_value=rough; b.inputs['Metallic'].default_value=metal
    x=t.nodes.new('ShaderNodeTexCoord'); no=t.nodes.new('ShaderNodeTexNoise'); no.inputs['Scale'].default_value=scale; no.inputs['Detail'].default_value=detail; t.links.new(x.outputs['Object'],no.inputs['Vector'])
    r=t.nodes.new('ShaderNodeValToRGB'); r.color_ramp.elements[0].position=.35; r.color_ramp.elements[1].position=.68; r.color_ramp.elements[0].color=(*c,1); r.color_ramp.elements[1].color=(*(c2 or c),1); t.links.new(no.outputs['Fac'],r.inputs['Fac'])
    # kıvrımlar koyulaşır
    ao=t.nodes.new('ShaderNodeAmbientOcclusion'); ao.inputs['Distance'].default_value=.12; mx=t.nodes.new('ShaderNodeMix'); mx.data_type='RGBA'; mx.blend_type='MULTIPLY'; mx.inputs[0].default_value=.75
    t.links.new(r.outputs['Color'],mx.inputs[6]); t.links.new(ao.outputs['Color'],mx.inputs[7]); t.links.new(mx.outputs[2],b.inputs['Base Color'])
    if sss: b.inputs['Subsurface Weight'].default_value=sss; b.inputs['Subsurface Radius'].default_value=(.08,.03,.015); b.inputs['Subsurface Scale'].default_value=.5
    n2=t.nodes.new('ShaderNodeTexNoise'); n2.inputs['Scale'].default_value=scale*6; n2.inputs['Detail'].default_value=6; t.links.new(x.outputs['Object'],n2.inputs['Vector'])
    bp=t.nodes.new('ShaderNodeBump'); bp.inputs['Strength'].default_value=bump; bp.inputs['Distance'].default_value=.02; t.links.new(n2.outputs['Fac'],bp.inputs['Height']); t.links.new(bp.outputs['Normal'],b.inputs['Normal']); return m
def lamp(at,e,c,s=1.):
    l=bpy.data.lights.new("l",'AREA'); l.energy=e; l.color=c; l.size=s; o=bpy.data.objects.new("l",l); sc.collection.objects.link(o); o.location=at; o.rotation_euler=(-o.location+__import__('mathutils').Vector((0,0,1))).to_track_quat('-Z','Y').to_euler(); return o
def cam(at,look,sz):
    c=bpy.data.cameras.new("c"); c.type='ORTHO'; c.ortho_scale=sz; o=bpy.data.objects.new("c",c); sc.collection.objects.link(o); V=__import__('mathutils').Vector; o.location=at; o.rotation_euler=(V(look)-V(at)).to_track_quat('-Z','Y').to_euler(); sc.camera=o
def last(m=None,smooth=True):
    o=bpy.context.object
    if m: o.data.materials.append(m)
    if smooth:
        for p in o.data.polygons: p.use_smooth=True
    return o
def cap(a,b,r1,r2):
    V=__import__('mathutils').Vector; a,b=V(a),V(b); d=b-a; bpy.ops.mesh.primitive_cone_add(vertices=24,radius1=r1,radius2=r2,depth=d.length,location=(a+b)/2,rotation=d.to_track_quat('Z','Y').to_euler()); o=[bpy.context.object]
    for p,r in ((a,r1),(b,r2)): bpy.ops.mesh.primitive_uv_sphere_add(segments=24,ring_count=16,radius=r,location=p); o.append(bpy.context.object)
    return o
def ell(at,s,rot=(0,0,0)): bpy.ops.mesh.primitive_uv_sphere_add(segments=32,ring_count=20,radius=1,location=at,rotation=rot); o=bpy.context.object; o.scale=s; return [o]
def fuse(os_,m,vox=.016,sm=6):
    bpy.ops.object.select_all(action='DESELECT')
    for o in os_: o.select_set(True)
    bpy.context.view_layer.objects.active=os_[0]; bpy.ops.object.join(); o=bpy.context.object; bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    r=o.modifiers.new("r",'REMESH'); r.mode='VOXEL'; r.voxel_size=vox; r.use_smooth_shade=True
    s=o.modifiers.new("s",'SMOOTH'); s.iterations=sm; s.factor=.5; o.data.materials.append(m); return o
skin=mat("ten",(.74,.36,.19),(.86,.47,.27),.45,2.5,.06,.1); hood=mat("kap",(.045,.075,.06),(.075,.115,.09),.8,5,.5); red=mat("fular",(.72,.03,.02),(.88,.07,.03),.6,5,.3); W1=mat("ak",(.98,.95,.88),None,.2,2,0); K=mat("kara",(.015,.012,.012),None,.35,2,0); br=mat("kaş",(.05,.025,.015),None,.8,8,.5)
fuse(ell((0,0,.12),(.62,.6,.74))+ell((0,-.56,.1),(.11,.12,.2)),skin,.02,4)
# kapüşon
H=ell((0,.12,.22),(.86,.8,.98))[0]; bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
D=ell((0,-.75,.13),(.6,.75,.72))[0]; bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
bo=H.modifiers.new("b",'BOOLEAN'); bo.object=D; bo.operation='DIFFERENCE'; D.hide_render=True; D.display_type='WIRE'; H.data.materials.append(hood); [setattr(p,'use_smooth',True) for p in H.data.polygons]
rim=[]
for q in range(40):
    f=lambda t:(.64*math.cos(t),-.47-.06*math.sin(t),.15+.76*math.sin(t)); rim+=cap(f(q*2*math.pi/40),f((q+1)*2*math.pi/40),.085,.085)
fuse(rim,hood,.022,4)
fuse(cap((0,.1,-.55),(0,.12,-1.2),.6,.95),hood,.03,6)
# fular
V=[];F=[]; n=40; m_=18
for j in range(m_+1):
    v=j/m_
    for i in range(n+1):
        u=(i/n-.5)*2; th=u*1.25; fold=.02*math.sin(u*16+v*5)*v; rr=.69+.05*v+fold; z=.13+.06*(1-abs(u))-v*(.62+.55*(1-abs(u))**1.3); V.append((rr*math.sin(th)*(1-.18*v),-rr*math.cos(th)*(1-.12*v)-.02,z))
for j in range(m_):
    for i in range(n): p=j*(n+1)+i; F.append((p,p+1,p+n+2,p+n+1))
me=bpy.data.meshes.new("f"); me.from_pydata(V,[],F); o=bpy.data.objects.new("f",me); sc.collection.objects.link(o); me.materials.append(red); [setattr(p,'use_smooth',True) for p in me.polygons]; o.modifiers.new("s",'SOLIDIFY').thickness=.04
for s in (1,-1):
    ell((s*.235,-.545,.31),(.15,.07,.085),(0,s*-.22,0))[0].data.materials.append(W1); e=ell((s*.205,-.612,.30),(.052,.03,.062))[0]; e.data.materials.append(K); ell((s*.19,-.645,.325),(.016,.01,.018))[0].data.materials.append(W1)
    fuse(cap((s*.07,-.64,.36),(s*.24,-.635,.45),.055,.06)+cap((s*.24,-.635,.45),(s*.42,-.53,.47),.06,.035),br,.012,2)
for o in sc.objects:
    if o.type=='MESH':
        for p in o.data.polygons: p.use_smooth=True
lamp((-2.0,-3.4,2.8),230,(1,.97,.9),1.6); lamp((2.8,.8,1.2),300,(1,.42,.08),1); lamp((-2.8,1.,1.2),240,(1,.22,.05),1); cam((0,-6,.75),(0,0,.12),2.45)
sc.render.filepath=OUT; bpy.ops.render.render(write_still=True)
