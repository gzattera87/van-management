export const environment = {
  production: true,
  // Indirizzo del servizio Cloud Run: da confrontare con status.url dopo il primo deploy (docs/setup-firebase-gcp.md).
  apiBase: 'https://van-management-api-226008531774.europe-west1.run.app',
  // Certificato Web Push (console Firebase → Cloud Messaging): senza, le notifiche restano nascoste.
  vapidKey: 'BFUL6SJbWmZJH7Tu2c2LWKQJVgRsybw5vJJVZu1Lai8Bo0CRLtEDFntFjt6qdRO6SA4dJr3-F4gm-P_iTdHDqFY',
  firebase: {
    apiKey: 'AIzaSyD2MmDNpkRcpZFKVuTzxJRLijDTZ4noTWI',
    authDomain: 'van-management-4a492.firebaseapp.com',
    projectId: 'van-management-4a492',
    appId: '1:226008531774:web:113da3e29db78cdccea26f',
    messagingSenderId: '226008531774',
  },
};
