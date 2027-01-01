// The sound demo on the home page. Both versions of a clip play at once, so you can switch
// noise removal on and off in the middle of a word.
import { Circles } from './circles.js';

const demo = document.querySelector('.demo');
const still = matchMedia('(prefers-reduced-motion: reduce)');
const play = demo.querySelector('.play');
const filter = demo.querySelector('[role=switch]');
const clips = [...demo.querySelectorAll('[name=clip]')];
const problem = demo.querySelector('.problem');
const circles = new Circles(demo.querySelector('svg.circles'), still.matches);

let audio, tracks = null, asked = 0, previous = 0, drawing = false;
const buffers = {};
const removesNoise = () => filter.getAttribute('aria-checked') === 'true';

async function load(name) {
  buffers[name] ||= Promise.all(['before', 'after'].map(async (side) => {
    const answer = await fetch(`assets/audio/${name}-${side}.mp3`);
    if (!answer.ok) throw new Error(answer.status);
    return audio.decodeAudioData(await answer.arrayBuffer());
  }));
  buffers[name].catch(() => { delete buffers[name]; });
  return buffers[name];
}

function stop() {
  asked++;
  tracks?.forEach((track) => track.source.stop());
  tracks = null;
  show(false);
}

function show(playing) {
  play.setAttribute('aria-pressed', playing);
  play.querySelector('span').textContent = playing ? 'Stop' : 'Hear it';
}

async function start() {
  stop();
  const turn = asked;
  problem.hidden = true;
  show(true);
  try {
    audio ||= new AudioContext();
    audio.resume();
    const pair = await load(clips.find((clip) => clip.checked).value);
    if (turn !== asked) return;
    const at = audio.currentTime + 0.05;
    tracks = pair.map((buffer, side) => {
      const source = audio.createBufferSource(), gain = audio.createGain(), meter = audio.createAnalyser();
      source.buffer = buffer;
      source.loop = true;
      meter.fftSize = 2048;
      gain.gain.value = removesNoise() === (side === 1) ? 1 : 0;
      source.connect(meter);
      source.connect(gain).connect(audio.destination);
      source.start(at);
      return { source, gain, meter, samples: new Float32Array(meter.fftSize) };
    });
    draw();
  } catch {
    if (turn !== asked) return;
    stop();
    problem.hidden = false;
  }
}

function loudness(track) {
  if (!track) return 0;
  track.meter.getFloatTimeDomainData(track.samples);
  let sum = 0;
  for (const sample of track.samples) sum += sample * sample;
  return Math.sqrt(sum / track.samples.length);
}

function frame(now) {
  const seconds = Math.min(0.05, Math.max(0, (now - previous) / 1000));
  previous = now;
  const quiet = still.matches;
  const moves = circles.step(quiet ? 0 : loudness(tracks?.[0]), quiet ? 0 : loudness(tracks?.[1]), removesNoise(), seconds);
  drawing = moves || Boolean(tracks && !quiet);
  if (drawing) requestAnimationFrame(frame);
}

function draw() {
  if (drawing) return;
  drawing = true;
  previous = performance.now();
  requestAnimationFrame(frame);
}

play.addEventListener('click', () => (play.getAttribute('aria-pressed') === 'true' ? stop() : start()));
clips.forEach((clip) => clip.addEventListener('change', start));
filter.addEventListener('click', () => {
  filter.setAttribute('aria-checked', !removesNoise());
  tracks?.forEach((track, side) => track.gain.gain.setTargetAtTime(removesNoise() === (side === 1) ? 1 : 0, audio.currentTime, 0.03));
  draw();
});
document.addEventListener('visibilitychange', () => { if (document.hidden) stop(); });

demo.classList.add('ready');
if (!still.matches) setTimeout(draw, 350);
