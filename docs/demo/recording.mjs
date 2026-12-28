// One media element and one graph per selection. Stream the file from a blob
// URL rather than copying an entire recording into a decoded AudioBuffer.
import { Spectrum } from './signal.mjs';

export class Recording {
  constructor(file, onChange, onError) {
    this.name = file.name;
    this.audio = new Audio();
    this.onError = onError;
    this.events = new AbortController();
    try {
      const Context = window.AudioContext || window.webkitAudioContext;
      this.context = new Context();
      this.source = this.context.createMediaElementSource(this.audio);
      this.analyser = this.context.createAnalyser();
      this.analyser.fftSize = 4096;
      this.analyser.smoothingTimeConstant = 0;
      this.source.connect(this.analyser);
      this.analyser.connect(this.context.destination);
      this.fft = new Float32Array(this.analyser.frequencyBinCount);
      this.spectrum = new Spectrum(this.context.sampleRate, this.analyser.fftSize);
      const listen = (name, fn) => this.audio.addEventListener(name, fn, { signal: this.events.signal });
      for (const event of ['play', 'pause', 'ended', 'durationchange', 'timeupdate']) listen(event, onChange);
      listen('pause', () => {
        if (this.audio.paused) this.context.suspend().catch(() => {});
      });
      listen('seeking', () => this.spectrum.reset());
      listen('error', () => onError(this, 'format'));
      this.url = URL.createObjectURL(file);
      this.audio.src = this.url;
    } catch (error) {
      this.close();
      throw error;
    }
  }

  async play() {
    try {
      // Both calls must happen within the user's click or file selection.
      await Promise.all([this.context.resume(), this.audio.play()]);
    } catch (error) {
      if (this.events.signal.aborted || error.name === 'AbortError') return;
      this.audio.pause();
      this.onError(this, error.name === 'NotAllowedError' ? 'gesture' : 'format');
    }
  }

  read(dt) {
    this.analyser.getFloatFrequencyData(this.fft);
    this.spectrum.read(this.fft, dt);
    return this.spectrum;
  }

  close() {
    this.events.abort();
    this.audio.pause();
    this.audio.removeAttribute('src');
    this.audio.load();
    if (this.url) URL.revokeObjectURL(this.url);
    this.source?.disconnect();
    this.analyser?.disconnect();
    this.context?.close().catch(() => {});
  }
}
