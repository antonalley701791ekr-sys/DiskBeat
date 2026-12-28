// The browser receives FFT magnitudes, not DiskBeat's WASAPI frames. Approximate
// the desktop detector's ranges and response times without decoding a whole song.
export const parts = ['Kick', 'Bass', 'Vocals', 'Cymbals', 'Piano', 'Electric guitar'];
const edges = [20, 155, 450, 1800, 2400, 4500, 16000];
const attack = [10, 35, 45, 5, 10, 15];
const release = [130, 300, 220, 180, 450, 250];
const clamp = x => Math.min(1, Math.max(0, x));
const fraction = (x, y) => clamp(x / Math.max(y, 1e-5));
const tau = Math.PI * 2;

// Silent demonstration: draw six cyclical control envelopes, never synthesize sound.
export function example(ms, out) {
  const pulse = (period, offset, fall) => Math.exp(-((ms + period - offset) % period) / fall);
  const swell = period => .5 + .5 * Math.sin(tau * ms / period);
  out[0] = .10 + .86 * pulse(560, 0, 185);
  out[1] = .17 + .66 * swell(1120) * (.77 + .23 * swell(560));
  out[2] = .12 + .76 * swell(2240) * (.68 + .32 * swell(640));
  out[3] = .14 + .65 * pulse(560, 280, 185) + .15 * pulse(280, 120, 80);
  out[4] = .25 + .66 * pulse(1120, 400, 440);
  out[5] = .20 + .69 * pulse(560, 160, 320) * (.6 + .4 * swell(2240));
  return Math.floor(ms / 560) * 3 % 10;
}

export class Spectrum {
  constructor(rate, fftSize) {
    this.step = rate / fftSize;
    this.bins = edges.map(hz => Math.min(fftSize / 2, Math.ceil(hz / this.step)));
    this.power = new Float32Array(6);
    this.rise = new Float32Array(6);
    this.prior = new Float32Array(fftSize / 2);
    this.levels = new Float32Array(6);
    this.peaks = new Float32Array(6);
    this.raw = new Float32Array(6);
    this.reset();
  }

  reset() {
    this.prior.fill(0);
    this.peaks.fill(.025);
    this.levels.fill(0);
    this.low = this.key = 0;
  }

  read(db, dt) {
    const { power, rise, levels, peaks, raw, prior, bins } = this;
    power.fill(0);
    rise.fill(0);
    let midPeak = 0, highPeak = 0, strike = 0, pitch = 0;
    for (let band = 0; band < 6; band++) {
      for (let i = bins[band]; i < bins[band + 1]; i++) {
        const amp = db[i] > -78 ? 10 ** (db[i] / 20) : 0;
        const onset = Math.max(0, amp - prior[i]);
        prior[i] = amp;
        power[band] += amp * amp;
        rise[band] += onset * onset;
        if (band === 5) highPeak = Math.max(highPeak, amp);
        else if (band > 0) {
          midPeak = Math.max(midPeak, amp);
          if (onset > strike) { strike = onset; pitch = i * this.step; }
        }
      }
    }
    const low = Math.sqrt(power[0]);
    const body = Math.sqrt(power[1]);
    const voice = Math.sqrt(power[2] + power[3]);
    const bite = Math.sqrt(power[3] + power[4]);
    const air = Math.sqrt(power[5]);
    const mid = Math.sqrt(power[1] + power[2] + power[3] + power[4]);
    const midRise = Math.sqrt(rise[1] + rise[2] + rise[3] + rise[4]);
    const thump = Math.min(fraction(Math.sqrt(rise[0]), low), fraction(1.6 * (low - this.low), low));
    const tonal = clamp((fraction(midPeak, mid) - .15) / .42);
    const attackStrength = fraction(midRise, mid) * clamp((fraction(strike, midRise) - .15) / .42);
    if (attackStrength > .035 && pitch >= 155) this.key = Math.min(9, Math.floor(2 * Math.log2(pitch / 155)));
    this.low = low;
    raw[0] = low * Math.max(0, thump - .08) * 1.6;
    raw[1] = (low + .65 * body) * (1 - .85 * thump);
    raw[2] = (.4 * body + 1.25 * voice) * (1 - .8 * fraction(Math.sqrt(rise[1] + rise[2] + rise[3]), body + voice)) * (.18 + .82 * tonal);
    raw[3] = air * (1.025 - fraction(1.5 * highPeak, air) + 1.15 * fraction(Math.sqrt(rise[5]), air));
    raw[4] = mid * (.065 * tonal + attackStrength * (1.3 - .85 * fraction(rise[3] + rise[4], midRise * midRise)));
    raw[5] = (bite * (.4 + 1.35 * fraction(Math.sqrt(rise[3] + rise[4]), bite)) + .12 * voice) * (.23 + .77 * tonal);
    dt = Math.min(100, Math.max(1, dt));
    for (let i = 0; i < 6; i++) {
      peaks[i] = Math.max(.004, raw[i], peaks[i] * Math.exp(-dt / 2200));
      const target = clamp(raw[i] / peaks[i]);
      const time = target > levels[i] ? attack[i] : release[i];
      levels[i] += (target - levels[i]) * (1 - Math.exp(-dt / time));
    }
    return this.key;
  }
}

export function sprite(row, energy, key, ms) {
  if (row === 4) return energy < .1 ? 0 : key + 1;
  if (row !== 1 && row !== 5) return Math.round(energy * 10);
  if (energy < .05) return 0;
  return 1 + Math.round(4.5 * (1 + energy * Math.sin(tau * ms / (row === 1 ? 500 : 250))));
}

export function supported(file) {
  return file.size > 0 && !/[\/\\]/.test(file.name) && /\.(mp3|wav|aac|m4a|flac|ogg|oga|opus|webm|aif|aiff)$/i.test(file.name);
}

export function elapsed(seconds) {
  if (!Number.isFinite(seconds) || seconds < 0) return '0:00';
  return `${Math.floor(seconds / 60)}:${String(Math.floor(seconds % 60)).padStart(2, '0')}`;
}
