export function practiceShortcut(event: KeyboardEvent, choices: number): number | 'enter' | null {
  if (event.defaultPrevented || event.isComposing || event.repeat || event.shiftKey || event.altKey ||
      event.ctrlKey || event.metaKey) return null;
  const target = event.target;
  if (target instanceof HTMLElement && (target.isContentEditable ||
      target.closest('input, textarea, select, button, a, [role="textbox"], [role="dialog"], [role="radio"]'))) return null;
  if (event.key === 'Enter') return 'enter';
  const number = Number(event.key);
  return Number.isInteger(number) && number >= 1 && number <= choices ? number - 1 : null;
}
