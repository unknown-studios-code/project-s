"""Poses the player's skeleton from directions and targets, and writes the poses to its bones.

author-clips.py imports this in Blender. A pose is written in the character's frame: r to its right, f to its front, u
up, in meters from the point between its feet, with yaw clockwise from above, pitch leaning forward and roll leaning
right, in degrees. Each bone gets the turn that takes it from the rest pose to the pose, as a rotation in that
frame, so nothing here depends on the bones' own axes, which differ between the left and the right side.
"""

import math

import bpy
import numpy as np
from mathutils import Matrix

# The character faces -Y in Blender with its left on +X.
TO_BLENDER = np.diag([-1.0, -1.0, 1.0])

RIGHT = np.array([1.0, 0.0, 0.0])
FRONT = np.array([0.0, 1.0, 0.0])
UP = np.array([0.0, 0.0, 1.0])

SPINE_SHARES = {'Spine_01': 0.3, 'Spine_02': 0.65, 'Spine_03': 1.0}
MAXIMUM_WRIST_DEGREES = 60.0
MAXIMUM_TWIST_DEGREES = 160.0
MAXIMUM_REACH = 0.997


def unit(vector):
    return np.asarray(vector, float) / max(np.linalg.norm(vector), 1e-9)


def direction(yaw, pitch):
    """The direction a yaw and a pitch point at; here a positive pitch points up."""
    a, b = math.radians(yaw), math.radians(pitch)
    return np.array([math.sin(a) * math.cos(b), math.cos(a) * math.cos(b), math.sin(b)])


def about(axis, degrees):
    """A right-handed rotation about an axis."""
    x, y, z = unit(axis)
    a = math.radians(degrees)
    skew = np.array([[0, -z, y], [z, 0, -x], [-y, x, 0]])
    return np.eye(3) + math.sin(a) * skew + (1 - math.cos(a)) * skew @ skew


def turn(yaw=0.0, pitch=0.0, roll=0.0):
    return about(UP, -yaw) @ about(RIGHT, -pitch) @ about(FRONT, roll)


def rotation_vector(matrix):
    angle = math.acos(np.clip((np.trace(matrix) - 1) / 2, -1, 1))
    if angle < 1e-7:
        return np.zeros(3)
    axis = np.array([matrix[2, 1] - matrix[1, 2], matrix[0, 2] - matrix[2, 0], matrix[1, 0] - matrix[0, 1]])
    return unit(axis) * angle


def share(start, end, amount):
    """The rotation part of the way from one to another."""
    vector = rotation_vector(end @ start.T)
    angle = np.linalg.norm(vector)
    return start if angle < 1e-7 else about(vector, math.degrees(angle * amount)) @ start


def basis(along, normal):
    first = unit(along)
    second = unit(normal - first * np.dot(normal, first))
    return np.column_stack([first, second, np.cross(first, second)])


def split_twist(rotation, axis):
    """Splits a rotation into swing @ twist, the twist about the axis. Returns the swing and the twist's degrees."""
    vector = rotation_vector(rotation)
    half = np.linalg.norm(vector) / 2
    w = math.cos(half)
    along = np.dot(unit(vector), axis) * math.sin(half) if half > 1e-7 else 0.0
    degrees = math.degrees(2 * math.atan2(along, w))
    degrees = (degrees + 180) % 360 - 180
    return rotation @ about(axis, degrees).T, degrees


