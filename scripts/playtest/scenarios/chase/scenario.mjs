import {
  damageWindowSeconds,
  feedbackWindowSeconds,
  healthDrops,
  hitFeedback,
  hitMeasures,
  isJudged,
  milliseconds,
  percentile,
  silentMisses,
  wanderingBot,
  windupSeconds,
} from '../../recording.mjs';
import { note, share } from '../../verdict.mjs';

const ticksPerSecond = 30;
// The blade has to be in front of the character while its hitbox is open, give or take one tick.
const strikeSeconds = 0.05;
// What a player feels of a hit, as each frame of the recording shows it: the pose of either body stands still, the camera is
// away from its orbit, or the body that was hit makes a sound.
const feedback = {
  'my pause': (frame) => frame.pose === 0,
  'its pause': (frame) => frame.oPose === 0,
  'camera shake': (frame) => frame.shake > 0.001,
  'impact sound': (frame) => frame.oSound === 1,
};

// How long after the hitbox opened on this screen the blade crossed the front of the character; negative when it was early.
// Null for a swing that never opened it: refused, or cancelled by a dodge or a death.
function strikeDelay(frames, swing, seconds) {
  const shown = frames.filter((frame) => frame.t >= swing.t && frame.t < swing.t + seconds);
  const opening = shown.find((frame) => frame.slash === 1);
  // The strike comes from the right to the left. The guard before it can sway over the front too, so the crossing closest to
  // the opening is the strike.
  const delays = shown
    .filter((frame, index) => index > 0 && shown[index - 1].blade > 0 && frame.blade <= 0 && shown[index - 1].blade - frame.blade < 180)
    .map((frame) => frame.t - (opening?.t ?? 0))
    .sort((a, b) => Math.abs(a) - Math.abs(b));
  return opening && delays.length > 0 ? delays[0] : null;
}

function strikeMeasures(frames, swings, seconds) {
  const delays = swings.map((swing) => strikeDelay(frames, swing, seconds)).filter((delay) => delay !== null);
  const onTime = delays.filter((delay) => Math.abs(delay) <= strikeSeconds);
  const worst = delays.reduce((a, b) => (Math.abs(b) > Math.abs(a) ? b : a), 0);
  return [
    share('strikes', onTime.length, delays.length, `swings brought the blade to the front within ${milliseconds(strikeSeconds)} of the hitbox opening`),
    ...(delays.length > 0 ? [note('strike time', `median ${milliseconds(percentile(delays, 0.5))} after it opens, worst ${milliseconds(worst)}`)] : []),
  ];
}

function measureChase(recording) {
  const { frames, events, config } = recording;
  const attack = config.Combat.BasicAttack;
  const windup = windupSeconds(config);
  const drops = [...healthDrops(events, 'other', config), ...healthDrops(events, 'me', config)];
  // The opponent's own swing makes it sound too, so a miss while it swings tells nothing.
  const misses = events
    .filter((event) => event.name === 'me.attack' && isJudged(frames, events, config, event))
    .map(({ t }) => ({ from: t + windup, to: t + windup + damageWindowSeconds }))
    .filter(({ from, to }) => !drops.some(({ t }) => t > from - feedbackWindowSeconds && t < to))
    .filter(({ from, to }) => !events.some(({ t, name }) => name === 'other.attack' && t > from - 1 && t < to));
  const swings = events.filter((event) => event.name === 'me.attack');
  return [
    ...hitMeasures(recording),
    ...strikeMeasures(frames, swings, windup + Math.ceil((attack.ActiveMilliseconds * ticksPerSecond) / 1000) / ticksPerSecond + 0.1),
    ...hitFeedback(frames, healthDrops(events, 'other', config), feedback),
    silentMisses(frames, misses, feedback),
  ];
}

export const scenario = {
  about: 'chase a moving bot and swing at it: do hits on screen count, does the blade strike when they do, and are they felt?',
  seconds: 50,
  bot: wanderingBot,
  measure: measureChase,
};
