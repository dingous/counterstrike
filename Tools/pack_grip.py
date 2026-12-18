"""Bake DanlyVostok's tactical glove into pistol-local space. See README for license."""
from pack_bots import tac, root, np, unit, rotate_between, Image, io, struct

out = root / 'Assets/Resources'
bones = np.linalg.inv(tac.inv)[:, :3, 3] * .001
wrist = bones[tac.names.index('RightHand')]

def joint(name):
    return bones[tac.names.index('RightHand'+name)] - wrist

up = unit(joint('Index1') - joint('Pinky1'))
side = unit(np.cross(up, joint('Middle1')))
frame = np.array([-side, up, np.cross(side, up)])
elbow = frame @ (bones[tac.names.index('RightForeArm')] - wrist)

# Millimetres from the barrel centre. Knuckle, two joints and tip.
grip = {
    'Thumb': [(-7,-51,-102),(-30,-43,-82),(-32,-38,-55),(-30,-39,-29)],
    'Index': [(32,-46,-44),(27,-50,-10),(8,-52,5),(-10,-52,-6)],
    'Middle': [(34,-68,-44),(20,-73,-16),(-9,-75,-14),(-27,-76,-35)],
    'Ring': [(35,-91,-47),(20,-94,-21),(-9,-96,-21),(-26,-96,-42)],
    'Pinky': [(30,-112,-56),(18,-114,-29),(-7,-115,-27),(-25,-115,-45)]
}
support = {
    'Thumb': [(30,-58,-81),(34,-49,-51),(34,-44,-20),(31,-41,9)],
    'Index': [(46,-74,-19),(24,-79,5),(-5,-81,6),(-29,-82,-4)],
    'Middle': [(46,-94,-16),(23,-100,3),(-9,-101,1),(-31,-101,-10)],
    'Ring': [(42,-114,-23),(21,-119,-3),(-9,-120,-5),(-30,-120,-18)],
    'Pinky': [(38,-132,-33),(17,-136,-15),(-6,-136,-14),(-26,-135,-24)]
}

def bake(assist):
    # Work in right-hand space and mirror the supporting glove after skinning.
    anchor = np.array([51,-110,-111] if assist else [15,-82,-139])
    palm = np.array([[.87,0,-.04 if assist else .22],[0,.88,-.09],[0,0,.88]])
    arm = rotate_between(elbow, [165 if assist else 114,-172,-209])
    rig = {}
    for digit, points in (support if assist else grip).items():
        for i in range(3):
            name = digit+str(i+1)
            src = frame @ joint(name)
            end = frame @ joint(digit+str(i+2))
            if np.linalg.norm(end)>300:
                end = src + [ -23, 16 if digit=='Thumb' else 0, 21 ]
            a,b = np.array(points[i:i+2])
            axis = unit(end-src)
            rot = rotate_between(axis, b-a)
            scale = np.linalg.norm(b-a)/np.linalg.norm(end-src)
            transform = rot @ (.87*np.eye(3)+(scale-.87)*np.outer(axis,axis))
            rig['RightHand'+name] = transform, a-transform@src
        rig['RightHand'+digit+'4'] = rig['RightHand'+digit+'3']

    verts, tris = [], []
    for part_index in (10,6):
        part = tac.doc['meshes'][part_index]['primitives'][0]
        a = part['attributes']
        pos = (tac.array(a['POSITION'])*.001-wrist)@frame.T
        normal = tac.array(a['NORMAL'])@frame.T
        indices = tac.array(a['JOINTS_0'])
        weights = tac.array(a['WEIGHTS_0']).astype(float)
        weights /= weights.sum(axis=1,keepdims=True)
        right = np.array([n.startswith(('RightHand','RightForeArm')) for n in tac.names])
        mask = right[indices[np.arange(len(pos)),weights.argmax(1)]]
        faces = tac.array(part['indices']).reshape(-1,3)
        faces = faces[mask[faces].any(axis=1)]
        ids, remap = np.unique(faces.ravel(),return_inverse=True)
        faces = remap.reshape(-1,3)+sum(map(len,verts))
        tris.append(faces if assist else faces[:,::-1])
        if part_index == 6:
            xyz = pos[ids] @ arm.T + anchor
            normals = normal[ids] @ arm.T
        else:
            xyz = np.zeros((len(ids),3))
            normals = np.zeros_like(xyz)
            for k in np.unique(indices[ids]):
                m,t = rig.get(tac.names[k],(palm,anchor))
                w = (weights[ids]*(indices[ids]==k)).sum(axis=1)[:,None]
                xyz += w*(pos[ids]@m.T+t)
                normals += w*(normal[ids]@np.linalg.inv(m))
        if assist:
            xyz[:,0] *= -1
            normals[:,0] *= -1
        normals /= np.linalg.norm(normals,axis=1,keepdims=True)
        uv = tac.array(a['TEXCOORD_0'])[ids]
        verts.append(np.column_stack((xyz*.001,normals,uv)))
    return np.vstack(verts),np.vstack(tris)

def magazine():
    # Spare magazine relative to the floor plate. Bevels share the dark glove fabric.
    profile = [(-9,-23),(9,-23),(13,-18),(13,18),(9,23),(-9,23),(-13,18),(-13,-18)]
    vertices, faces = [], []
    for y,scale in [(0,1.1),(2,1.2),(8,1.2),(10,1),(108,1),(113,.83)]:
        for x,z in profile:
            n = unit(np.array([x,0,z*.5]))
            i = len(vertices)
            vertices.append([x*scale*.001,y*.001,z*scale*.001,*n,.5,.51])
            if i >= 8:
                j = i+1 if i%8!=7 else i-7
                faces.extend([(i-8,i,j),(j,j-8,i-8)])
    for i in range(1,7):
        faces.extend([(0,i,i+1),(40,41+i,40+i)])
    return np.array(vertices),np.array(faces)

def export():
    meshes = [bake(False),bake(True)]
    tex = tac.doc['textures'][tac.doc['materials'][4]['pbrMetallicRoughness']['baseColorTexture']['index']]
    img = tac.doc['images'][tex['extensions']['EXT_texture_webp']['source']]
    buf = tac.doc['bufferViews'][img['bufferView']]
    start = buf.get('byteOffset',0)
    with Image.open(io.BytesIO(tac.binary[start:start+buf['byteLength']])) as image:
        size = np.array(image.size)
        uv = meshes[0][0][:,6:]
        lo = np.maximum(0,np.floor(uv.min(0)*size)-4).astype(int)
        hi = np.minimum(size,np.ceil(uv.max(0)*size)+4).astype(int)
        image.crop((*lo,*hi)).convert('RGB').save(out/'GloveAtlas.png')
    for vertices,_ in meshes:
        vertices[:,6:] = (vertices[:,6:]*size-lo)/(hi-lo)
        vertices[:,7] = 1-vertices[:,7]
    meshes.append(magazine())
    for name,(vertices,faces) in zip(('FiringHand','SupportHand','SpareMagazine'),meshes):
        assert np.isfinite(vertices).all() and faces.max()<len(vertices)<65536
        with (out/(name+'.grip')).open('wb') as stream:
            stream.write(struct.pack('<ii',len(vertices),faces.size))
            stream.write(vertices.astype('<f4').tobytes())
            stream.write(faces.astype('<u2').tobytes())

if __name__ == '__main__':
    export()
