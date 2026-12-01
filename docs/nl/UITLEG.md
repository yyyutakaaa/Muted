# Muted: wat doet de app?

Dit is de Nederlandse samenvatting. De app zelf en de volledige gids in [FEATURES.md](../FEATURES.md) zijn in het Engels. Namen van knoppen en pagina's staan hier dus ook in het Engels.

Muted is een Windows-app die je microfoon opschoont voor Discord, Teams, Zoom of een game het geluid hoort. Alles gebeurt op je eigen pc. Je hebt geen account nodig en er gaat niets naar de cloud.

## Hoe het werkt

Een gewone app mag in Windows geen nieuwe microfoon aanmaken. Muted gebruikt daarom een virtuele audiokabel, bijvoorbeeld het gratis VB-CABLE.

```text
je echte microfoon
  → Muted (ruis weg, galm weg, volume, gate, limiter)
  → virtuele kabel (afspeelkant)
  → virtuele kabel (opnamekant) = "microfoon" in Discord, Teams of je game
```

In je call-app kies je dus de opnamekant van de kabel als microfoon, meestal `CABLE Output`. Hoe je de kabel installeert staat in [VIRTUELE-KABEL.md](VIRTUELE-KABEL.md).

Muted start nooit naar gewone speakers of een headset. Zo komt je eigen geluid niet per ongeluk terug in je microfoon. Herkent Muted je kabel niet aan de naam, zet dan This is my virtual cable aan bij Devices in Settings.

## De drie pagina's

Op Home staan de aan-knop, je microfoon, de schakelaar voor Studio Voice en een snelle stemtest. Meer heeft bijna niemand nodig.

Advanced gaat over hoe je klinkt. Daar vind je Sound, Your voice, Processing, Voice test, Profiles, What you hear en Shortcuts. Zolang je daar zelf niets aanpast, verandert er niets aan je geluid.

Settings gaat over de app zelf, met Devices, Startup, Indicators, Appearance, Updates, Help en About.

## Geluid opschonen

De gewone ruisonderdrukking werkt met RNNoise, een open model van Xiph. Het filtert ventilator, sis en toetsenbord weg. Harde klikken terwijl je praat komen er soms nog deels door, dat is een grens van het model.

Studio Voice gaat verder en haalt ook de galm van je kamer weg. Je kiest tussen Classic, Balanced en Maximum. Classic is het lichtst en Maximum houdt het meeste detail over. Heeft je pc het te druk in een game, dan stapt Maximum vanzelf terug naar Balanced.

Daarnaast is er een voice gate die je zachter zet als je niet praat, en een high-pass filter tegen gerommel van je bureau.

## Volume

Je stelt het microfoonniveau en de voice level zelf in. Automatic level houdt je stem op een gelijk volume en de limiter vangt pieken op, zodat het geluid niet clipt.

Shout guard grijpt in als je te luid wordt. De ander hoort dan even niets, of hoort je 20 dB zachter als je dat kiest. Muted kijkt 20 ms vooruit, dus ook het begin van een schreeuw wordt opgevangen.

## Je stem afstellen

Tune to my voice is een korte meting. Je blijft eerst even stil, leest dan een zin voor en zegt daarna één keer iets luid. Whisper luistert op je eigen pc mee en gaat verder zodra je klaar bent. De zin die je voorleest is in het Engels. Daarna zet Muted zelf de gate, de high-pass, de schreeuwgrens en de warme stem goed. Je hoort het resultaat meteen en kiest Keep of Undo.

De meting leert ook hoe je stem klinkt. Zet je Only my voice aan, dan houdt Muted andere stemmen tegen zolang jij niet praat, zoals de tv of iemand achter je. Praat je tegelijk met iemand anders, dan komt een deel van die stem nog mee. Met Forget my voice wis je wat Muted geleerd heeft.

Keep tuning while I talk staat uit tot je het zelf aanzet. Het stelt het microfoonniveau en de gate langzaam bij terwijl je praat, in kleine stappen.

Warm radio voice geeft je een volle stem die dichtbij klinkt. Je regelt dat met vijf schuifregelaars.

## Praten zonder headset

Met Echo cancellation luistert Muted mee met wat je speakers afspelen en haalt dat uit je microfoon. De ander hoort zichzelf dan niet terug.

## Bediening

Je kan sneltoetsen instellen voor push to talk, push to mute, mute en starten of stoppen. Ze werken ook in games op volledig scherm en nemen geen toetsaanslag weg.

Het tray-icoon toont de status en heeft snelle knoppen. Daar staat ook Quit. Er is een compact venster dat altijd bovenop blijft en een indicator die je in je game ziet.

Voor Stream Deck, OBS en scripts start je `Muted.exe` met een opdracht, bijvoorbeeld `Muted.exe --toggle-mute`.

## Profielen

Er zijn vijf presets: Natural, Gaming, Podcast, Meeting en Warm Radio. Je kan ook eigen profielen opslaan, importeren en exporteren. Een profiel kan vanzelf actief worden zolang een bepaald programma draait.

## Testen en controleren

Bij Voice test neem je een paar seconden op en hoor je wat anderen horen. Je kan een WAV bewaren met hetzelfde stukje zonder en met Muted.

Check setup staat bij Help in Settings. Het kijkt de kabel, de samplefrequentie, het microfoonsignaal en de stabiliteit na. Met Report a problem open je een bugmelding die al ingevuld is.

Clean what you hear gebruikt dezelfde ruisonderdrukking op het geluid van anderen. Daarvoor heb je een tweede virtuele kabel nodig.

## Als er iets misloopt

Valt je microfoon weg, dan blijft Muted opnieuw verbinden. Je krijgt een melding vanuit de tray als hij wegvalt en als hij terug is.

Muted bewaart een reservekopie van je instellingen. Raakt het instellingenbestand beschadigd, dan gaat Muted terug naar die kopie.

Muted zoekt naar updates bij het starten en daarna om de zes uur. Het downloadt pas iets als jij dat goedkeurt.

## Wat je nodig hebt

Je hebt Windows 10 of 11 nodig in de x64-versie, en een virtuele audiokabel zoals het gratis VB-CABLE. Al de rest zit in de installer en in de zip. De download is ongeveer 170 MB, want de AI-modellen zitten erin.

De installer is nog niet digitaal ondertekend. Windows toont daarom een blauw venster met "Windows protected your PC". Kies More info en dan Run anyway. In de [README](../../README.md#windows-protected-your-pc) staat hoe je eerst nakijkt dat het bestand echt van deze repository komt.

## Snel starten

1. Installeer de virtuele kabel en herstart Windows als dat gevraagd wordt.
2. Start Muted en kies je echte microfoon bij Microphone.
3. Kies bij Cable output de afspeelkant van de kabel, `CABLE Input`.
4. Druk op de aan-knop.
5. Kies in Discord, Teams, Zoom of je game de opnamekant `CABLE Output` als microfoon.
6. Zet de ruisonderdrukking van de call-app uit, in Discord is dat Krisp. Anders wordt je stem twee keer gefilterd.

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

Muted is open source onder de MIT-licentie. Je mag het overal gebruiken, ook voor je werk of op een stream waar je geld mee verdient.

## Meer lezen

- [README.md](../../README.md) over installeren, in het Engels
- [FEATURES.md](../FEATURES.md) met alles wat Muted doet en waar het staat, in het Engels
- [ARCHITECTURE.md](../ARCHITECTURE.md) over de technische opbouw, in het Engels
- [VIRTUELE-KABEL.md](VIRTUELE-KABEL.md) over de kabel instellen en problemen oplossen
