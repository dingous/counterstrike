"""Sample MeshyRig movements for the soldiers. Run from pack_bots.py via Blender."""
import hashlib
import json
from pathlib import Path
import sys

import bpy
import numpy as np

folder = Path(__file__).resolve().parents[1] / "Originals/Bots/Meshy"
samples = {}
for record in json.loads((folder / "manifest.json").read_text("utf-8"))["files"]:
    fbx = folder / record["file"]
    if hashlib.sha256(fbx.read_bytes()).hexdigest() != record["sha256"]:
        raise ValueError(f"Unexpected Meshy motion file: {fbx}")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(fbx), anim_offset=0)
    rig, = [obj for obj in bpy.context.scene.objects if obj.type == 'ARMATURE']
    scene = bpy.context.scene
    start, end = rig.animation_data.action.frame_range
    if record["motion"] == "Lower_Weapon_Look_Raise":
        # Use the raised part of the clip. The full take turns away from the target.
        names = ["Hips"] + [side + bone for side in ("Left", "Right")
                            for bone in ("Arm", "ForeArm", "Hand")]
        frames = []
        for t in np.linspace(start, end, int(end-start)+1):
            scene.frame_set(int(t))
            points = np.array([rig.matrix_world @ rig.pose.bones[n].head for n in names])
            frames.append((points[:, [0, 2, 1]] - points[0, [0, 2, 1]]) * [1, 1, -1])
        samples[record["motion"]] = np.array(frames)
        continue
    # Each export repeats three cycles. Evaluate subframes from the original
    # action, not interpolated Euler angles, then close the loop exactly.
    names = ["Hips"] + [side + bone for side in ("Left", "Right")
                       for bone in ("UpLeg", "Leg", "Foot", "ToeBase")]
    frames = []
    for t in np.linspace(start, start + (end-start)/3, 24, endpoint=False):
        scene.frame_set(int(t), subframe=float(t-int(t)))
        points = np.array([rig.matrix_world @ rig.pose.bones[n].head for n in names])
        frames.append((points[:, [0, 2, 1]] - points[0, [0, 2, 1]]) * [1, 1, -1])
    samples[record["motion"]] = np.array(frames + frames[:1])
np.savez(sys.argv[-1], **samples)
