const ALLOWED_TAGS = new Set([
  'p',
  'br',
  'strong',
  'em',
  'u',
  'mark',
  'code',
  'ul',
  'ol',
  'li',
  'span',
]);

const DROP_SUBTREE_TAGS = new Set([
  'script',
  'style',
  'iframe',
  'object',
  'embed',
  'svg',
  'math',
  'template',
  'noscript',
]);

const TAG_NORMALIZATION: Readonly<Record<string, string>> = {
  b: 'strong',
  i: 'em',
  div: 'p',
};

function escapeHtml(text: string): string {
  return text
    .replaceAll('&', '&amp;')
    .replaceAll('<', '&lt;')
    .replaceAll('>', '&gt;')
    .replaceAll('"', '&quot;')
    .replaceAll("'", '&#39;');
}

function hasRichHtmlMarkup(input: string): boolean {
  return /<\/?(?:p|br|strong|b|em|i|u|mark|code|ul|ol|li|span|div)\b[^>]*>/i.test(input);
}

/**
 * Converts lightweight inline markdown (**, *, ==, `) and simple bullet lines
 * into safe semantic HTML when plain text is provided.
 */
function inlineMarkdownToHtml(input: string): string {
  const escaped = escapeHtml(input);
  const applyInline = (line: string): string =>
    line
      .replace(/`([^`\n]+)`/g, '<code>$1</code>')
      .replace(/==([^=\n]+)==/g, '<mark>$1</mark>')
      .replace(/\*\*([^*\n]+)\*\*/g, '<strong>$1</strong>')
      .replace(/(^|[\s([«"'])\*([^*\n]+)\*(?=$|[\s.,;:!?)\]»"'])/g, '$1<em>$2</em>');

  const lines = escaped.split(/\r?\n/);
  const out: string[] = [];
  let inList = false;

  for (const rawLine of lines) {
    const bullet = rawLine.match(/^\s*[-•]\s+(.+)$/);
    if (bullet) {
      if (!inList) {
        out.push('<ul>');
        inList = true;
      }
      out.push(`<li>${applyInline(bullet[1])}</li>`);
    } else {
      if (inList) {
        out.push('</ul>');
        inList = false;
      }
      const trimmed = rawLine.trim();
      if (trimmed.length > 0) {
        out.push(lines.length === 1 ? applyInline(rawLine) : `<p>${applyInline(trimmed)}</p>`);
      }
    }
  }

  if (inList) out.push('</ul>');
  return out.join('');
}

function serializeCleanNode(node: Node): string {
  if (node.nodeType === 3 /* TEXT_NODE */) {
    return escapeHtml(node.textContent ?? '');
  }
  if (node.nodeType !== 1 /* ELEMENT_NODE */) {
    return '';
  }

  const el = node as Element;
  const rawTag = el.tagName.toLowerCase();
  if (DROP_SUBTREE_TAGS.has(rawTag)) {
    return '';
  }

  const tag = TAG_NORMALIZATION[rawTag] ?? rawTag;
  const inner = Array.from(el.childNodes).map(serializeCleanNode).join('');

  if (tag === 'br') {
    return '<br>';
  }

  if (!ALLOWED_TAGS.has(tag)) {
    return inner;
  }

  if (tag === 'span') {
    return inner;
  }

  return `<${tag}>${inner}</${tag}>`;
}

/**
 * Strictly sanitizes rich text HTML (or lightweight inline markdown) to a safe
 * allowlist of semantic formatting tags with zero attributes.
 */
export function sanitizeRichTextHtml(raw: string | null | undefined): string {
  const input = (raw ?? '').trim();
  if (!input) return '';

  const candidate = hasRichHtmlMarkup(input) ? input : inlineMarkdownToHtml(input);

  if (typeof DOMParser !== 'undefined') {
    try {
      const doc = new DOMParser().parseFromString(`<div>${candidate}</div>`, 'text/html');
      const container = doc.body.firstElementChild;
      if (container) {
        return Array.from(container.childNodes).map(serializeCleanNode).join('').trim();
      }
    } catch {
      // If the DOM parser is unavailable, render the source as plain text.
    }
  }

  return escapeHtml(input);
}

export function richTextToPlainText(raw: string | null | undefined): string {
  const input = (raw ?? '').trim();
  if (!input) return '';
  if (typeof DOMParser !== 'undefined') {
    try {
      const doc = new DOMParser().parseFromString(sanitizeRichTextHtml(input), 'text/html');
      return (doc.body.textContent ?? '').replace(/\s+/g, ' ').trim();
    } catch {
      // fallback below
    }
  }
  return input.replace(/<[^>]+>/g, ' ').replace(/\s+/g, ' ').trim();
}
