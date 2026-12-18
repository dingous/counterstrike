"""Pack the two licensed GLBs into one Unity skin and clip library. Requires Blender, NumPy and Pillow."""
from pathlib import Path
import io, json, os, re, struct, subprocess, tempfile
import numpy as np
from grip_points import grip, support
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

def unit(v):
    return v/np.linalg.norm(v)

def rotate_between(src, dst):
    a, b = unit(src), unit(dst)
    x,y,z = np.cross(a,b)
    k = np.array([[0,-z,y],[z,0,-x],[-y,x,0]])
    return np.eye(3) + k + k@k/(1+a@b)

def retarget(body, side, samples, key, direction):
    """Preserve forward travel for patrol, or turn the heel path for a strafe."""
    i = base.names.index(side+'UpLeg')
    leg, foot = [base.names.index(side+n) for n in ('Leg','Foot')]
    lateral = 1 if side == 'Left' else -1
    first = 1 if side == 'Left' else 5
    src = samples[:,first:first+4]
    thigh, shin, ankle = bind[[i,leg,foot],:3,3]
    a, b = np.linalg.norm(shin-thigh), np.linalg.norm(ankle-shin)

    # Transfer the measured ankle path relative to the hip. Limit stride width
    # so neither boot steps through the other when the soldier keeps aiming.
    trail = src[:,2] - src[:,0]
    step = trail[key,2] - np.mean(trail[:-1,2])
    stride = step / np.max(np.abs(trail[:,2]-np.mean(trail[:-1,2])))
    lift = (trail[key,1] - np.min(trail[:,1])) * 1.35
    hip = body[i,:3,3].copy()
    if direction == 0:
        # The FBX-to-GLB conversion preserves positive Z as forward. Keep
        # both boots in separate lanes and preserve the exported sway.
        sway = trail[key,0] - np.mean(trail[:-1,0])
        # Compensate for the longer boots during the exported swing phase.
        # Use the centered, cyclic rate of ankle advancement from the FBX.
        cycle = len(trail)-1
        swing = trail[(key+1)%cycle,2] - trail[(key-1)%cycle,2]
        lift += .52*max(0,swing)
        target = hip + np.array([lateral*.026 + np.clip(sway,-.025,.025),
                                 -.955+lift, .295*stride])
    else:
        target = hip + np.array([lateral*.137 + direction*.145*stride,
                                 -.955+lift, lateral*.086])
    # Two-bone IK preserves the human thigh and shin lengths. The bend plane
    # follows the original knee direction without twisting the aiming torso.
    reach = target-hip
    d = np.linalg.norm(reach)
    along = unit(reach)
    bend = src[key,1] - src[key,0]
    bend -= unit(trail[key]) * (bend @ unit(trail[key]))
    pole = np.array([np.clip(bend[0],-.023,.023),0,max(.075,bend[2])])
    offset = (a*a+d*d-b*b)/(2*d)
    if not abs(a-b) < d < a+b:
        raise ValueError('Unreachable ankle')
    knee = hip + along*offset + unit(pole-along*(pole@along))*np.sqrt(a*a-offset*offset)
    for bone, origin, dest, rest in [(i,hip,knee,shin-thigh),(leg,knee,target,ankle-shin)]:
        body[bone,:3,:3] = rotate_between(rest,dest-origin) @ bind[bone,:3,:3]
        body[bone,:3,3] = origin

    # Retain the toe roll relative to the planted foot of the source stride.
    toe_dir = src[:,3] - src[:,2]
    pitch = np.arctan2(toe_dir[:,1],toe_dir[:,2])
    angle = pitch[key] - np.median(pitch[trail[:,1] < trail[:,1].min()+.018])
    # Full roll on a longer boot would drive its toe below the planted foot.
    angle *= .22
    c,s = np.cos(angle),np.sin(angle)
    rotation = np.array([[1,0,0],[0,c,s],[0,-s,c]])
    for j,name in enumerate(base.names):
        if name.startswith(side+'Toe') or j == foot:
            body[j,:3,:3] = rotation @ bind[j,:3,:3]
            body[j,:3,3] = target + rotation @ (bind[j,:3,3]-ankle)

