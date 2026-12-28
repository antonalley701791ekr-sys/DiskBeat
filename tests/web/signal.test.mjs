import test from 'node:test';
import assert from 'node:assert/strict';
import { elapsed, example, parts, Spectrum, sprite, supported } from '../../docs/demo/signal.mjs';

function fixture(rate = 48000) {
  const spectrum = new Spectrum(rate, 4096);
  const db = new Float32Array(2048).fill(-Infinity);
  function sample(hz, frames = 1) {
    db.fill(-Infinity);
    if (hz) db[Math.round(hz / spectrum.step)] = -16;
    for (let i = 0; i < frames; i++) spectrum.read(db, 33);
    return [...spectrum.levels];
  }
  return { spectrum, sample };
}

test('the initial low transient hits the kick; a sustained low note goes to bass', () => {
  for (const rate of [22050, 44100, 48000, 96000]) {
    const { sample } = fixture(rate);
    const hit = sample(70);
    assert.ok(hit[0] > .9 && hit[1] < hit[0]);
    const held = sample(70, 30);
    assert.ok(held[0] < .01 && held[1] > .9);
    assert.deepEqual(held.slice(2), [0, 0, 0, 0]);
  }
});

test('midrange attacks change piano keys; a held tone excites vocals', () => {
  const { spectrum, sample } = fixture();
  assert.ok(sample(650)[4] > .9);
  const key = spectrum.key;
  assert.ok(sample(650, 20)[2] > .9);
  assert.ok(sample(3100)[5] > .75);
  assert.ok(spectrum.key > key);
});

test('a high transient moves cymbals, subsonic and ultrasonic bins are ignored', () => {
  const { sample } = fixture();
  assert.deepEqual(sample(9), [0, 0, 0, 0, 0, 0]);
  assert.deepEqual(sample(18000), [0, 0, 0, 0, 0, 0]);
  const result = sample(8500);
  assert.ok(result[3] > .9);
  assert.ok(result.every((x, i) => i === 3 || x === 0));
});

test('silence decays and seeking resets the detector including prior peaks', () => {
  const { spectrum, sample } = fixture();
  const first = sample(1550);
  assert.ok(sample(0, 130).every(x => x < .001));
  sample(700);
  spectrum.reset();
  assert.equal(spectrum.key, 0);
  assert.ok(spectrum.levels.every(x => x === 0));
  assert.deepEqual(sample(1550), first);
});

test('silent envelopes drive all six rows within the eleven exported sprite poses', () => {
  const values = new Float32Array(parts.length);
  const poses = parts.map(() => new Set());
  for (let t = 0; t < 20000; t += 16) {
    const key = example(t, values);
    values.forEach((value, row) => {
      assert.ok(value >= 0 && value <= 1);
      const pose = sprite(row, value, key, t);
      assert.ok(Number.isInteger(pose) && pose >= 0 && pose < 11);
      poses[row].add(pose);
    });
  }
  assert.equal(poses.length, 6);
  for (const [row, set] of poses.entries()) {
    assert.ok(set.size >= 5);
    assert.equal(sprite(row, 0, 9, 100), 0);
  }
});

test('file picker rejects empty files, URL strings and playlists', () => {
  for (const name of ['a.mp3', '乐队.M4A', 'a.b.WaV', 'new song.flac', 'recording.ogg', 'voice.opus']) {
    assert.equal(supported({ name, size: 88 }), true);
  }
  assert.equal(supported({ name: 'empty.wav', size: 0 }), false);
  for (const name of ['track.mp3.txt', 'a.m3u8', 'audio.pls', 'stream.url', 'https://example.com/live.wav']) {
    assert.equal(supported({ name, size: 88 }), false);
  }
});

test('elapsed labels are stable for incomplete metadata and long files', () => {
  assert.deepEqual([-1, Infinity, NaN, 0, 9.9, 59.99, 60, 3659].map(elapsed),
    ['0:00', '0:00', '0:00', '0:00', '0:09', '0:59', '1:00', '60:59']);
});
