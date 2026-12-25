#!/usr/bin/env python3
"""Converte gli export di Odoo nei modelli Excel che l'app sa importare.

Legge da dati/: clienti, fornitori (oppure contatti) e prodotti, in .xlsx o .csv.
Scrive in dati/pronti/ i file da caricare, numerati nell'ordine di caricamento, e da-controllare.xlsx.
Non modifica gli export e non si collega né a Odoo né all'app. Vedi LEGGIMI.md.
"""
import argparse
import csv
import hashlib
import json
import re
import sys
import unicodedata
from decimal import ROUND_HALF_UP, Decimal, InvalidOperation
from html import unescape
from pathlib import Path

import openpyxl
from openpyxl.styles import Font

QUI = Path(__file__).resolve().parent
RIGHE_MASSIME = 2000  # LettoreExcel.RigheMassime


class Interrotto(Exception):
    pass


# --- Colonne di Odoo: nome tecnico -> etichette possibili nell'export non "compatibile con l'importazione" -----------

COLONNE = {
    "id": ["external id", "id esterno"],
    "name": ["name", "nome", "nome prodotto", "product name"],
    "is_company": ["is a company", "e un'azienda", "e una azienda"],
    "company_type": ["company type", "tipo azienda", "tipologia azienda"],
    "parent_id": ["related company", "azienda correlata", "azienda collegata", "parent_id/id", "parent_id/name"],
    "customer_rank": ["customer rank", "livello cliente", "rango cliente", "classificazione cliente"],
    "supplier_rank": ["supplier rank", "livello venditore", "vendor rank", "rango fornitore",
                      "classificazione fornitore"],
    "vat": ["tax id", "partita iva", "p. iva", "partita iva/codice fiscale"],
    "l10n_it_codice_fiscale": ["codice fiscale"],
    "l10n_it_pa_index": ["destination code", "destination code (sdi)", "codice destinatario (sdi)",
                         "codice destinatario", "codice univoco", "codice sdi", "pa index"],
    "l10n_it_pec_email": ["pec e-mail", "pec e-mail address", "pec", "indirizzo pec", "e-mail pec", "pec destinatario"],
    "email": ["email", "e-mail"],
    "phone": ["phone", "telefono"],
    "mobile": ["mobile", "cellulare"],
    "street": ["street", "via", "indirizzo"],
    "street2": ["street2", "via 2", "via2", "indirizzo 2"],
    "zip": ["zip", "cap"],
    "city": ["city", "citta", "comune"],
    "state_id": ["state", "provincia", "stato/provincia", "state_id/code", "state_id/name",
                 "provincia/codice provincia"],
    "country_id": ["country", "paese", "nazione", "country_id/code", "country_id/name", "paese/codice paese"],
    "comment": ["notes", "note"],
    "default_code": ["internal reference", "riferimento interno"],
    "description_sale": ["sales description", "descrizione vendite", "descrizione di vendita", "descrizione vendita"],
    "type": ["product type", "tipologia prodotto", "tipo prodotto", "detailed_type"],
    "is_storable": ["track inventory", "traccia magazzino", "tieni traccia dell'inventario", "traccia inventario"],
    "bom_count": ["# bill of material", "n. distinta base", "numero distinte base"],
    "categ_id": ["product category", "categoria prodotto", "categ_id/complete_name", "category", "categoria"],
    "uom_id": ["unit of measure", "unita di misura", "unit", "unita", "uom_id/name"],
    "list_price": ["sales price", "prezzo di vendita", "prezzo vendita", "lst_price", "public price",
                   "prezzo pubblico"],
    "standard_price": ["cost", "costo"],
    "taxes_id": ["customer taxes", "sales taxes", "imposte vendite", "imposte cliente", "imposte di vendita",
                 "imposte sulle vendite",
                 "taxes_id/name"],
    "weight": ["weight", "peso"],
    "barcode": ["barcode", "codice a barre"],
    "qty_available": ["quantity on hand", "quantita giacenza fisica", "quantita a disposizione",
                      "quantita disponibile", "quantita in magazzino"],
    "product_template_variant_value_ids": ["variant values", "valori variante"],
}

# --- Traduzioni predefinite; mappa.json le completa -------------------------------------------------------------------

UNITA = {
    "pz": ["units", "unit", "unit(s)", "unita", "pz", "pezzo", "pezzi", "piece", "pieces", "nr", "n."],
    "h": ["h", "hour", "hours", "hour(s)", "ora", "ore"],
    "m": ["m", "metro", "metri", "meter", "meters", "ml"],
    "m²": ["m²", "m2", "mq", "metro quadrato", "metri quadrati", "square meter"],
    "m³": ["m³", "m3", "mc", "metro cubo", "metri cubi", "cubic meter"],
    "kg": ["kg", "chilogrammo", "chilogrammi"],
    "l": ["l", "lt", "litro", "litri", "liter", "liters", "liter(s)"],
    "conf": ["conf", "conf.", "confezione", "confezioni", "pack", "box"],
    "rotolo": ["rotolo", "rotoli", "roll"],
}
# "ml" in ferramenta è il metro lineare; se in Odoo sono millilitri va corretto in mappa.json.

