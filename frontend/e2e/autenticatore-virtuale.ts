import type { Page } from '@playwright/test';

/**
 * Autenticatore WebAuthn integrato simulato (Chromium, via DevTools Protocol): fa le veci di impronta e volto.
 * Va installato prima di aprire la pagina. Con `isUserVerified: false` la conferma biometrica fallisce.
 */
export async function autenticatoreVirtuale(
  page: Page,
  { isUserVerified = true } = {},
): Promise<{ verificaUtente: (v: boolean) => Promise<unknown> }> {
  const cdp = await page.context().newCDPSession(page);
  await cdp.send('WebAuthn.enable');
  const { authenticatorId } = await cdp.send('WebAuthn.addVirtualAuthenticator', {
    options: {
      protocol: 'ctap2',
      transport: 'internal',
      hasResidentKey: true,
      hasUserVerification: true,
      isUserVerified,
      automaticPresenceSimulation: true,
    },
  });
  return {
    verificaUtente: (v: boolean) => cdp.send('WebAuthn.setUserVerified', { authenticatorId, isUserVerified: v }),
  };
}

/** Ambiente WebAuthn senza alcun autenticatore: un dispositivo senza biometria, qualunque sia la macchina dei test. */
export async function senzaAutenticatore(page: Page): Promise<void> {
  const cdp = await page.context().newCDPSession(page);
  await cdp.send('WebAuthn.enable');
}
