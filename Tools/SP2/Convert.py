from pathlib import Path
import numpy as np
import xml.etree.ElementTree as ET
import struct

import sys
sys.path.insert(0, str(Path(__file__).resolve().parent))
from GeometryStream import read

import bpy
import hashlib
import json
from mathutils import Matrix

folder=Path(sys.argv[sys.argv.index('--')+1])
xml=folder/'source.xml'
craft=ET.parse(xml).getroot()
parts={int(p.get('id')):p for p in craft.findall('Assembly/Parts/Part')}
palette=[p.get('color') for p in craft.find('Theme') if p.get('hidden')!='true']
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.unit_settings.system='METRIC'
scene['aircraft']=craft.get('name')
scene['source_sha256']=hashlib.sha256(xml.read_bytes()).hexdigest()
basis=np.eye(4)[[0,2,1,3]]
data={}
for pid,kind,m,v,t,r in read(folder/'geometry.bin'):
    data.setdefault(pid,{}).setdefault(kind,[]).append((m.astype(float),v,t,r))
if set(parts)!=set(data):
    raise ValueError(f'Part mismatch {set(parts)^set(data)}')

def collection(name):
    col=bpy.data.collections.new(name)
    scene.collection.children.link(col)
    return col

groups={k:collection(k) for k in ('01 Fuselage','02 Wings','03 Controls','04 Windows','05 Gear doors','06 Mounts')}
guides=collection('07 Reference bounds')
guides.hide_viewport=guides.hide_render=True

def group(kind):
    for prefix,key in [('JFuselage','01 Fuselage'),('JWing','02 Wings'),('ControlSurface','03 Controls'),('ModifierWindow','04 Windows'),('GearBay','05 Gear doors')]:
        if kind.startswith(prefix):return groups[key]
    return groups['06 Mounts']

def material(slot):
    color=palette[slot] if 0<=slot<len(palette) else '878D99FF'
    name=f'Paint {slot:02} {color}'
    mat=bpy.data.materials.get(name)
    if mat:return mat
    mat=bpy.data.materials.new(name)
    rgb=[int(color[j:j+2],16)/255 for j in (0,2,4)]
    mat.diffuse_color=tuple(x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4 for x in rgb)+(1,)
    mat.roughness=.42
    mat.metallic=.18
    return mat

def world(record):
    m,v,t,r=record
    return v[t,:3]@m[:3,:3].T+m[:3,3]

def mount(col,name,mat):
    obj=bpy.data.objects.new(name,None)
    col.objects.link(obj)
    obj.empty_display_size=.035
    obj.matrix_world=Matrix(basis@mat@basis)
    return obj

# Write exact float buffers. Blender's generic exporter can discard tiny valid faces.
doc=dict(asset=dict(version="2.0",generator="AF SP2 geometry"),scene=0,
         scenes=[dict(nodes=[])],nodes=[],materials=[],meshes=[],accessors=[],bufferViews=[])
binary=bytearray()
paints={}
def accessor(values,indices=False):
    a=np.asarray(values,dtype='<u4' if indices else '<f4').reshape(-1,1 if indices else 3)
    desc=dict(bufferView=len(doc['bufferViews']),componentType=5125 if indices else 5126,
              count=len(a),type='SCALAR' if indices else 'VEC3',min=a.min(0).tolist(),max=a.max(0).tolist())
    doc['bufferViews'].append(dict(buffer=0,byteOffset=len(binary),byteLength=a.nbytes,target=34963 if indices else 34962))
    binary.extend(a.tobytes())
    doc['accessors'].append(desc)
    return len(doc['accessors'])-1

def separate_repeats(vertices,indices):
    # Blender validates coincident door faces by index and would drop repeats.
    faces=indices.reshape(-1,3)
    _,first=np.unique(np.sort(faces,axis=1),axis=0,return_index=True)
    again=np.setdiff1d(np.arange(len(faces)),first)
    if len(again):
        faces=faces.copy()
        extra=vertices[faces[again,0]]
        faces[again,0]=len(vertices)+np.arange(len(again))
        vertices=np.vstack([vertices,extra])
    return vertices,faces.ravel()

