const LATO_MASSIMO = 256;
const BYTE_MASSIMI = 512 * 1024;

/**
 * Riduce l'immagine a 256 px di lato lungo (senza mai ingrandirla) in PNG, che conserva la trasparenza; se supera
 * 512 KB riprova in WebP. Fallisce se il browser non sa decodificare il file.
 */
export async function ridimensionaLogo(file: Blob): Promise<Blob> {
  const immagine = await createImageBitmap(file);
  const scala = Math.min(1, LATO_MASSIMO / Math.max(immagine.width, immagine.height));
  const tela = document.createElement('canvas');
  tela.width = Math.max(1, Math.round(immagine.width * scala));
  tela.height = Math.max(1, Math.round(immagine.height * scala));
  tela.getContext('2d')!.drawImage(immagine, 0, 0, tela.width, tela.height);
  immagine.close();

  const png = await esporta(tela, 'image/png');
  return png.size <= BYTE_MASSIMI ? png : esporta(tela, 'image/webp', 0.9);
}

function esporta(tela: HTMLCanvasElement, tipo: string, qualita?: number): Promise<Blob> {
  return new Promise((risolvi, rifiuta) =>
    tela.toBlob((b) => (b ? risolvi(b) : rifiuta(new Error('Immagine non esportabile'))), tipo, qualita));
}
