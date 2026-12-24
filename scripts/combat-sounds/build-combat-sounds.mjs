// Synthesizes the combat sounds: prototype placeholders until a sound designer's recordings replace them.
//
//   npm run content:combat-sounds
//
// It writes Assets/_Project/Content/Audio/SFX/SFX_Sword_*.wav, 16-bit mono at 48 kHz, and prints what each one measures.
// A seeded generator makes every run write the same bytes. The open Editor imports the files when it next gets the focus.
// To replace a sound, put another .wav in its place under the same name and take it out of the list below, or this script
// would write over it. A swing has to be loudest at the Swing Peak Seconds of the CharacterSoundView on PF_PlayerBase; a
// test compares them.
// Exits 0 when every file was written.
import { mkdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { header, projectRoot, say } from '../unity/_lib.mjs';
import { measure } from './measure-sound.mjs';

const folder = join(projectRoot, 'Assets/_Project/Content/Audio/SFX');
const sampleRate = 48000;
const fadeSeconds = 0.005;
const swingPeakSeconds = 0.12;

// A small seeded generator (mulberry32), because Math.random would write other bytes on every run.
function seeded(seed) {
  let state = seed;
  return () => {
    state = (state + 0x6d2b79f5) | 0;
    let mixed = Math.imul(state ^ (state >>> 15), 1 | state);
    mixed = (mixed + Math.imul(mixed ^ (mixed >>> 7), 61 | mixed)) ^ mixed;
    return ((mixed ^ (mixed >>> 14)) >>> 0) / 4294967296;
  };
}

const synthesize = (seconds, sampleAt) => Float64Array.from({ length: Math.round(seconds * sampleRate) }, (_, index) => sampleAt(index / sampleRate));
const noise = (seconds, random) => synthesize(seconds, () => 2 * random() - 1);
const mix = (...layers) => layers[0].map((_, index) => layers.reduce((sum, layer) => sum + layer[index], 0));
const shape = (samples, gainAt) => samples.map((sample, index) => sample * gainAt(index / sampleRate));
const decay = (seconds) => (time) => Math.exp(-time / seconds);

// A state-variable filter whose frequency may move over time. Returns the part of the sound the mode names.
function filter(samples, mode, resonance, frequencyAt) {
  let low = 0;
  let band = 0;
  return samples.map((sample, index) => {
    const step = 2 * Math.sin((Math.PI * Math.min(frequencyAt(index / sampleRate), sampleRate / 6)) / sampleRate);
    low += step * band;
    const high = sample - low - band / resonance;
    band += step * high;
    return { low, band, high }[mode];
  });
}

// A tone that falls from one frequency toward another, as a struck body does.
function drop(seconds, from, to, fallSeconds) {
  let phase = 0;
  return synthesize(seconds, (time) => {
    phase += (2 * Math.PI * (to + (from - to) * Math.exp(-time / fallSeconds))) / sampleRate;
    return Math.sin(phase);
  });
}

// Divides a noise by its own loudness, so that the envelope given to it decides where it peaks and not its luck.
function level(samples) {
  const reach = Math.round(0.015 * sampleRate);
  const sums = new Float64Array(samples.length + 1);
  samples.forEach((sample, index) => (sums[index + 1] = sums[index] + sample * sample));
  return samples.map((sample, index) => {
    const [from, to] = [Math.max(0, index - reach), Math.min(samples.length, index + reach)];
    return sample / Math.sqrt((sums[to] - sums[from]) / (to - from) + 1e-9);
  });
}

// The air a blade moves: noise in a band that rises as the blade speeds up and falls behind it.
function buildSwing({ seed, seconds, low, high, tail }) {
  const random = seeded(seed);
  const nearness = (time) => Math.exp(-(((time - swingPeakSeconds) / (time < swingPeakSeconds ? 0.055 : tail)) ** 2));
  const air = level(filter(noise(seconds, random), 'band', 2.2, (time) => low + (high - low) * nearness(time)));
  const edge = level(filter(noise(seconds, random), 'band', 5, (time) => 1.9 * (low + (high - low) * nearness(time))));
  return shape(mix(air, shape(edge, () => 0.35)), (time) => nearness(time) ** 1.3);
}

// The weight of a hit: a tone that drops like a struck chest, its overtone for speakers too small for the tone, and a dull
// slap on top.
function buildBody({ seed, from, to, slap }) {
  const seconds = 0.24;
  const random = seeded(seed);
  const tone = shape(drop(seconds, from, to, 0.04), decay(0.05));
  const overtone = shape(drop(seconds, 2.1 * from, 2.3 * to, 0.03), decay(0.035));
  const dull = shape(level(filter(noise(seconds, random), 'low', 0.9, () => slap)), decay(0.025));
  return mix(tone, shape(overtone, () => 0.6), shape(dull, () => 0.5)).map((sample) => Math.tanh(1.5 * sample));
}

// The edge of a hit: a click, a handful of grains that crunch after it, and a short ring of the blade.
function buildBite({ seed, bright, partials }) {
  const seconds = 0.24;
  const random = seeded(seed);
  const hiss = level(filter(noise(seconds, random), 'band', 0.8, () => bright));
  const grains = Array.from({ length: 9 }, () => ({ at: 0.004 + 0.075 * random() ** 1.5, gain: 0.35 + 0.65 * random() }));
  const crunch = shape(hiss, (time) =>
    grains.reduce((sum, { at, gain }) => sum + (time < at ? 0 : gain * Math.exp(-(time - at) / 0.0045) * Math.exp(-at / 0.05)), Math.exp(-time / 0.007))
  );
  const ring = mix(
    ...partials.map((frequency, index) => shape(synthesize(seconds, (time) => Math.sin(2 * Math.PI * frequency * time + index)), decay(0.075 / (1 + 0.5 * index))))
  );
  return mix(crunch, shape(ring, () => 0.16));
}

const sounds = [
  { name: 'SFX_Sword_Swing01', peak: 0.5, samples: buildSwing({ seed: 11, seconds: 0.36, low: 320, high: 1500, tail: 0.075 }) },
  { name: 'SFX_Sword_Swing02', peak: 0.5, samples: buildSwing({ seed: 12, seconds: 0.36, low: 380, high: 1850, tail: 0.065 }) },
  { name: 'SFX_Sword_Swing03', peak: 0.5, samples: buildSwing({ seed: 13, seconds: 0.38, low: 280, high: 1250, tail: 0.085 }) },
  { name: 'SFX_Sword_HitBody01', peak: 0.9, samples: buildBody({ seed: 21, from: 300, to: 92, slap: 1100 }) },
  { name: 'SFX_Sword_HitBody02', peak: 0.9, samples: buildBody({ seed: 22, from: 260, to: 80, slap: 850 }) },
  { name: 'SFX_Sword_HitBite01', peak: 0.8, samples: buildBite({ seed: 31, bright: 3400, partials: [2350, 3710, 5480] }) },
  { name: 'SFX_Sword_HitBite02', peak: 0.8, samples: buildBite({ seed: 32, bright: 2700, partials: [1980, 3240, 4890] }) },
];

// Fades both edges, which would click otherwise, and brings the loudest sample to the peak.
function finish(samples, peak) {
  const seconds = samples.length / sampleRate;
  const faded = shape(samples, (time) => Math.min(1, time / fadeSeconds, (seconds - 1 / sampleRate - time) / fadeSeconds));
  const loudest = faded.reduce((most, sample) => Math.max(most, Math.abs(sample)), 0);
  return faded.map((sample) => (sample * peak) / loudest);
}

function toWav(samples) {
  const data = Buffer.alloc(44 + 2 * samples.length);
  data.write('RIFF', 0);
  data.writeUInt32LE(36 + 2 * samples.length, 4);
  data.write('WAVEfmt ', 8);
  data.writeUInt32LE(16, 16);
  data.writeUInt16LE(1, 20);
  data.writeUInt16LE(1, 22);
  data.writeUInt32LE(sampleRate, 24);
  data.writeUInt32LE(2 * sampleRate, 28);
  data.writeUInt16LE(2, 32);
  data.writeUInt16LE(16, 34);
  data.write('data', 36);
  data.writeUInt32LE(2 * samples.length, 40);
  samples.forEach((sample, index) => data.writeInt16LE(Math.round(32767 * sample), 44 + 2 * index));
  return data;
}

header('combat sounds');
mkdirSync(folder, { recursive: true });
for (const { name, peak, samples } of sounds) {
  const finished = finish(samples, peak);
  writeFileSync(join(folder, `${name}.wav`), toWav(finished));
  say('', `${name.padEnd(20)} ${measure(finished, sampleRate)}`);
}
say('green', `OK    ${sounds.length} sounds are written. Nobody has heard them yet: listen before you trust the numbers.`);
