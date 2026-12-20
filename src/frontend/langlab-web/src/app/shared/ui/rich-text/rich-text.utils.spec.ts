import { vi } from 'vitest';
import { richTextToPlainText, sanitizeRichTextHtml } from './rich-text.utils';

describe('rich-text.utils', () => {
  it('preserves allowed semantic tags and strips attributes and unsafe subtrees', () => {
    const dirty =
      '<p class="x" onclick="alert(1)">Use <strong style="color:red">ser</strong> + <code>de</code> <mark>ALWAYS</mark>!<script>evil()</script><img src=x onerror=alert(1)></p>';
    expect(sanitizeRichTextHtml(dirty)).toBe(
      '<p>Use <strong>ser</strong> + <code>de</code> <mark>ALWAYS</mark>!</p>',
    );
  });

  it('normalizes b/i/div tags and keeps lists clean', () => {
    const html = '<div><b>Rule:</b> <i>never</i> drop</div><ul><li data-x="1">One</li><li>Two</li></ul>';
    expect(sanitizeRichTextHtml(html)).toBe(
      '<p><strong>Rule:</strong> <em>never</em> drop</p><ul><li>One</li><li>Two</li></ul>',
    );
  });

  it('converts lightweight inline markdown and bullet lines when no HTML markup is present', () => {
    expect(sanitizeRichTextHtml('**Rule:** use `ser` ==ALWAYS== and *never* omit it.')).toBe(
      '<strong>Rule:</strong> use <code>ser</code> <mark>ALWAYS</mark> and <em>never</em> omit it.',
    );
    expect(sanitizeRichTextHtml('- First `hola`\n- Second **adiós**')).toBe(
      '<ul><li>First <code>hola</code></li><li>Second <strong>adiós</strong></li></ul>',
    );
  });

  it('escapes markup when no DOM parser is available', () => {
    vi.stubGlobal('DOMParser', undefined);
    try {
      expect(sanitizeRichTextHtml('<p>hola</p>')).toBe('&lt;p&gt;hola&lt;/p&gt;');
    } finally {
      vi.unstubAllGlobals();
    }
  });

  it('extracts clean plain text from rich HTML', () => {
    expect(richTextToPlainText('<p>Rule: <code>ser</code> + <mark>de</mark></p>')).toBe('Rule: ser + de');
    expect(richTextToPlainText('')).toBe('');
  });
});
