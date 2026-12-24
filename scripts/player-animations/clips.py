"""The player's clips: what the body does over time, as poses for rig.py. author-clips.py imports this in Blender.

Every clip is a function from its normalized time (0 to 1) to a pose, in the frame rig.py describes. The numbers are
meters and degrees. A key table lists (time, value) pairs; between keys the value eases without overshooting them.
"""

import math

import numpy as np

from rig import direction, turn

RUN_SPEED = 5.0
LEFT, RIGHT = -1.0, 1.0

# The normalized marks the game plays the attack by, whatever the server's timings: the blade crosses the front of the
# character on the first, as the hitbox opens, and the hitbox closes on the second. SwingClipTime.cs holds the same two.
STRIKE_MARK = 0.55
ACTIVE_END_MARK = 0.65

# How far the runs turn the pelvis toward the way they go: sideways, and between that and the front or the back.
SIDE_PELVIS, DIAGONAL_PELVIS = 48, 40
MAXIMUM_BACK_TWIST = 75


def smooth(value):
    value = min(max(value, 0.0), 1.0)
    return value * value * (3 - 2 * value)


class Track:
    """Values keyed over time. Between keys it follows a monotone cubic, so it eases in and out of every held pose."""

    def __init__(self, *keys, loop=False):
        times = [key[0] for key in keys]
        values = [np.atleast_1d(np.asarray(key[1], float)) for key in keys]
        self.scalar = np.ndim(keys[0][1]) == 0
        if loop:
            times = [times[-2] - 1] + times + [times[1] + 1]
            values = [values[-2]] + values + [values[1]]
        self.times, self.values = np.array(times), np.array(values)
        steps = np.diff(self.times)[:, None]
        slopes = np.diff(self.values, axis=0) / steps
        tangents = np.zeros_like(self.values)
        for i in range(1, len(times) - 1):
            before, after = slopes[i - 1], slopes[i]
            weight_before, weight_after = 2 * steps[i] + steps[i - 1], steps[i] + 2 * steps[i - 1]
            same = before * after > 0
            with np.errstate(divide='ignore', invalid='ignore'):
                mean = (weight_before + weight_after) / (weight_before / before + weight_after / after)
            tangents[i] = np.where(same, mean, 0)
        self.tangents = tangents

    def __call__(self, time):
        i = int(np.clip(np.searchsorted(self.times, time, side='right') - 1, 0, len(self.times) - 2))
        width = self.times[i + 1] - self.times[i]
        x = np.clip((time - self.times[i]) / width, 0, 1)
        value = (
            (1 + 2 * x) * (1 - x) ** 2 * self.values[i]
            + x * (1 - x) ** 2 * width * self.tangents[i]
            + x * x * (3 - 2 * x) * self.values[i + 1]
            + x * x * (x - 1) * width * self.tangents[i + 1]
        )
        return float(value[0]) if self.scalar else value


def wave(time, cycles=1.0, phase=0.0):
    return math.sin(2 * math.pi * (cycles * time + phase))


def around(bearing, radius, height):
    """A point at a bearing (clockwise from the front) and a distance from the character's axis."""
    a = math.radians(bearing)
    return np.array([radius * math.sin(a), radius * math.cos(a), height])


# Idle: a guard with the sword ready.


def ready(breath=0.0, sway=0.0):
    """The guard every other clip starts from or returns to. Breath and sway are -1 to 1."""
    return {
        'hips': {'turn': (18, 2, 0 + 0.6 * sway), 'shift': (0.012 * sway, -0.02, -0.085 + 0.006 * breath)},
        'chest': {'turn': (14, 6 - 1.8 * breath, 0.8 * sway)},
        'head': {'turn': (0, 3 - 0.8 * breath, 0)},
        'right_hand': {
            'at': (0.27 + 0.004 * sway, 0.27, 1.0 + 0.014 * breath),
            'blade': direction(-14 + 1.5 * sway, 48 + 2.0 * breath),
            'edge': (-0.2, 0.7, -0.7),
            'elbow': (0.75, -0.6, -0.6),
        },
        'left_hand': {
            'at': (-0.23, 0.27 + 0.006 * sway, 1.1 + 0.016 * breath),
            'palm': (0.85, -0.1, -0.5),
            'elbow': (-0.75, -0.35, -0.7),
            'curl': 45,
        },
        'left_foot': {'at': (-0.15, 0.25), 'yaw': -4},
        'right_foot': {'at': (0.17, -0.12), 'yaw': 42},
    }


