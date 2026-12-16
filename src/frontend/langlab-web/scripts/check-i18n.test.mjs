import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import test from 'node:test';
import { fileURLToPath } from 'node:url';

const check = fileURLToPath(new URL('./check-i18n.mjs', import.meta.url));

for (const [label, invalid, reason] of [
  ['invalid byte', Buffer.from('{"label":"\xff"}', 'latin1'), /not valid for encoding utf-8/i],
  ['replacement character', '{"label":"\uFFFD"}', /U\+FFFD in label/],
  ['escaped replacement character', '{"label":"\\ufffd"}', /U\+FFFD in label/],
]) {
  test('rejects ' + label + ' even when keys match', t => {
    const cwd = mkdtempSync(join(tmpdir(), 'langlab-i18n-'));
    t.after(() => rmSync(cwd, { force: true, recursive: true }));
    const directory = join(cwd, 'public', 'i18n');
    mkdirSync(directory, { recursive: true });
    writeFileSync(join(directory, 'uk.json'), invalid);
    writeFileSync(join(directory, 'en.json'), '{"label":"OK"}');
    const result = spawnSync(process.execPath, [check], { cwd, encoding: 'utf8' });
    assert.equal(result.status, 1);
    assert.match(result.stderr, /uk\.json/);
    assert.match(result.stderr, reason);
  });
}
