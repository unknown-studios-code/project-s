import { damageWindowSeconds, frameAt, healthDrops, windupSeconds } from '../../recording.mjs';
import { limit } from '../../verdict.mjs';

// Whether a pillar stands between the two bodies on screen. The pillars are 1.6 m squares halfway between multiples of 12 m;
// a line that only clips the outer 0.2 m counts as neither covered nor open, since the server's copy may pass beside it.
function isPillarBetween(frame, halfMeters) {
  const fromPillar = (value) => value - (Math.floor(value / 12) + 0.5) * 12;
  return Array.from({ length: 41 }, (_, step) => step / 40).some(
    (share) =>
      Math.abs(fromPillar(frame.grX + share * (frame.oGrX - frame.grX))) < halfMeters &&
      Math.abs(fromPillar(frame.grZ + share * (frame.oGrZ - frame.grZ))) < halfMeters
  );
}

// Counts the swings of both that could reach the other when their hitbox opened, through a pillar and in the open.
function measureCover({ frames, events, config }) {
  const attack = config.Combat.BasicAttack;
  const windup = windupSeconds(config);
  const swings = events
    .filter(({ name }) => name === 'me.attack' || name === 'other.attack')
    .map(({ t, name }) => ({ t, target: name === 'me.attack' ? 'other' : 'me', open: frameAt(frames, t + windup) }))
    .filter(({ t, open }) => t + windup + damageWindowSeconds < frames[frames.length - 1].t && open.hp > 0 && open.ohp > 0)
    .filter(({ open }) => Math.hypot(open.oGrX - open.grX, open.oGrZ - open.grZ) < attack.ReachMeters + attack.RadiusMeters);
  const landed = (group) =>
    group.filter(({ t, target }) =>
      healthDrops(events, target, config).some((drop) => drop.t > t + windup - 0.15 && drop.t < t + windup + damageWindowSeconds)
    );
  const covered = swings.filter(({ open }) => isPillarBetween(open, 0.6));
  const open = swings.filter((swing) => !isPillarBetween(swing.open, 1));
  const count = (group, target) => group.filter((swing) => swing.target === target).length;
  return [
    ['my', 'other'],
    ['its', 'me'],
  ].flatMap(([who, target]) => [
    limit(`${who} covered swings`, count(covered, target), `${who} swings through the pillar`, { minimum: 1 }),
    limit(`${who} hits through cover`, count(landed(covered), target), `${who} swings that did damage through it`, { maximum: 0 }),
    limit(`${who} hits in the open`, count(landed(open), target), `${who} swings that did damage in the open, the control`, { minimum: 1 }),
  ]);
}

export const scenario = {
  about:
    'let a bot swing through a pillar, swing back through it, then fight in the open: does the pillar protect both, and do the same swings hit without it?',
  seconds: 36,
  // Against the pillar the bodies stand 2.5 m apart, so the bot has to swing from a little farther than it does by itself.
  bot: ['-botReachMeters', '2.8'],
  measure: measureCover,
};
