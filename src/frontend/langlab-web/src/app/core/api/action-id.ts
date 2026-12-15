const UUID_OCTETS = 16;
const VERSION_OCTET = 6;
const VARIANT_OCTET = 8;
const VERSION_4 = 0x40;
const RFC_VARIANT = 0x80;

// randomUUID is restricted to secure contexts. LAN clients still need a canonical Guid for trainer resets.
export function newActionId(): string {
  if (typeof crypto.randomUUID === 'function') return crypto.randomUUID();

  const bytes = crypto.getRandomValues(new Uint8Array(UUID_OCTETS));
  bytes[VERSION_OCTET] = (bytes[VERSION_OCTET] & 0x0f) | VERSION_4;
  bytes[VARIANT_OCTET] = (bytes[VARIANT_OCTET] & 0x3f) | RFC_VARIANT;
  const hex = Array.from(bytes, (byte) => byte.toString(16).padStart(2, '0')).join('');
  return hex.replace(/^(.{8})(.{4})(.{4})(.{4})(.{12})$/, '$1-$2-$3-$4-$5');
}
