import { describe, expect, it } from 'vitest';
import { computeLineDiff } from './agent-versions';

describe('computeLineDiff', () => {
  it('identifies unchanged, removed, and added lines cleanly', () => {
    const before = 'Line 1\nOld rule\nLine 3';
    const after = 'Line 1\nNew rule\nExtra hint\nLine 3';

    const diff = computeLineDiff(before, after);

    expect(diff).toEqual([
      { kind: 'same', text: 'Line 1' },
      { kind: 'removed', text: 'Old rule' },
      { kind: 'added', text: 'New rule' },
      { kind: 'added', text: 'Extra hint' },
      { kind: 'same', text: 'Line 3' },
    ]);
  });

  it('normalizes Windows CRLF line endings', () => {
    const diff = computeLineDiff('A\r\nB', 'A\nB');
    expect(diff).toEqual([
      { kind: 'same', text: 'A' },
      { kind: 'same', text: 'B' },
    ]);
  });
});
