import test from 'node:test';
import assert from 'node:assert/strict';
import { sampleBeat } from '../../docs/demo/beat.mjs';

test('the opt-in beat is eight seconds of mono PCM with headroom and quiet endpoints', async () => {
  const beat = sampleBeat();
  assert.equal(beat.type, 'audio/wav');
  const wav = Buffer.from(await beat.arrayBuffer());
  assert.equal(wav.toString('ascii', 0, 4), 'RIFF');
  assert.equal(wav.readUInt32LE(4), wav.length - 8);
  assert.equal(wav.toString('ascii', 8, 16), 'WAVEfmt ');
  assert.equal(wav.readUInt16LE(20), 1);
  assert.equal(wav.readUInt16LE(22), 1);
  assert.equal(wav.readUInt16LE(34), 16);
  const rate = wav.readUInt32LE(24);
  assert.equal(wav.readUInt32LE(28), rate * 2);
  assert.equal(wav.toString('ascii', 36, 40), 'data');
  assert.equal(wav.readUInt32LE(40), wav.length - 44);
  assert.equal(wav.length - 44, 8 * rate * 2);
  assert.equal(wav.readInt16LE(44), 0);
  assert.equal(wav.readInt16LE(wav.length - 2), 0);

  // Check every half second, not just a loud first kick followed by silence.
  for (let start = 44; start < wav.length; start += rate) {
    let peak = 0;
    for (let i = start; i < start + rate; i += 2) peak = Math.max(peak, Math.abs(wav.readInt16LE(i)));
    assert.ok(peak > 3000 && peak < 24000, `unexpected peak ${peak} at byte ${start}`);
  }
});
