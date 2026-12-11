import { Preferences } from '@capacitor/preferences';

const CHIAVE = 'invitoInSospeso';

/** Codice dell'invito aperto senza sessione: lo si riprende dopo il login o la registrazione. */
export async function salvaInvitoInSospeso(codice: string): Promise<void> {
  await Preferences.set({ key: CHIAVE, value: codice });
}

/** Restituisce il codice in sospeso e lo dimentica, così il rientro avviene una volta sola. */
export async function prendiInvitoInSospeso(): Promise<string | null> {
  const { value } = await Preferences.get({ key: CHIAVE });
  if (value) await Preferences.remove({ key: CHIAVE });
  return value;
}