def idle(time):
    return ready(breath=wave(time), sway=wave(time, phase=0.2))


# Run: one cycle, the same steps in any direction.


class Gait:
    """The steps of a run toward one bearing, in place: the planted foot moves back exactly as fast as the body runs."""

    def __init__(self, bearing, seconds, stance, reach, lift, kick):
        self.along = direction(bearing, 0)
        self.seconds, self.stance, self.reach = seconds, stance, reach
        self.lift, self.kick = lift, kick
        self.stride = RUN_SPEED * seconds * stance

    def foot(self, phase):
        """How far the foot is ahead of the hips along the run, how high and how pitched, at a phase from its landing."""
        phase %= 1.0
        if phase < self.stance:
            x = phase / self.stance
            pitch = Track((0, -4), (0.18, 0), (0.55, 0), (1, 48))(x)
            return self.reach - self.stride * x, 0.0, pitch
        x = (phase - self.stance) / (1 - self.stance)
        # Leaves and lands at the ground's speed, so the foot does not skid as it touches down.
        speed = -RUN_SPEED * self.seconds * (1 - self.stance)
        back = self.reach - self.stride
        ahead = (
            (1 + 2 * x) * (1 - x) ** 2 * back
            + x * (1 - x) ** 2 * speed
            + x * x * (3 - 2 * x) * self.reach
            + x * x * (x - 1) * speed
        )
        # It leaves and meets the ground briskly: a foot that skims it looks like it slips.
        height = Track((0, 0), (0.07, 0.055), (0.3, self.kick), (0.62, self.lift), (0.92, 0.055), (1, 0))(x)
        pitch = Track((0, 48), (0.25, 70), (0.6, 22), (0.86, -12), (1, -4))(x)
        return ahead, height, pitch


def run(bearing, pelvis, seconds, stance, reach, lift, kick, lean, backward=False):
    """A run toward a bearing with the pelvis turned part of the way there and the chest kept to the front."""
    gait = Gait(bearing, seconds, stance, reach, lift, kick)
    across = direction(pelvis + 90, 0)
    tilt = direction(bearing, 0) * lean

    def pose(time):
        # Left foot lands at 0, right foot half a cycle later; the hips are lowest over each planted foot.
        middle = stance / 2
        bounce = -math.cos(4 * math.pi * (time - middle))
        stride = math.cos(2 * math.pi * (time - 0.02))
        weight = math.cos(2 * math.pi * (time - middle))
        feet = {}
        for name, side, phase in (('left_foot', LEFT, time), ('right_foot', RIGHT, time + 0.5)):
            ahead, height, pitch = gait.foot(phase)
            place = gait.along * ahead + across * side * 0.075
            # A foot that runs backward lands on its toes and does not roll over them.
            pitch = (20 + 0.35 * max(pitch, 0)) if backward else pitch
            yaw = pelvis + side * 4
            feet[name] = {
                'at': place[:2],
                'lift': height,
                'yaw': yaw,
                'pitch': pitch,
                'knee': direction(yaw + side * 4, 0),
                'toes_flat': 1.0 if height < 0.02 else smooth(1 - height / 0.12),
            }

        swing = stride * (-1 if backward else 1)
        hips_shift = -across * 0.018 * weight + np.array([0, 0, -0.105 + 0.03 * bounce])
        chest_yaw = pelvis * 0.12 + 11 * swing
        return {
            'hips': {
                'turn': (pelvis - 9 * swing, 0.45 * tilt[1], 0.45 * tilt[0] + 3.0 * weight),
                'shift': hips_shift,
            },
            'chest': {'turn': (chest_yaw, tilt[1] + 1.5 * bounce, tilt[0] - 1.5 * weight)},
            'head': {'turn': (0, 0.35 * tilt[1] + 1.0 * bounce, 0.25 * tilt[0])},
            'right_hand': {
                'in_chest': True,
                'at': (0.33 - 0.05 * swing, 0.13 - 0.17 * swing, 1.0 - 0.05 * swing + 0.02 * bounce),
                'blade': direction(16 + 6 * swing, 52 + 13 * swing - 4 * bounce),
                'elbow': (0.55, -1.0, -0.35),
            },
            'left_hand': {
                'in_chest': True,
                'at': (-0.24 + 0.1 * max(swing, 0), 0.12 + 0.24 * swing, 1.09 + 0.13 * swing + 0.02 * bounce),
                'palm': (1.0, 0.0, -0.15),
                'elbow': (-0.45, -1.0, -0.4),
                'curl': 62,
            },
            **feet,
        }

    return pose