def add_surface(obj,points,indices,normals,material_ids,mids,node):
    # Split vertices at normal discontinuities only.
    xyz=points[indices].reshape(-1,3)
    zup_to_gltf=np.array([[1,0,0],[0,0,1],[0,-1,0]])
    attributes,order=np.unique(np.column_stack((xyz,normals.reshape(-1,3))),axis=0,return_inverse=True)
    attributes,order=separate_repeats(attributes,order)
    attrs=dict(POSITION=accessor(attributes[:,:3]@zup_to_gltf.T),NORMAL=accessor(attributes[:,3:]@zup_to_gltf.T))
    primitives=[]
    for mid,slot in zip(mids,obj.data.materials):
        if slot.name not in paints:
            paints[slot.name]=len(doc['materials'])
            doc['materials'].append(dict(name=slot.name,pbrMetallicRoughness=dict(baseColorFactor=list(slot.diffuse_color),metallicFactor=.18,roughnessFactor=.42)))
        sub=order.reshape(-1,3)[material_ids==mid]
        primitives.append(dict(attributes=attrs,indices=accessor(sub,True),material=paints[slot.name]))
    node.setdefault('children',[]).append(len(doc['nodes']))
    doc['nodes'].append(dict(name=obj.name,mesh=len(doc['meshes']),extras=dict(part_id=obj['part_id'])))
    doc['meshes'].append(dict(name=obj.name,primitives=primitives))

report=dict(craft=craft.get('name'),sha256=scene['source_sha256'],parts=[],triangles=0,invalidNormals=0,zeroArea=0)
for pid,block in data.items():
    part=parts[pid]
    kind=part.get('partType')
    col=group(kind)
    label=f'{pid:04} {kind}'
    base=block['anchor'][0][0]
    anchor=mount(col,label,base)
    anchor['part_id']=pid
    gl=np.diag([1,1,-1,1])
    node=dict(name=label,matrix=(gl@base@gl).T.flatten().tolist(),extras=dict(part_id=pid))
    doc['scenes'][0]['nodes'].append(len(doc['nodes']))
    doc['nodes'].append(node)
    slots=[int(i) for i in part.get('materials','').split(',') if i]
    rec=dict(id=pid,type=kind,triangles=0,bounds=len(block.get('bounds',[])))
    report['parts'].append(rec)
    for j,(box,*_) in enumerate(block.get('bounds',[])):
        obj=mount(guides,f'{label} bounds {j}',box)
        obj.empty_display_type='CUBE'
        obj.empty_display_size=.5
    meshes=block.get('render',[]) or block.get('native',[])
    if 'render' in block and 'native' in block:
        native=block['native'][0]
        if len(meshes)==1 and len(native[2])==len(meshes[0][2]):
            actual=meshes[0]
            rec['positionError']=float(np.max(np.abs(world(native)-world(actual))))
            rec['normalMatch']=bool(np.allclose(native[1][native[2],3:],actual[1][actual[2],3:],equal_nan=True))
    for j,(mat,v,t,runs) in enumerate(meshes):
        # Keep the original part pivot and convert Unity handedness once.
        local=basis@np.linalg.inv(base)@mat
        xyz=v[:,:3]@local[:3,:3].T+local[:3,3]
        normals=v[:,3:]@np.linalg.inv(local[:3,:3])
        if np.linalg.det(local[:3,:3])<0:t=t[:,[0,2,1]]
        a,b,c=xyz[t].transpose(1,0,2)
        if not np.isfinite(xyz[t]).all():raise ValueError(label)
        cross=np.cross(b-a,c-a)
        size=np.linalg.norm(cross,axis=1)
        keep=size>1e-12
        report['zeroArea']+=int((~keep).sum())
        if not keep.any():continue
        material_ids=np.zeros(len(t),dtype=int)
        for start,k in runs:material_ids[start:]=k
        material_ids=material_ids[keep]
        t=t[keep]
        # Weld identical positions within a component, retaining split corner normals.
        points,indices=np.unique(xyz[t].reshape(-1,3).astype('f'),axis=0,return_inverse=True)
        points,indices=separate_repeats(points,indices)
        mesh=bpy.data.meshes.new(f'{label} surface {j}')
        mesh.from_pydata(points.tolist(),[],indices.reshape(-1,3).tolist())
        mesh.update()
        if len(mesh.loops)!=3*len(t):raise ValueError(label)
        n=normals[t].copy()
        lengths=np.linalg.norm(n,axis=2)
        bad=(lengths<1e-7)|~np.isfinite(lengths)
        report['invalidNormals']+=int(bad.sum())
        n[bad]=np.broadcast_to((cross[keep]/size[keep,None])[:,None,:],n.shape)[bad]
        n/=np.linalg.norm(n,axis=2)[:,:,None]
        mesh.polygons.foreach_set('use_smooth',np.ones(len(t),dtype=bool))
        mesh.normals_split_custom_set(n.reshape(-1,3).tolist())
        mids,per_face=np.unique(material_ids,return_inverse=True)
        for k in mids:mesh.materials.append(material(slots[k] if k<len(slots) else (slots[0] if slots else -1)))
        mesh.polygons.foreach_set('material_index',per_face.astype('i'))
        obj=bpy.data.objects.new(mesh.name,mesh)
        col.objects.link(obj)
        obj.parent=anchor
        obj['part_id']=pid
        add_surface(obj,points,indices,n,material_ids,mids,node)
        rec['triangles']+=len(t)
        report['triangles']+=len(t)
        if kind.startswith('JFuselage-Cone'):
            front=world((mat,v,t,runs)).reshape(-1,3)
            rec['forwardEndSpan']=np.ptp(front[front[:,2]>=front[:,2].max()-1e-5],axis=0).tolist()

