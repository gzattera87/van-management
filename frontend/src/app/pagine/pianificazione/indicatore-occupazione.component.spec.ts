import { TestBed } from '@angular/core/testing';

import { IndicatoreOccupazioneComponent, SPIEGAZIONE_STIMA } from './indicatore-occupazione.component';

function monta(minuti: number, capienza: number, extra: { stima?: boolean; compatto?: boolean } = {}) {
  const f = TestBed.createComponent(IndicatoreOccupazioneComponent);
  f.componentRef.setInput('minuti', minuti);
  f.componentRef.setInput('capienza', capienza);
  if (extra.stima !== undefined) f.componentRef.setInput('stima', extra.stima);
  if (extra.compatto !== undefined) f.componentRef.setInput('compatto', extra.compatto);
  f.detectChanges();
  const el = f.nativeElement as HTMLElement;
  return {
    el,
    testo: el.querySelector('.testo')!.textContent!.trim(),
    larghezza: (el.querySelector('.pieno') as HTMLElement).style.width,
  };
}

describe('IndicatoreOccupazioneComponent', () => {
  it('mostra ore pianificate su capienza, con le mezz’ore', () => {
    const a = monta(300, 480);
    expect(a.testo).toBe('5/8 h');
    expect(a.el.dataset['livello']).toBe('parziale');
    expect(a.larghezza).toBe('62.5%');
    expect(a.el.getAttribute('aria-label')).toBe('Occupazione 5 ore su 8, parziale');

    const b = monta(450, 480);
    expect(b.testo).toBe('7,5/8 h');
    expect(b.el.dataset['livello']).toBe('piena');
  });

  it('oltre la capienza: "10/8 h", livello Oltre e barra piena', () => {
    const o = monta(600, 480);
    expect(o.testo).toBe('10/8 h');
    expect(o.el.dataset['livello']).toBe('oltre');
    expect(o.larghezza).toBe('100%');
    expect(o.el.querySelector('.contenitore')!.classList).toContain('oltre');
    // Assente con un lavoro: capienza 0.
    expect(monta(180, 0).el.dataset['livello']).toBe('oltre');
  });

  it('libera senza minuti', () => {
    const l = monta(0, 480);
    expect([l.testo, l.el.dataset['livello'], l.larghezza]).toEqual(['0/8 h', 'libera', '0%']);
  });

  it('segnala la stima con asterisco e spiegazione', () => {
    const s = monta(480, 480, { stima: true });
    expect(s.testo).toBe('8/8 h*');
    expect(s.el.getAttribute('title')).toBe(SPIEGAZIONE_STIMA);
    expect(s.el.querySelector('.stima')!.getAttribute('title')).toBe(SPIEGAZIONE_STIMA);
    expect(s.el.getAttribute('aria-label')).toContain(SPIEGAZIONE_STIMA);

    const senza = monta(480, 480);
    expect(senza.el.querySelector('.stima')).toBeNull();
    expect(senza.el.getAttribute('title')).toBeNull();
  });

  it('la variante compatta omette "h"', () => {
    const c = monta(300, 480, { compatto: true });
    expect(c.testo).toBe('5/8');
    expect(c.el.classList).toContain('compatto');
  });
});