# Attack: a slash from over the right shoulder down to the left hip.


def attack(pelvis=None):
    """The slash. With a pelvis bearing, the same slash over legs that run that way: only its upper body is played."""
    s, a = STRIKE_MARK, ACTIVE_END_MARK
    hips_turn = Track(
        (0, (18, 2, 0)),
        (0.14, (32, -3, 2)),
        (0.42, (40, -5, 3)),
        (0.5, (14, 6, 0)),
        (s, (-6, 10, -2)),
        (a, (-24, 13, -3)),
        (0.74, (-28, 12, -3)),
        (1, (18, 2, 0)),
    )
    hips_shift = Track(
        (0, (0, -0.02, -0.085)),
        (0.14, (0.03, -0.09, -0.11)),
        (0.42, (0.035, -0.13, -0.15)),
        (0.49, (0.01, 0.04, -0.13)),
        (s, (-0.01, 0.16, -0.17)),
        (a, (-0.03, 0.2, -0.2)),
        (0.76, (-0.03, 0.18, -0.19)),
        (1, (0, -0.02, -0.085)),
    )
    chest_keys = [
        (0, (14, 6, 0)),
        (0.14, (54, -4, 5)),
        (0.42, (72, -9, 8)),
        (0.5, (38, 4, 4)),
        (s, (2, 17, -3)),
        (a, (-44, 26, -8)),
        (0.74, (-54, 25, -8)),
        (1, (14, 6, 0)),
    ]
    if pelvis is not None:
        # A back twists only so far from the hips, so the coil is cut short on the side the legs turn away from.
        hips_turn = Track((0, (pelvis, 4, 0)), (1, (pelvis, 4, 0)))
        limit = MAXIMUM_BACK_TWIST
        chest_keys = [
            (time, (min(max(yaw, pelvis - limit), pelvis + limit), pitch, roll))
            for time, (yaw, pitch, roll) in chest_keys
        ]
    chest_turn = Track(*chest_keys)
    head_turn = Track(
        (0, (0, 3, 0)),
        (0.15, (4, 2, -2)),
        (0.42, (6, 4, -4)),
        (s, (0, 8, 0)),
        (0.72, (-8, 9, 0)),
        (1, (0, 3, 0)),
    )
    # The sword hand, as a bearing around the body, a distance from its axis and a height.
    hand = Track(
        (0, (45, 0.38, 1.0)),
        (0.08, (72, 0.4, 1.28)),
        (0.17, (112, 0.36, 1.56)),
        (0.42, (130, 0.38, 1.63)),
        (0.48, (100, 0.5, 1.53)),
        (s, (4, 0.8, 1.17)),
        (0.6, (-36, 0.7, 0.92)),
        (a, (-54, 0.55, 0.8)),
        (0.74, (-66, 0.45, 0.76)),
        (0.88, (-10, 0.42, 0.86)),
        (1, (45, 0.38, 1.0)),
    )
    # The blade, as the bearing it points at and how far up.
    blade = Track(
        (0, (-14, 48)),
        (0.08, (30, 74)),
        (0.17, (112, 64)),
        (0.42, (148, 42)),
        (0.48, (120, 34)),
        (s, (-0.5, 2)),
        (0.6, (-72, -16)),
        (a, (-112, -24)),
        (0.74, (-130, -22)),
        (0.88, (-60, 14)),
        (1, (-14, 48)),
    )
    # The way the sharp edge faces: down in the guard, and along the cut from the strike on.
    edge = Track(
        (0, (-0.2, 0.7, -0.7)),
        (0.08, (-0.45, 0.85, -0.2)),
        (0.17, (-0.2, 0.9, 0.3)),
        (0.42, (0.1, 0.8, 0.6)),
        (0.48, (0.2, 0.9, 0.4)),
        (s, (-0.87, 0.0, -0.5)),
        (0.6, (-0.1, -0.85, -0.5)),
        (a, (0.5, -0.5, -0.7)),
        (0.74, (0.6, -0.2, -0.8)),
        (0.88, (-0.2, 0.1, -1.0)),
        (1, (-0.2, 0.7, -0.7)),
    )
    elbow = Track(
        (0, (0.75, -0.6, -0.6)),
        (0.2, (0.8, -0.2, -0.3)),
        (0.42, (0.9, -0.1, 0.0)),
        (s, (0.9, -0.1, -0.5)),
        (a, (0.5, 0.5, -0.4)),
        (0.74, (0.5, 0.5, -0.4)),
        (1, (0.75, -0.6, -0.6)),
    )
    left = Track(
        (0, (-0.23, 0.27, 1.1)),
        (0.15, (-0.16, 0.5, 1.3)),
        (0.42, (-0.08, 0.56, 1.32)),
        (0.5, (-0.24, 0.4, 1.18)),
        (s, (-0.38, 0.14, 1.05)),
        (a, (-0.44, -0.08, 1.0)),
        (0.76, (-0.42, -0.08, 1.0)),
        (1, (-0.23, 0.27, 1.1)),
    )
    # The front foot steps into the strike and lands with it, then steps back into the guard.
    step = Track((0, 0.25), (0.42, 0.25), (s, 0.5), (0.8, 0.5), (0.95, 0.25), (1, 0.25))
    step_height = Track((0, 0), (0.42, 0), (0.49, 0.07), (s, 0), (0.8, 0), (0.88, 0.035), (0.95, 0), (1, 0))
    front_pitch = Track((0, 0), (0.42, 0), (0.5, -14), (s, 0), (0.8, 0), (0.87, 10), (0.95, 0), (1, 0))
    back_heel = Track((0, 0), (0.42, 0), (s, 34), (0.76, 38), (1, 0))
    back_yaw = Track((0, 42), (0.42, 46), (s, 24), (0.74, 18), (1, 42))

    def pose(time):
        return {
            'hips': {'turn': hips_turn(time), 'shift': hips_shift(time)},
            'chest': {'turn': chest_turn(time)},
            'head': {'turn': head_turn(time)},
            'right_hand': {
                'at': around(*hand(time)),
                'blade': direction(*blade(time)),
                'edge': edge(time),
                'elbow': elbow(time),
            },
            'left_hand': {
                'at': left(time),
                'palm': (0.85, -0.1, -0.5),
                'elbow': (-0.75, -0.35, -0.7),
                'curl': 45,
            },
            'left_foot': {
                'at': (-0.15, step(time)),
                'lift': step_height(time),
                'yaw': -4,
                'pitch': front_pitch(time),
            },
            'right_foot': {'at': (0.17, -0.12), 'yaw': back_yaw(time), 'pitch': back_heel(time)},
        }

    return pose


