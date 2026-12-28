import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { createServer } from 'node:http';
import { extname } from 'node:path';
import { chromium } from 'playwright-core';
import { sampleBeat } from '../../docs/demo/beat.mjs';

// Serve only the static site and its existing manual checks on an ephemeral loopback port.
const types = { '.html': 'text/html', '.css': 'text/css', '.js': 'text/javascript',
  '.mjs': 'text/javascript', '.png': 'image/png', '.woff2': 'font/woff2' };
const server = createServer(async (req, res) => {
  const { pathname } = new URL(req.url, 'http://localhost');
  const type = types[extname(pathname)];
  if (req.method !== 'GET' || !type || !(pathname.startsWith('/docs/') || pathname === '/tests/web/browser.html')) {
    return res.writeHead(404).end();
  }
  try {
    const body = await readFile(new URL('../..' + pathname, import.meta.url));
    res.writeHead(200, { 'Content-Type': type }).end(body);
  } catch {
    res.writeHead(404).end();
  }
});
await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
const origin = `http://127.0.0.1:${server.address().port}`;
const url = lang => `${origin}/docs/index.html?lang=${lang}`;

async function checkDemo(browser, width, height, lang, reduced) {
  const phone = width < 600;
  const page = await browser.newPage({ viewport: { width, height }, isMobile: phone, hasTouch: phone,
    reducedMotion: reduced ? 'reduce' : 'no-preference' });
  const errors = [];
  page.on('pageerror', e => errors.push(e.message));
  await page.route('**/*', route => {
    const req = route.request();
    if (req.method() === 'GET' && new URL(req.url()).origin === origin) return route.continue();
    errors.push(`${req.method()} ${req.url()}`);
    return route.abort();
  });
  page.setDefaultTimeout(10000);
  const el = id => page.locator('#' + id);
  await page.addInitScript(() => {
    const play = HTMLMediaElement.prototype.play;
    window.playAttempts = 0;
    HTMLMediaElement.prototype.play = function () {
      window.playAttempts++;
      return play.call(this);
    };
  });
  await page.goto(url(lang));
  await el('sample').waitFor();
  const labels = {
    en: { play: 'Play', pause: 'Pause', silent: 'Silent demo', sample: 'Sample beat' },
    zh: { play: '播放', pause: '暂停', silent: '无声试演', sample: '示例节拍' }
  };
  const first = labels[lang];
  const other = lang === 'en' ? labels.zh : labels.en;
  const initial = reduced ? 'play' : 'pause';
  assert.equal(await el('play').getAttribute('title'), first[initial]);
  assert.equal(await el('source').innerText(), first.silent);
  assert.ok(await el('seek').isHidden());
  const bottom = await page.evaluate(() => Math.max(...['play', 'sample', 'choose'].map(id => {
    const button = document.getElementById(id);
    const rect = button.getBoundingClientRect();
    if (rect.left < 0 || rect.right > innerWidth || rect.height < 44 || button.scrollWidth > button.clientWidth) {
      throw Error(`Clipped or undersized first action: ${id}`);
    }
    return rect.bottom;
  })));
  assert.ok(bottom <= height, `Playback controls below fold: ${bottom} > ${height}`);

  // A trusted activation, with the real browser decoder and analyser. Mute only the output.
  assert.equal(await page.evaluate(() => window.playAttempts), 0);
  if (phone) await el('sample').tap();
  else await el('sample').press('Enter');
  await el('seek').waitFor();
  await page.waitForFunction(() => document.querySelector('#seek').valueAsNumber > 0 &&
    [...document.querySelectorAll('.meter canvas')].some(canvas => {
      // The silent floor is 4%. A filled pixel at 25% requires an actual signal.
      const pixel = canvas.getContext('2d').getImageData(canvas.width / 4, 1, 1, 1).data;
      return pixel[0] !== 228 || pixel[1] !== 231 || pixel[2] !== 235;
    }));
  assert.equal(await page.evaluate(() => window.playAttempts), 1);
  const player = await el('player').boundingBox();
  const header = await page.locator('header').boundingBox();
  assert.ok(player.y >= header.height && player.y + player.height <= height + 1,
    `Player is cropped during playback: ${player.y}–${player.y + player.height} at ${width}x${height}`);
  assert.equal(await el('play').getAttribute('title'), first.pause);
  assert.match(await el('time').textContent(), / \/ 0:08$/);
  assert.ok(await el('play').evaluate(button => document.activeElement === button));
  await el('play').click();
  assert.equal(await el('play').getAttribute('title'), first.play);
  await el('language').click();
  assert.equal(await el('source').textContent(), other.sample);
  await el('windows').click();
  assert.equal(await el('windows').getAttribute('aria-pressed'), 'true');
  await el('seek').evaluate(seek => {
    seek.value = 925;
    seek.dispatchEvent(new Event('input'));
  });
  await el('play').click();
  await page.waitForFunction(() => ['Replay', '重播'].includes(document.querySelector('#play').title));
  await el('play').click();
  await page.waitForFunction(() => document.querySelector('#seek').valueAsNumber < 500);
  await el('reset').click();
  assert.ok(await el('sample').evaluate(button => document.activeElement === button));
  assert.ok(await el('seek').isHidden());
  assert.equal(await el('play').getAttribute('title'), other[initial]);

  // Exercise the actual native picker, not just the change event in browser.html.
  if (!phone) {
    await page.keyboard.press('Tab');
    assert.ok(await el('audio-file').evaluate(input => {
      const style = getComputedStyle(input);
      return input.matches(':focus-visible') && style.opacity === '1' && parseFloat(style.outlineWidth) >= 2;
    }), 'visible keyboard focus from sample to native file input');
  }
  const [picker] = await Promise.all([
    page.waitForEvent('filechooser'),
    phone ? el('audio-file').tap() : el('audio-file').press('Enter')
  ]);
  const name = 'Local <test> song.wav';
  await picker.setFiles({ name, mimeType: 'audio/wav', buffer: Buffer.from(await sampleBeat().arrayBuffer()) });
  await el('seek').waitFor();
  assert.equal(await el('source').textContent(), name);
  await el('reset').click();
  assert.ok(await el('audio-file').evaluate(input => document.activeElement === input));
  assert.deepEqual(errors, []);
  console.log(`PASS ${width}x${height} ${lang} reduced=${reduced}: controls end at ${Math.round(bottom)}px; beat, pause, seek, replay, file picker, reset`);

  await page.goto(`${origin}/tests/web/browser.html`);
  await page.waitForFunction(() => ['PASS', 'FAIL'].includes(document.title));
  const report = await el('results').textContent();
  assert.equal(await page.title(), 'PASS', report);
  assert.deepEqual(errors, []);
  console.log(report);
  await page.close();
}

async function checkRecovery(browser) {
  const page = await browser.newPage();
  await page.route('**/demo/player.mjs', route => route.abort(), { times: 1 });
  await page.goto(url('zh'));
  await page.locator('#retry').waitFor({ timeout: 10000 });
  assert.ok(await page.locator('#choose').isHidden());
  assert.ok(await page.locator('.hero .btn--primary').isVisible());
  await page.locator('#retry').click();
  await page.locator('#sample').waitFor({ timeout: 10000 });
  assert.equal(await page.locator('#source').textContent(), '无声试演');
  await page.close();
  console.log('PASS failed module: static preview, Windows link and retry to silent demo');
}

let browser;
try {
  browser = await chromium.launch({ channel: 'chrome', args: ['--mute-audio'] });
  console.log(`Chrome ${browser.version()}`);
  await checkDemo(browser, 1440, 900, 'en', false);
  await checkDemo(browser, 390, 844, 'en', false);
  await checkDemo(browser, 375, 667, 'zh', true);
  await checkDemo(browser, 320, 568, 'en', true);
  await checkRecovery(browser);
} finally {
  await browser?.close();
  server.close();
}
