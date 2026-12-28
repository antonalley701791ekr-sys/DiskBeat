// Four original bars at 120 BPM. Render only on request, synchronously so the
// same click can unlock Web Audio. The result takes the normal local-file path.
export function sampleBeat() {
  const rate = 24000;
  const mix = new Float32Array(8 * rate);
  const tau = Math.PI * 2;
  let seed = 1;
  function noise() {
    seed = (Math.imul(seed, 1664525) + 1013904223) | 0;
    return seed / 2147483648;
  }

  // A step is a sixteenth note. Taper both ends, including the last note of the clip.
  function add(step, seconds, voice) {
    const start = step * rate / 8;
    const count = Math.min(Math.round(seconds * rate), mix.length - start);
    for (let i = 0; i < count; i++) {
      const fade = Math.min(1, i / 72, (count - 1 - i) / 480);
      mix[start + i] += fade * voice(i / rate);
    }
  }
  function note(step, midi, bass) {
    const w = tau * 440 * 2 ** ((midi - 69) / 12);
    if (bass) {
      add(step, .36, t => .17 * Math.exp(-5 * t) * (Math.sin(w * t) + .32 * Math.sin(2 * w * t)));
    } else {
      add(step, .64, t => .07 * Math.exp(-6 * t) * Math.sin(w * t + 1.4 * Math.exp(-15 * t) * Math.sin(3 * w * t)));
    }
  }

  // Dm7 – G7 – Em7 – Cmaj7. Leave gaps between the bass, keys and backbeat.
  const bars = [[38, 53, 57, 60], [43, 53, 59, 62], [40, 55, 59, 62], [36, 52, 55, 59]];
  for (const [bar, [root, ...chord]] of bars.entries()) {
    const s = bar * 16;
    for (const beat of [0, 6, 8]) {
      add(s + beat, .35, t => .32 * Math.exp(-12 * t) * Math.sin(tau * (53 * t - 3 * Math.exp(-42 * t))));
    }
    for (const beat of [4, 12]) {
      add(s + beat, .23, t => .13 * Math.exp(-18 * t) * (noise() + Math.sin(tau * 190 * t)));
    }
    for (let i = 0; i < 16; i += 2) {
      let last = 0;
      add(s + i, .09, t => {
        const before = last;
        last = noise();
        return (last - before) * (i % 4 ? .05 : .018) * Math.exp(-50 * t);
      });
    }
    note(s, root, true);
    note(s + 5, root + 12, true);
    note(s + 8, root, true);
    note(s + 11, root + 7, true);
    for (const key of chord) note(s + 2, key, false);
    for (const [i, key] of chord.entries()) note(s + 7 + i * 3, key + 12, false);
  }
  return wav(mix, rate);
}

function wav(samples, rate) {
  const bytes = samples.length * 2;
  const data = new DataView(new ArrayBuffer(44 + bytes));
  const tag = (offset, text) => {
    for (const c of text) data.setUint8(offset++, c.charCodeAt(0));
  };
  tag(0, 'RIFF'); tag(8, 'WAVEfmt '); tag(36, 'data');
  data.setUint32(4, 36 + bytes, true);
  data.setUint32(16, 16, true);
  data.setUint16(20, 1, true); // PCM
  data.setUint16(22, 1, true); // mono
  data.setUint32(24, rate, true);
  data.setUint32(28, rate * 2, true);
  data.setUint16(32, 2, true);
  data.setUint16(34, 16, true);
  data.setUint32(40, bytes, true);
  for (let i = 0; i < samples.length; i++) {
    data.setInt16(44 + 2 * i, Math.round(Math.max(-1, Math.min(1, samples[i])) * 32767), true);
  }
  return new Blob([data], { type: 'audio/wav' });
}