PAESI = {
    "IT": "italia|italy", "DE": "germania|germany", "FR": "francia|france", "ES": "spagna|spain", "AT": "austria",
    "CH": "svizzera|switzerland", "NL": "paesi bassi|olanda|netherlands", "BE": "belgio|belgium",
    "GB": "united kingdom|regno unito", "SI": "slovenia", "HR": "croazia|croatia", "PL": "polonia|poland",
    "CZ": "czech republic|repubblica ceca|czechia|cechia", "SK": "slovacchia|slovakia", "HU": "ungheria|hungary",
    "RO": "romania", "BG": "bulgaria", "PT": "portogallo|portugal", "SE": "svezia|sweden", "DK": "danimarca|denmark",
    "NO": "norvegia|norway", "FI": "finlandia|finland", "IE": "irlanda|ireland", "LU": "lussemburgo|luxembourg",
    "SM": "san marino", "VA": "holy see (vatican city state)|citta del vaticano|santa sede (stato citta del vaticano)", "MC": "monaco|principato di monaco",
    "GR": "grecia|greece", "CN": "cina|china", "US": "united states|stati uniti", "TR": "turkiye|turchia|turkey",
    "LT": "lituania|lithuania", "LV": "lettonia|latvia", "EE": "estonia", "MT": "malta", "CY": "cipro|cyprus",
}

PROVINCE = """AG Agrigento|AL Alessandria|AN Ancona|AO Aosta|AR Arezzo|AP Ascoli Piceno|AT Asti|AV Avellino|BA Bari
BT Barletta-Andria-Trani|BL Belluno|BN Benevento|BG Bergamo|BI Biella|BO Bologna|BZ Bolzano|BS Brescia|BR Brindisi
CA Cagliari|CL Caltanissetta|CB Campobasso|CE Caserta|CT Catania|CZ Catanzaro|CH Chieti|CO Como|CS Cosenza|CR Cremona
KR Crotone|CN Cuneo|EN Enna|FM Fermo|FE Ferrara|FI Firenze|FG Foggia|FC Forlì-Cesena|FR Frosinone|GE Genova|GO Gorizia
GR Grosseto|IM Imperia|IS Isernia|SP La Spezia|AQ L'Aquila|LT Latina|LE Lecce|LC Lecco|LI Livorno|LO Lodi|LU Lucca
MC Macerata|MN Mantova|MS Massa-Carrara|MT Matera|ME Messina|MI Milano|MO Modena|MB Monza e della Brianza|NA Napoli
NO Novara|NU Nuoro|OR Oristano|PD Padova|PA Palermo|PR Parma|PV Pavia|PG Perugia|PU Pesaro e Urbino|PE Pescara
PC Piacenza|PI Pisa|PT Pistoia|PN Pordenone|PZ Potenza|PO Prato|RG Ragusa|RA Ravenna|RC Reggio Calabria|RE Reggio Emilia
RI Rieti|RN Rimini|RM Roma|RO Rovigo|SA Salerno|SS Sassari|SV Savona|SI Siena|SR Siracusa|SO Sondrio|SU Sud Sardegna
TA Taranto|TE Teramo|TR Terni|TO Torino|TP Trapani|TN Trento|TV Treviso|TS Trieste|UD Udine|VA Varese|VE Venezia
VB Verbano-Cusio-Ossola|VC Vercelli|VR Verona|VV Vibo Valentia|VI Vicenza|VT Viterbo|MB Monza e Brianza|MB Monza Brianza
AO Valle d'Aosta|RC Reggio di Calabria|RE Reggio nell'Emilia|BZ Bolzano/Bozen|BZ Alto Adige|CI Carbonia-Iglesias
VS Medio Campidano|OG Ogliastra|OT Olbia-Tempio"""


def norma(v):
    t = unicodedata.normalize("NFD", str(v if v is not None else "").strip().lower().replace("’", "'"))
    return " ".join("".join(c for c in t if unicodedata.category(c) != "Mn").split())


def chiave_provincia(v):
    return re.sub(r"[^a-z]", "", norma(v))


TAVOLA_PROVINCE = {chiave_provincia(x[3:]): x[:2] for x in PROVINCE.replace("\n", "|").split("|")}
SIGLE_PROVINCE = set(TAVOLA_PROVINCE.values())
TAVOLA_PAESI = {nome: sigla for sigla, nomi in PAESI.items() for nome in nomi.split("|")}


# --- Lettura ----------------------------------------------------------------------------------------------------------

