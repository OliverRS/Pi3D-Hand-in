import math
import os

import bpy
from mathutils import Vector


PROJECT = r"D:\My project (5)"
SOURCE_FBX = os.path.join(PROJECT, "Assets", "playerCharacter", "source", "karin.fbx")
TEXTURE_DIR = os.path.join(PROJECT, "Assets", "playerCharacter", "textures")
OUTPUT_DIR = os.path.join(PROJECT, "Assets", "playerCharacter", "animated")
OUTPUT_FBX = os.path.join(OUTPUT_DIR, "Karin_WalkRun.fbx")
OUTPUT_BLEND = os.path.join(PROJECT, "Tools", "Karin_WalkRun.blend")
PREVIEW_PNG = r"C:\Users\olive\.codex\visualizations\2026\12\05\01a246e7-15a0-7953-a403-f131fcd67fc6\karin-pockets-preview.png"


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=SOURCE_FBX, use_image_search=True)


def remap_textures():
    for image in bpy.data.images:
        filename = os.path.basename(bpy.path.abspath(image.filepath))
        candidate = os.path.join(TEXTURE_DIR, filename)
        if os.path.isfile(candidate):
            image.filepath = candidate
            image.reload()
            image.pack()


def add_bone(edit_bones, name, head, tail, parent=None, deform=True, roll_axis=(1, 0, 0)):
    bone = edit_bones.new(name)
    bone.head = head
    bone.tail = tail
    bone.use_deform = deform
    if parent:
        bone.parent = parent
    axis = Vector(roll_axis)
    direction = (Vector(tail) - Vector(head)).normalized()
    if axis.length > 0 and abs(direction.dot(axis.normalized())) < 0.985:
        bone.align_roll(axis)
    return bone


def build_armature():
    data = bpy.data.armatures.new("KarinSkeleton")
    armature = bpy.data.objects.new("KarinRig", data)
    bpy.context.scene.collection.objects.link(armature)
    bpy.context.view_layer.objects.active = armature
    armature.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bones = {}

    bones["root"] = add_bone(data.edit_bones, "root", (0, 0, 0), (0, 0, 0.18), deform=False)
    bones["pelvis"] = add_bone(data.edit_bones, "pelvis", (0, 0, 0.88), (0, 0, 1.12), bones["root"])
    bones["spine"] = add_bone(data.edit_bones, "spine", (0, 0, 1.12), (0, 0, 1.43), bones["pelvis"])
    bones["chest"] = add_bone(data.edit_bones, "chest", (0, 0, 1.43), (0, 0, 1.73), bones["spine"])
    bones["neck"] = add_bone(data.edit_bones, "neck", (0, 0, 1.73), (0, 0, 1.98), bones["chest"])
    bones["head"] = add_bone(data.edit_bones, "head", (0, 0, 1.98), (0, 0, 2.34), bones["neck"])

    for side, sign in (("L", 1), ("R", -1)):
        xhip = 0.115 * sign
        thigh = add_bone(data.edit_bones, f"thigh.{side}", (xhip, 0, 0.99), (xhip, 0, 0.53), bones["pelvis"], roll_axis=(1, 0, 0))
        shin = add_bone(data.edit_bones, f"shin.{side}", (xhip, 0, 0.53), (xhip, -0.005, 0.105), thigh, roll_axis=(1, 0, 0))
        add_bone(data.edit_bones, f"foot.{side}", (xhip, -0.005, 0.105), (xhip, -0.29, 0.055), shin, roll_axis=(1, 0, 0))

        shoulder = (0.27 * sign, 0, 1.72)
        elbow = (0.51 * sign, -0.005, 1.49)
        wrist = (0.70 * sign, -0.055, 1.20)
        hand_end = (0.73 * sign, -0.095, 1.04)
        upper = add_bone(data.edit_bones, f"upper_arm.{side}", shoulder, elbow, bones["chest"], roll_axis=(0, 0, 1))
        forearm = add_bone(data.edit_bones, f"forearm.{side}", elbow, wrist, upper, roll_axis=(0, 0, 1))
        add_bone(data.edit_bones, f"hand.{side}", wrist, hand_end, forearm, roll_axis=(0, 0, 1))

        pocket_wrist = (0.18 * sign, -0.02, 1.16)
        add_bone(data.edit_bones, f"hand_target.{side}", pocket_wrist,
                 (pocket_wrist[0], pocket_wrist[1], pocket_wrist[2] + 0.12),
                 bones["chest"], deform=False, roll_axis=(1, 0, 0))
        pole = (0.53 * sign, 0.20, 1.48)
        add_bone(data.edit_bones, f"elbow_pole.{side}", pole,
                 (pole[0], pole[1], pole[2] + 0.08), bones["chest"], deform=False,
                 roll_axis=(1, 0, 0))

    bpy.ops.object.mode_set(mode="OBJECT")
    return armature


