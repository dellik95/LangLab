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
    "import type { Course } from './features/catalog/catalog-query';",
    "export * from './shared/ui';",
    "const lazy = () => import('./layouts/admin/admin.routes');",
  ].join('\n'));
  assert.deepEqual(imports, [
    'features/catalog/catalog-query.ts', 'shared/ui/index.ts', 'layouts/admin/admin.routes.ts',
  ]);
});

function violations(graph) {
  const result = new Set();
  const admin = /^(features|layouts)\/admin\//;
  for (const from of graph.keys()) {
    if (!/^(core|shared|features|layouts)\//.test(from) || admin.test(from)) continue;
    const pending = new Set(graph.get(from));
    for (const to of pending) {
      if (admin.test(to) || (/^(core|shared)\//.test(from) && to.startsWith('features/'))) {
        result.add(from + ' -> ' + to);
        continue;
      }
      for (const next of graph.get(to) ?? []) pending.add(next);
    }
  }
  return [...result];
}

test('follows indirect imports through barrels and cycles', () => {
  const files = new Map([
    ['core/x.ts', ['index.ts']],
    ['index.ts', ['index.ts', 'features/catalog/a.ts']],
    ['features/student/x.ts', ['exports.ts']],
    ['exports.ts', ['layouts/admin/b.ts']],
  ]);
  assert.deepEqual(violations(files), [
    'core/x.ts -> features/catalog/a.ts', 'features/student/x.ts -> layouts/admin/b.ts',
  ]);
});

test('platform and student code keep their feature and admin boundaries', () => {
  const graph = new Map(config.fileNames.map(file => [local(file), dependencies(file, readFileSync(file, 'utf8'))]));
  assert.deepEqual(violations(graph), [], 'New dependencies need a shared contract.');
});