# Dodge: a low dash, the same body in any direction.


def dodge(bearing, pelvis, lean):
    along = direction(bearing, 0)
    across = direction(pelvis + 90, 0)
    tilt = along * lean
    low = Track((0, -0.12), (0.14, -0.3), (0.35, -0.27), (0.7, -0.28), (0.86, -0.33), (1, -0.2))
    lean_in = Track((0, 0.2), (0.14, 0.9), (0.4, 1.0), (0.75, 0.75), (1, 0.15))
    turned = Track((0, 0.35), (0.16, 1), (0.75, 1), (1, 0.35))
    # The foot on the dashing side reaches out first; the other pushes off and trails.
    lead_ahead = Track((0, 0.12), (0.2, 0.42), (0.6, 0.5), (0.85, 0.42), (1, 0.2))
    lead_height = Track((0, 0), (0.2, 0.12), (0.55, 0.13), (0.84, 0), (1, 0))
    trail_ahead = Track((0, -0.2), (0.16, -0.42), (0.55, -0.52), (0.85, -0.3), (1, -0.18))
    trail_height = Track((0, 0), (0.14, 0), (0.45, 0.16), (0.88, 0.02), (1, 0))
    trail_pitch = Track((0, 10), (0.14, 48), (0.5, 60), (0.88, 25), (1, 5))
    lead_pitch = Track((0, 0), (0.3, -12), (0.8, -8), (0.9, 0), (1, 0))
    sword_hand = Track(
        (0, (0.3, 0.2, 1.04)),
        (0.2, (0.38, 0.0, 1.02)),
        (0.7, (0.38, -0.03, 1.02)),
        (1, (0.29, 0.22, 1.02)),
    )
    blade = Track((0, (0, 46)), (0.22, (84, 16)), (0.7, (88, 12)), (1, (-6, 42)))
    free_hand = Track(
        (0, (-0.24, 0.22, 1.1)),
        (0.2, (-0.2, 0.36, 1.22)),
        (0.7, (-0.2, 0.36, 1.2)),
        (1, (-0.23, 0.25, 1.1)),
    )

    def pose(time):
        amount, facing = lean_in(time), pelvis * turned(time)
        chest_yaw = 0.3 * facing + 10 * (1 - turned(time))
        leads_left = np.dot(along, direction(pelvis + 90, 0)) <= 0
        feet = {}
        for name, side in (('left_foot', LEFT), ('right_foot', RIGHT)):
            leads = leads_left == (side == LEFT)
            ahead = (lead_ahead if leads else trail_ahead)(time)
            height = (lead_height if leads else trail_height)(time)
            pitch = (lead_pitch if leads else trail_pitch)(time)
            yaw = facing + side * 8
            feet[name] = {
                'at': (along * ahead + across * side * 0.1)[:2],
                'lift': height,
                'yaw': yaw,
                'pitch': pitch,
                'knee': direction(yaw + side * 10, 0),
            }
        chest = (chest_yaw, 10 + tilt[1] * amount, tilt[0] * amount)
        return {
            'hips': {
                'turn': (facing, 0.5 * tilt[1] * amount, 0.5 * tilt[0] * amount),
                'shift': np.array([0, 0, low(time)]) - along * 0.03 * amount,
            },
            'chest': {'turn': chest},
            'head': {'turn': (0, 4 + 0.3 * tilt[1] * amount, 0.2 * tilt[0] * amount)},
            'right_hand': {
                'in_chest': True,
                'at': sword_hand(time),
                # The blade trails outward, level with the ground however far the chest leans.
                'blade': turn(*chest).T @ direction(*blade(time)),
                'elbow': (0.7, -0.8, -0.3),
            },
            'left_hand': {
                'in_chest': True,
                'at': free_hand(time),
                'palm': (0.85, -0.1, -0.5),
                'elbow': (-0.85, -0.3, -0.5),
                'curl': 50,
            },
            **feet,
        }

    return pose


