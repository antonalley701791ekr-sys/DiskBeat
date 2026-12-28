import { sampleBeat } from './beat.mjs';
import { Drive } from './drive.mjs';
import { Recording } from './recording.mjs';
import { elapsed, example, parts, supported } from './signal.mjs';

const $ = id => document.getElementById(id);
const reduced = matchMedia('(prefers-reduced-motion: reduce)');
const hasAudio = typeof (window.AudioContext || window.webkitAudioContext) === 'function';
const drives = parts.map((_, i) => new Drive($('drives'), i));
const zhParts = ['底鼓', '贝斯', '人声', '镲片', '钢琴', '电吉他'];
const demo = { levels: new Float32Array(6), key: 0 };
let demoTime = 72, running = !reduced.matches, band = true;
let recording = null, failure = '', frame = 0, last = 0, visible = true;
let zh = document.documentElement.lang === 'zh-Hans';
const text = (en, cn) => zh ? cn : en;
const copy = [...document.querySelectorAll('[data-zh]')].map(node => [node, node.textContent]);
const guide = [...document.querySelectorAll('[data-src-zh]')].map(link => ({
  link, en: link.getAttribute('href'), label: link.querySelector('span')
}));
const names = [
  ['nav', 'Main', '主导航'], ['.nav__toggle', 'Menu', '菜单'], ['#player', 'DiskBeat demo', 'DiskBeat 试演'],
  ['.console', 'Playback', '播放控制'], ['.themes', 'Drive theme', '磁盘主题'], ['#reset', 'Back to silent demo', '返回无声试演'],
  ['#seek', 'Playback position', '播放进度']
];
const errors = {
  format: ['Cannot play this file. Try an MP3 or WAV.', '无法播放此文件，请试试 MP3 或 WAV。'],
  gesture: ['Press play to start the audio.', '点播放按钮开始播放。'],
  unavailable: ['Audio analysis is unavailable in this browser.', '当前浏览器不支持音频分析。']
};

// Keep real, localized links while the player is in view. Don't let the preload
// scanner fetch English screenshots before we know which language to show.
let guideVisible = false;
function updateGuide(printing = false) {
  for (const { link, en, label } of guide) {
    const src = text(en, link.dataset.srcZh);
    if (link.getAttribute('href') !== src) {
      link.href = src;
      link.replaceChildren(label);
    }
    if (!guideVisible && !printing) continue;
    if (label.isConnected) {
      const img = new Image(Number(link.dataset.width), Number(link.dataset.height));
      const thumb = src.split('/').pop().replace('.png', '-small.png');
      img.alt = label.textContent;
      img.onerror = () => img.replaceWith(label);
      img.loading = 'lazy';
      img.sizes = '(max-width: 640px) 90vw, 48vw';
      img.srcset = `demo/${thumb} 560w, ${src} ${link.dataset.width}w`;
      img.src = src;
      label.replaceWith(img);
    }
    if (printing) link.querySelector('img').loading = 'eager';
  }
}

function translate() {
  document.documentElement.lang = zh ? 'zh-Hans' : 'en';
  document.title = text('DiskBeat · A music visualizer for Windows File Explorer', 'DiskBeat · Windows 资源管理器音乐可视化');
  $('language').lang = zh ? 'en' : 'zh-Hans';
  $('language').textContent = text('简体中文', 'English');
  for (const [node, en] of copy) node.textContent = text(en, node.dataset.zh);
  if (!hasAudio) {
    document.querySelector('.hero__lead').textContent = text(
      'Watch six drives move in silence. To play music, open this page in a browser with Web Audio.',
      '当前浏览器只能无声试演。想试听节拍或选择歌曲，请换用支持 Web Audio 的浏览器。');
  }
  updateGuide();
  for (const [selector, en, cn] of names) document.querySelector(selector).setAttribute('aria-label', text(en, cn));
  $('reset').title = $('reset').getAttribute('aria-label');
  setTheme(band);
  update();
}

function setTheme(useBand) {
  band = useBand;
  $('band').setAttribute('aria-pressed', band);
  $('windows').setAttribute('aria-pressed', !band);
  $('drives').classList.toggle('windows', !band);
  drives.forEach((drive, i) => drive.label(text(parts[i], zhParts[i]), zh, band));
  paint(0);
}

function paint(dt) {
  if (!recording) {
    demoTime += dt;
    demo.key = example(demoTime, demo.levels);
  }
  const ms = recording ? recording.audio.currentTime * 1000 : demoTime;
  const { levels, key } = recording ? (dt ? recording.read(dt) : recording.spectrum) : demo;
  for (const [i, drive] of drives.entries()) drive.draw(levels[i], ms, key, band, reduced.matches);
}

function playing() {
  return recording ? !recording.audio.paused && !recording.audio.ended : running;
}

function tick(now) {
  const dt = now - last;
  if (dt >= (reduced.matches ? 125 : 32)) {
    paint(last ? Math.min(dt, 100) : 32);
    last = now;
  }
  frame = requestAnimationFrame(tick);
}

function schedule() {
  if (playing() && visible && !document.hidden) {
    if (!frame) frame = requestAnimationFrame(tick);
  } else {
    cancelAnimationFrame(frame);
    frame = last = 0;
  }
}

