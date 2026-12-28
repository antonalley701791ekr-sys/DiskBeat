import test from 'node:test';
import assert from 'node:assert/strict';
import { Recording } from '../../docs/demo/recording.mjs';

// Exercise the media lifecycle without browser permissions, a network, or an audio device.
function install(t, fail = false) {
  const calls = [];
  class Media extends EventTarget {
    play() { this.paused = false; return Promise.resolve(); }
    pause() { this.paused = true; this.dispatchEvent(new Event('pause')); }
    removeAttribute(name) { delete this[name]; }
    load() { calls.push('unload'); }
  }
  class Context {
    sampleRate = 44100;
    createMediaElementSource() {
      return { connect() {}, disconnect() { calls.push('disconnect source'); } };
    }
    createAnalyser() {
      if (fail) throw new Error('no analyser');
      return {
        get frequencyBinCount() { return this.fftSize / 2; },
        connect() {}, disconnect() { calls.push('disconnect analyser'); },
        getFloatFrequencyData(db) { db.fill(-Infinity); db[7] = -12; }
      };
    }
    async resume() { calls.push('resume'); }
    async suspend() { calls.push('suspend'); }
    async close() { calls.push('close'); }
  }
  globalThis.Audio = Media;
  globalThis.window = { AudioContext: Context };
  t.after(() => { delete globalThis.Audio; delete globalThis.window; });
  t.mock.method(URL, 'createObjectURL', file => `blob:local/${file.size}`);
  t.mock.method(URL, 'revokeObjectURL', url => { calls.push('revoke ' + url); });
  return calls;
}

test('each track streams a blob, seeks cleanly and releases its graph and listeners', async t => {
  const calls = install(t);
  const track = new Recording({ name: 'local.wav', size: 44 }, () => calls.push('update'), assert.fail);
  assert.equal(track.audio.src, 'blob:local/44');
  await track.play();
  assert.ok(track.read(32).levels[0] > .9);
  track.audio.dispatchEvent(new Event('seeking'));
  assert.equal(track.spectrum.levels[0], 0);
  track.audio.pause();
  track.close();
  track.audio.dispatchEvent(new Event('error'));
  assert.equal(track.audio.src, undefined);
  assert.deepEqual(calls, ['resume', 'update', 'suspend', 'unload', 'revoke blob:local/44',
    'disconnect source', 'disconnect analyser', 'close']);
});

test('partial construction failure closes the audio context', t => {
  const calls = install(t, true);
  assert.throws(() => new Recording({ name: 'a.wav' }, assert.fail, assert.fail), /no analyser/);
  assert.deepEqual(calls, ['unload', 'disconnect source', 'close']);
});

test('a blocked start offers a retry; a late failure of a replaced file is ignored', async t => {
  install(t);
  const errors = [];
  const track = new Recording({ name: 'a.wav', size: 44 }, () => {}, (_, code) => errors.push(code));
  track.audio.play = () => Promise.reject(new DOMException('blocked', 'NotAllowedError'));
  await track.play();
  assert.equal(track.audio.paused, true);
  assert.deepEqual(errors, ['gesture']);
  track.audio.play = () => Promise.reject(new DOMException('unsupported', 'NotSupportedError'));
  const pending = track.play();
  track.close();
  await pending;
  assert.deepEqual(errors, ['gesture']);
});
