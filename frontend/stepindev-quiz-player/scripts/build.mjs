import { spawnSync } from 'node:child_process';
import { copyFileSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import * as esbuild from 'esbuild';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const dist = join(root, 'dist');
const src = join(root, 'src');

const sync = spawnSync(process.execPath, [join(root, 'scripts/sync-attempt-limits.mjs')], {
  cwd: root,
  stdio: 'inherit',
});
if (sync.status !== 0) {
  process.exit(sync.status ?? 1);
}

mkdirSync(dist, { recursive: true });

const cssAsText = { '.css': 'text' };

await esbuild.build({
  absWorkingDir: root,
  entryPoints: ['src/main.ts'],
  bundle: true,
  format: 'iife',
  platform: 'browser',
  target: ['es2022'],
  outfile: 'dist/player.iife.js',
  minify: true,
  legalComments: 'none',
  loader: cssAsText,
});

await esbuild.build({
  absWorkingDir: root,
  entryPoints: ['src/compile/compile-html.ts'],
  bundle: true,
  format: 'esm',
  platform: 'node',
  target: ['es2022'],
  outfile: 'dist/compile-html.mjs',
  legalComments: 'none',
  loader: cssAsText,
});

const { compileOfflineHtml, compilePlayerTemplate } = await import(
  join(root, 'dist/compile-html.mjs')
);
const playerScript = readFileSync(join(dist, 'player.iife.js'), 'utf8');
if (/\bimport\s+|^\s*export\s+/m.test(playerScript)) {
  throw new Error('Player bundle must be a classic IIFE without ESM import/export.');
}

writeFileSync(join(dist, 'player.template.html'), compilePlayerTemplate(playerScript));

const sampleDocument = JSON.parse(
  readFileSync(join(root, 'fixtures/sample-document.json'), 'utf8'),
);
writeFileSync(join(dist, 'sample.html'), compileOfflineHtml(playerScript, sampleDocument));

const samplePracticeDocument = JSON.parse(
  readFileSync(join(root, 'fixtures/sample-practice-document.json'), 'utf8'),
);
writeFileSync(
  join(dist, 'sample-practice.html'),
  compileOfflineHtml(playerScript, samplePracticeDocument),
);

copyFileSync(join(src, 'session/shell.css'), join(dist, 'shell.css'));
copyFileSync(join(src, 'compile/page-chrome.css'), join(dist, 'page-chrome.css'));

console.log(
  'Wrote dist/player.iife.js, dist/player.template.html, dist/sample.html, dist/sample-practice.html, dist/shell.css, and dist/page-chrome.css',
);