def leggi(percorso, colonne_extra):
    """Righe come dizionari per nome tecnico; '_riga' è il numero di riga nel file."""
    if percorso.suffix.lower() == ".csv":
        testo = percorso.read_text(encoding="utf-8-sig")
        prima = testo.split("\n", 1)[0]
        tabella = list(csv.reader(testo.splitlines(keepends=True), delimiter=";" if prima.count(";") > prima.count(",") else ","))
    else:
        foglio = openpyxl.load_workbook(percorso, data_only=True).worksheets[0]
        tabella = [list(r) for r in foglio.iter_rows(values_only=True)]
    if not tabella:
        raise Interrotto(f"{percorso.name} è vuoto.")

    nomi = {}
    for tecnico, etichette in COLONNE.items():
        for e in [tecnico, *etichette]:
            nomi.setdefault(norma(e), tecnico)
    for etichetta, tecnico in colonne_extra.items():
        if tecnico not in COLONNE:
            raise Interrotto(f"mappa.json, colonne: \"{tecnico}\" non è un campo previsto. Ammessi: {', '.join(COLONNE)}")
        nomi[norma(etichetta)] = tecnico

    posizioni, ignorate = {}, []
    for i, intestazione in enumerate(tabella[0]):
        if intestazione in (None, ""):
            continue
        tecnico = nomi.get(norma(intestazione))
        if tecnico and tecnico not in posizioni:
            posizioni[tecnico] = i
        else:
            ignorate.append(str(intestazione))
    righe, senza_nome = [], []
    multipli = {"taxes_id", "product_template_variant_value_ids"} & set(posizioni)
    for n, r in enumerate(tabella[1:], start=2):
        d = {t: r[i] if i < len(r) else None for t, i in posizioni.items()}
        # Un record con più imposte o valori di variante continua su righe che hanno solo quelli: si riuniscono.
        piene = [i for i, v in enumerate(r) if testo_di(v)]
        if righe and piene and all(i in {posizioni[c] for c in multipli} for i in piene):
            for c in multipli:
                if testo_di(d[c]):
                    righe[-1][c] = ", ".join(x for x in (testo_di(righe[-1][c]), testo_di(d[c])) if x)
            continue
        if testo_di(d.get("name")):
            righe.append({**d, "_riga": n, "_file": percorso.name})
        elif any(testo_di(v) for v in r):
            senza_nome.append(n)
    print(f"  {percorso.name}: {len(righe)} record" + (f"; colonne ignorate: {', '.join(ignorate)}" if ignorate else ""))
    if righe and len(righe) % 80 == 0:
        print(f"    ATTENZIONE: {len(righe)} record sono pagine intere di Odoo (80 righe): controlla di averli selezionati tutti")
    if senza_nome:
        elenco = ", ".join(map(str, senza_nome[:10])) + ("..." if len(senza_nome) > 10 else "")
        print(f"    attenzione: {len(senza_nome)} righe senza nome saltate (righe {elenco})")
    return righe, set(posizioni)


def testo_di(v):
    if v is None or v is False:
        return None
    if isinstance(v, float) and v.is_integer():
        v = int(v)
    t = str(v).replace("\xa0", " ").strip()
    return None if not t or t.lower() == "false" else t


def vero(v):
    return norma(v) in ("true", "1", "1.0", "vero", "si", "yes", "x")


def numero(v):
    if v in (None, "", False):
        return None
    try:
        n = Decimal(str(v).replace("€", "").replace("\xa0", "").strip())
    except InvalidOperation:
        t = str(v).replace("€", "").replace("\xa0", "").replace(" ", "").replace(".", "").replace(",", ".")
        try:
            n = Decimal(t)
        except InvalidOperation:
            return None
    return n if n.is_finite() else None


def arrotonda(n, decimali):
    return n.quantize(Decimal(1).scaleb(-decimali), rounding=ROUND_HALF_UP)


def senza_html(v):
    t = testo_di(v)
    if not t:
        return None
    t = re.sub(r"(?i)<br\s*/?>|</p>|</div>|</li>", "\n", t)
    t = unescape(re.sub(r"</?[a-zA-Z][^>]*>", "", t)).replace("\xa0", " ")
    return re.sub(r"\n\s*\n+", "\n", t).strip() or None


# --- Codici fiscali (stesse regole di CodiciFiscali.cs) ---------------------------------------------------------------

def partita_iva_valida(s):
    if not re.fullmatch(r"[0-9]{11}", s or ""):
        return False
    somma = 0
    for i in range(10):
        d = int(s[i]) * (2 if i % 2 else 1)
        somma += d - 9 if d > 9 else d
    return (10 - somma % 10) % 10 == int(s[10])


DISPARI = [1, 0, 5, 7, 9, 13, 15, 17, 19, 21, 2, 4, 18, 20, 11, 3, 6, 8, 12, 14, 16, 10, 22, 25, 24, 23]


def codice_fiscale_valido(s):
    if not s:
        return False
    if len(s) == 11:
        return partita_iva_valida(s)
    if not re.fullmatch(r"[0-9A-Z]{16}", s):
        return False
    valori = [int(c) if c.isdigit() else ord(c) - 65 for c in s[:15]]
    return s[15] == chr(65 + sum(DISPARI[v] if i % 2 == 0 else v for i, v in enumerate(valori)) % 26)


def _lettere(parola, nome):
    p = re.sub(r"[^A-Z]", "", norma(parola).upper())
    cons, voc = [c for c in p if c not in "AEIOU"], [c for c in p if c in "AEIOU"]
    if nome and len(cons) >= 4:
        cons = [cons[0], cons[2], cons[3]]
    return "".join((cons + voc + ["X"] * 3)[:3])


