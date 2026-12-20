import { vi } from 'vitest';
import { BYTE_MASSIMI_FOTO, dimensioniRidotte, preparaFoto } from './ridimensiona-foto';

/** jsdom non decodifica immagini né disegna: si simulano la bitmap e l'esportazione del canvas. */
function simula(width: number, height: number, byte: (qualita: number) => number = () => 100) {
  vi.stubGlobal('createImageBitmap', vi.fn().mockResolvedValue({ width, height, close: () => undefined }));
  const esportate: { larghezza: number; altezza: number; qualita: number }[] = [];
  vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue({ drawImage: () => undefined } as never);
  vi.spyOn(HTMLCanvasElement.prototype, 'toBlob').mockImplementation(function (
    this: HTMLCanvasElement,
    fatto,
    tipo,
    q,
  ) {
    esportate.push({ larghezza: this.width, altezza: this.height, qualita: q as number });
    fatto(new Blob([new Uint8Array(byte(q as number))], { type: tipo }));
  });
  return esportate;
}

describe('dimensioniRidotte', () => {
  it('porta il lato lungo al massimo mantenendo le proporzioni', () => {
    expect(dimensioniRidotte(4000, 3000, 1600)).toEqual({ larghezza: 1600, altezza: 1200 });
    expect(dimensioniRidotte(3000, 4000, 1600)).toEqual({ larghezza: 1200, altezza: 1600 });
  });

  it('non ingrandisce le foto piccole', () => {
    expect(dimensioniRidotte(800, 600, 1600)).toEqual({ larghezza: 800, altezza: 600 });
  });
});

describe('preparaFoto', () => {
  afterEach(() => {
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
  });

  it('ricava foto da 1600 px e miniatura da 320 px in JPEG', async () => {
    const esportate = simula(4000, 3000);
    const r = await preparaFoto(new Blob());
    expect(r.foto.type).toBe('image/jpeg');
    expect(r.miniatura.type).toBe('image/jpeg');
    expect(esportate.map((e) => [e.larghezza, e.altezza])).toEqual([
      [1600, 1200],
      [320, 240],
    ]);
  });

  it('abbassa la qualità finché la foto sta sotto il limite', async () => {
    const esportate = simula(4000, 3000, (q) => (q > 0.6 ? BYTE_MASSIMI_FOTO + 1 : 1000));
    const r = await preparaFoto(new Blob());
    expect(r.foto.size).toBe(1000);
    expect(esportate.filter((e) => e.larghezza === 1600).map((e) => e.qualita)).toEqual([0.85, 0.7, 0.55]);
  });
});
