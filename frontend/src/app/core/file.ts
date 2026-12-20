export interface FileScaricato {
  blob: Blob;
  nome: string;
}

/** Nome del file da `Content-Disposition` (preferisce `filename*`, in UTF-8). */
export function nomeDaContentDisposition(header: string | null, predefinito: string): string {
  if (!header) return predefinito;
  const esteso = /filename\*=UTF-8''([^;]+)/i.exec(header);
  if (esteso) return decodeURIComponent(esteso[1]);
  const semplice = /filename="?([^";]+)"?/i.exec(header);
  return semplice ? semplice[1] : predefinito;
}

/** Salva il file con il nome indicato (link temporaneo con `download`). */
export function scaricaFile(f: FileScaricato): void {
  const url = URL.createObjectURL(f.blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = f.nome;
  document.body.appendChild(a);
  a.click();
  a.remove();
  setTimeout(() => URL.revokeObjectURL(url), 10_000);
}
