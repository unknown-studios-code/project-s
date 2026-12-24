"""Writes the player's clips as FBX files, one per clip, holding the character's skeleton and its animation and no mesh.

build-player-animations.mjs starts Blender with this file; Blender runs no other scripting language, so it is Python and
not Node like the project's other scripts. The clips themselves are in clips.py and the skeleton's solver in rig.py.

  blender --background --factory-startup --python author-clips.py -- <character.fbx> <output folder>
"""

import sys
from pathlib import Path

import bpy

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).parent))

import rig  # noqa: E402
from clips import CLIPS  # noqa: E402

character, output = sys.argv[sys.argv.index('--') + 1 :]
player = rig.load(character)
scene = bpy.context.scene
for item in bpy.data.objects:
    item.select_set(item == player.armature)

for name, (seconds, frames_per_second, loops, pose) in CLIPS.items():
    player.armature.animation_data_clear()
    player.warnings.clear()
    last = round(seconds * frames_per_second)
    scene.render.fps = frames_per_second
    scene.frame_start, scene.frame_end = 0, last
    for frame in range(last + 1):
        # A loop's last frame is its first one again.
        time = (frame % last if loops else frame) / last
        player.key(*player.solve(pose(time)), frame)

    bpy.ops.export_scene.fbx(
        filepath=str(Path(output) / f'{name}.fbx'),
        use_selection=True,
        object_types={'ARMATURE'},
        add_leaf_bones=False,
        # Meters in the file, so the avatar meets a skeleton of its own size: any other option scales the hips' motion.
        apply_scale_options='FBX_SCALE_ALL',
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_simplify_factor=0,
    )
    print(f'CLIP  {name}: {seconds} s, {last + 1} frames')
    for problem, amount in player.warnings.items():
        print(f'WARN  {name}: {problem}: {amount:.1f}')
