import { feedbackWindowSeconds, healthDrops, milliseconds, reportHitFeedback, reportSilentMisses } from '../../recording.mjs';
import { say } from '../../../unity/_lib.mjs';

// What a player feels of a hit, as each frame of the recording shows it: the pose of either body stands still, the camera is
// away from its orbit, or the body that was hit makes a sound.
const feedback = {
  'my pause': (frame) => frame.pose === 0,
  'camera shake': (frame) => frame.shake > 0.001,
  'impact sound': (frame) => frame.sound === 1,
};

function reportDodge(frames, events, config) {
  const windup = config.Combat.BasicAttack.WindupMilliseconds / 1000;
  const drops = healthDrops(events, 'me', config);
  const byDelay = new Map();
  for (const swing of events.filter((event) => event.name.startsWith('swing.delay.'))) {
    const delay = Number(swing.name.slice('swing.delay.'.length));
    const wasHit = events.some(({ t, name }) => /^me\.health\.(?!100$)/.test(name) && t > swing.t + 0.05 && t < swing.t + windup + 0.35);
    const row = byDelay.get(delay) ?? { swings: 0, hits: 0 };
    byDelay.set(delay, { swings: row.swings + 1, hits: row.hits + (wasHit ? 1 : 0) });
  }

  say('', `      windup         ${config.Combat.BasicAttack.WindupMilliseconds} ms, invulnerable for ${config.Combat.Dodge.InvulnerabilityMilliseconds} ms`);
  for (const [delay, { swings, hits }] of [...byDelay].sort((a, b) => a[0] - b[0])) {
    say('', `      ${delay < 0 ? 'no dodge      ' : `after ${milliseconds(delay)}`.padEnd(14)} avoided ${swings - hits} of ${swings}`);
  }

  // From the moment the swing can hit, so the last of an earlier hit's feedback is over.
  const avoided = events
    .filter((event) => event.name.startsWith('swing.delay.'))
    .map(({ t }) => ({ from: t + windup, to: t + windup + 0.35 }))
    .filter(({ from, to }) => to < frames[frames.length - 1].t && !drops.some(({ t }) => t > from - feedbackWindowSeconds && t < to));
  reportHitFeedback(frames, drops, feedback);
  reportSilentMisses(frames, avoided, feedback);
}

export const scenario = {
  about: "dodge a bot's swings after set reaction times: how late is too late, and is a hit felt while a dodged one is not?",
  seconds: 75,
  bot: [],
  report: ({ frames, events, config }) => reportDodge(frames, events, config),
};