# Jump: from the push off the ground to the reach for it, the same body in any direction.


def jump(bearing, pelvis, lean, stride):
    """A jump toward a bearing. The game raises the body by itself, so the clip only moves the limbs around the hips.

    The stride is how far the legs split along the way: none for a jump on the spot, one for a leap out of a run.
    """
    along = direction(bearing, 0)
    across = direction(pelvis + 90, 0)
    tilt = along * lean
    # Stretched as it leaves the ground, gathered at the top, and bent again as it lands.
    low = Track((0, -0.1), (0.08, 0.02), (0.45, -0.03), (0.8, 0.0), (1, -0.1))
    lean_in = Track((0, 0.8), (0.12, 0.3), (0.45, 1.0), (0.8, 0.9), (1, 1.1))
    # Each foot, as how far it is ahead of the hips and how high. On the spot both tuck up, one a little higher.
    lead_ahead = Track((0, 0.06), (0.1, 0.0), (0.45, 0.16), (0.8, 0.1), (1, 0.12))
    trail_ahead = Track((0, -0.1), (0.1, -0.1), (0.45, -0.1), (0.8, -0.08), (1, -0.1))
    lead_leap = Track((0, 0.0), (0.18, 0.3), (0.45, 0.36), (0.8, 0.24), (1, 0.06))
    trail_leap = Track((0, -0.2), (0.14, -0.36), (0.45, -0.34), (0.8, -0.18), (1, -0.06))
    lead_height = Track((0, 0), (0.09, 0.03), (0.4, 0.34), (0.62, 0.3), (0.88, 0.05), (1, 0))
    trail_height = Track((0, 0), (0.1, 0.05), (0.45, 0.26), (0.66, 0.22), (0.9, 0.04), (1, 0))
    lead_pitch = Track((0, 0), (0.09, 48), (0.4, 22), (0.75, 4), (0.92, 10), (1, 0))
    trail_pitch = Track((0, 20), (0.1, 58), (0.45, 50), (0.75, 26), (0.92, 16), (1, 4))
    # The arms swing up with the push and open for balance on the way down.
    sword_hand = Track(
        (0, (0.29, 0.18, 0.98)),
        (0.16, (0.36, 0.2, 1.16)),
        (0.5, (0.42, 0.1, 1.12)),
        (0.82, (0.44, 0.08, 1.16)),
        (1, (0.29, 0.24, 1.0)),
    )
    blade = Track((0, (-6, 40)), (0.2, (24, 56)), (0.6, (42, 44)), (0.85, (36, 48)), (1, (-10, 44)))
    free_hand = Track(
        (0, (-0.25, 0.1, 1.02)),
        (0.16, (-0.3, 0.34, 1.32)),
        (0.5, (-0.42, 0.22, 1.26)),
        (0.82, (-0.48, 0.12, 1.28)),
        (1, (-0.25, 0.25, 1.08)),
    )

    def pose(time):
        amount = lean_in(time)
        leads_left = np.dot(along, across) <= 0
        feet = {}
        for name, side in (('left_foot', LEFT), ('right_foot', RIGHT)):
            leads = leads_left == (side == LEFT)
            ahead = (lead_ahead if leads else trail_ahead)(time)
            leap = (lead_leap if leads else trail_leap)(time)
            yaw = pelvis + side * 7
            feet[name] = {
                'at': (direction(pelvis, 0) * ahead * (1 - stride) + along * leap * stride + across * side * 0.11)[:2],
                'lift': (lead_height if leads else trail_height)(time),
                'yaw': yaw,
                'pitch': (lead_pitch if leads else trail_pitch)(time),
                'knee': direction(yaw + side * 8, 0),
            }
        return {
            'hips': {
                'turn': (pelvis, 0.4 * tilt[1] * amount + 4, 0.4 * tilt[0] * amount),
                'shift': (0, 0, low(time)),
            },
            'chest': {'turn': (0.2 * pelvis, 6 + 8 * amount + tilt[1] * amount, tilt[0] * amount)},
            'head': {'turn': (0, 2 + 0.3 * tilt[1] * amount, 0.2 * tilt[0] * amount)},
            'right_hand': {
                'in_chest': True,
                'at': sword_hand(time),
                'blade': direction(*blade(time)),
                'elbow': (0.75, -0.7, -0.4),
            },
            'left_hand': {
                'in_chest': True,
                'at': free_hand(time),
                'palm': (0.85, -0.1, -0.5),
                'elbow': (-0.85, -0.4, -0.4),
                'curl': 40,
            },
            **feet,
        }

    return pose


