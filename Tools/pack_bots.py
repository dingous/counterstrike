"""Pack the two licensed GLBs into one Unity skin and clip library. Requires NumPy and Pillow."""
from pathlib import Path
import io, json, re, struct
import numpy as np
from PIL import Image

root = Path(__file__).resolve().parents[1]

class Model:
    def __init__(self, name):
        raw = (root / 'Originals/Bots' / (name+'.glb')).read_bytes()
        end = 20 + struct.unpack_from('<I',raw,12)[0]
        self.doc = json.loads(raw[20:end])
        self.binary = raw[end+8:]
        self.nodes = self.doc['nodes']
        skin = self.doc['skins'][0]
        self.joints = skin['joints']
        self.names = [re.sub(r'_0\d+$','',self.nodes[i]['name'].split(':')[-1]) for i in self.joints]
        self.inv = self.array(skin['inverseBindMatrices']).reshape(-1,4,4).transpose(0,2,1).astype(float)

    def array(self, i):
        a = self.doc['accessors'][i]
        v = self.doc['bufferViews'][a['bufferView']]
        n = dict(SCALAR=1,VEC2=2,VEC3=3,VEC4=4,MAT4=16)[a['type']]
        dtype = np.dtype({5121:'u1',5123:'<u2',5125:'<u4',5126:'<f4'}[a['componentType']])
        stride = v.get('byteStride',n*dtype.itemsize)
        return np.ndarray((a['count'],n), dtype, self.binary,
                          v.get('byteOffset',0)+a.get('byteOffset',0),(stride,dtype.itemsize))

    def colors(self, part):
        # Sample the source albedo at mesh vertices to avoid a separate material per garment.
        m = self.doc['materials'][part['material']]['pbrMetallicRoughness']
        uv = self.array(part['attributes']['TEXCOORD_0'])
        if 'baseColorTexture' not in m:
            return np.tile(m['baseColorFactor'][:3],(len(uv),1))
        t = self.doc['textures'][m['baseColorTexture']['index']]
        image = self.doc['images'][t['extensions']['EXT_texture_webp']['source']]
        view = self.doc['bufferViews'][image['bufferView']]
        start = view.get('byteOffset',0)
        with Image.open(io.BytesIO(self.binary[start:start+view['byteLength']])) as img:
            x,y = ((uv%1)*img.size).astype(int).T
            return (np.asarray(img)[y,x,:3]/255.)**2.2

base = Model('soldier')
tac = Model('soldier_tac')
bind = np.linalg.inv(base.inv)
flip = np.diag([-1,1,1,1])
nodes = base.nodes
parents = {c:i for i,n in enumerate(nodes) for c in n.get('children',[])}
clips = {a['name'].split('@')[0]:a for a in base.doc['animations']}

def pose(clip, phase):
    changes = {}
    for name in clip:
        anim = clips[name]
        for ch in anim['channels']:
            s = anim['samplers'][ch['sampler']]
            times = base.array(s['input'])[:,0]
            values = base.array(s['output'])
            t = phase*times[-1]
            i = min(len(times)-1,np.searchsorted(times,t))
            if i == 0: value = values[0]
            else:
                a,b = values[i-1],values[i]
                if len(a)==4 and a@b < 0: b=-b
                value = a+(b-a)*((t-times[i-1])/(times[i]-times[i-1]))
            changes.setdefault(ch['target']['node'],{})[ch['target']['path']] = value
    cache = {}
    def matrix(i):
        if i in cache: return cache[i]
        node = {**nodes[i],**changes.get(i,{})}
        q = np.array(node.get('rotation',[0,0,0,1]),float)
        x,y,z,w = q/np.linalg.norm(q)
        mat = np.eye(4)
        mat[:3,:3] = [[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],
                      [2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],
                      [2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]]
        mat[:3,:3] *= node.get('scale',[1,1,1])
        mat[:3,3] = node.get('translation',[0,0,0])
        if i in parents: mat = matrix(parents[i])@mat
        cache[i]=mat
        return mat
    return np.array([matrix(i) for i in base.joints])


