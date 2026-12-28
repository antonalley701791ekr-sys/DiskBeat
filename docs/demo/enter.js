const root = document.documentElement;
const preferred = new URLSearchParams(location.search).get('lang');
if (preferred === 'zh' || (preferred !== 'en' && /^zh\b/i.test(navigator.language))) root.lang = 'zh-Hans';
root.classList.add('m-enter', 'mo-js');
setTimeout(() => root.classList.add('m-enter-done'), 700);
setTimeout(() => root.classList.add('mo-safe'), 2500);

// A missing or stalled module must not leave a blank player with inert controls.
setTimeout(() => {
  const retry = document.getElementById('retry');
  if (!retry) return;
  document.getElementById('loading').hidden = true;
  retry.onclick = () => location.reload();
  retry.hidden = false;
}, 5000);