def dividi_nome(completo, cf):
    """(nome, cognome, certo): certo se il codice fiscale conferma la divisione."""
    completo = re.sub(r"(?i)^(sig\.ra|sig\.na|sig\.|sig|signora|signor|dott\.ssa|dott\.|ing\.|geom\.|avv\.)\s+(?=\S)", "", completo)
    parole = completo.replace(",", " ").split()
    if len(parole) == 1:
        return None, parole[0], False
    if cf and len(cf) == 16:
        for i in range(1, len(parole)):
            a, b = " ".join(parole[:i]), " ".join(parole[i:])
            for nome, cognome in ((a, b), (b, a)):
                if _lettere(cognome, False) + _lettere(nome, True) == cf[:6]:
                    return nome, cognome, True
    return " ".join(parole[:-1]), parole[-1], False


# --- Rapporto ---------------------------------------------------------------------------------------------------------

class Rapporto:
    def __init__(self):
        self.esclusi, self.verifiche, self.riepilogo = [], [], []

    def escludi(self, r, motivo):
        self.esclusi.append((r["_file"], r["_riga"], testo_di(r.get("name")), motivo))

    def verifica(self, r, motivo):
        self.verifiche.append((r["_file"], r["_riga"], testo_di(r.get("name")), motivo))


# --- Soggetti ---------------------------------------------------------------------------------------------------------

COLONNE_SOGGETTI = ["Forma", "Denominazione", "Nome", "Cognome", "Partita IVA", "Paese", "Codice fiscale", "Codice SDI",
                    "PEC", "Email", "Telefono", "Via", "CAP", "Comune", "Provincia", "Origine", "Note"]


def soggetto(r, presenti, mappa, rap):
    nome = " ".join(testo_di(r["name"]).split())
    note = [senza_html(r.get("comment"))]

    def scarta_valore(etichetta, valore, perche):
        note.append(f"Da Odoo: {etichetta} \"{valore}\"")
        rap.verifica(r, f"{etichetta} \"{valore}\" {perche}: spostato nelle note")

    # Paese e partita IVA: in Odoo la partita IVA porta spesso il prefisso del paese.
    iva = re.sub(r"[\s.\-/]", "", testo_di(r.get("vat")) or "").upper() or None
    prefisso = iva[:2] if iva and re.fullmatch(r"[A-Z]{2}[0-9A-Z]+", iva) and not codice_fiscale_valido(iva) else None
    prefisso = "GR" if prefisso == "EL" else prefisso
    p = testo_di(r.get("country_id"))
    if p:
        paese = p.upper() if re.fullmatch(r"[A-Za-z]{2}", p) else mappa["paesi"].get(norma(p)) or TAVOLA_PAESI.get(norma(p))
        if not paese:
            rap.escludi(r, f"Paese \"{p}\" non riconosciuto: aggiungilo in mappa.json, sezione paesi")
            return None
    else:
        paese = prefisso if prefisso in PAESI else "IT"
    if prefisso and prefisso == paese:
        iva = iva[2:]

    cf = re.sub(r"\s", "", testo_di(r.get("l10n_it_codice_fiscale")) or "").upper() or None
    if cf and cf.startswith("IT") and partita_iva_valida(cf[2:]):
        cf = cf[2:]
    if paese == "IT":
        # Excel o un passaggio in CSV possono aver tolto gli zeri iniziali.
        if iva and iva.isdigit() and len(iva) < 11 and partita_iva_valida(iva.zfill(11)):
            iva = iva.zfill(11)
        if cf and cf.isdigit() and len(cf) < 11 and partita_iva_valida(cf.zfill(11)):
            cf = cf.zfill(11)
        if iva and len(iva) == 16 and codice_fiscale_valido(iva):
            cf, iva = cf or iva, None
        if iva and not partita_iva_valida(iva):
            scarta_valore("partita IVA", iva, "non valida")
            iva = None
        if cf and not codice_fiscale_valido(cf):
            scarta_valore("codice fiscale", cf, "non valido")
            cf = None
    else:
        if iva and not 2 <= len(iva) <= 28:
            scarta_valore("partita IVA", iva, "di lunghezza non ammessa")
            iva = None
        if cf and len(cf) > 16:
            scarta_valore("codice fiscale", cf, "troppo lungo")
            cf = None

    sdi = re.sub(r"\s", "", testo_di(r.get("l10n_it_pa_index")) or "").upper() or None
    if sdi and sdi.isdigit() and len(sdi) < 6:
        sdi = sdi.zfill(7)
    ente = bool(sdi and re.fullmatch(r"[A-Z0-9]{6}", sdi))
    if ente:
        scarta_valore("codice ufficio PA", sdi, "ha 6 caratteri e l'app ne accetta 7")
        sdi = None
    elif sdi and not re.fullmatch(r"[A-Z0-9]{7}", sdi):
        scarta_valore("codice SDI", sdi, "non valido")
        sdi = None

    # Forma: un "individuo" di Odoo con partita IVA è una ditta individuale.
    if "is_company" in presenti:
        azienda = vero(r.get("is_company"))
    elif "company_type" in presenti:
        azienda = norma(r.get("company_type")) in ("company", "azienda", "societa")
    else:
        azienda = bool(iva)
    if not azienda and iva:
        azienda = True
        rap.verifica(r, "In Odoo è una persona ma ha la partita IVA: importato come Azienda")
    forma = "Ente" if ente else "Azienda" if azienda else "Privato"

    denominazione = nome_proprio = cognome = None
    if forma == "Privato":
        nome_proprio, cognome, certo = dividi_nome(nome, cf)
        if not certo:
            rap.verifica(r, f"Controlla la divisione: nome \"{nome_proprio or ''}\", cognome \"{cognome}\"")
        if len(nome_proprio or "") > 60 or len(cognome) > 60:
            rap.escludi(r, "Nome o cognome oltre 60 caratteri")
            return None
        completo = f"{cognome} {nome_proprio or ''}".strip()
    else:
        if len(nome) > 120:
            rap.escludi(r, "Denominazione oltre 120 caratteri")
            return None
        denominazione = completo = nome

    def posta(campo, etichetta):
        t = testo_di(r.get(campo))
        if not t:
            return None
        parti = [x for x in re.split(r"[;,\s]+", t) if x]
        buone = [x for x in parti if re.fullmatch(r"[^@]+@[^@]+", x) and len(x) <= 256]
        if len(buone) != 1 or len(parti) != 1:
            scarta_valore(etichetta, t, "non è un indirizzo singolo (si usa il primo valido)" if buone else "non valida")
        return buone[0] if buone else None

    telefoni = list(dict.fromkeys(x for x in (testo_di(r.get("phone")), testo_di(r.get("mobile"))) if x))
    telefono = next((t for t in telefoni if len(t) <= 30), None)
    note += [f"Altro telefono: {t}" for t in telefoni if t != telefono]

    cap = testo_di(r.get("zip"))
    if cap and paese == "IT":
        if re.fullmatch(r"\d{3,4}", cap):
            cap = cap.zfill(5)
        if not re.fullmatch(r"\d{5}", cap):
            scarta_valore("CAP", cap, "non ha 5 cifre")
            cap = None
    elif cap and len(cap) > 10:
        scarta_valore("CAP", cap, "troppo lungo")
        cap = None

    provincia = None
    stato = testo_di(r.get("state_id"))
    if stato and paese == "IT":
        pulito = re.sub(r"\s*\(.*\)\s*$", "", stato)  # "Milano (IT)"
        provincia = pulito.upper() if pulito.upper() in SIGLE_PROVINCE else TAVOLA_PROVINCE.get(chiave_provincia(pulito))
        if not provincia:
            scarta_valore("provincia", stato, "non riconosciuta")

    via = ", ".join(x for x in (testo_di(r.get("street")), testo_di(r.get("street2"))) if x) or None
    comune = testo_di(r.get("city"))
    if via and len(via) > 150:
        scarta_valore("via", via, "oltre 150 caratteri")
        via = None
    if comune and len(comune) > 80:
        scarta_valore("comune", comune, "oltre 80 caratteri")
        comune = None

    pec, email = posta("l10n_it_pec_email", "PEC"), posta("email", "email")
    annotazioni = "\n".join(x for x in note if x)
    if len(annotazioni) > 2000:
        rap.verifica(r, "Note oltre 2000 caratteri: troncate")
        annotazioni = annotazioni[:2000]
    chiavi = [f"p:{paese}:{iva}" if iva else None, f"c:{cf}" if cf else None, f"n:{completo.lower()}"]
    valori = [forma, denominazione, nome_proprio, cognome, iva, paese, cf, sdi, pec, email, telefono, via, cap, comune,
              provincia, "Odoo", annotazioni or None]
    return valori, [k for k in chiavi if k]


