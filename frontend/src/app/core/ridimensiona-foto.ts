export const LATO_FOTO = 1600;
export const LATO_MINIATURA = 320;
/** Il server rifiuta oltre 2 MB: si resta un po' sotto. */
export const BYTE_MASSIMI_FOTO = 1_900_000;

/** Dimensioni con il lato lungo ridotto a `massimo`, mai ingrandite. */
export function dimensioniRidotte(
  larghezza: number,
  altezza: number,
  massimo: number,
): { larghezza: number; altezza: number } {
  const scala = Math.min(1, massimo / Math.max(larghezza, altezza));
  return { larghezza: Math.max(1, Math.round(larghezza * scala)), altezza: Math.max(1, Math.round(altezza * scala)) };
}

function esporta(tela: HTMLCanvasElement, qualita: number): Promise<Blob> {
  return new Promise((risolvi, rifiuta) =>
    tela.toBlob((b) => (b ? risolvi(b) : rifiuta(new Error('Foto non esportabile'))), 'image/jpeg', qualita),
  );
}

async function ridimensiona(immagine: ImageBitmap, lato: number, qualita: number): Promise<Blob> {
  const { larghezza, altezza } = dimensioniRidotte(immagine.width, immagine.height, lato);
  const tela = document.createElement('canvas');
  tela.width = larghezza;
  tela.height = altezza;
  tela.getContext('2d')!.drawImage(immagine, 0, 0, larghezza, altezza);
  let blob = await esporta(tela, qualita);
  // Una foto molto dettagliata può restare sopra il limite: si abbassa la qualità.
  for (const q of [0.7, 0.55, 0.4]) {
    if (blob.size <= BYTE_MASSIMI_FOTO) break;
    blob = await esporta(tela, q);
  }
  return blob;
}

/**
 * Riduce la foto a 1600 px e ne ricava una miniatura da 320 px, in JPEG. Ridisegnarla elimina anche i dati EXIF, e con
 * loro la posizione. Fallisce se il browser non sa decodificare il file.
 */
export async function preparaFoto(file: Blob): Promise<{ foto: Blob; miniatura: Blob }> {
  const immagine = await createImageBitmap(file, { imageOrientation: 'from-image' });
  try {
    return {
      foto: await ridimensiona(immagine, LATO_FOTO, 0.85),
      miniatura: await ridimensiona(immagine, LATO_MINIATURA, 0.8),
    };
  } finally {
    immagine.close();
  }
}