def armed_pose(body, take, key):
    # Loop the last raise and first lowering around the matching armed pose.
    sample = take[key-13] if key < 12 else take[key-12]
    # Crossfade the two ends of the excerpt where it returns to ready.
    blend = max(0, 1-min(key,24-key)/6)
    sample = sample*(1-blend) + .5*(take[-13]+take[12])*blend
    ref = take[0]
    # Both wrists must meet at one short grip. Preserve the motion of the
    # dominant hand relative to its shoulder and the original elbow planes.
    delta = (sample[6]-sample[4]) - (ref[6]-ref[4])
    barrel = body[0,:3,3] + [-.022,.54,.637] + delta * [.18,.34,.19]
    for side,first,sign,points,anchor in [
            ('Left',1,1,support,[51,-110,-111]),
            ('Right',4,-1,grip,[15,-82,-139])]:
        def idx(suffix):
            return base.names.index(side+suffix)
        arm,fore,hand = [idx(n) for n in ('Arm','ForeArm','Hand')]
        def rest(i):
            return bind[i,:3,3]
        def set_bone(i,pos,rot):
            body[i,:3,3] = pos
            body[i,:3,:3] = rot @ bind[i,:3,:3]
        def local(mm):
            return barrel + np.array(mm)*[sign*.001,.001,.001]
        shoulder = body[arm,:3,3]
        wrist = local(anchor)
        axis = unit(wrist-shoulder)
        d = np.linalg.norm(wrist-shoulder)
        a,b = np.linalg.norm(rest(fore)-rest(arm)),np.linalg.norm(rest(hand)-rest(fore))
        if not abs(a-b)<d<a+b:
            raise ValueError(f'{side} wrist out of reach: {d}')
        along = (a*a+d*d-b*b)/(2*d)
        upper = unit(sample[first+1]-sample[first])
        pole = upper + [sign*.28,-.38,0]
        elbow = shoulder + axis*along + unit(pole-axis*(pole@axis))*np.sqrt(a*a-along*along)
        for i,j,start,end in [(arm,fore,shoulder,elbow),(fore,hand,elbow,wrist)]:
            set_bone(i,start,rotate_between(rest(j)-rest(i),end-start))
        # Each curve is in model space. Rotate the palm and all digits explicitly.
        up = unit(rest(idx('HandIndex1'))-rest(idx('HandPinky1')))
        right = unit(np.cross(up,rest(idx('HandMiddle1'))-rest(hand)))
        palm = np.array([right,up,np.cross(right,up)])
        palm = rotate_between(np.array([0,0,1]),local(points['Middle'][0])-wrist) @ palm
        set_bone(hand,wrist,palm)
        for digit,markers in points.items():
            for n in range(3):
                i = idx('Hand'+digit+str(n+1))
                src,dst = map(local,markers[n:n+2])
                rot = rotate_between(palm@(rest(i+1)-rest(i)),dst-src) @ palm
                set_bone(i,src,rot)
            set_bone(i+1,dst,rot)
            set_bone(i+2,dst+rot@(rest(i+2)-rest(i+1)),rot)

def frames(armed, walk=None, direction=0):
    for key, phase in enumerate(np.linspace(0,1,25)):
        body = pose(['aim_idle'],phase)
        armed_pose(body,armed,key if key < 24 else 0)
        if walk is not None:
            for side in ('Left','Right'):
                retarget(body,side,walk,key,direction)
        if direction:
            # Mirror the shoulder tilt of the armed Meshy take into the step.
            # Apply one rigid rotation to the flattened upper body, including both hands.
            sample = armed[key-13] if key < 12 else armed[key-12]
            shoulder = sample[1]-sample[4]
            angle = -direction*min(.12,abs(np.arctan2(shoulder[1],np.linalg.norm(shoulder[[0,2]]))))
            angle *= np.sin(np.pi*phase)**2
            c,s = np.cos(angle),np.sin(angle)
            lean = np.array([[c,-s,0],[s,c,0],[0,0,1]])
            torso = body[base.names.index('Spine'):base.names.index('LeftUpLeg')]
            pivot = torso[0,:3,3].copy()
            torso[:,:3,:3] = lean @ torso[:,:3,:3]
            torso[:,:3,3] = (torso[:,:3,3]-pivot) @ lean.T + pivot
        # Flatten the hierarchy and rebase the rotations at the bind pivots.
        world=body.copy()
        world[:,:3,:3]=(body@base.inv)[:,:3,:3]
        world[:,:3,3]-=body[0,:3,3].copy()
        world[:,2,3]-=.073
        yield (flip@world@flip)[:,:3,[3,2,1]]

