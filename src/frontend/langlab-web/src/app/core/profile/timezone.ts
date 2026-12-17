const timezones = ['UTC', ...Intl.supportedValuesOf('timeZone')].map(value => ({ value, label: value }));

export function validZone(zone: string): boolean {
  if (!zone.trim()) return false;
  try {
    new Intl.DateTimeFormat('en', { timeZone: zone });
    return true;
  } catch {
    return false;
  }
}

export function zoneOptions(zone: string) {
  return !zone || timezones.some(item => item.value === zone)
    ? timezones : [{ value: zone, label: zone }, ...timezones];
}
