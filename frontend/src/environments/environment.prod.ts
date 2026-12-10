export const environment = {
  production: true,
  apiBase: 'https://rapportini-api-qr7w665gjq-ew.a.run.app',
  firebase: {
    apiKey: 'AIzaSyCl0qogXFKFKDCv7Wev97w7gTS3JwzSviA',
    authDomain: 'green-sheets-ef2ac.firebaseapp.com',
    projectId: 'green-sheets-ef2ac',
    appId: '1:170061183644:web:f6d8b232ec39b94837cb59',
    messagingSenderId: '170061183644',
  },
  // Chiave pubblica VAPID: console Firebase → Impostazioni progetto → Cloud Messaging → Certificati push web.
  // Vuota = notifiche non disponibili.
  vapidKey: 'BOjkY8kXYaRlXtO5Wug_OWd6W4l4EJwiTY7XpvyyPAGejCt07iscgkPYQFJjRmHFwcwDwFcVJUtev6HJuaAKTGQ',
};