def ground(vertices, frames, label):
    # Match SquadImporter's LookRotation and bind translations exactly.
    joints = vertices[:,9:13].astype(int)
    weights = vertices[:,13:]
    offsets = vertices[:,None,:3] - bind[joints,:3,3]*[-1,1,1]
    keys = frames.copy()
    bounds=[]
    right = [i for i,n in enumerate(base.names) if n.startswith(("RightFoot","RightToe"))]
    shin, foot = base.names.index("RightLeg"), base.names.index("RightFoot")
    rear = np.isin(joints[:,0],right)
    for k in keys:
        z = k[:,:,1]
        z = z/np.linalg.norm(z,axis=1)[:,None]
        x = np.cross(k[:,:,2],z)
        x = x/np.linalg.norm(x,axis=1)[:,None]
        y = np.cross(z,x)
        vertical = np.stack((x[:,1],y[:,1],z[:,1]),axis=-1)
        heights = (weights*((offsets*vertical[joints]).sum(-1)+k[joints,1,0])).sum(-1)
        if label.endswith("Aim"):
            # Both boots are planted at rest. Rotate the rear shin towards
            # vertical, preserving shin length and the boot pitch.
            drop = heights[rear].min() - heights.min()
            old = k[foot,:,0] - k[shin,:,0]
            new = old.copy()
            new[1] -= drop
            new[2] = np.copysign(np.sqrt(old@old-new[:2]@new[:2]),old[2])
            k[shin,:,1:] = rotate_between(old,new) @ k[shin,:,1:]
            k[right,:,0] += new-old
        k[:,1,0] -= heights.min()
        heights -= heights.min()
        bounds.append([heights.min(), heights.max(), k[base.names.index('RightHand'),1,0]])
    bounds=np.array(bounds)
    print(label, 'sole, crown, hand Y:',bounds.min(0).round(5),bounds.max(0).round(5))
    return keys

if __name__=='__main__':
    with tempfile.TemporaryDirectory() as work:
        captured = Path(work)/'walks.npz'
        subprocess.run([os.environ.get('BLENDER','blender'),'-b','--factory-startup','-noaudio','-t','1',
                        '--python-exit-code','1','--python',str(root/'Tools/sample_meshy_walks.py'),
                        '--',str(captured)],check=True)
        with np.load(captured) as walks:
            # Left in Unity is +X before the GLB mirror.
            armed = walks['Lower_Weapon_Look_Raise']
            actions = {'Aim':np.array(list(frames(armed))),
                       'Left':np.array(list(frames(armed,walks['Quick_Walk'],1))),
                       'Right':np.array(list(frames(armed,walks['Casual_Walk'],-1)))}
            patrol = {'Forward':np.array(list(frames(armed,walks['Quick_Walk'])))}
    path=root/'Assets/Resources/Operators.squad'
    with io.BytesIO() as output:
        def put(a,fmt='<f4'): output.write(np.asarray(a,dtype=fmt).tobytes())
        put([len(base.names),base.names.index('RightHand')],'<i4')
        put(bind[:,:3,3]*[-1,1,1])
        meshes = [geometry(base),geometry(tac)]
        for v,f in meshes:
            put([len(v),f.size],'<i4')
            put(v)
            put(f,'<u2')
        # Append patrol poses after the six legacy clips, in importer order.
        for group in (actions,patrol):
            for prefix,(v,_) in zip(('','Scout'),meshes):
                for name,frameset in group.items():
                    keys=ground(v,frameset,prefix+name)
                    assert np.isfinite(keys).all()
                    put([len(keys)],'<i4')
                    put(keys.transpose(1,0,3,2))
        path.write_bytes(output.getvalue())