def converti_soggetti(gruppi, mappa, rap):
    """gruppi: [(righe, colonne presenti, ruolo fisso o None)] -> {"clienti": [...], "fornitori": [...]}."""
    esito = {"clienti": [], "fornitori": []}
    viste = {"clienti": {}, "fornitori": {}}
    for righe, presenti, ruolo in gruppi:
        for r in righe:
            padre = testo_di(r.get("parent_id"))
            if padre and not vero(r.get("is_company")):
                rap.escludi(r, f"Persona o indirizzo di \"{padre}\": l'app non importa i contatti, va aggiunto alla scheda")
                continue
            ruoli = [ruolo] if ruolo else [n for n, c in (("clienti", "customer_rank"), ("fornitori", "supplier_rank"))
                                           if (numero(r.get(c)) or 0) > 0]
            if not ruoli:
                rap.escludi(r, "In Odoo non è né cliente né fornitore")
                continue
            convertito = soggetto(r, presenti, mappa, rap)
            if not convertito:
                continue
            valori, chiavi = convertito
            for nome_ruolo in ruoli:
                v = viste[nome_ruolo]
                doppia = next((v[k] for k in chiavi if k in v), None)
                if doppia:
                    rap.escludi(r, f"Doppione tra i {nome_ruolo}: stessa partita IVA, codice fiscale o nome della riga {doppia}")
                    continue
                for k in chiavi:
                    v[k] = r["_riga"]
                esito[nome_ruolo].append(valori)
    return esito


# --- Articoli ---------------------------------------------------------------------------------------------------------

COLONNE_CATEGORIE = ["Categoria", "Prefisso"]
COLONNE_ARTICOLI = ["Descrizione", "Tipo", "Categoria", "Unità di misura", "Prezzo di listino", "Costo",
                    "Aliquota IVA", "Peso kg", "Codice a barre", "Gestito a magazzino", "Scorta minima", "Descrizione estesa"]