# Hit: added on top of whatever the body is doing.


def hit(time):
    """A blow to the chest: the torso snaps back and twists, and recovers. It starts and ends on the guard."""
    pain = Track((0, 0), (0.16, 1), (0.3, 0.82), (0.62, 0.12), (0.8, -0.08), (1, 0))(time)
    late = Track((0, 0), (0.1, -0.15), (0.26, 1), (0.6, 0.2), (1, 0))(time)
    pose = ready()
    yaw, pitch, roll = pose['chest']['turn']
    pose['chest']['turn'] = (yaw + 24 * pain, pitch - 30 * pain, roll + 8 * pain)
    pose['hips']['turn'] = (18 + 5 * pain, 2 - 7 * pain, 2 * pain)
    pose['hips']['shift'] = (0, -0.02 - 0.06 * pain, -0.085 - 0.03 * pain)
    pose['head']['turn'] = (12 * late, 3 - 22 * late + 10 * pain, 8 * late)
    pose['right_hand']['at'] = np.array([0.27, 0.27, 1.0]) + np.array([0.12, -0.1, 0.05]) * pain
    pose['right_hand']['blade'] = direction(-14 + 22 * pain, 48 + 18 * late)
    pose['left_hand']['at'] = np.array([-0.23, 0.27, 1.1]) + np.array([-0.12, -0.08, 0.1]) * late
    return pose


