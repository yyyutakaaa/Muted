// Puts the website together: node website/build.mjs, and the result is in website/out.
// Every file in pages/ is the text of one page. The layout, the menus and the little
// pictures of settings are made here. Versions come from CHANGELOG.md, the virus scan from README.md.
import { cpSync, mkdirSync, readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const out = join(here, 'out');
const site = 'https://muted.mehdioul.dev/';
const repo = 'https://github.com/yyyutakaaa/Muted';
const changelog = readFileSync(join(here, '..', 'CHANGELOG.md'), 'utf8').replaceAll('\r', '');
const readme = readFileSync(join(here, '..', 'README.md'), 'utf8').replaceAll('\r', '');

// ---------------------------------------------------------------- versions

const versions = changelog.split(/^## \[/m).slice(1)
  .map((part) => {
    const [, version, date, text] = part.match(/^([^\]]+)\](?: - (\S+))?\n([\s\S]*)$/);
    return { version, date, text, beta: version.includes('-'), core: version.split('-')[0] };
  })
  .filter((entry) => entry.date);
const stable = versions.find((entry) => !entry.beta);
const beta = versions[0].beta ? versions[0] : null;
const installer = (entry) => `${repo}/releases/download/v${entry.version}/Muted-Setup-${entry.core}.exe`;
const release = (entry) => `${repo}/releases/tag/v${entry.version}`;
// The README names the version that was scanned. Without a scan of this one, the page says nothing.
const scan = readme.match(/VirusTotal found nothing in the (\S+) installer: (\d+ of \d+ scanners) flagged it on\s+([^.]+)\. \[See the scan\]\((\S+?)\)/);
// The tutorials show the window that came with the betas of 0.12 and 1.0.
const tutorialsNeedBeta = Number(stable.core.split('.')[0]) === 0 && Number(stable.core.split('.')[1]) < 12;
const day = (date) => new Date(date + 'T00:00:00Z').toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric', timeZone: 'UTC' });

// ---------------------------------------------------------------- tutorials

const groups = [
  ['Start here', ['set-up', 'window']],
  ['Connect an app', ['discord', 'teams', 'zoom', 'meet', 'obs', 'games']],
  ['Sound better', ['modes', 'tune', 'speakers', 'voice-test', 'clean-what-you-hear']],
  ['Every day', ['shortcuts', 'profiles', 'stream-deck']]
];
const order = groups.flatMap(([, names]) => names);

// ---------------------------------------------------------------- pieces

const escape = (text) => text.replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;').replaceAll('"', '&quot;');
const icons = {
  mic: '<rect x="9" y="3" width="6" height="11" rx="3"/><path d="M5 11a7 7 0 0 0 14 0M12 18v3"/>',
  muted: '<circle cx="8.500" cy="12" r="6"/><circle cx="15.500" cy="12" r="6"/>',
  cable: '<circle cx="5" cy="7" r="2.5"/><circle cx="19" cy="17" r="2.5"/><path d="M7.5 7H10a2.5 2.5 0 0 1 2.5 2.5v5A2.5 2.5 0 0 0 15 17h1.5"/>',
  call: '<path d="M4 5h16v11H11l-4 4v-4H4z"/>'
};
const icon = (name) => `<svg viewBox="0 0 24 24" aria-hidden="true">${icons[name]}</svg>`;

const circle = (x, y, r) => `M${x - r} ${y}a${r} ${r} 0 1 0 ${2 * r} 0a${r} ${r} 0 1 0 ${-2 * r} 0Z`;
const circles = (id, width, height, r) => {
  const mic = circle(width / 2 - r * 0.6, height / 2, r), sent = circle(width / 2 + r * 0.6, height / 2, r);
  return `<clipPath id="${id}"><path class="clip" d="${mic}"/></clipPath><path class="mic" d="${mic}"/><path class="sent" d="${sent}"/><path class="both" d="${sent}" clip-path="url(#${id})"/>`;
};

