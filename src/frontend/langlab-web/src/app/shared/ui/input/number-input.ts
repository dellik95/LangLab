export interface NumberBounds {
  readonly min: number;
  readonly max: number | null;
  readonly decimalPlaces?: number | null;
  readonly integer?: boolean;
}

/** HTML number inputs expose text, including an empty string while editing. */
export function parseNumberInput(raw: string, bounds: NumberBounds): number | null {
  const text = raw.trim();
  if (!/^-?(?:\d+(?:\.\d+)?|\.\d+)(?:[eE][+-]?\d+)?$/.test(text)) return null;
  const value = Number(text);
  if (!Number.isFinite(value) || value < bounds.min || (bounds.max !== null && value > bounds.max)) return null;
  if (bounds.decimalPlaces != null && Number(value.toFixed(bounds.decimalPlaces)) !== value) return null;
  return bounds.integer && !Number.isSafeInteger(value) ? null : value;
}