# Death: knocked off its feet, onto its back.


def death():
    hips_shift = Track(
        (0, (0, -0.02, -0.085)),
        (0.08, (0.0, -0.08, -0.08)),
        (0.26, (0.02, -0.18, -0.3)),
        (0.46, (0.02, -0.42, -0.7)),
        (0.52, (0.02, -0.46, -0.74)),
        (0.6, (0.02, -0.47, -0.72)),
        (0.68, (0.02, -0.47, -0.75)),
        (1, (0.02, -0.47, -0.75)),
    )
    hips_turn = Track(
        (0, (18, 2, 0)),
        (0.08, (20, -8, 0)),
        (0.26, (16, -8, 2)),
        (0.46, (10, -52, 3)),
        (0.62, (8, -84, 4)),
        (0.72, (8, -86, 4)),
        (1, (8, -86, 4)),
    )
    chest_turn = Track(
        (0, (14, 6, 0)),
        (0.08, (30, -22, 4)),
        (0.26, (22, -10, 3)),
        (0.46, (12, -46, 4)),
        (0.62, (9, -90, 5)),
        (0.7, (9, -86, 5)),
        (0.8, (9, -89, 5)),
        (1, (9, -89, 5)),
    )
    head_turn = Track(
        (0, (0, 3, 0)),
        (0.08, (6, -26, 4)),
        (0.28, (4, 10, 0)),
        (0.5, (4, -28, 0)),
        (0.64, (6, -84, 6)),
        (0.72, (14, -74, 6)),
        (0.84, (26, -84, 8)),
        (1, (28, -85, 8)),
    )
    sword_hand = Track(
        (0, (0.27, 0.27, 1.0)),
        (0.1, (0.46, 0.1, 1.12)),
        (0.3, (0.54, -0.02, 0.92)),
        (0.5, (0.66, -0.55, 0.48)),
        (0.64, (0.75, -0.9, 0.09)),
        (0.7, (0.75, -0.91, 0.13)),
        (0.78, (0.75, -0.91, 0.08)),
        (1, (0.75, -0.91, 0.08)),
    )
    blade = Track(
        (0, (-14, 48)),
        (0.12, (20, 62)),
        (0.32, (52, 40)),
        (0.5, (70, 22)),
        (0.66, (62, 1)),
        (0.72, (62, 4)),
        (0.8, (60, -1)),
        (1, (60, -1)),
    )
    free_hand = Track(
        (0, (-0.23, 0.27, 1.1)),
        (0.1, (-0.42, 0.16, 1.2)),
        (0.3, (-0.52, 0.06, 0.98)),
        (0.5, (-0.64, -0.6, 0.6)),
        (0.66, (-0.7, -1.16, 0.1)),
        (0.72, (-0.7, -1.18, 0.15)),
        (0.82, (-0.7, -1.19, 0.07)),
        (1, (-0.7, -1.19, 0.07)),
    )
    # Bent below the body while it stands, and lying on the ground at the end.
    sword_elbow = Track(
        (0, (0.75, -0.6, -0.6)),
        (0.3, (0.6, -0.7, -0.4)),
        (0.64, (0.1, -1, 0.05)),
        (1, (0.1, -1, 0.05)),
    )
    free_elbow = Track(
        (0, (-0.75, -0.35, -0.7)),
        (0.3, (-0.5, -0.7, -0.5)),
        (0.64, (-0.3, 1, 0.05)),
        (1, (-0.3, 1, 0.05)),
    )
    palm = Track((0, (0.85, -0.1, -0.5)), (0.3, (0.5, 0.4, -0.7)), (0.6, (0.2, 0.9, -0.3)), (1, (0.1, 1, 0)))
    left_foot = Track((0, (-0.15, 0.25)), (0.36, (-0.15, 0.25)), (0.78, (-0.22, 0.47)), (1, (-0.22, 0.48)))
    left_lift = Track((0, 0), (0.4, 0), (0.54, 0.12), (0.74, 0.0), (0.79, 0.025), (0.86, 0), (1, 0))
    left_pitch = Track((0, 0), (0.42, 0), (0.6, -30), (0.78, -62), (1, -64))
    right_foot = Track(
        (0, (0.17, -0.12)),
        (0.22, (0.18, -0.06)),
        (0.46, (0.2, 0.02)),
        (0.8, (0.27, 0.0)),
        (1, (0.28, -0.01)),
    )
    right_knee = Track((0, (0.67, 0.74, 0)), (0.4, (0.5, 0.8, 0.6)), (0.86, (1, 0.35, 0.9)), (1, (1, 0.35, 0.86)))

    def pose(time):
        return {
            'hips': {'turn': hips_turn(time), 'shift': hips_shift(time)},
            'chest': {'turn': chest_turn(time)},
            'head': {'turn': head_turn(time)},
            'right_hand': {'at': sword_hand(time), 'blade': direction(*blade(time)), 'elbow': sword_elbow(time)},
            'left_hand': {
                'at': free_hand(time),
                'palm': palm(time),
                'elbow': free_elbow(time),
                'curl': 45 - 20 * smooth(time / 0.6),
            },
            'left_foot': {
                'at': left_foot(time),
                'lift': left_lift(time),
                'yaw': -4 - 14 * smooth(time / 0.7),
                'pitch': left_pitch(time),
                'knee': direction(-14, 60),
            },
            'right_foot': {'at': right_foot(time), 'yaw': 42, 'knee': right_knee(time)},
        }

    return pose