def attach_weighted_mesh(obj, armature):
    world = obj.matrix_world.copy()
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    armature.select_set(True)
    bpy.context.view_layer.objects.active = armature
    result = bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    bpy.context.view_layer.update()
    has_weights = bool(obj.vertex_groups) and any(len(v.groups) for v in obj.data.vertices)
    if "FINISHED" in result and has_weights and obj.name != "body":
        return

    if obj.parent is not None:
        obj.parent = None
        obj.matrix_world = world
    obj.parent = armature
    obj.matrix_parent_inverse = armature.matrix_world.inverted()
    obj.matrix_world = world
    for modifier in list(obj.modifiers):
        if modifier.type == "ARMATURE":
            obj.modifiers.remove(modifier)
    modifier = obj.modifiers.new("KarinRig", "ARMATURE")
    modifier.object = armature

    if obj.name == "body":
        for group in list(obj.vertex_groups):
            obj.vertex_groups.remove(group)

    deform_bones = [bone for bone in armature.data.bones if bone.use_deform]
    groups = {bone.name: obj.vertex_groups.get(bone.name) or obj.vertex_groups.new(name=bone.name) for bone in deform_bones}
    assignments = {bone.name: [] for bone in deform_bones}
    for vertex in obj.data.vertices:
        point = obj.matrix_world @ vertex.co
        if obj.name == "body" and 0.44 < point.z < 1.0 and abs(point.x) < 0.34:
            assignments["pelvis"].append((vertex.index, 1.0))
            continue
        candidates = []
        for bone in deform_bones:
            start = bone.head_local
            end = bone.tail_local
            segment = end - start
            t = max(0.0, min(1.0, (point - start).dot(segment) / max(segment.length_squared, 1e-8)))
            closest = start + segment * t
            distance = (point - closest).length
            candidates.append((distance, bone.name))
        candidates.sort(key=lambda item: item[0])
        nearest = candidates[:3]
        scores = [1.0 / max(distance, 0.025) ** 2 for distance, _ in nearest]
        total = sum(scores)
        for score, (_, name) in zip(scores, nearest):
            assignments[name].append((vertex.index, score / total))
    for name, entries in assignments.items():
        for index, weight in entries:
            groups[name].add([index], weight, "REPLACE")


def attach_head_mesh(obj, armature):
    world = obj.matrix_world.copy()
    obj.parent = armature
    obj.matrix_parent_inverse = armature.matrix_world.inverted()
    obj.matrix_world = world
    modifier = obj.modifiers.new("KarinRig", "ARMATURE")
    modifier.object = armature
    group = obj.vertex_groups.get("head") or obj.vertex_groups.new(name="head")
    if len(obj.data.vertices):
        group.add(list(range(len(obj.data.vertices))), 1.0, "REPLACE")


def attach_rigid_mesh(obj, armature, bone_name):
    world = obj.matrix_world.copy()
    obj.parent = armature
    obj.matrix_parent_inverse = armature.matrix_world.inverted()
    obj.matrix_world = world
    modifier = obj.modifiers.new("KarinRig", "ARMATURE")
    modifier.object = armature
    group = obj.vertex_groups.get(bone_name) or obj.vertex_groups.new(name=bone_name)
    if len(obj.data.vertices):
        group.add(list(range(len(obj.data.vertices))), 1.0, "REPLACE")


def add_ik_constraints(armature):
    for side in ("L", "R"):
        constraint = armature.pose.bones[f"forearm.{side}"].constraints.new("IK")
        constraint.name = f"Pocket Reach {side}"
        constraint.target = armature
        constraint.subtarget = f"hand_target.{side}"
        constraint.chain_count = 2
        constraint.use_stretch = False
        constraint.pole_target = armature
        constraint.pole_subtarget = f"elbow_pole.{side}"
        constraint.pole_angle = math.pi if side == "L" else 0.0


def prepare_pose_bones(armature):
    for pose_bone in armature.pose.bones:
        pose_bone.rotation_mode = "XYZ"