const pieces = {
  // {{ui|In Discord|Input Device=CABLE Output|Noise Suppression=off}}
  ui: (where, ...rows) => `<div class="ui"><small>${where}</small>${rows.map((row) => {
    const [name, value] = row.split('=');
    const shown = value === 'on' || value === 'off'
      ? `<span class="switch ${value}" role="img" aria-label="${value}"></span>`
      : `<b>${value}</b>`;
    return `<div><span>${name}</span>${shown}</div>`;
  }).join('')}</div>`,
  route: () => `<ol class="route">
<li><i>${icon('mic')}</i><strong>Your microphone</strong><span>Your voice and the noise around it</span></li>
<li><i>${icon('muted')}</i><strong>Muted</strong><span>Takes the noise out</span></li>
<li><i>${icon('cable')}</i><strong>Virtual cable</strong><span>Goes in at CABLE Input, comes out at CABLE Output</span></li>
<li><i>${icon('call')}</i><strong>Your call app or game</strong><span>Uses CABLE Output as its microphone</span></li>
</ol>`,
  circles: () => `<svg class="circles" viewBox="0 0 440 224" data-r="100" role="img" aria-label="A blue and an orange circle that overlap in purple">${circles('lens', 440, 224, 100)}</svg>`,
  window: () => readFileSync(join(here, 'window.svg'), 'utf8').replace('{{circles}}', circles('home', 340, 190, 68)),
  tutorials: () => groups.map(([name, list]) => `<h2>${name}</h2>\n<ul class="tiles">${list.map((file) => {
    const page = pages.get(`tutorials/${file}`);
    return `<li><a href="tutorials/${file}.html"><strong>${page.title}</strong><span>${page.summary}</span></a></li>`;
  }).join('')}</ul>`).join('\n'),
  'download-main': () => `<a class="pill main" href="${installer(stable)}">Download for Windows</a>`,
  'download-stable': () => `<p><a class="pill main" href="${installer(stable)}">Download Muted ${stable.version}</a></p><p class="second">From ${day(stable.date)}. <a href="${release(stable)}">All files and the checksum</a></p>`,
  'virus-scan': () => scan?.[1] !== stable.version ? '' : `<p>VirusTotal found nothing in the ${scan[1]} installer: ${scan[2]} flagged it on ${scan[3]}. <a href="${scan[4]}">See the scan</a>.</p>`,
  'download-beta': () => !beta ? '' : `<h2 id="beta">Beta</h2>
<p>The beta gets new things first, and now and then a new bug.${tutorialsNeedBeta ? ' It has the window with the two circles that you see on this website. The normal version still looks different.' : ''}</p>
<p><a class="pill" href="${installer(beta)}">Download ${beta.version}</a></p>
<p class="second">From ${day(beta.date)}. <a href="${release(beta)}">All files and the checksum</a>. If you already have Muted, choose Beta under Settings, Updates.</p>`,
  'beta-note': () => tutorialsNeedBeta ? '<p class="beta">This is about Muted 1.0, which is <a href="download.html#beta">in beta</a>. Older versions look different.</p>' : '',
  changelog: () => versions.slice(0, 8).map((entry, index) => `<details${index ? '' : ' open'}><summary>${entry.version}${entry.beta ? ' beta' : ''}, ${day(entry.date)}</summary><div class="fold">${markdown(entry.text)}</div></details>`).join('\n')
};

// Only what CHANGELOG.md uses: small headings, lists, bold, code and links.
function markdown(text) {
  const inline = (line) => escape(line)
    .replace(/`([^`]+)`/g, '<code>$1</code>')
    .replace(/\*\*([^*]+)\*\*/g, '$1')
    .replace(/\[([^\]]+)\]\((https?:[^)]+)\)/g, '<a href="$2">$1</a>');
  return text.trim().split(/\n{2,}/).map((block) => {
    if (block.startsWith('### ')) return `<h3>${inline(block.slice(4))}</h3>`;
    if (/^- /.test(block)) return `<ul>${block.slice(2).split(/\n- /).map((item) => `<li>${inline(item.replace(/\s*\n\s*/g, ' '))}</li>`).join('')}</ul>`;
    return `<p>${inline(block.replace(/\s*\n\s*/g, ' '))}</p>`;
  }).join('\n');
}

// ---------------------------------------------------------------- pages

const pages = new Map();
for (const file of readdirSync(join(here, 'pages'), { recursive: true }).map((name) => name.replaceAll('\\', '/')).filter((name) => name.endsWith('.html'))) {
  const text = readFileSync(join(here, 'pages', file), 'utf8').replaceAll('\r', '');
  const [, head, body] = text.match(/^<!--\n([\s\S]*?)\n-->\n([\s\S]*)$/);
  const facts = Object.fromEntries(head.split('\n').map((line) => [line.slice(0, line.indexOf(':')), line.slice(line.indexOf(':') + 1).trim()]));
  pages.set(file.slice(0, -5), { ...facts, body });
}

const fill = (body) => body.replace(/\{\{([^}]+)\}\}/g, (_, call) => {
  const [name, ...values] = call.split('|');
  if (!pieces[name]) throw new Error(`Unknown piece: ${name}`);
  return pieces[name](...values);
});

const menu = [['tutorials', 'Tutorials'], ['faq', 'FAQ'], ['support', 'Support'], ['download', 'Download']];

function layout(name, page) {
  const tutorial = name.startsWith('tutorials/') && name.slice(10);
  const here = tutorial ? 'tutorials' : name;
  let body = fill(page.body);
  if (tutorial) {
    const at = order.indexOf(tutorial);
    if (at < 0) throw new Error(`${name} is not in a group`);
    const link = (file, rel, label) => file ? `<a rel="${rel}" href="tutorials/${file}.html"><small>${label}</small>${pages.get(`tutorials/${file}`).title}</a>` : '';
    body = `<div class="wrap tutorial"><nav class="side" aria-label="Tutorials">${groups.map(([title, files]) => `<p>${title}</p>${files.map((file) => `<a href="tutorials/${file}.html"${file === tutorial ? ' aria-current="page"' : ''}>${pages.get(`tutorials/${file}`).short}</a>`).join('')}`).join('')}</nav>