FORWARD = {'seconds': 0.6, 'stance': 0.22, 'reach': 0.29, 'lift': 0.2, 'kick': 0.34}
BACKWARD = {'seconds': 0.5, 'stance': 0.25, 'reach': 0.27, 'lift': 0.13, 'kick': 0.13, 'backward': True}

# name: (seconds, frames per second, loops, the pose at a normalized time)
CLIPS = {
    'Idle': (3.2, 30, True, idle),
    'RunForward': (FORWARD['seconds'], 60, True, run(0, 0, lean=15, **FORWARD)),
    'RunForwardRight': (FORWARD['seconds'], 60, True, run(45, DIAGONAL_PELVIS, lean=14, **FORWARD)),
    'RunRight': (FORWARD['seconds'], 60, True, run(90, SIDE_PELVIS, lean=11, **FORWARD)),
    'RunBackwardRight': (BACKWARD['seconds'], 60, True, run(135, -DIAGONAL_PELVIS, lean=6, **BACKWARD)),
    'RunBackward': (BACKWARD['seconds'], 60, True, run(180, 0, lean=4, **BACKWARD)),
    'RunBackwardLeft': (BACKWARD['seconds'], 60, True, run(-135, DIAGONAL_PELVIS, lean=6, **BACKWARD)),
    'RunLeft': (FORWARD['seconds'], 60, True, run(-90, -SIDE_PELVIS, lean=11, **FORWARD)),
    'RunForwardLeft': (FORWARD['seconds'], 60, True, run(-45, -DIAGONAL_PELVIS, lean=14, **FORWARD)),
    'Attack': (1.0, 60, False, attack()),
    'AttackTurnedRight': (1.0, 60, False, attack(pelvis=(SIDE_PELVIS + DIAGONAL_PELVIS) / 2)),
    'AttackTurnedLeft': (1.0, 60, False, attack(pelvis=-(SIDE_PELVIS + DIAGONAL_PELVIS) / 2)),
    'DodgeForward': (0.36, 60, False, dodge(0, 0, lean=36)),
    'DodgeRight': (0.36, 60, False, dodge(90, 40, lean=26)),
    'DodgeBackward': (0.36, 60, False, dodge(180, 0, lean=14)),
    'DodgeLeft': (0.36, 60, False, dodge(-90, -40, lean=26)),
    # The length of a jump is the server's: the game plays the clip over it, whatever the config says.
    'JumpInPlace': (0.7, 60, False, jump(0, 0, lean=0, stride=0)),
    'JumpForward': (0.7, 60, False, jump(0, 0, lean=12, stride=1)),
    'JumpRight': (0.7, 60, False, jump(90, SIDE_PELVIS, lean=9, stride=1)),
    'JumpBackward': (0.7, 60, False, jump(180, 0, lean=5, stride=0.7)),
    'JumpLeft': (0.7, 60, False, jump(-90, -SIDE_PELVIS, lean=9, stride=1)),
    'Hit': (0.4, 60, False, hit),
    'Death': (1.3, 60, False, death()),
}
