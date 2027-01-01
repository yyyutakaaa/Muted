// Opens the answer that a link points at, and copies commands.
function reveal() {
  const target = location.hash && document.getElementById(decodeURIComponent(location.hash.slice(1)));
  const answer = target && target.closest('details');
  if (answer) { answer.open = true; target.scrollIntoView(); }
}
addEventListener('hashchange', reveal);
reveal();

for (const block of document.querySelectorAll('pre')) {
  const button = document.createElement('button');
  button.type = 'button';
  button.className = 'copy';
  button.textContent = 'Copy';
  button.addEventListener('click', async () => {
    try { await navigator.clipboard.writeText(block.querySelector('code').textContent); button.textContent = 'Copied'; }
    catch { button.textContent = 'Select the text to copy it'; }
    setTimeout(() => { button.textContent = 'Copy'; }, 2000);
  });
  const wrap = document.createElement('div');
  wrap.className = 'code';
  block.replaceWith(wrap);
  wrap.append(block, button);
}