class Rig:
    """The skeleton at rest, and the solver that turns a pose into bone rotations."""

    def __init__(self, armature):
        self.armature = armature
        self.world = np.array(armature.matrix_world.to_3x3())
        self.bones = [bone.name for bone in armature.data.bones]
        self.parent = {bone.name: bone.parent.name if bone.parent else None for bone in armature.data.bones}
        self.rest = {
            bone.name: TO_BLENDER @ self.world @ np.array(bone.head_local) for bone in armature.data.bones
        }
        self.warnings = {}

    def warn(self, problem, amount):
        self.warnings[problem] = max(amount, self.warnings.get(problem, 0.0))

    def offset(self, start, end):
        return self.rest[end] - self.rest[start]

    def solve(self, pose):
        """Returns the turn from rest of every bone, and where every bone's head is."""
        turns, heads = {}, {}
        hips, chest, head = pose['hips'], pose['chest'], pose['head']
        turns['Hips'] = turn(*hips['turn'])
        heads['Hips'] = self.rest['Hips'] + np.asarray(hips['shift'], float)

        chest_turn = turn(*chest['turn'])
        for name, amount in SPINE_SHARES.items():
            turns[name] = share(turns['Hips'], chest_turn, amount)
        head_turn = turn(*head['turn'])
        turns['Neck'] = share(chest_turn, head_turn, 0.4)
        turns['Head'] = head_turn
        self.place(turns, heads)

        self.solve_arm(turns, heads, 'R', pose['right_hand'])
        self.solve_arm(turns, heads, 'L', pose['left_hand'])
        self.solve_leg(turns, heads, 'R', pose['right_foot'])
        self.solve_leg(turns, heads, 'L', pose['left_foot'])
        self.place(turns, heads)
        return turns, heads

    def place(self, turns, heads):
        """Gives every bone its parent's turn when it has none of its own, and puts it at the end of its parent."""
        for name in self.bones:
            parent = self.parent[name]
            if parent is None:
                continue
            turns.setdefault(name, turns[parent])
            heads[name] = heads[parent] + turns[parent] @ self.offset(parent, name)

    def follow(self, turns, heads, name):
        """Moves everything below a bone after its turn changed, so the next limb starts from the right place."""
        for child in self.bones:
            if self.parent[child] == name:
                turns[child] = turns[name]
                heads[child] = heads[name] + turns[name] @ self.offset(name, child)
                self.follow(turns, heads, child)

    def solve_arm(self, turns, heads, side, hand):
        clavicle, upper, lower, wrist = (f'{part}_{side}' for part in ('Clavicle', 'Shoulder', 'Elbow', 'Hand'))
        sign = 1.0 if side == 'R' else -1.0
        chest = turns['Spine_03']
        target = np.asarray(hand['at'], float)
        if hand.get('in_chest', False):
            target = heads['Spine_03'] + chest @ (target - self.rest['Spine_03'])

        # The collarbone follows part of the arm: up when the hand is over the shoulder, forward when it reaches out.
        reach = chest.T @ unit(target - heads[upper])
        lift = np.clip(reach[2], -0.2, 1.0) * 22
        advance = np.clip(reach[1], -0.6, 1.0) * 14
        turns[clavicle] = chest @ about(FRONT, -sign * lift) @ about(UP, sign * advance)
        self.follow(turns, heads, clavicle)

        shoulder = heads[upper]
        pole = np.asarray(hand['elbow'], float)
        if hand.get('in_chest', False):
            pole = chest @ pole
        elbow, target = self.bend(shoulder, target, pole, (upper, lower, wrist))
        hinge = sign * UP
        normal = np.cross(elbow - shoulder, target - elbow)
        if np.linalg.norm(normal) < 1e-5:
            normal = np.cross(pole, target - shoulder)
        turns[upper] = basis(elbow - shoulder, normal) @ basis(self.offset(upper, lower), hinge).T
        forearm = basis(target - elbow, normal) @ basis(self.offset(lower, wrist), hinge).T

        wanted = self.hand_turn(side, hand, chest, unit(target - elbow))
        axis = unit(self.offset(lower, wrist))
        swing, twist = split_twist(forearm.T @ wanted, axis)
        vector = rotation_vector(swing)
        bend = math.degrees(np.linalg.norm(vector))
        if bend > MAXIMUM_WRIST_DEGREES:
            self.warn(f'{wrist} is held back from bending this many degrees', bend)
            swing = about(vector, MAXIMUM_WRIST_DEGREES)
        if abs(twist) > MAXIMUM_TWIST_DEGREES:
            self.warn(f'{lower} twists this many degrees', abs(twist))
        # The hand has no twist of its own on a humanoid: the forearm carries it.
        self.follow(turns, heads, upper)
        turns[lower] = forearm @ about(axis, twist)
        self.follow(turns, heads, lower)
        turns[wrist] = forearm @ swing @ about(axis, twist)
        self.follow(turns, heads, wrist)
        self.curl(turns, heads, side, turns[wrist], hand.get('curl', 60.0))

    def hand_turn(self, side, hand, chest, forearm):
        sign = 1.0 if side == 'R' else -1.0
        fingers = sign * RIGHT
        if 'blade' in hand:
            # The grip lies across the palm, tipped toward the fingers as a hand closes on a handle.
            blade = unit(hand['blade'])
            if hand.get('in_chest', False):
                blade = chest @ blade
            grip = unit(FRONT * math.cos(math.radians(25)) + fingers * math.sin(math.radians(25)))
            edge = np.asarray(hand['edge'], float) if 'edge' in hand else forearm
            return basis(blade, edge) @ basis(grip, fingers).T
        return basis(forearm, chest @ np.asarray(hand['palm'], float)) @ basis(fingers, -UP).T

    def curl(self, turns, heads, side, hand, degrees):
        """Closes the fingers around the palm, a fist at about 75 degrees a joint."""
        sign = 1.0 if side == 'R' else -1.0
        suffix = '_1' if side == 'R' else ''
        # The humanoid has no muscle for Finger_01, so the outer fingers bend from their second joint.
        for finger, first in (('Finger', 2), ('IndexFinger', 1)):
            for joint in range(3):
                name = f'{finger}_0{first + joint}{suffix}'
                turns[name] = hand @ about(FRONT, sign * degrees * (joint + 1))
                self.follow(turns, heads, name)
        for joint in range(1, 4):
            name = f'Thumb_0{joint}{suffix}'
            closed = about(UP, sign * -degrees * 0.35) @ about(FRONT, sign * degrees * 0.5 * joint)
            turns[name] = hand @ closed
            self.follow(turns, heads, name)

    def solve_leg(self, turns, heads, side, foot):
        upper, lower, ankle, ball = (f'{part}_{side}' for part in ('UpperLeg', 'LowerLeg', 'Ankle', 'Ball'))
        yaw, pitch = foot.get('yaw', 0.0), foot.get('pitch', 0.0)
        flat = turn(yaw)
        sole = turn(yaw, pitch, foot.get('roll', 0.0))
        to_ball = self.offset(ankle, ball)
        ground = np.array([foot['at'][0], foot['at'][1], foot.get('lift', 0.0)])
        if pitch >= 0:
            target = ground + UP * self.rest[ball][2] - sole @ to_ball
        else:
            # Toes up: the foot turns on its heel, which stays where it would be with the foot flat.
            heel = np.array([0.0, -0.05, -self.rest[ankle][2]])
            target = ground + flat @ ((heel - to_ball) * np.array([1, 1, 0])) - sole @ heel
        hip = heads[upper]
        pole = np.asarray(foot.get('knee', direction(yaw, 0)), float)
        knee, target = self.bend(hip, target, pole, (upper, lower, ankle))
        normal = np.cross(knee - hip, target - knee)
        if np.linalg.norm(normal) < 1e-5:
            normal = np.cross(direction(yaw, 0), target - hip)
        turns[upper] = basis(knee - hip, normal) @ basis(self.offset(upper, lower), -RIGHT).T
        self.follow(turns, heads, upper)
        turns[lower] = basis(target - knee, normal) @ basis(self.offset(lower, ankle), -RIGHT).T
        self.follow(turns, heads, lower)
        turns[ankle] = sole
        self.follow(turns, heads, ankle)
        # The toes stay flat while the heel rises, and follow the foot when it is in the air.
        turns[ball] = share(sole, turn(yaw, min(pitch, 0.0)), foot.get('toes_flat', 1.0))
        self.follow(turns, heads, ball)

    def bend(self, start, target, pole, chain):
        """Places the middle joint of a two-bone limb on the side the pole points at. Returns it and the point reached."""
        first, second = np.linalg.norm(self.offset(*chain[:2])), np.linalg.norm(self.offset(*chain[1:]))
        span = target - start
        distance = np.linalg.norm(span)
        limit = (first + second) * MAXIMUM_REACH
        if distance > limit:
            self.warn(f'{chain[2]} is out of reach by this many centimeters', 100 * (distance - limit))
            distance = limit
        along = unit(span)
        side = unit(pole - along * np.dot(pole, along))
        cosine = np.clip((first**2 + distance**2 - second**2) / (2 * first * distance), -1, 1)
        middle = start + along * first * cosine + side * first * math.sqrt(1 - cosine**2)
        return middle, start + along * distance

    def key(self, turns, heads, frame):
        """Keys a solved pose on the armature's bones."""
        inverse = self.world.T
        posed = {}
        for name in self.bones:
            pose_bone = self.armature.pose.bones[name]
            rest = pose_bone.bone.matrix_local
            rotation = inverse @ TO_BLENDER @ turns[name] @ TO_BLENDER @ self.world @ np.array(rest.to_3x3())
            head = inverse @ TO_BLENDER @ heads[name]
            matrix = Matrix.Translation(head) @ Matrix(rotation.tolist()).to_4x4()
            posed[name] = matrix
            parent = self.parent[name]
            if parent is None:
                local = rest.inverted() @ matrix
            else:
                rest_local = pose_bone.parent.bone.matrix_local.inverted() @ rest
                local = rest_local.inverted() @ posed[parent].inverted() @ matrix
            rotation_quaternion = local.to_quaternion()
            pose_bone.rotation_mode = 'QUATERNION'
            if frame > 0 and pose_bone.rotation_quaternion.dot(rotation_quaternion) < 0:
                rotation_quaternion.negate()
            pose_bone.rotation_quaternion = rotation_quaternion
            pose_bone.keyframe_insert('rotation_quaternion', frame=frame)
            if parent is None:
                pose_bone.location = local.to_translation()
                pose_bone.keyframe_insert('location', frame=frame)


def load(character):
    """Loads the character into an empty scene and returns its rig."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=character)
    armature = next(item for item in bpy.data.objects if item.type == 'ARMATURE')
    return Rig(armature)
