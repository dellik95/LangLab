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

for (const [caseName, uk, en, html, expected] of [
  ['different parameters', 'Hello {{name}}', 'Hello {{user}}', '', /Different placeholders/],
  ['missing UI key', 'OK', 'OK', "{{ 'form.missing' | t }}", /Missing UI key/],
  ['valid course content and reordered parameters', '{{a}} {{b}}', '{{b}} {{a}}', '<p lang="es">¿Qué tal?</p>', null],
]) {
  test(caseName, t => {
    const cwd = mkdtempSync(join(tmpdir(), 'langlab-i18n-'));
    t.after(() => rmSync(cwd, { force: true, recursive: true }));
    mkdirSync(join(cwd, 'public', 'i18n'), { recursive: true });
    mkdirSync(join(cwd, 'src', 'app'), { recursive: true });
    writeFileSync(join(cwd, 'src', 'app', 'page.html'), html);
    for (const [locale, text] of [['uk', uk], ['en', en]]) {
      writeFileSync(join(cwd, 'public', 'i18n', locale + '.json'), JSON.stringify({ form: { label: text } }));
    }
    const result = spawnSync(process.execPath, [check], { cwd, encoding: 'utf8' });
    assert.equal(result.status, expected ? 1 : 0);
    if (expected) assert.match(result.stderr, expected);
  });
}
