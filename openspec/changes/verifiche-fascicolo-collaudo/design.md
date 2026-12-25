## Context

Verifiche separate da `add-fascicolo-collaudo`, già implementato e testato, così che quel change si
possa archiviare. I modelli iniziali sono nella decisione D2 del suo design
(`changes/archive/2026-12-25-add-fascicolo-collaudo/design.md`).

Stato al 24 dicembre 2026:
- Modelli: non ancora rivisti con il tecnico delle pratiche.
- Circolari successive a ottobre 2026: nessuna trovata con la ricerca web, ma la verifica non è
  conclusiva, perché la ricerca normativa su mit.gov.it richiede un CAPTCHA. Da controllare a mano.

## Decisions

- Nessun codice nuovo: ogni esito va annotato nei task con la data.
- Le correzioni ai modelli già creati si fanno dall'app; se serve cambiare i dati iniziali o il
  comportamento, si apre un nuovo change.

## Risks / Trade-offs

- Un modello sbagliato dà falsa sicurezza: finché non è confermato, l'app mostra l'avviso in ogni
  fascicolo che lo usa.
