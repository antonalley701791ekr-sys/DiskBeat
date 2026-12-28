import assert from 'node:assert/strict';

const names = {
  en: ['start-en', 'diskbeat-en', 'diskband-en'],
  zh: ['start-zh', 'diskbeat', 'diskband']
};
const full = lang => names[lang].map((name, i) => `${i ? '' : 'demo/'}${name}.png`);
const preview = lang => `demo/${names[lang][2]}-small.png`;

export async function checkGuide(browser, origin, width, height, lang) {
  const phone = width < 600;
  const page = await browser.newPage({ viewport: { width, height }, isMobile: phone, hasTouch: phone });
  page.setDefaultTimeout(10000);
  const requests = [], errors = [];
  page.on('pageerror', error => errors.push(error.message));
  page.on('request', request => {
    const path = new URL(request.url()).pathname;
    if (/\/(start-|diskbeat|diskband).*\.png$/.test(path)) requests.push(path.slice('/docs/'.length));
  });
  const links = page.locator('#setup .mo-pc__visual');
  const candidates = language => phone ? names[language].map(name => `demo/${name}-small.png`) : full(language);
  const targets = () => links.evaluateAll(items => items.map(link => link.getAttribute('href')));
  const checkImages = async language => {
    await page.waitForFunction(() => {
      const images = [...document.querySelectorAll('#setup img')];
      return images.length === 3 && images.every(img => img.complete && img.naturalWidth && img.alt);
    });
    assert.deepEqual(await targets(), full(language));
    const actual = await links.locator('img').evaluateAll(items => items.map(img => new URL(img.currentSrc).pathname));
    assert.deepEqual(actual, candidates(language).map(path => '/docs/' + path));
    assert.equal(await links.first().locator('img').getAttribute('alt'),
      language === 'zh' ? 'DiskBeat 快速上手' : 'DiskBeat Quick start');
  };

  // The initial static player may reuse the small Disk Band thumbnail. Neither
  // the guide nor a language switch at the top should fetch any other artwork.
  await page.goto(`${origin}/docs/?lang=${lang}`, { waitUntil: 'networkidle' });
  assert.deepEqual(await targets(), full(lang));
  const other = lang === 'zh' ? 'en' : 'zh';
  await page.locator('#language').click();
  assert.deepEqual(await targets(), full(other));
  assert.equal(await links.locator('img').count(), 0);
  assert.deepEqual(requests.filter(path => path !== preview(lang)), []);
  await page.locator('#setup').evaluate(node => node.scrollIntoView({ behavior: 'instant' }));
  await checkImages(other);
  assert.deepEqual(requests.filter(path => path !== preview(lang)).sort(), candidates(other).sort());
  await page.locator('#language').click();
  await checkImages(lang);
  if (!phone) {
    // Narrow laptops use a flex layout but still pin the screenshots. Walk all
    // three chapters and check the visible content, not just the section height.
    await page.setViewportSize({ width: 1024, height: 768 });
    for (const [step, src] of full(lang).entries()) {
      await page.locator('#setup').evaluate((section, index) => {
        const top = scrollY + section.getBoundingClientRect().top;
        scrollTo({ top: top + index * innerHeight * 0.45, behavior: 'instant' });
      }, step);
      await page.locator(`#setup.is-live a.is-on[href="${src}"]`).waitFor();
      for (const selector of ['.mo-pc__text', '.mo-pc__visuals']) {
        const box = await page.locator(selector).boundingBox();
        assert.ok(box.y >= 0 && box.y + box.height <= 768, `${selector} cropped at step ${step + 1}`);
      }
    }
  }
  assert.deepEqual(errors, []);
  console.log(`PASS ${width}x${height} ${lang}: deferred guide, responsive images and both language switches`);
  await page.close();
}

export async function checkFallbacks(browser, origin) {
  const page = await browser.newPage({ viewport: { width: 375, height: 667 }, reducedMotion: 'reduce' });
  await page.addInitScript(() => {
    for (const name of ['AudioContext', 'webkitAudioContext']) Object.defineProperty(window, name, { value: undefined });
  });
  await page.route('**/demo/start-zh*.png', route => route.abort());
  await page.goto(`${origin}/docs/?lang=zh#setup`);
  const first = page.locator('#setup .mo-pc__visual').first();
  await page.locator('#setup img').first().waitFor();
  await first.locator('span').waitFor();
  assert.equal(await first.getAttribute('href'), 'demo/start-zh.png');
  assert.equal(await first.innerText(), 'DiskBeat 快速上手');
  assert.ok(await page.locator('#sample').isHidden() && await page.locator('#choose').isHidden());
  assert.match(await page.locator('.hero__lead').innerText(), /无声试演/);
  await page.locator('#play').click();
  assert.equal(await page.locator('#play').getAttribute('title'), '暂停');
  await page.locator('#language').click();
  assert.match(await page.locator('.hero__lead').innerText(), /Web Audio/);
  await page.close();

  const staticPage = await browser.newPage({ javaScriptEnabled: false });
  await staticPage.goto(`${origin}/docs/?lang=en#setup`);
  const images = staticPage.locator('#setup img');
  assert.equal(await images.count(), 3);
  assert.ok(await images.evaluateAll(items => items.every(img => img.alt && img.naturalWidth && img.src === img.closest('a').href)));
  await staticPage.close();
  console.log('PASS silent-only playback, failed thumbnail link and no-script guide');
}