function update() {
  const audio = recording?.audio;
  const label = playing() ? text('Pause', '暂停') : audio?.ended ? text('Replay', '重播') : text('Play', '播放');
  $('play').setAttribute('aria-label', label);
  $('play').title = label;
  $('symbol').setAttribute('d', playing() ? 'M4 3h4v14H4zm8 0h4v14h-4z' : 'M5 2L18 10L5 18Z');
  // A generated Blob has no filename, unlike a File from the picker or a drop.
  const name = recording?.name ?? (audio ? text('Sample beat', '示例节拍') : text('Silent demo', '无声试演'));
  $('sample').hidden = !hasAudio || !!audio;
  if ($('source').textContent !== name) $('source').textContent = name;
  $('reset').hidden = $('time').hidden = !audio;
  $('seek').hidden = !audio || !Number.isFinite(audio.duration) || audio.duration <= 0;
  if (audio) {
    const time = `${elapsed(audio.currentTime)} / ${elapsed(audio.duration)}`;
    $('time').textContent = time;
    $('seek').setAttribute('aria-valuetext', time);
    if (!$('seek').hidden) $('seek').value = Math.round(1000 * audio.currentTime / audio.duration);
  }
  $('error').hidden = !failure;
  const message = failure ? text(...errors[failure]) : '';
  if (message !== $('error').textContent) $('error').textContent = message;
  schedule();
}

function reset(error = '') {
  recording?.close();
  recording = null;
  failure = error;
  paint(0);
  update();
}

function playbackError(track, error) {
  if (track !== recording) return;
  if (error === 'format') reset(track.name ? error : 'unavailable');
  else { failure = error; update(); }
}

function choose(file) {
  if (!file) return;
  if (!supported(file)) {
    failure = 'format';
    update();
    return;
  }
  start(file);
}

function start(file) {
  recording?.close();
  recording = null;
  failure = '';
  try {
    recording = new Recording(file ?? sampleBeat(), update, playbackError);
  } catch {
    reset('unavailable');
    return;
  }
  recording.play();
  paint(0);
  update();
  // The seek row expands the player. Reveal all six drives on a short phone,
  // without moving a player that already fits or scrolling on resume/seek.
  $('player').scrollIntoView({ block: 'nearest', behavior: 'instant' });
}

$('language').onclick = () => {
  zh = !zh;
  const url = new URL(location.href);
  url.searchParams.set('lang', zh ? 'zh' : 'en');
  history.replaceState(null, '', url);
  translate();
};
$('band').onclick = () => setTheme(true);
$('windows').onclick = () => setTheme(false);
$('play').onclick = () => {
  failure = '';
  if (!recording) running = !running;
  else if (playing()) recording.audio.pause();
  else recording.play();
  update();
};
$('seek').oninput = event => {
  const audio = recording?.audio;
  if (audio && Number.isFinite(audio.duration)) audio.currentTime = audio.duration * event.target.valueAsNumber / 1000;
};
$('sample').onclick = () => {
  start();
  // The sample button leaves the tab order during playback.
  if (recording) $('play').focus({ preventScroll: true });
};
$('reset').onclick = () => {
  const next = recording?.name ? 'audio-file' : 'sample';
  reset();
  $(next).focus({ preventScroll: true });
};
$('choose').hidden = !hasAudio;
$('audio-file').onchange = event => {
  const [file] = event.target.files;
  event.target.value = '';
  choose(file);
};
// Never navigate away to a dropped file. Only the player accepts a selection.
for (const type of ['dragover', 'drop']) {
  document.addEventListener(type, event => {
    if (!event.dataTransfer.types.includes('Files')) return;
    event.preventDefault();
    const inside = hasAudio && $('player').contains(event.target);
    $('player').classList.toggle('drop', inside && type === 'dragover');
    if (type === 'drop' && inside) choose(event.dataTransfer.files[0]);
  });
}
$('player').ondragleave = event => {
  if (!$('player').contains(event.relatedTarget)) $('player').classList.remove('drop');
};
reduced.addEventListener('change', () => { running = !reduced.matches; paint(0); update(); });
document.addEventListener('visibilitychange', schedule);
if ('IntersectionObserver' in window) {
  new IntersectionObserver(([entry]) => {
    visible = entry.isIntersecting;
    schedule();
  }).observe($('player'));
  // Start as the setup section enters the viewport, before its first screenshot.
  new IntersectionObserver(([entry]) => {
    guideVisible = entry.isIntersecting;
    if (guideVisible) updateGuide();
  }, { rootMargin: '0px 0px -1px' }).observe($('setup'));
  const links = document.querySelectorAll('.nav__links a[href^="#"]');
  const nav = new IntersectionObserver(entries => {
    for (const entry of entries) {
      const link = [...links].find(a => a.hash === '#' + (entry.target.id || 'top'));
      if (entry.isIntersecting) link.setAttribute('aria-current', 'location');
      else link.removeAttribute('aria-current');
    }
  }, { rootMargin: '-30% 0px -69% 0px' });
  nav.observe(document.querySelector('.hero'));
  nav.observe($('setup'));
} else guideVisible = true;
window.addEventListener('beforeprint', () => updateGuide(true));
window.addEventListener('pagehide', () => { visible = false; reset(); });
window.addEventListener('pageshow', () => { visible = true; schedule(); });
translate();
$('preview').remove();