def insert_pose_key(armature, frame, phase, running=False, idle=False, cycle_duration=1.0, gait_speed=1.5):
    scene = bpy.context.scene
    scene.frame_set(frame)
    for pose_bone in armature.pose.bones:
        pose_bone.location = (0, 0, 0)
        pose_bone.rotation_euler = (0, 0, 0)

    if idle:
        breathe = 0.012 * math.sin((frame - 1) * 2 * math.pi / 48)
        armature.pose.bones["chest"].rotation_euler.z = breathe
        for pose_bone in armature.pose.bones:
            pose_bone.keyframe_insert(data_path="location", frame=frame, group=pose_bone.name)
            pose_bone.keyframe_insert(data_path="rotation_euler", frame=frame, group=pose_bone.name)
        return

    pelvis_bob = (0.025 if running else 0.012) * (0.5 - 0.5 * math.cos(2 * phase))
    armature.pose.bones["chest"].rotation_euler.z = math.radians(7 if running else 3)
    stance_travel = gait_speed * cycle_duration * 0.5
    stride_radius = stance_travel * 0.5
    swing_height = 0.22 if running else 0.11

    ankle_targets = {}
    for side, phase_offset in (("L", 0), ("R", math.pi)):
        cycle = ((phase + phase_offset) / (2 * math.pi)) % 1.0
        if cycle < 0.5:
            stance_progress = cycle * 2.0
            ankle_y = -stride_radius + stance_travel * stance_progress
            lift = 0.0
        else:
            swing_progress = (cycle - 0.5) * 2.0
            eased_swing = swing_progress * swing_progress * (3.0 - 2.0 * swing_progress)
            ankle_y = stride_radius - stance_travel * eased_swing
            lift = swing_height * math.sin(math.pi * swing_progress)
        ankle_targets[side] = (ankle_y, 0.105 + lift)
        armature.pose.bones[f"hand_target.{side}"].location.y = pelvis_bob * 0.18

    # Lower the pelvis only enough to keep both ankle targets inside the leg
    # lengths. The analytic knee solve below then bends both knees toward the
    # front of the character instead of relying on an unstable pole target.
    thigh_length = armature.data.bones["thigh.L"].length
    shin_length = armature.data.bones["shin.L"].length
    leg_reach = thigh_length + shin_length
    hip_rest_z = armature.data.bones["thigh.L"].head_local.z
    max_hip_drop = 0.0
    for ankle_y, ankle_z in ankle_targets.values():
        allowed_vertical = math.sqrt(max(0.0, leg_reach * leg_reach - ankle_y * ankle_y))
        vertical_gap = hip_rest_z + pelvis_bob - ankle_z
        max_hip_drop = max(max_hip_drop, vertical_gap - allowed_vertical)
    pelvis_location_y = pelvis_bob - max(0.0, max_hip_drop)
    armature.pose.bones["pelvis"].location.y = pelvis_location_y
    hip_z = hip_rest_z + pelvis_location_y

    for side, (ankle_y, ankle_z) in ankle_targets.items():
        distance = math.sqrt(ankle_y * ankle_y + (ankle_z - hip_z) ** 2)
        distance = max(abs(thigh_length - shin_length) + 1e-5, min(leg_reach - 1e-5, distance))
        cos_knee = (thigh_length * thigh_length + distance * distance - shin_length * shin_length) / (2 * thigh_length * distance)
        knee_angle = math.acos(max(-1.0, min(1.0, cos_knee)))
        direction_y = ankle_y / distance
        direction_z = (ankle_z - hip_z) / distance
        # This perpendicular points toward -Y, Karin's forward side.
        perpendicular_y = direction_z
        perpendicular_z = -direction_y
        knee_y = thigh_length * math.cos(knee_angle) * direction_y + thigh_length * math.sin(knee_angle) * perpendicular_y
        knee_z = hip_z + thigh_length * math.cos(knee_angle) * direction_z + thigh_length * math.sin(knee_angle) * perpendicular_z

        thigh_angle = math.atan2(knee_y, hip_z - knee_z)
        shin_angle = math.atan2(ankle_y - knee_y, knee_z - ankle_z)
        armature.pose.bones[f"thigh.{side}"].rotation_euler.z = thigh_angle
        armature.pose.bones[f"shin.{side}"].rotation_euler.z = shin_angle - thigh_angle
        armature.pose.bones[f"foot.{side}"].rotation_euler.z = -shin_angle

    for name in ("pelvis", "chest"):
        armature.pose.bones[name].keyframe_insert(data_path="location", frame=frame, group=name)
        armature.pose.bones[name].keyframe_insert(data_path="rotation_euler", frame=frame, group=name)
    for pose_bone in armature.pose.bones:
        if pose_bone.name.startswith(("thigh.", "shin.", "foot.", "hand_target.")):
            pose_bone.keyframe_insert(data_path="rotation_euler", frame=frame, group=pose_bone.name)
            pose_bone.keyframe_insert(data_path="location", frame=frame, group=pose_bone.name)


