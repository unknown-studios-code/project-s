// Describes a sound by numbers, for whoever cannot listen to it. build-combat-sounds.mjs prints this for each file.
const windowSeconds = 0.02;
const toDecibels = (value) => 20 * Math.log10(Math.max(value, 1e-6));
const rootMeanSquare = (samples) => Math.sqrt(samples.reduce((sum, sample) => sum + sample * sample, 0) / samples.length);

// The balance point of the spectrum, in hertz: low for a thud, high for a hiss.
function centroid(samples, sampleRate) {
  let weighted = 0;
  let total = 0;
  for (let frequency = 50; frequency < 12000; frequency += 50) {
    let real = 0;
    let imaginary = 0;
    samples.forEach((sample, index) => {
      const hann = 0.5 - 0.5 * Math.cos((2 * Math.PI * index) / samples.length);
      const angle = (2 * Math.PI * frequency * index) / sampleRate;
      real += hann * sample * Math.cos(angle);
      imaginary += hann * sample * Math.sin(angle);
    });
    const power = real * real + imaginary * imaginary;
    weighted += power * frequency;
    total += power;
  }
  return total > 0 ? weighted / total : 0;
}

/** Gives the length, the peak, the loudness, the loudest moment and how the brightness moves, in one line. */
export function measure(samples, sampleRate) {
  const length = Math.round(windowSeconds * sampleRate);
  const windows = [];
  for (let start = 0; start + length <= samples.length; start += length / 4) {
    windows.push({ time: (start + length / 2) / sampleRate, samples: samples.subarray(start, start + length) });
  }
  const loudness = windows.map((window) => rootMeanSquare(window.samples));
  const loudest = windows[loudness.indexOf(Math.max(...loudness))];
  const peak = samples.reduce((most, sample) => Math.max(most, Math.abs(sample)), 0);
  const brightness = windows
    .filter((_, index) => index % 8 === 0)
    .map((window) => `${Math.round(1000 * window.time)}:${Math.round(centroid(window.samples, sampleRate))}`);
  return [
    `${Math.round((1000 * samples.length) / sampleRate)} ms`,
    `peak ${toDecibels(peak).toFixed(1)} dB`,
    `rms ${toDecibels(rootMeanSquare(samples)).toFixed(1)} dB`,
    `loudest at ${Math.round(1000 * loudest.time)} ms`,
    `centroid by ms in Hz ${brightness.join(' ')}`,
  ].join(', ');
}
