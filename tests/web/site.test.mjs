import { readFileSync } from 'node:fs';
import test from 'node:test';
import assert from 'node:assert/strict';

const root = new URL('../../docs/', import.meta.url);
const page = readFileSync(new URL('index.html', root), 'utf8');

test('the demo loads assets locally and has no upload or remote media destination', () => {
  const policy = page.match(/http-equiv="Content-Security-Policy" content="([^"]+)"/)[1];
  const rules = policy.split(';').map(s => s.trim());
  for (const rule of ["default-src 'none'", "connect-src 'none'", "form-action 'none'", "media-src blob:", "script-src 'self'"]) {
    assert.ok(rules.includes(rule), `Missing policy: ${rule}`);
  }
  assert.doesNotMatch(page, /<(form|iframe)\b/i);
  for (const [, asset] of page.matchAll(/(?:\bsrc|data-src-zh|<link rel="(?:icon|stylesheet|preload|modulepreload)"[^>]*?href)="([^"]+)"/g)) {
    const path = new URL(asset, root);
    assert.ok(path.href.startsWith(root.href), `Non-local asset: ${asset}`);
    assert.ok(readFileSync(path).length, `Missing asset: ${asset}`);
  }
});

test('the native sprite atlas contains six rows of eleven square frames', () => {
  const atlas = readFileSync(new URL('demo/instruments.png', root));
  assert.equal(atlas.toString('ascii', 1, 4), 'PNG');
  assert.equal(atlas.readUInt32BE(16), 11 * 112);
  assert.equal(atlas.readUInt32BE(20), 6 * 112);
});