<main id="main" class="prose"><a class="back" href="tutorials.html">All tutorials</a><h1>${page.title}</h1>\n<p>${page.summary}</p>\n${fill('{{beta-note}}')}\n${body}\n<nav class="next" aria-label="More tutorials">${link(order[at - 1], 'prev', 'Previous')}${link(order[at + 1], 'next', 'Next')}</nav></main></div>`;
  } else {
    body = `<main id="main" class="wrap ${page.style ?? 'page'}">${body}</main>`;
  }

  const title = name === 'index' ? page.title : `${page.title} | Muted`;
  const html = `<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>${escape(title)}</title>
<meta name="description" content="${escape(page.summary)}">
<meta property="og:title" content="${escape(title)}">
<meta property="og:description" content="${escape(page.summary)}">
<meta property="og:image" content="${site}assets/og.png">
<meta name="twitter:card" content="summary_large_image">
${name === '404' ? '<meta name="robots" content="noindex">' : `<link rel="canonical" href="${site}${address(name + '.html').slice(1)}">`}
<meta name="theme-color" content="#F5F5F7" media="(prefers-color-scheme: light)">
<meta name="theme-color" content="#17161E" media="(prefers-color-scheme: dark)">
<link rel="icon" href="assets/icon.svg" type="image/svg+xml">
<link rel="preload" href="assets/fonts/Montserrat-SemiBold.woff2" as="font" type="font/woff2" crossorigin>
<link rel="stylesheet" href="assets/site.css">
</head>
<body>
<a class="skip" href="#main">Skip to the text</a>
<header class="wrap top"><a class="brand" href="index.html"><img src="assets/icon.svg" alt="" width="32" height="32">Muted</a>
<nav aria-label="Website">${menu.map(([file, label]) => `<a href="${file}.html"${file === here ? ' aria-current="page"' : ''}>${label}</a>`).join('')}</nav></header>
${body}
<footer class="foot"><div class="wrap"><p>Made by Mehdi Oulad Khlie. Free and open source.</p><a href="whats-new.html">What's new</a><a href="privacy.html">Privacy</a><a href="credits.html">Credits</a><a href="${repo}">GitHub</a><a href="https://www.buymeacoffee.com/yyyutakaaa">Buy me a coffee</a></div></footer>
<script src="assets/site.js" defer></script>${name === 'index' ? '\n<script type="module" src="assets/demo.js"></script>' : ''}
</body>
</html>
`;
  // The texts link to the files in pages/. Visitors get the address without .html.
  return html.replace(/(href|src)="(?!https?:|#|mailto:)([^"]+)"/g, (_, kind, target) => `${kind}="${address(target)}"`);
}

// faq.html#free becomes /faq#free, and index.html becomes /. Vercel does the other half, see cleanUrls in vercel.json.
function address(file) {
  return '/' + file.replace(/^index\.html/, '').replace(/\.html(?=#|$)/, '');
}

rmSync(out, { recursive: true, force: true });
mkdirSync(join(out, 'tutorials'), { recursive: true });
cpSync(join(here, 'assets'), join(out, 'assets'), { recursive: true });
const made = new Map([...pages].map(([name, page]) => [name + '.html', layout(name, page)]));

// A link to a page or a heading that is not there stops the build.
for (const [file, html] of made) {
  for (const [, target] of html.matchAll(/href="([^"]+)"/g)) {
    if (/^(https?:|mailto:)/.test(target)) continue;
    const url = new URL(target, 'http://x' + address(file));
    const path = decodeURIComponent(url.pathname.slice(1));
    if (path.startsWith('assets/')) { readFileSync(join(out, path)); continue; }
    const page = (path || 'index') + '.html';
    if (!made.has(page)) throw new Error(`${file} links to ${target}, which does not exist`);
    if (url.hash && !made.get(page).includes(`id="${url.hash.slice(1)}"`)) throw new Error(`${file} links to ${target}, but that heading does not exist`);
  }
}
for (const [file, html] of made) writeFileSync(join(out, file), html);
writeFileSync(join(out, 'sitemap.xml'), `<?xml version="1.0" encoding="UTF-8"?>\n<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">\n${[...made.keys()].filter((file) => file !== '404.html').map((file) => `<url><loc>${site}${address(file).slice(1)}</loc></url>`).join('\n')}\n</urlset>\n`);
console.log(`${made.size} pages in website/out`);
