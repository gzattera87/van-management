import type { FileScaricato } from './periodi.service';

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

export type EsitoCondivisione = 'condiviso' | 'scaricato' | 'annullato';

/**
 * Condivisione di sistema con il file allegato (Web Share API Level 2: WhatsApp, email…) dove il browser la supporta,
 * altrimenti scaricamento.
 */
export async function condividiFile(f: FileScaricato, titolo: string): Promise<EsitoCondivisione> {
  const file = new File([f.blob], f.nome, { type: f.blob.type || 'application/octet-stream' });
  if (typeof navigator.canShare === 'function' && navigator.canShare({ files: [file] })) {
    try {
      await navigator.share({ files: [file], title: titolo });
      return 'condiviso';
    } catch (e) {
      if (e instanceof DOMException && e.name === 'AbortError') return 'annullato';
    }
  }
  scaricaFile(f);
  return 'scaricato';
}
