// Paint only inside the filled portion. The text and the pattern share one
// fraction, so changing themes doesn't cause the simulated capacity to jump.
import { sprite } from './signal.mjs';

const colors = ['#ed6318', '#863bce', '#008aa8', '#d68c04', '#306ed4', '#dc3048'];
const capacity = [256, 512, 384, 128, 512, 256];
const tau = Math.PI * 2;
const atlas = new Image();
atlas.src = new URL('instruments.png', import.meta.url).href;

export class Drive {
  constructor(parent, i) {
    this.i = i;
    this.element = document.querySelector('#drive').content.firstElementChild.cloneNode(true);
    this.icon = this.element.querySelector('.drive-icon');
    this.name = this.element.querySelector('.drive-name');
    this.value = this.element.querySelector('b');
    this.total = this.element.querySelector('small');
    this.track = this.element.querySelector('.meter canvas');
    this.ctx = this.track.getContext('2d', { alpha: false });
    this.pose = 0;
    if (!atlas.complete) atlas.addEventListener('load', () => this.drawPose(), { once: true });
    else this.drawPose();
    parent.append(this.element);
  }

  drawPose() {
    if (!atlas.naturalWidth) return;
    const side = this.icon.width;
    this.icon.getContext('2d').drawImage(atlas, this.pose * side, this.i * side,
      side, side, 0, 0, side, side);
  }

  label(name, zh, band) {
    const letter = String.fromCharCode(67 + this.i);
    this.name.textContent = `${band ? name : zh ? '本地磁盘' : 'Local Disk'} (${letter}:)`;
    this.total.textContent = zh ? ` 可用，共 ${capacity[this.i]} GB` : ` free of ${capacity[this.i]} GB`;
  }

  draw(level, ms, key, band, reduced) {
    const { ctx, i } = this;
    const filled = .04 + level * .94;
    const text = `${Math.round((1 - filled) * capacity[i])} GB`;
    if (text !== this.value.textContent) this.value.textContent = text;
    const color = band ? colors[i] : filled > .9 ? '#d32b2b' : '#199fd8';
    const { width, height } = this.track;
    const w = Math.round(width * filled);
    ctx.fillStyle = '#e4e7eb';
    ctx.fillRect(0, 0, width, height);
    ctx.fillStyle = color;
    ctx.fillRect(0, 0, w, height);
    if (!band) return;
    const pose = reduced ? 0 : sprite(i, level, key, ms);
    if (pose !== this.pose) {
      this.pose = pose;
      this.drawPose();
    }
    const phase = reduced ? 0 : tau * ms / 1000;
    ctx.save();
    ctx.beginPath();
    ctx.rect(0, 0, w, height);
    ctx.clip();
    ctx.fillStyle = '#fffe';
    ctx.strokeStyle = '#fffd';
    ctx.lineWidth = 2;
    if (i === 0) {
      for (let x = 0; x < w; x += 3) {
        const d = (w - x) / height;
        const amp = Math.abs(Math.cos(9 * d)) * Math.exp(-d * 1.35) * level * height / 2;
        ctx.fillRect(x, height / 2 - amp, 3, 2 + 2 * amp);
      }
    } else if (i === 1 || i === 5) {
      const strings = i === 1 ? 4 : 1;
      for (let n = 0; n < strings; n++) {
        ctx.beginPath();
        for (let x = 0; x <= w; x += 2) {
          const wave = Math.sin(x / (i === 1 ? 31 : 6) + phase * 2 + n);
          const amp = i === 1 ? 2.3 : 10 * Math.cos(x / 75 + phase);
          ctx.lineTo(x, (n + .5) * height / strings + wave * amp * level);
        }
        ctx.stroke();
      }
    } else if (i === 2) {
      for (let x = 0; x < w; x += 11) {
        const amp = 1 + Math.abs(Math.sin(x / 23 + phase) + Math.cos(x / 7)) * level * 6;
        ctx.fillRect(x, height / 2 - amp, 7, amp * 2);
      }
    } else if (i === 3) {
      for (let x = 5; x < w + 12; x += 23) {
        ctx.globalAlpha = .6 + .4 * Math.cos(x + phase * 3);
        ctx.lineWidth = 6;
        ctx.beginPath();
        ctx.moveTo(x, 0);
        ctx.lineTo(x - 9, height);
        ctx.stroke();
      }
    } else {
      for (let x = 0, k = 0; x < w; x += 24, k++) {
        ctx.fillStyle = k % 10 === key && level > .1 ? '#fff' : '#c1d6fa';
        ctx.fillRect(x, 0, 22, height - 5);
        if (![2, 6].includes(k % 7)) {
          ctx.fillStyle = '#122956';
          ctx.fillRect(x + 17, 0, 11, 16);
        }
      }
    }
    ctx.restore();
  }
}
