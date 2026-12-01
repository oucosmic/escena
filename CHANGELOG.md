# Canvis

Numeració: MAJOR.MENOR.CORRECCIÓ. Mentre el primer número sigui 0, Escena encara és en desenvolupament.
La versió del format dels fitxers `.show` va a part (ara és la 5) i només canvia quan canvia com es desen els espectacles.

## 0.10.0 — 2026-12-02

Novetats:

- **Passades d'assaig:** botons Passada, Pausa / Continua i Acaba a la barra de dalt (també en mode funció). El temps acumulat (sense les pauses) es veu a la barra, al panell del mode funció i a la vista de regidor. Cada passada es desa a `Assajos\` al costat del `.show` (CSV amb tot el que ha passat i un resum `.md` amb la durada i les notes).
- **Notes d'assaig:** la tecla N apunta una nota lligada a l'última cue disparada i al temps de la passada. El registre té una pestanya Notes per marcar-les com a fetes o passar-les a les notes de la cue.
- El registre d'assaig també apunta el temps de passada, les aturades (Esc), les pauses (P) i el pànic.
- **Saltar dins d'una cue que sona:** un clic (o arrossegar) a la barra de progrés de «En curs» o del mode funció porta el vídeo, l'àudio, la imatge o el text a aquell moment, sense tornar-lo a començar. En passar-hi el ratolí, una etiqueta mostra el temps d'aquell punt.
- La barra de dalt ocupa menys: sense passada només hi ha la icona del cronòmetre; amb passada, el temps i tres icones (pausa, nota, acaba).
- **Editar a la llista:** doble clic a #, Nom, Pre, Post o Notes per editar-los al lloc; a Després, un desplegable; a Tecla, «Prem una tecla…».
- **Iguala el volum de tot l'espectacle** (Eines o «Tot l'espectacle…»): totes les cues d'àudio i vídeo o les que es marquin, al nivell que es triï (-23, -20, -16, -14 dB o el que s'escrigui).
- **Moure cues amb Ctrl+↑↓** entra als grups oberts i en surt pels extrems (els plegats se salten sencers).

## 0.9.0 — 2026-11-18

Novetats:

- **Control remot des del mòbil:** «Eines → Control remot des del mòbil…» obre un servidor web a la xarxa local amb codi QR i PIN. Des del navegador del mòbil o la tauleta es fa GO, Pausa, Atura-ho tot i Pànic (aquests dos mantenint-los premuts), es tria la cue en espera, es canvia el volum general i es veu el que sona, la cue en espera amb les seves notes i la llista de cues. No cal instal·lar res.
- **Guió tècnic (CSV o .md):** «Eines → Importa guió tècnic…» munta o actualitza l'espectacle a partir d'una llista de cues (escena, número, tipus, nom, entrada, fitxer, destí, volum, foses, temps, bucle, què passa després i notes). Pot ser un full de càlcul o un `.md` de l'Obsidian, amb un títol per escena i una taula de cues a sota. «Exporta guió tècnic…» fa el camí invers. També des de la línia d'ordres: `Escena.exe --importa-guio`, `--exporta-guio` i `--converteix-guio` (.md ↔ .csv).
- **Cue Nota:** no fa res i passa sola a la següent; serveix per marcar parts de l'espectacle.
- **Iguala el volum** de diverses cues d'àudio i vídeo seleccionades (nivell mitjà en dB, sense saturar).
- En canviar el nom d'una cue, les foses i Atura/Pausa que hi apunten actualitzen el nom.

Correccions:

- El GO entra als grups «Entra» que hi ha dins d'altres grups.

## 0.8.0 — 2026-11-13

Novetats:

- **Mode funció** (F9 o el cadenat de la barra): bloqueja l'edició i mostra en gran la cue en espera amb les notes, la de després i les cues en marxa amb el compte enrere.
- **Inspector a sota de la llista, amb pestanyes:** «General» i les de cada tipus de cue («Fitxer i temps», «Nivells i foses», «Sortides»…). La forma d'ona ocupa tot l'ample. Ctrl+Tab canvia de pestanya; l'alçada es pot arrossegar i es recorda. En mode funció l'inspector s'amaga i la llista guanya alçada.
- **Icona i color de cada tipus de cue** a la llista, a la botonera i a l'inspector.
- **Desfer i refer** (Ctrl+Z, Ctrl+Y o Ctrl+Maj+Z): afegir, esborrar, moure, agrupar, enganxar i canviar propietats, fins a 100 passos. No atura el que sona.
- **Barra d'eines amb icones:** en passar-hi el punter surt el nom, què fa i la drecera. Els botons amb un + verd afegeixen una cue.
- **Moure diverses cues alhora** amb Ctrl+↑↓ o arrossegant-les.
- Pausar, reprendre i tallar fan una rampa de 12 ms per no fer «clic».
- Avís en tancar amb cues en marxa i en obrir un espectacle fet amb un Escena més nou.
- Amb tot en pausa, una cue disparada amb tecla directa o botonera sona i el botó torna a dir «Pausa».

