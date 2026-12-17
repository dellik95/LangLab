// Mirrors MediaFileValidator and MediaAssetConfiguration. Server-side scanning is authoritative.
const maxFileBytes = 10 * 1024 * 1024;
const maxFileName = 256;
export const maxAltLength = 500;
const images = ['image/png', 'image/jpeg', 'image/webp'];
const mediaTypes = [
  ...images,
  'audio/mpeg',
  'audio/wav',
  'audio/ogg',
  'audio/webm',
  'application/pdf',
];
export const imageAccept = images.join(',');
export const mediaAccept = mediaTypes.join(',');

export function validMedia(file: File, imageOnly = false) {
  return (
    file.size > 0 &&
    file.size <= maxFileBytes &&
    file.name.length <= maxFileName &&
    (imageOnly ? images : mediaTypes).includes(file.type)
  );
}

export function mediaPayload(file: File, altText = '', language = '') {
  const data = new FormData();
  data.append('file', file);
  if (altText.trim()) data.append('altText', altText.trim());
  if (language) data.append('language', language);
  return data;
}