def create_action(armature, name, frames, phase_values, running=False, idle=False):
    action = bpy.data.actions.new(name)
    action.use_fake_user = True
    if armature.animation_data is None:
        armature.animation_data_create()
    armature.animation_data.action = action
    prepare_pose_bones(armature)
    cycle_duration = (frames[-1] - frames[0]) / bpy.context.scene.render.fps
    gait_speed = 3.0 if running else 1.5
    for frame, phase in zip(frames, phase_values):
        insert_pose_key(armature, frame, phase, running=running, idle=idle,
                        cycle_duration=cycle_duration, gait_speed=gait_speed)
    return action


def preview(armature, idle_action):
    scene = bpy.context.scene
    armature.animation_data.action = idle_action
    scene.frame_set(1)
    camera_data = bpy.data.cameras.new("KarinPreviewCamera")
    camera = bpy.data.objects.new("KarinPreviewCamera", camera_data)
    scene.collection.objects.link(camera)
    camera.location = (0, -5.5, 1.22)
    camera.rotation_euler = (math.pi / 2, 0, 0)
    camera_data.type = "ORTHO"
    camera_data.ortho_scale = 2.8
    scene.camera = camera
    light_data = bpy.data.lights.new("KarinPreviewLight", "AREA")
    light = bpy.data.objects.new("KarinPreviewLight", light_data)
    scene.collection.objects.link(light)
    light.location = (-3, -4, 4)
    light_data.energy = 500
    light_data.size = 4
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 720
    scene.render.resolution_y = 720
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.filepath = PREVIEW_PNG
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(camera, do_unlink=True)
    bpy.data.objects.remove(light, do_unlink=True)
    bpy.data.cameras.remove(camera_data)
    bpy.data.lights.remove(light_data)


def main():
    os.makedirs(OUTPUT_DIR, exist_ok=True)
    reset_scene()
    remap_textures()
    for obj in bpy.context.scene.objects:
        if obj.animation_data is not None:
            obj.animation_data_clear()
    for action in list(bpy.data.actions):
        bpy.data.actions.remove(action)
    meshes = [obj for obj in bpy.context.scene.objects if obj.type == "MESH"]
    armature = build_armature()

    flexible_names = {"body", "jacket", "sweater", "shoe"}
    for mesh in meshes:
        if mesh.name == "skirt":
            attach_rigid_mesh(mesh, armature, "pelvis")
        elif mesh.name in flexible_names:
            attach_weighted_mesh(mesh, armature)
        else:
            attach_head_mesh(mesh, armature)

    add_ik_constraints(armature)
    scene = bpy.context.scene
    scene.render.fps = 30
    scene.frame_start = 1
    create_action(armature, "Idle_Pockets", [1, 13, 25, 37, 49], [0, 0, 0, 0, 0], idle=True)
    walk_frames = list(range(1, 26))
    walk_phases = [2 * math.pi * index / 24 for index in range(25)]
    run_frames = list(range(1, 18))
    run_phases = [2 * math.pi * index / 16 for index in range(17)]
    create_action(armature, "Walk_Pockets", walk_frames, walk_phases)
    create_action(armature, "Run_Pockets", run_frames, run_phases, running=True)
    idle_action = bpy.data.actions["Idle_Pockets"]
    scene.frame_end = 49
    preview(armature, idle_action)

    bpy.ops.object.select_all(action="DESELECT")
    for obj in meshes:
        obj.select_set(True)
    armature.select_set(True)
    bpy.context.view_layer.objects.active = armature
    bpy.ops.wm.save_as_mainfile(filepath=OUTPUT_BLEND)
    bpy.ops.export_scene.fbx(
        filepath=OUTPUT_FBX,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        use_mesh_modifiers=True,
        use_armature_deform_only=False,
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=True,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
        path_mode="RELATIVE",
        embed_textures=False,
        axis_forward="-Z",
        axis_up="Y",
    )
    print("Created", OUTPUT_BLEND)
    print("Created", OUTPUT_FBX)
    print("Weighted meshes:", [mesh.name for mesh in meshes if mesh.vertex_groups])
    print("Actions:", [action.name for action in bpy.data.actions])


if __name__ == "__main__":
    main()
