import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { relative, resolve, sep } from 'node:path';
import test from 'node:test';
import ts from 'typescript';

const config = ts.getParsedCommandLineOfConfigFile('tsconfig.app.json', {}, {
  ...ts.sys,
  onUnRecoverableConfigFileDiagnostic(error) {
    throw new Error(ts.flattenDiagnosticMessageText(error.messageText, '\n'));
  },
});
assert.deepEqual(config.errors, []);
const app = resolve('src/app');
const cache = ts.createModuleResolutionCache(process.cwd(), ts.createGetCanonicalFileName(ts.sys.useCaseSensitiveFileNames), config.options);
const local = file => relative(app, file).split(sep).join('/');

function dependencies(file, source) {
  const modules = [];
  for (const { fileName } of ts.preProcessFile(source).importedFiles) {
    const { resolvedModule } = ts.resolveModuleName(fileName, file, config.options, ts.sys, cache);
    if (resolvedModule && !resolvedModule.isExternalLibraryImport) {
      modules.push(local(resolvedModule.resolvedFileName));
    }
  }
  return modules;
}

test('resolves barrels, type-only imports, re-exports and lazy imports', () => {
  const imports = dependencies(resolve(app, 'app.routes.ts'), [
    "import type { Course } from './features/catalog/catalog-api.service';",
    "export * from './shared/ui';",
    "const lazy = () => import('./layouts/admin/admin.routes');",
  ].join('\n'));
  assert.deepEqual(imports, [
    'features/catalog/catalog-api.service.ts', 'shared/ui/index.ts', 'layouts/admin/admin.routes.ts',
  ]);
});

test('platform and student code keep their feature and admin boundaries', () => {
  const exceptions = new Set([
    // API1. Delete each entry when its contract has a shared owner.
    'core/offline/offline-storage.service.ts -> features/catalog/catalog-api.service.ts',
    'features/lesson-player/lesson-player-page.ts -> features/admin/admin-cms-api.service.ts',
  ]);
  const violations = new Set();
  const admin = /^(features|layouts)\/admin\//;
  for (const file of config.fileNames) {
    const from = local(file);
    if (!/^(core|shared|features|layouts)\//.test(from) || admin.test(from)) continue;
    for (const to of dependencies(file, readFileSync(file, 'utf8'))) {
      if (admin.test(to) || (/^(core|shared)\//.test(from) && to.startsWith('features/'))) {
        violations.add(from + ' -> ' + to);
      }
    }
  }
  assert.deepEqual(violations, exceptions, 'Remove stale exceptions. New dependencies need a shared contract.');
});