COLONNE_UNITA = ["Sigla", "Descrizione", "Decimali"]


def categoria(testo, r, rap, avvisate):
    parti = [p.strip().replace("/", "-") for p in re.split(r"\s+/\s+", testo or "") if p.strip()]
    if parti and norma(parti[0]) in ("all", "tutti", "tutte", "tutto", "goods", "beni"):
        parti = parti[1:]
    if len(parti) > 2:
        if testo not in avvisate:
            rap.verifica(r, f"Categoria \"{testo}\": l'app ha due livelli, diventa \"{parti[0]} / {parti[-1]}\"")
            avvisate.add(testo)
        parti = [parti[0], parti[-1]]
    return " / ".join(p[:60].strip() for p in parti) or None


def righe_categorie(articoli, prefissi):
    """(Categoria, Prefisso) delle categorie usate dagli articoli, le superiori prima: ognuna ha la sua riga."""
    percorsi = {}
    for a in articoli:
        parti = a[2].split(" / ")
        for livelli in range(1, len(parti) + 1):
            percorso = " / ".join(parti[:livelli])
            percorsi.setdefault(percorso.lower(), percorso)
    ordinati = sorted(percorsi.values(), key=lambda p: (p.count(" / "), norma(p)))

    righe, mancanti, usati, errori = [], [], {}, []
    for percorso in ordinati:
        prefisso = str(prefissi.get(norma(percorso)) or "").strip().upper()
        if not prefisso:
            mancanti.append(percorso)
        elif not re.fullmatch(r"[A-Z]{1,6}", prefisso):
            errori.append(f"\"{percorso}\": il prefisso \"{prefisso}\" non ha da 1 a 6 lettere dalla A alla Z")
        elif prefisso in usati:
            errori.append(f"\"{percorso}\" e \"{usati[prefisso]}\" hanno lo stesso prefisso {prefisso}")
        else:
            usati[prefisso] = percorso
            righe.append([percorso, prefisso])
    if mancanti:
        elenco = ",\n".join(f"    {json.dumps(p, ensure_ascii=False)}: \"\"" for p in mancanti)
        errori.insert(0, "mancano i prefissi di queste categorie. Copiali in mappa.json, sezione prefissi, e scrivi "
                         f"per ognuna da 1 a 6 lettere diverse:\n{elenco}")
    if errori:
        raise Interrotto("\n".join(errori))
    return righe


def aliquota(testo, r, mappa, rap):
    """(codice o None per la predefinita, True se utilizzabile)."""
    if not testo:
        rap.verifica(r, "Senza IVA in Odoo: prende l'aliquota predefinita dell'app")
        return None, True
    if norma(testo) in mappa["iva"]:
        return mappa["iva"][norma(testo)], True
    percentuali = {Decimal(x.replace(",", ".")) for x in re.findall(r"(\d+(?:[.,]\d+)?)\s*%", testo)}
    if len(percentuali) == 1 and (p := percentuali.pop()) in (22, 10, 4):
        if re.search(r"\binc", norma(testo)):
            rap.verifica(r, f"Imposta \"{testo}\": il prezzo in Odoo sembra IVA inclusa, l'app lo vuole senza IVA")
        return str(int(p)), True
    rap.escludi(r, f"Imposta \"{testo}\" senza corrispondenza: crea l'aliquota nell'app e indicala in mappa.json, sezione iva")
    return None, False


