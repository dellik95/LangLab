import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';

const i18nDir = resolve(process.cwd(), 'public', 'i18n');
const ukPath = resolve(i18nDir, 'uk.json');
const enPath = resolve(i18nDir, 'en.json');

const uk = JSON.parse(readFileSync(ukPath, 'utf8'));
const en = JSON.parse(readFileSync(enPath, 'utf8'));

function flattenKeys(obj, prefix = '') {
  const result = new Map();
  for (const [key, value] of Object.entries(obj)) {
    const fullKey = prefix ? `${prefix}.${key}` : key;
    if (value !== null && typeof value === 'object' && !Array.isArray(value)) {
      for (const [nestedKey, nestedVal] of flattenKeys(value, fullKey)) {
        result.set(nestedKey, nestedVal);
      }
    } else {
      result.set(fullKey, value);
    }
  }
  return result;
}

const ukKeys = flattenKeys(uk);
const enKeys = flattenKeys(en);
const errors = [];

for (const [key, value] of ukKeys) {
  if (!enKeys.has(key)) {
    errors.push(`Missing in en.json: ${key}`);
  }
  if (typeof value !== 'string' || value.trim().length === 0) {
    errors.push(`Empty value in uk.json: ${key}`);
  }
}

for (const [key, value] of enKeys) {
  if (!ukKeys.has(key)) {
    errors.push(`Missing in uk.json: ${key}`);
  }
  if (typeof value !== 'string' || value.trim().length === 0) {
    errors.push(`Empty value in en.json: ${key}`);
  }
}

if (errors.length > 0) {
  console.error('i18n key parity check failed:');
  for (const err of errors) {
    console.error(`  - ${err}`);
  }
  process.exit(1);
}

console.log(`i18n parity check passed: ${ukKeys.size} keys matched between uk.json and en.json.`);
