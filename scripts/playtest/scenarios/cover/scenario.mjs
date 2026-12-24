import { damageWindowSeconds, frameAt, healthDrops, windupSeconds } from '../../recording.mjs';
import { say } from '../../../unity/_lib.mjs';

// Whether a pillar stands between the two bodies on screen. The pillars are 1.6 m squares halfway between multiples of 12 m;
// a line that only clips the outer 0.2 m counts as neither covered nor open, since the server's copy may pass beside it.
function isPillarBetween(frame, halfMeters) {
  const fromPillar = (value) => value - (Math.floor(value / 12) + 0.5) * 12;
  return Array.from({ length: 41 }, (_, step) => step / 40).some(
    (share) =>
      Math.abs(fromPillar(frame.grX + share * (frame.oGrX - frame.grX))) < halfMeters && Math.abs(fromPillar(frame.grZ + share * (frame.oGrZ - frame.grZ))) < halfMeters
  );
}

// Counts the swings of both that could reach the other when their hitbox opened, through a pillar and in the open.
function reportCover(frames, events, config) {
  const attack = config.Combat.BasicAttack;
  const windup = windupSeconds(config);
  const swings = events
    .filter(({ name }) => name === 'me.attack' || name === 'other.attack')
    .map(({ t, name }) => ({ t, target: name === 'me.attack' ? 'other' : 'me', open: frameAt(frames, t + windup) }))
    .filter(({ t, open }) => t + windup + damageWindowSeconds < frames[frames.length - 1].t && open.hp > 0 && open.ohp > 0)
    .filter(({ open }) => Math.hypot(open.oGrX - open.grX, open.oGrZ - open.grZ) < attack.ReachMeters + attack.RadiusMeters);
  const landed = (group) => group.filter(({ t, target }) => healthDrops(events, target, config).some((drop) => drop.t > t + windup - 0.15 && drop.t < t + windup + damageWindowSeconds));
  const covered = swings.filter(({ open }) => isPillarBetween(open, 0.6));
  const open = swings.filter((swing) => !isPillarBetween(swing.open, 1));
  for (const [place, group] of [
    ['covered', covered],
    ['open', open],
  ]) {
    for (const [who, target] of [
      ['my', 'other'],
      ['its', 'me'],
    ]) {
      const own = group.filter((swing) => swing.target === target);
      const isWrong = own.length === 0 || (place === 'covered' ? landed(own).length > 0 : landed(own).length === 0);
      say(isWrong ? 'red' : '', `      ${place.padEnd(14)} ${landed(own).length} of ${own.length} ${who} swings did damage`);
    }
  }
}

export const scenario = {
  about: 'let a bot swing through a pillar, swing back through it, then fight in the open: does the pillar protect both, and do the same swings hit without it?',
  seconds: 36,
  // Against the pillar the bodies stand 2.5 m apart, so the bot has to swing from a little farther than it does by itself.
  bot: ['-botReachMeters', '2.8'],
  report: ({ frames, events, config }) => reportCover(frames, events, config),
};