def converti_articoli(righe, presenti, mappa, rap):
    articoli, unita_nuove = [], {}
    avvisate = set()
    predefinita = categoria(mappa["categoria_predefinita"], {"_file": "mappa.json", "_riga": None}, rap, avvisate)
    tavola = {norma(n): s for s, nomi in UNITA.items() for n in nomi} | mappa["unita"]
    for r in righe:
        grezzo = " ".join(testo_di(r["name"]).split())
        codice = testo_di(r.get("default_code"))
        if codice and grezzo.startswith(f"[{codice}]"):
            grezzo = grezzo[len(codice) + 2:].strip() or codice
        variante = testo_di(r.get("product_template_variant_value_ids"))
        if variante:
            valori = [x.split(": ", 1)[-1].strip() for x in variante.split(",")]
            grezzo += f" ({', '.join(valori)})"

        prezzo, costo, peso = (numero(r.get(c)) for c in ("list_price", "standard_price", "weight"))
        if prezzo is None:
            prezzo = Decimal(0)
            rap.verifica(r, "Senza prezzo di vendita: importato a 0")
        if prezzo < 0 or (costo or 0) < 0 or (peso or 0) < 0:
            rap.escludi(r, "Prezzo, costo o peso negativo")
            continue
        if arrotonda(prezzo, 2) != prezzo:
            rap.verifica(r, f"Prezzo {prezzo} arrotondato a {arrotonda(prezzo, 2)}")

        iva, utilizzabile = aliquota(testo_di(r.get("taxes_id")), r, mappa, rap)
        if not utilizzabile:
            continue

        nome_categoria = categoria(testo_di(r.get("categ_id")), r, rap, avvisate) or predefinita
        if not nome_categoria:
            rap.escludi(r, "Senza categoria: assegnala in Odoo oppure indica categoria_predefinita in mappa.json")
            continue

        nome_unita = testo_di(r.get("uom_id"))
        if not nome_unita:
            sigla = "pz"
            rap.verifica(r, "Senza unità di misura: pz")
        else:
            sigla = tavola.get(norma(nome_unita))
            if not sigla:
                if len(nome_unita) > 15:
                    rap.escludi(r, f"Unità \"{nome_unita}\" oltre 15 caratteri: indica la sigla in mappa.json, sezione unita")
                    continue
                if norma(nome_unita) not in {norma(u) for u in unita_nuove}:
                    rap.verifica(r, f"Unità \"{nome_unita}\" non prevista: verrà creata da 0-unita-misura.xlsx")
                sigla = next((u for u in unita_nuove if norma(u) == norma(nome_unita)), nome_unita)
                unita_nuove[sigla] = [sigla, None, 2]

        # Tipo: "product" e simili erano gli stoccabili fino a Odoo 17; dopo c'è il campo is_storable.
        tipo_odoo = norma(r.get("type"))
        servizio = tipo_odoo in ("service", "servizio")
        assieme = (numero(r.get("bom_count")) or 0) > 0
        tipo = "Assieme" if assieme else "Servizio" if servizio else "Materiale"
        quantita = numero(r.get("qty_available"))
        stoccabile = vero(r.get("is_storable")) or tipo_odoo in ("product", "storable product", "prodotto stoccabile",
                                                                "prodotto immagazzinabile") or bool(quantita)
        gestito = tipo == "Materiale" and stoccabile

        estesa = senza_html(r.get("description_sale"))
        descrizione = grezzo
        if len(descrizione) > 200:
            estesa = "\n".join(x for x in (descrizione, estesa) if x)
            descrizione = descrizione[:200].strip()
            rap.verifica(r, "Descrizione oltre 200 caratteri: il testo completo è nella descrizione estesa")
        # Il codice lo assegna l'app: il riferimento di Odoo resta qui, per ritrovare l'articolo.
        riferimento = f"Riferimento Odoo: {codice}" if codice else None
        spazio = 2000 - (len(riferimento) + 1 if riferimento else 0)
        if estesa and len(estesa) > spazio:
            estesa = estesa[:spazio]
            rap.verifica(r, "Descrizione estesa oltre 2000 caratteri: troncata")
        estesa = "\n".join(x for x in (estesa, riferimento) if x) or None
        barre = testo_di(r.get("barcode"))
        if barre and len(barre) > 30:
            rap.verifica(r, f"Codice a barre \"{barre}\" oltre 30 caratteri: tolto")
            barre = None

        # Costo 0 in Odoo vuol dire "mai compilato"; nell'app vuoto e 0 sono cose diverse.
        costo = arrotonda(costo, 4) if costo else None
        peso = arrotonda(peso, 3) if peso else None
        articoli.append([descrizione, tipo, nome_categoria, sigla, arrotonda(prezzo, 2), costo, iva, peso or None, barre,
                         "Sì" if gestito else "No", None, estesa])
        if quantita:
            if not gestito:
                rap.verifica(r, f"Giacenza {quantita} in Odoo: nell'app è {tipo}, non gestito a magazzino")
            elif quantita < 0:
                rap.verifica(r, f"Giacenza negativa in Odoo ({quantita}): contala")
            else:
                rap.verifica(r, f"Giacenza {quantita} in Odoo: registrala con il modello dell'app dopo l'importazione")
    return articoli, list(unita_nuove.values())


# --- Scrittura --------------------------------------------------------------------------------------------------------

def scrivi_foglio(foglio, colonne, righe):
    foglio.append(colonne)
    for c in foglio[1]:
        c.font = Font(bold=True)
    for i, riga in enumerate(righe, start=2):
        for j, v in enumerate(riga, start=1):
            if v is None:
                continue
            cella = foglio.cell(i, j)
            if isinstance(v, str):
                # Testo sempre come testo: niente formule da "=" e niente zeri iniziali persi.
                cella.value = re.sub(r"[\x00-\x08\x0b\x0c\x0e-\x1f]", "", v)
                cella.data_type = "s"
                cella.number_format = "@"
            else:
                cella.value = v
    foglio.freeze_panes = "A2"
    for j, nome in enumerate(colonne, start=1):
        massimo = max([len(str(nome))] + [len(str(r[j - 1])) for r in righe[:200] if r[j - 1] is not None])
        foglio.column_dimensions[openpyxl.utils.get_column_letter(j)].width = min(massimo + 2, 70)


def scrivi(cartella, nome, foglio, colonne, righe, rap):
    parti = [righe[i:i + RIGHE_MASSIME] for i in range(0, len(righe), RIGHE_MASSIME)]
    for n, parte in enumerate(parti, start=1):
        libro = openpyxl.Workbook()
        libro.active.title = foglio
        scrivi_foglio(libro.active, colonne, parte)
        file = f"{nome}-parte{n}.xlsx" if len(parti) > 1 else f"{nome}.xlsx"
        libro.save(cartella / file)
        rap.riepilogo.append((file, len(parte)))


