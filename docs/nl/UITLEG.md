# Muted: wat doet de app?

> Nederlandse samenvatting. De app zelf en de volledige gids
> ([FEATURES.md](../FEATURES.md)) zijn in het Engels; namen van knoppen en
> pagina's staan hier daarom in het Engels.

Muted is een Windows-app die je microfoon opschoont voordat Discord, Teams, Zoom
of een game het geluid hoort. Alles gebeurt op je eigen pc: geen account, geen
cloud en geen telemetrie.

## In één zin

Muted haalt achtergrondgeluid (ventilator, ruis, toetsenbord) en galm uit je
stem en stuurt de schone stem door naar je call-app.

## Hoe het werkt

Windows laat een gewone app geen nieuwe microfoon aanmaken. Daarom gebruikt
Muted een **virtuele audiokabel**, bijvoorbeeld het gratis VB-CABLE:

```text
je echte microfoon
  → Muted (ruis weg, galm weg, volume, gate, limiter)
  → virtuele kabel (afspeelkant)
  → virtuele kabel (opnamekant) = "microfoon" in Discord, Teams of je game
```

In je call-app kies je dus niet je echte microfoon, maar de opnamekant van de
kabel (meestal `CABLE Output`). Zie [VIRTUELE-KABEL.md](VIRTUELE-KABEL.md) voor
de installatie.

Muted weigert te starten naar gewone speakers of een headset. Zo komt je eigen
geluid nooit per ongeluk terug in je microfoon. Herkent Muted je kabel niet aan
de naam, zet dan **This is my virtual cable** aan onder Settings → Devices.

## De drie pagina's

- **Home**: de aan-knop, je microfoon, de schakelaar voor Studio Voice en een
  snelle stemtest. Meer heeft bijna niemand nodig.
- **Advanced**: alles over hoe je klinkt. Sound, Your voice, Processing, Voice
  test, Profiles, What you hear en Shortcuts.
- **Settings**: alles over de app zelf. Devices, Startup, Indicators,
  Appearance, Updates, Help en About.

Niets op Advanced verandert je geluid zolang je het zelf niet aanpast.

## Wat de app voor je doet

### Geluid opschonen
- **Ruisonderdrukking** met RNNoise, een bekend, open model van Xiph. Het
  filtert ventilator, sis en toetsenbordgeklik. Harde klikken tijdens het
  praten kunnen er deels nog doorheen komen; dat is een grens van het model.
- **Studio Voice**: AI-ruisverwijdering die ook galm van de kamer weghaalt. Drie
  modellen: Classic (lichtst), Balanced en Maximum (zwaarst, meeste detail).
  Wordt je pc te druk, bijvoorbeeld in een game, dan stapt Maximum vanzelf
  terug naar Balanced.
- **Voice gate**: zachter als je niet praat, met een instelbare hold-tijd.
- **High-pass filter** tegen gerommel van je bureau.

### Volume onder controle
- **Microfoonniveau en voice level**.
- **Automatic level**: houdt je stem rustig op een gelijk volume.
- **Limiter**: vangt pieken af in plaats van te laten clippen.
- **Shout guard**: word je te luid, dan hoort de ander niets meer, of je komt
  20 dB zachter door als je dat kiest. Muted kijkt 20 ms vooruit, dus ook het
  begin van een schreeuw wordt opgevangen.

### Stem afstellen
- **Tune to my voice**: een korte begeleide meting. Eerst even stil zijn, dan
  een zin voorlezen, dan één keer iets hard zeggen. Muted luistert met Whisper
  op je eigen pc mee en gaat verder zodra je klaar bent. De voorleeszin is in
  het Engels. Daarna zet Muted zelf de gate, de high-pass, de schreeuwgrens en
  de warme-stem-regelaars goed. Je hoort het meteen en kiest **Keep** of
  **Undo**.
- **Only my voice**: de meting leert ook hoe je stem klinkt. Zet je dit aan,
  dan houdt Muted andere stemmen tegen, zoals iemand achter je of de tv, zolang
  jij zelf niet praat. Praat je tegelijk met iemand anders, dan komt een deel
  van die stem nog mee. **Forget my voice** wist wat hij geleerd heeft.
- **Keep tuning while I talk**: staat uit tot je het aanzet. Stelt tijdens het
  praten langzaam het microfoonniveau en de gate bij, in kleine stappen en nooit
  ver van je startpunt.
