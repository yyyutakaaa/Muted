// The two circles of Muted, moving the way they do in the app (src/Muted.Core/Dsp/CirclesMotion.cs).
// Blue is the microphone, orange is what goes out, purple is where Muted works.
const WAVES = 8, SPEED = 5, HEIGHT = 0.058, GAP = 0.1, OVERLAP = 0.8, MEMORY = 0.3, POINTS = 180;

const clamp = (x) => Math.min(1, Math.max(0, x));
const smooth = (x) => { const t = clamp(x); return t * t * (3 - 2 * t); };
const mix = (a, b, part) => a + (b - a) * part;
const approach = (now, goal, part) => Math.abs(goal - now) < 0.004 ? goal : mix(now, goal, 1 - Math.exp(-part));

// How high a wave stands, measured above the noise of the room.
class Wave {
  constructor() { this.time = 0; this.level = 0; this.floor = null; this.past = [[0, 0]]; }
  step(sound, seconds) {
    this.time += seconds;
    const db = Math.max(-66, 20 * Math.log10(Math.max(sound, 1e-7)));
    if (this.floor === null) { if (db > -66) this.floor = Math.min(db, -42); }
    else this.floor = db < this.floor ? mix(this.floor, db, Math.min(1, seconds * 12)) : Math.min(db, this.floor + 1.5 * seconds);
    const goal = this.floor === null ? 0 : clamp((db - Math.max(-52, this.floor) - 9) / 32);
    this.level = mix(this.level, goal, 1 - Math.exp(-seconds / (goal > this.level ? 0.05 : 0.14)));
    if (!goal && this.level < 0.004) this.level = 0;
    this.past.push([this.time, this.level]);
    while (this.past[1] && this.past[1][0] < this.time - 0.5) this.past.shift();
  }
  get flat() { return this.past.every((moment) => !moment[1]); }
  at(ago) {
    const moment = this.time - ago;
    let i = this.past.length - 1;
    while (i > 0 && this.past[i][0] > moment) i--;
    const a = this.past[i], b = this.past[i + 1] || a;
    return b[0] > a[0] ? mix(a[1], b[1], clamp((moment - a[0]) / (b[0] - a[0]))) : a[1];
  }
}

export class Circles {
  constructor(svg, together = true) {
    this.svg = svg;
    this.mic = new Wave();
    this.sent = new Wave();
    this.together = together ? 1 : 0;
    this.time = 0;
    const box = svg.viewBox.baseVal;
    this.x = box.width / 2; this.y = box.height / 2; this.r = Number(svg.dataset.r);
    this.parts = Object.fromEntries(['mic', 'sent', 'both', 'clip'].map((name) => [name, svg.querySelector('.' + name)]));
    this.draw();
  }
  // Returns false once the next picture would be the same as this one.
  step(mic, sent, removesNoise, seconds) {
    this.time += seconds;
    this.mic.step(mic, seconds);
    this.sent.step(sent, seconds);
    this.together = approach(this.together, removesNoise ? 1 : 0, seconds / 0.16);
    this.draw();
    return !(this.mic.flat && this.sent.flat && this.together === (removesNoise ? 1 : 0));
  }
  draw() {
    const offset = this.r * (2 + GAP - (OVERLAP + GAP) * this.together) / 2;
    const mic = this.edge(-offset, (ago, side) => mix(this.mic.at(ago), this.sent.at(ago), this.together * smooth((side - 0.1) / 0.5)));
    const sent = this.edge(offset, (ago) => mix(this.mic.at(ago), this.sent.at(ago), this.together));
    this.parts.mic.setAttribute('d', mic);
    this.parts.clip.setAttribute('d', mic);
    this.parts.sent.setAttribute('d', sent);
    this.parts.both.setAttribute('d', sent);
  }
  edge(centre, levelAt) {
    const half = POINTS / 2, levels = [], path = [];
    for (let i = 0; i <= half; i++) {
      const side = -Math.cos(Math.PI * i / half);
      levels.push(levelAt(MEMORY * (1 + side) / 2, side));
    }
    for (let i = 0; i < POINTS; i++) {
      const angle = 2 * Math.PI * i / POINTS, phase = WAVES * angle - SPEED * this.time;
      const wave = Math.sin(phase) + 0.13 * Math.cos(2 * phase);
      const distance = this.r * (1 + HEIGHT * levels[Math.abs(half - i)] * wave);
      path.push((this.x + centre + distance * Math.cos(angle)).toFixed(1) + ' ' + (this.y + distance * Math.sin(angle)).toFixed(1));
    }
    return 'M' + path.join('L') + 'Z';
  }
}
