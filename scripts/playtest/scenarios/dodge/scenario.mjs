import { feedbackWindowSeconds, healthDrops, hitFeedback, milliseconds, silentMisses } from '../../recording.mjs';
import { note, share } from '../../verdict.mjs';

// A dodge this soon after the swing appears has to avoid it at 150 ms. The design names no reaction time yet. At 250 ms the
// game works about three times in four, which the notes show; the easy tries must not hide it in one share with them.
const reactionSeconds = 0.2;

// What a player feels of a hit, as each frame of the recording shows it: the pose of either body stands still, the camera is
// away from its orbit, or the body that was hit makes a sound.
const feedback = {
  'my pause': (frame) => frame.pose === 0,
  'camera shake': (frame) => frame.shake > 0.001,
  'impact sound': (frame) => frame.sound === 1,
};

function measureDodge({ frames, events, config }) {
  const windup = config.Combat.BasicAttack.WindupMilliseconds / 1000;
  const drops = healthDrops(events, 'me', config);
  const swings = events
    .filter((event) => event.name.startsWith('swing.delay.'))
    .map(({ t, name }) => ({
      t,
      delay: Number(name.slice('swing.delay.'.length)),
      hasHit: drops.some((drop) => drop.t > t + 0.05 && drop.t < t + windup + 0.35),
    }))
    .filter(({ t }) => t + windup + 0.35 < frames[frames.length - 1].t);
  const inTime = swings.filter(({ delay }) => delay >= 0 && delay <= reactionSeconds);
  const control = swings.filter(({ delay }) => delay < 0);
  const count = (delay) => {
    const tries = swings.filter((swing) => swing.delay === delay);
    return note(`after ${milliseconds(delay)}`, `avoided ${tries.filter(({ hasHit }) => !hasHit).length} of ${tries.length}`);
  };
  // From the moment the swing can hit, so the last of an earlier hit's feedback is over.
  const avoided = swings
    .filter(({ hasHit }) => !hasHit)
    .map(({ t }) => ({ from: t + windup, to: t + windup + 0.35 }))
    .filter(({ from, to }) => !drops.some(({ t }) => t > from - feedbackWindowSeconds && t < to));
  return [
    share(
      'dodged in time',
      inTime.filter(({ hasHit }) => !hasHit).length,
      inTime.length,
      `swings dodged within ${milliseconds(reactionSeconds)} did no damage`
    ),
    share('not dodged', control.filter(({ hasHit }) => hasHit).length, control.length, 'swings nobody dodged hit'),
    ...[...new Set(swings.map(({ delay }) => delay))]
      .filter((delay) => delay >= 0)
      .sort((a, b) => a - b)
      .map(count),
    ...hitFeedback(frames, drops, feedback),
    silentMisses(frames, avoided, feedback),
  ];
}

export const scenario = {
  about: "dodge a bot's swings after set reaction times: how late is too late, and is a hit felt while a dodged one is not?",
  seconds: 75,
  bot: [],
  measure: measureDodge,
};
