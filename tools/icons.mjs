// Writes an icon for every action into src/package/actionsymbols, using Tabler Icons (MIT).
// Which icon belongs to which action is in icons.json. To run it:
//   npm pack @tabler/icons@3.63.0 && tar xzf tabler-icons-3.63.0.tgz && node tools/icons.mjs package
import { mkdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';

const source = process.argv[2] ?? (console.error('Give the folder of the unpacked @tabler/icons package.'), process.exit(1));
const target = new URL('../src/package/actionsymbols/', import.meta.url);
const actions = JSON.parse(readFileSync(new URL('icons.json', import.meta.url), 'utf8'));

rmSync(target, { recursive: true, force: true });
mkdirSync(target);

function write(action, icon) {
  const shapes = readFileSync(`${source}/icons/outline/${icon}.svg`, 'utf8')
    .match(/<(path|circle|rect|line|polyline|polygon|ellipse) [^>]*>/g)
    .filter(shape => !shape.includes('stroke="none" d="M0 0h24v24H0z"'))
    .join('')
    .replaceAll('currentColor', '#000');
  // Logitech wants single-colour black symbols. The plugin turns them white to draw keys.
  writeFileSync(new URL(`Loupedeck.DialcraftPlugin.${action}.svg`, target),
    '<svg xmlns="http://www.w3.org/2000/svg" width="96" height="96" viewBox="0 0 24 24" fill="none" stroke="#000" ' +
    `stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round">${shapes}</svg>\n`);
}

for (const [action, icons] of Object.entries(actions)) {
  if (typeof icons === 'string') {
    write(action, icons);
  } else {
    for (const [id, icon] of Object.entries(icons)) write(`${action}___${id}`, icon);
  }
}