bpy.context.view_layer.update()
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            view=area.spaces.active
            view.overlay.show_overlays=False
            view.region_3d.view_distance=max(5,float(craft.find('Specifications').get('Length','16'))*1.3)
            view.region_3d.view_location=tuple(np.mean([obj.location[:] for obj in scene.objects if obj.type=='EMPTY' and 'part_id' in obj],axis=0))
            view.shading.color_type='MATERIAL'
            view.shading.show_cavity=True
(folder/'geometry.json').write_text(json.dumps(report,indent=2),encoding='utf8')
bpy.ops.wm.save_as_mainfile(filepath=str(folder/'Aircraft.blend'),compress=True)
doc['buffers']=[dict(byteLength=len(binary))]
payload=json.dumps(doc,separators=(',',':'),allow_nan=False).encode()
payload+=b' '*(-len(payload)%4)
with open(folder/'Aircraft.glb','wb') as stream:
    stream.write(struct.pack('<4sIIII',b'glTF',2,28+len(payload)+len(binary),len(payload),0x4e4f534a))
    stream.write(payload)
    stream.write(struct.pack('<II',len(binary),0x004e4942))
    stream.write(binary)
print('EXPORTED',report['triangles'],report['invalidNormals'],report['zeroArea'])

# Verify the delivered GLB against each original triangle corner in aircraft space.
def verify():
    from mathutils import Quaternion
    with open(folder/'Aircraft.glb','rb') as f:
        assert f.read(4)==b'glTF'
        f.seek(12)
        length,tag=struct.unpack('<I4s',f.read(8))
        doc=json.loads(f.read(length))
        length,tag=struct.unpack('<I4s',f.read(8))
        blob=f.read(length)

    def decode(i):
        a=doc['accessors'][i]
        buf=doc['bufferViews'][a['bufferView']]
        n={'VEC3':3,'SCALAR':1}[a['type']]
        typ={5126:'<f4',5125:'<u4',5123:'<u2',5121:'u1'}[a['componentType']]
        start=buf.get('byteOffset',0)+a.get('byteOffset',0)
        return np.frombuffer(blob,dtype=typ,count=a['count']*n,offset=start).reshape(-1,n)

    seen=set()
    positions=[]
    errors=[]
    bad=0
    count=0
    def visit(i,parent):
        nonlocal bad,count
        node=doc['nodes'][i]
        mat=np.eye(4)
        x,y,z,w=node.get('rotation',(0,0,0,1))
        mat[:3,:3]=np.array(Quaternion((w,x,y,z)).to_matrix())@np.diag(node.get('scale',[1]*3))
        mat[:3,3]=node.get('translation',[0]*3)
        if 'matrix' in node:mat=np.array(node['matrix']).reshape(4,4).T
        mat=parent@mat
        for child in node.get('children',[]):visit(child,mat)
        if 'mesh' not in node:return
        pid=node['extras']['part_id']
        idx=int(node['name'].split(' surface ')[1])
        seen.add((pid,idx))
        block=data[pid]
        m,v,t,runs=(block.get('render',[]) or block['native'])[idx]
        local=basis@np.linalg.inv(block["anchor"][0][0])@m
        points=(v[:,:3]@local[:3,:3].T+local[:3,3])[t]
        keep=np.linalg.norm(np.cross(points[:,1]-points[:,0],points[:,2]-points[:,0]),axis=1)>1e-12
        mats=np.zeros(len(t),dtype=int)
        for start,k in runs:mats[start:]=k
        keys=np.unique(mats[keep])
        mesh=doc['meshes'][node['mesh']]
        assert len(keys)==len(mesh['primitives']),node['name']
        for key,prim in zip(keys,mesh['primitives']):
            ids=decode(prim['indices']).ravel()
            xyz=decode(prim['attributes']['POSITION'])[ids]@mat[:3,:3].T+mat[:3,3]
            nor=decode(prim['attributes']['NORMAL'])[ids]@np.linalg.inv(mat[:3,:3])
            xyz[:,2]*=-1
            nor[:,2]*=-1
            subset=t[keep&(mats==key)]
            if np.linalg.det(m[:3,:3])>0:subset=subset[:,[0,2,1]]
            source=v[subset.ravel()]
            target=source[:,:3]@m[:3,:3].T+m[:3,3]
            normal=source[:,3:]@np.linalg.inv(m[:3,:3])
            valid=np.isfinite(normal).all(1)&(np.linalg.norm(normal,axis=1)>1e-7)
            bad+=int((~valid).sum())
            count+=len(ids)
            assert np.isfinite(xyz).all() and np.isfinite(nor).all()
            assert len(xyz)==len(target),(pid,idx,len(xyz),len(target))
            positions.extend(np.linalg.norm(xyz-target,axis=1))
            dot=np.sum(nor[valid]*normal[valid],axis=1)
            dot/=np.linalg.norm(nor[valid],axis=1)*np.linalg.norm(normal[valid],axis=1)
            errors.extend(np.degrees(np.arccos(np.clip(dot,-1,1))))
    for root in doc['scenes'][doc['scene']]['nodes']:visit(root,np.eye(4))
    result=dict(meshes=len(seen),corners=count,max_position_m=float(max(positions)),
                max_normal_deg=float(max(errors)),p99_normal_deg=float(np.percentile(errors,99)),fallback=bad)
    print('GLB CHECK',result)
    (folder/'verification.json').write_text(json.dumps(result,indent=2))
    if count!=3*report['triangles'] or max(positions)>1e-4 or max(errors)>.1:
        raise ValueError('Geometry verification failed')
verify()
