import { createHash } from 'node:crypto';
import { readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const dist = 'dist/langlab-web';
const root = join(dist, 'browser');
const { outputs } = JSON.parse(readFileSync(join(dist, 'browser-stats.json'), 'utf8'));
const entries = new Map(Object.entries(outputs).map(([name, output]) => [output.entryPoint, name]));
const main = entries.get('src/main.ts');

function collect(target, entry) {
  const name = entries.get(entry);
  if (!name) throw new Error('Missing offline entry point: ' + entry);
  function visit(file) {
    if (target.has('/' + file)) return;
    target.add('/' + file);
    for (const dependency of outputs[file].imports) {
      if (!dependency.external && dependency.kind !== 'dynamic-import') visit(dependency.path);
    }
  }
  visit(name);
}

const shell = new Set(['/index.html', '/manifest.webmanifest', '/favicon.ico']);
collect(shell, 'src/main.ts');
collect(shell, 'angular:styles/global:styles');
const learning = new Set();
for (const entry of [
  'layouts/student/student.routes', 'features/catalog/catalog-page', 'features/catalog/course-detail-page',
  'features/lesson-player/lesson-player-page', 'features/dashboard/student-dashboard-page',
  'core/offline/offline-storage.service', 'shared/ui/word-context-menu/ui-word-context-menu',
  'shared/ui/lesson-handbook/ui-lesson-handbook', 'shared/ui/lesson-reader/lesson-reader',
]) collect(learning, 'src/app/' + entry + '.ts');
for (const file of shell) learning.delete(file);

const locales = {};
for (const [locale, data] of Object.entries({ uk: 'uk', en: 'en-GB' })) {
  const files = new Set(['/i18n/' + locale + '.json']);
  collect(files, 'node_modules/@angular/common/locales/' + data + '.js');
  locales[locale] = [...files].filter(path => !shell.has(path));
}

const images = readdirSync(join(root, 'images')).filter(file => /\.(?:webp|jpe?g|png|svg|avif)$/i.test(file))
  .map(file => '/images/' + file).sort();
const worker = readFileSync('public/sw.js', 'utf8');
const hash = createHash('sha256').update(worker);
for (const file of [...shell, ...learning, ...Object.values(locales).flat(), ...images]) hash.update(file).update(readFileSync(join(root, file)));
const build = { version: hash.digest('hex'), main, shell: [...shell], learning: [...learning], locales, images };
writeFileSync(join(root, 'sw.js'), worker.replace('const BUILD = null;', 'const BUILD = ' + JSON.stringify(build) + ';'));
console.log('Versioned offline assets:', shell.size, 'shell,', learning.size, 'offline learning,', images.length, 'images on demand');