def remap(name):
    if name.endswith('_Knee_Pads'): name=name.split('_')[0]+'Leg'
    if name.endswith('_Elbow_Pads'): name=name.split('_')[0]+'ForeArm'
    if 'Pouch' in name or name=='_rootJoint': name='Hips'
    return base.names.index(name)

def geometry(model):
    vertices,faces=[],[]
    offset=0
    names=model.names
    mapping=np.array([remap(name) for name in names])
    shift=bind[mapping,:3,3]-np.linalg.inv(tac.inv)[:,:3,3]*1e-6 if model is tac else None
    for mesh in model.doc['meshes']:
        # Exclude the detached headset stored above the cap in the source.
        if model is tac and mesh['name']=='4': continue
        for part in mesh['primitives']:
            attr=part['attributes']
            pos=model.array(attr['POSITION']).astype(float)
            normal=model.array(attr['NORMAL']).astype(float)
            if model is tac: pos*=1e-6
            if 'JOINTS_0' in attr:
                indices=model.array(attr['JOINTS_0'])
                weights=model.array(attr['WEIGHTS_0']).astype(float)
            else:
                # Eye accessory has a 180-degree rotation about X.
                pos[:,1:]*=-1
                normal[:,1:]*=-1
                indices=np.full((len(pos),4),names.index('Head'))
                weights=np.tile([1.,0,0,0],(len(pos),1))
            weights/=weights.sum(axis=1,keepdims=True)
            if shift is not None:
                pos+=(shift[indices]*weights[:,:,None]).sum(1)
            pos[:,0]*=-1
            normal[:,0]*=-1
            order=np.argsort(-weights,axis=1)
            joints=np.take_along_axis(mapping[indices],order,1)
            weights=np.take_along_axis(weights,order,1)
            vertices.append(np.hstack((pos,normal,model.colors(part),joints,weights)))
            faces.append(model.array(part['indices']).reshape(-1,3)[:,::-1]+offset)
            offset+=len(pos)
    v,f=np.vstack(vertices),np.vstack(faces)
    assert np.isfinite(v).all() and f.max()<len(v)<65536
    return v,f

def frames(action):
    # Use the aiming upper body with the corresponding lateral motion below the hips.
    count=25
    for phase in np.linspace(0,1,count):
        body=pose(['aim_idle'],phase)
        if action:
            legs=pose(['aim_idle',action],phase)
            for i,name in enumerate(base.names):
                if any(k in name for k in ('Leg','Foot','Toe')):
                    body[i]=legs[i]
                    body[i,:3,3]+=body[0,:3,3]-legs[0,:3,3]
        # Flatten the hierarchy and rebase the rotations at the bind pivots.
        world=body.copy()
        world[:,:3,:3]=(body@base.inv)[:,:3,:3]
        world[:,:3,3]-=body[0,:3,3].copy()
        world[:,1,3]+=1.142
        world[:,2,3]-=.073
        yield (flip@world@flip)[:,:3,[3,2,1]]

if __name__=='__main__':
    path=root/'Assets/Resources/Operators.squad'
    with path.open('wb') as output:
        def put(a,fmt='<f4'): output.write(np.asarray(a,dtype=fmt).tobytes())
        put([len(base.names),base.names.index('RightHand')],'<i4')
        put(bind[:,:3,3]*[-1,1,1])
        for model in (base,tac):
            v,f=geometry(model)
            print(len(v),'vertices',len(f),'triangles',v[:,:3].min(0),v[:,:3].max(0))
            put([len(v),f.size],'<i4')
            put(v)
            put(f,'<u2')
        for action in (None,'mocap_walk_L','mocap_walk_R'):
            keys=np.array(list(frames(action)))
            assert np.isfinite(keys).all()
            put([len(keys)],'<i4')
            put(keys.transpose(1,0,3,2))
