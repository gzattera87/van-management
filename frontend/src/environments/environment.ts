// Import the functions you need from the SDKs you need
import { initializeApp } from "firebase/app";
// TODO: Add SDKs for Firebase products that you want to use
// https://firebase.google.com/docs/web/setup#available-libraries


export const environment = {
  production: false,
  apiBase: 'http://localhost:5080',
  firebase: {
    apiKey: 'AIzaSyCl0qogXFKFKDCv7Wev97w7gTS3JwzSviA',
    authDomain: 'green-sheets-ef2ac.firebaseapp.com',
    projectId: 'green-sheets-ef2ac',
    appId: '1:170061183644:web:f6d8b232ec39b94837cb59',
  },
};


// Your web app's Firebase configuration
const firebaseConfig = {
  apiKey: "AIzaSyCl0qogXFKFKDCv7Wev97w7gTS3JwzSviA",
  authDomain: "green-sheets-ef2ac.firebaseapp.com",
  projectId: "green-sheets-ef2ac",
  storageBucket: "green-sheets-ef2ac.firebasestorage.app",
  messagingSenderId: "170061183644",
  appId: "1:170061183644:web:f6d8b232ec39b94837cb59"
};

// Initialize Firebase
const app = initializeApp(firebaseConfig);