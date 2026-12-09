// IndexedDB in memoria per gli unit test (jsdom non lo implementa): cache e coda offline.
import 'fake-indexeddb/auto';
import { IDBFactory } from 'fake-indexeddb';

// Ogni test parte senza database locali.
beforeEach(() => {
  globalThis.indexedDB = new IDBFactory();
});

// Polyfills for running unit tests under jsdom (the default Vitest environment).
// Ionic components such as ion-menu and ion-split-pane query `window.matchMedia`,
// which jsdom does not implement.
if (!window.matchMedia) {
  window.matchMedia = (query: string): MediaQueryList =>
    ({
      matches: false,
      media: query,
      onchange: null,
      addListener: () => undefined,
      removeListener: () => undefined,
      addEventListener: () => undefined,
      removeEventListener: () => undefined,
      dispatchEvent: () => false,
    }) as MediaQueryList;
}