- **Warm radio voice**: een volle, dichtbij klinkende stem, met vijf
  schuifregelaars.

### Zonder headset praten
- **Echo cancellation**: Muted luistert mee met wat je speakers afspelen en
  haalt dat uit je microfoon. De ander hoort zichzelf dan niet terug.

### Bediening
- **Sneltoetsen** voor push to talk, push to mute, mute en start/stop. Ze werken
  ook in games op volledig scherm en nemen geen toetsaanslag weg.
- **Tray-icoon** met status en snelle knoppen. Daar staat ook **Quit**.
- **Compact venster** dat altijd bovenop blijft, en een **in-game indicator**.
- **Opdrachten** voor Stream Deck, OBS en scripts, zoals
  `Muted.exe --toggle-mute`.
- **Lichte en donkere modus**.

### Profielen
- Presets: **Natural, Gaming, Podcast, Meeting, Warm Radio**.
- Eigen profielen opslaan, wisselen vanuit de app of de tray, importeren en
  exporteren, en automatisch laten wisselen zolang een bepaald programma draait.

### Controleren en testen
- **Voice test**: neem een paar seconden op en hoor wat anderen horen. Je kunt
  een WAV bewaren met hetzelfde stukje zonder en met Muted.
- **Check setup** (Settings → Help): controleert de kabel, de samplefrequentie,
  het microfoonsignaal en de stabiliteit. Met **Report a problem** open je een
  ingevulde bugmelding.
- **Clean what you hear**: dezelfde ruisonderdrukking op het geluid van
  anderen. Daarvoor is een tweede virtuele kabel nodig.

### Betrouwbaarheid
- Valt je microfoon weg, dan blijft Muted proberen opnieuw te verbinden en
  krijg je een melding vanuit de tray, ook als hij terug is.
- Kan de standaardmicrofoon van Windows volgen.
- Bewaart een reservekopie van je instellingen en valt daarop terug als het
  instellingenbestand beschadigd raakt.
- Controleert op updates bij het starten en daarna om de zes uur, en vraagt
  altijd eerst toestemming voor het iets downloadt.

## Wat je nodig hebt

- Windows 10 of 11 (x64)
- Een virtuele audiokabel, zoals het gratis VB-CABLE

De installer en de zip bevatten al het andere. De download is ongeveer 170 MB,
omdat de AI-modellen erin zitten.

De installer is nog niet digitaal ondertekend. Windows toont daarom een blauw
venster "Windows protected your PC". Kies **More info** en dan **Run anyway**.
In de [README](../../README.md#windows-protected-your-pc) staat hoe je eerst
controleert dat het bestand echt van deze repository komt.

## Snel starten

1. Installeer de virtuele kabel en herstart Windows als dat gevraagd wordt.
2. Start Muted en kies je echte microfoon bij **Microphone**.
3. Kies bij **Cable output** de afspeelkant van de kabel (`CABLE Input`).
4. Druk op de aan-knop.
5. Kies in Discord, Teams, Zoom of je game de opnamekant (`CABLE Output`) als
   microfoon.
6. Zet de ruisonderdrukking van de call-app uit (Krisp in Discord), zodat je
   stem niet twee keer gefilterd wordt.

De eerste keer loopt Muted deze stappen zelf met je door.

## Waar staan je gegevens?

| Wat | Waar |
|---|---|
| Instellingen | `%LOCALAPPDATA%\Muted\settings.json` |
| Reservekopie | `%LOCALAPPDATA%\Muted\settings.backup.json` |
| Logbestand | `%LOCALAPPDATA%\Muted\Muted.log` |
| Stemprofiel voor Only my voice | 512 getallen in `settings.json`, geen audio |
| Opnames | alleen in het geheugen, tenzij je zelf een WAV opslaat |

## Licentie

Muted is open source onder de MIT-licentie. Je mag het overal gebruiken, ook
voor je werk of op een stream waar je geld mee verdient.

## Meer lezen

- [README.md](../../README.md): installeren en overzicht (Engels)
- [FEATURES.md](../FEATURES.md): alles wat Muted doet en waar het staat (Engels)
- [ARCHITECTURE.md](../ARCHITECTURE.md): technische opbouw van de audioketen (Engels)
- [VIRTUELE-KABEL.md](VIRTUELE-KABEL.md): kabel instellen en problemen oplossen
