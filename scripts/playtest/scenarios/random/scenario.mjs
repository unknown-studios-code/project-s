import { frameAt, restingHeightMeters } from '../../recording.mjs';
import { limit, share } from '../../verdict.mjs';

function measureRandom({ frames, events, config }) {
  const count = (pattern) => events.filter(({ name }) => pattern.test(name)).length;
  const highest = (height) => Number((Math.max(...frames.map((frame) => frame[height])) - restingHeightMeters).toFixed(2));
  const ceiling = Number((1.1 * config.Movement.Jump.HeightMeters).toFixed(2));
  const wrongHealth = frames.filter(({ hp, ohp }) => [hp, ohp].some((health) => !(health >= 0 && health <= config.Combat.MaximumHealth)));
  const fromTheDead = events.filter(({ t, name }) => t > frames[0].t && (name === 'me.attack' || name === 'me.dodge') && frameAt(frames, t).hp <= 0);
  const refused = count(/^me\.(attack|dodge)Rejected/);
  const asked = count(/^me\.(attack|dodge)$/);
  return [
    limit('attacks', count(/^me\.attack$/), 'attacks it started', { minimum: 3 }),
    limit('dodges', count(/^me\.dodge$/), 'dodges it started', { minimum: 3 }),
    limit('jumps', frames.filter((frame, index) => index > 0 && frame.jump === 1 && frames[index - 1].jump === 0).length, 'jumps it made', { minimum: 3 }),
    share('accepted', asked - refused, asked, 'attacks and dodges the client started were accepted by the server'),
    limit('my height', highest('grY'), 'the highest my body got, in meters', { maximum: ceiling }),
    limit('its height', highest('oGrY'), 'the highest the opponent got, in meters', { maximum: ceiling }),
    limit('wrong health', wrongHealth.length, 'frames with a health no character can have', { maximum: 0 }),
    limit('dead actions', fromTheDead.length, 'attacks and dodges started by a dead character', { maximum: 0 }),
  ];
}

export const scenario = {
  about: 'press random keys in the middle of a fight, from a seed: does anything break that no scenario thought of?',
  seconds: 60,
  bot: ['-botDodgeChance', '0.1', '-botJumpChance', '0.1'],
  measure: measureRandom,
};
