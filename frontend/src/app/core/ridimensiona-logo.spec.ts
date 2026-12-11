import { vi } from 'vitest';
import { ridimensionaLogo } from './ridimensiona-logo';

/** jsdom non decodifica immagini né disegna: si simulano la bitmap e l'esportazione del canvas. */
function simula(width: number, height: number, bytePng = 100) {
  vi.stubGlobal('createImageBitmap', vi.fn().mockResolvedValue({ width, height, close: () => undefined }));
  const esportate: { tipo: string; larghezza: number; altezza: number }[] = [];
  vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue({ drawImage: () => undefined } as never);
  vi.spyOn(HTMLCanvasElement.prototype, 'toBlob').mockImplementation(function (this: HTMLCanvasElement, fatto, tipo) {
    esportate.push({ tipo: tipo!, larghezza: this.width, altezza: this.height });
    fatto(new Blob([new Uint8Array(tipo === 'image/png' ? bytePng : 100)], { type: tipo }));
  });
  return esportate;
}

describe('ridimensionaLogo', () => {
  afterEach(() => {
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
  });

  it('porta il lato lungo a 256 px mantenendo le proporzioni', async () => {
    const esportate = simula(1024, 512);
    expect((await ridimensionaLogo(new Blob())).type).toBe('image/png');
    expect(esportate).toEqual([{ tipo: 'image/png', larghezza: 256, altezza: 128 }]);
  });

  it('non ingrandisce le immagini piccole', async () => {
    const esportate = simula(80, 40);
    await ridimensionaLogo(new Blob());
    expect(esportate[0]).toMatchObject({ larghezza: 80, altezza: 40 });
  });

  it('se il PNG supera 512 KB riprova in WebP', async () => {
    const esportate = simula(256, 256, 600 * 1024);
    expect((await ridimensionaLogo(new Blob())).type).toBe('image/webp');
    expect(esportate.map((e) => e.tipo)).toEqual(['image/png', 'image/webp']);
  });
});
