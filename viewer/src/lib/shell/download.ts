// viewer/src/lib/shell/download.ts
// Saves text the page built as a file, through a link to a blob URL: the replay's log and an admin's game export.

/** Starts the browser's download of `text` as `fileName`. */
export function saveText(fileName: string, text: string, type: string): void {
  const url = URL.createObjectURL(new Blob([text], { type }));
  const link = document.createElement('a');
  link.href = url;
  link.download = fileName;
  document.body.append(link);
  link.click();
  link.remove();
  setTimeout(() => URL.revokeObjectURL(url), 0);
}

/** A name as a file name: lower case, letters and digits, runs of anything else one hyphen (management's GameArchiveEndpoints.FileName). */
export function slugOf(name: string): string {
  const slug = name.toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-+|-+$/g, '');
  return slug === '' ? 'game' : slug;
}
