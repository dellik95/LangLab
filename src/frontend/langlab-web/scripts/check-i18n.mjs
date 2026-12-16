import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';

const i18nDir = resolve(process.cwd(), 'public', 'i18n');
const ukPath = resolve(i18nDir, 'uk.json');
const enPath = resolve(i18nDir, 'en.json');

function readDictionary(path) {
  const bytes = readFileSync(path);
  try {
    const json = new TextDecoder('utf-8', { fatal: true }).decode(bytes);
    return JSON.parse(json, (key, value) => {
      if (key.includes('\uFFFD') || (typeof value === 'string' && value.includes('\uFFFD'))) {
        throw new Error(`Replacement character U+FFFD in ${key}`);
      }
      return value;
    });
  } catch (error) {
    throw new Error(`Invalid UTF-8 dictionary ${path}: ${error.message}`, { cause: error });
  }
}

const uk = readDictionary(ukPath);
const en = readDictionary(enPath);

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