Correccions:

- Tornar a disparar un grup aleatori ja no talla la fill que sona.
- «Encadena amb l'anterior» del registre d'assaig té en compte els grups.
- Cada finestra d'Escena té la seva recuperació: tancar-ne una no esborra la de l'altra.
- Una tecla mantinguda (Esc, Maj+Esc, Espai, Supr, tecles directes) compta un sol cop.
- Un fitxer que falla mentre sona acaba només aquella cue; si una sortida d'àudio cau, es torna a obrir sola.
- Si el projector es desendolla, la finestra de vídeo no es queda tapant Escena, i hi torna quan es torna a endollar.
- Canviar les sortides demana confirmació si hi ha cues en marxa, i no toca res si no ha canviat res.
- Empaquetar no deixa l'espectacle a mitges si falla una còpia.
- Maj+↑↓ ja no selecciona cues amagades dins d'un grup plegat.
- La forma d'ona es torna a calcular si el fitxer se substitueix pel mateix nom.

## 0.7.0 — 2026-11-11

- **Zoom a la forma d'ona:** roda del ratolí al voltant del punter, Maj+roda o botó del mig per desplaçar-se, i els botons 🔍+ 🔍− «Tot», «▏Inici» i «Final▕» per afinar l'inici i el final fins al mil·lisegon (els camps d'inici i final ara tenen tres decimals).
- **Ordinador despert:** mentre Escena és obert, Windows no adorm l'ordinador ni apaga la pantalla, perquè el projector no perdi el senyal mentre s'espera el primer GO. Es pot desactivar a ⚙ Ajustos.
- **Atura/Pausa nova:** si en crear-la hi ha una cue seleccionada, actua sobre aquella (si és una fosa, sobre la cue de la fosa); sense cap cue seleccionada, sobre totes.
- Espectacle d'exemple actualitzat al format actual (amb un grup).

## 0.6.0 — 2026-11-10

- **Exporta al QLab (Mac):** crea una carpeta amb els fitxers, un AppleScript que fa les cues al QLab 5 i un informe del que cal acabar a mà.
- **So del vídeo per:** cada cue de vídeo tria per quina sortida d'àudio surt el so (predeterminat de Windows o una sortida d'Escena, amb volum general, foses, pausa i ducking, sincronitzat amb la imatge).
- **Copiar, retallar, enganxar i duplicar** diverses cues (Ctrl+C/X/V/D i menú del botó dret), també entre espectacles. Supr esborra totes les seleccionades.
- **Editar diverses cues alhora:** amb diverses cues seleccionades, el panell mostra les propietats comunes i els canvis s'apliquen a totes. Botó «Numera».
- Al final de la llista, clicar una cue amb el ratolí la posa en espera.
- La versió surt al títol de la finestra. Instruccions en HTML al costat del programa.

## 0.5.0

- Matriu de sortides i enviaments, sortides multicanal, ducking.
- Grups com al QLab (contenen les seves cues) amb cinc modes: línia de temps, llista, entra, primera i aleatòria.
- Començar des d'un temps, tecles directes, cues de micròfon i de text (sobretítols).
- Comprovació abans de la funció, empaquetar l'espectacle, registre d'assaig, vista de regidor.
- Traduccions (català i anglès), diverses pantalles i correcció del projector.

## 0.4.0

- Cursor d'espera separat de la selecció, protecció de doble GO, números lliures i notes, pànic de dos nivells.
- Fosa de volum i panorama, bucles dins del fitxer amb «Surt del bucle», escoltar sense tocar l'espectacle.
- Còpia automàtica i recuperació després d'un tancament inesperat.

## 0.1.0

- Primera versió: cues d'àudio, vídeo, imatge, fosa, atura i espera, sortides d'àudio, llista i botonera.