def trova(cartella, nome):
    trovati = [p for p in sorted(cartella.iterdir()) if p.stem.lower() == nome and p.suffix.lower() in (".xlsx", ".csv")]
    if len(trovati) > 1:
        raise Interrotto(f"Ci sono più file \"{nome}\": lasciane uno solo.")
    return trovati[0] if trovati else None


def carica_mappa(percorso):
    dati = json.loads(percorso.read_text(encoding="utf-8")) if percorso.exists() else {}
    return {s: {norma(k): v for k, v in dati.get(s, {}).items()} for s in ("unita", "iva", "paesi", "prefissi")} | {
        "colonne": dati.get("colonne", {}), "categoria_predefinita": dati.get("categoria_predefinita")}


def richiedi(presenti, campi, file):
    mancanti = [c for c in campi if c not in presenti]
    if mancanti:
        raise Interrotto(f"{file}: mancano le colonne {', '.join(mancanti)}. Aggiungile all'export, oppure se ci sono con un "
                         "altro nome indicalo in mappa.json, sezione colonne (\"intestazione nel file\": \"campo\").")


def esegui(dati, mappa_file):
    if not dati.is_dir():
        raise Interrotto(f"Non trovo la cartella {dati}.")
    mappa = carica_mappa(mappa_file)
    rap = Rapporto()
    print("Letti:")

    gruppi = []
    for nome, ruolo in (("clienti", "clienti"), ("fornitori", "fornitori"), ("contatti", None)):
        if file := trova(dati, nome):
            righe, presenti = leggi(file, mappa["colonne"])
            richiedi(presenti, ["name"] if ruolo else ["name", "customer_rank", "supplier_rank"], file.name)
            for c in ("vat", "l10n_it_codice_fiscale", "l10n_it_pa_index", "is_company", "parent_id"):
                if c not in presenti:
                    print(f"    attenzione: manca la colonna {c}")
            gruppi.append((righe, presenti, ruolo))
    if len(gruppi) > 1 and gruppi[-1][2] is None:
        raise Interrotto("Usa clienti e fornitori oppure contatti, non entrambi.")
    file_prodotti = trova(dati, "prodotti")
    if not gruppi and not file_prodotti:
        raise Interrotto(f"In {dati} non ci sono file clienti, fornitori, contatti o prodotti (.xlsx o .csv).")

    soggetti = converti_soggetti(gruppi, mappa, rap)
    articoli, unita = [], []
    if file_prodotti:
        righe, presenti = leggi(file_prodotti, mappa["colonne"])
        richiedi(presenti, ["name", "list_price", "uom_id"], file_prodotti.name)
        for c in ("taxes_id", "standard_price", "categ_id", "type", "qty_available"):
            if c not in presenti:
                print(f"    attenzione: manca la colonna {c}")
        articoli, unita = converti_articoli(righe, presenti, mappa, rap)
    # Prima di scrivere: con un prefisso mancante non deve restare un giro a metà.
    categorie = righe_categorie(articoli, mappa["prefissi"])

    pronti = dati / "pronti"
    pronti.mkdir(exist_ok=True)
    scrivi(pronti, "0-unita-misura", "Unità di misura", COLONNE_UNITA, unita, rap)
    scrivi(pronti, "1-clienti", "Clienti", COLONNE_SOGGETTI, soggetti["clienti"], rap)
    scrivi(pronti, "2-fornitori", "Fornitori", COLONNE_SOGGETTI, soggetti["fornitori"], rap)
    scrivi(pronti, "3-categorie", "Categorie", COLONNE_CATEGORIE, categorie, rap)
    scrivi(pronti, "4-articoli", "Articoli", COLONNE_ARTICOLI, articoli, rap)

    libro = openpyxl.Workbook()
    libro.active.title = "Riepilogo"
    righe = [*rap.riepilogo, ("Righe escluse", len(rap.esclusi)), ("Avvisi da verificare", len(rap.verifiche))]
    scrivi_foglio(libro.active, ["File", "Righe"], righe)
    intestazione = ["File Odoo", "Riga", "Nome", "Motivo"]
    scrivi_foglio(libro.create_sheet("Esclusi"), intestazione, rap.esclusi)
    scrivi_foglio(libro.create_sheet("Da verificare"), intestazione, rap.verifiche)
    libro.save(pronti / "da-controllare.xlsx")

    # File di un giro precedente che questo giro non ha riscritto: caricarli sarebbe un errore.
    scritti = {f for f, _ in rap.riepilogo} | {"da-controllare.xlsx"}
    vecchi = [p.name for p in pronti.glob("*.xlsx") if p.name not in scritti]
    print("\nScritti in", pronti)
    for etichetta, n in righe:
        print(f"  {etichetta}: {n}")
    if vecchi:
        print("  ATTENZIONE, file di un giro precedente da eliminare:", ", ".join(vecchi))


def main():
    p = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    p.add_argument("--dati", type=Path, default=QUI / "dati", help="cartella con gli export (predefinita: dati)")
    p.add_argument("--mappa", type=Path, default=QUI / "mappa.json")
    a = p.parse_args()
    try:
        esegui(a.dati, a.mappa)
    except (Interrotto, json.JSONDecodeError, PermissionError) as e:
        print(f"Errore: {e}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
