## Context

Passaggi di verifica esterna separati da `add-fatturazione`, già implementato e testato, così che quel change si possa archiviare.

## Decisions

- Nessun codice nuovo: ogni esito va annotato nei task con la data.
- Se un esito richiede modifiche all'XML o alle regole, si apre un task di correzione in `add-fatturazione` o in un nuovo change.

## Risks / Trade-offs

- Il portale può rifiutare XML validi sullo schema: per questo si provano tre casi diversi prima di emettere fatture reali.
