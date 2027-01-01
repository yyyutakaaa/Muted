# Muted: wat doet de app?

Dit is de Nederlandse samenvatting. De app zelf en de volledige gids in [FEATURES.md](../FEATURES.md) zijn in het Engels. Namen van knoppen en pagina's staan hier dus ook in het Engels.

Muted is een Windows-app die je microfoon opschoont voor Discord, Teams, Zoom of een game het geluid hoort. Alles gebeurt op je eigen pc. Je hebt geen account nodig en er gaat niets naar de cloud.

## Hoe het werkt

Een gewone app mag in Windows geen nieuwe microfoon aanmaken. Muted gebruikt daarom een virtuele audiokabel, bijvoorbeeld het gratis VB-CABLE.

```text
je echte microfoon
  → Muted (echo weg, ruis weg, gelijk volume, limiter)
  → virtuele kabel (afspeelkant)
  → virtuele kabel (opnamekant) = "microfoon" in Discord, Teams of je game
```

In je call-app kies je dus de opnamekant van de kabel als microfoon, meestal `CABLE Output`. Muted helpt je om de kabel te installeren. Meer daarover staat in [VIRTUELE-KABEL.md](VIRTUELE-KABEL.md).

Muted start nooit naar gewone speakers of een headset. Zo komt je eigen geluid niet per ongeluk terug in je microfoon. Herkent Muted je kabel niet aan de naam, zet dan This is my virtual cable aan bij Devices in Settings.

## Waar staat wat?

Home toont wat Muted nu doet: of je stem buitengaat, welke app naar je luistert en de laatste vijf seconden geluid. Bovenaan zie je wat je microfoon hoort, eronder in het paars wat de anderen krijgen. Je kiest er ook de stand en je microfoon.

Adjust sound gaat over hoe je klinkt: echo, ruis, volume, de stemtest en Tune to my voice. Onderaan staat Expert met alle losse instellingen. De meeste mensen hebben die niet nodig.

Settings gaat over de app zelf: je apparaten, je call-app, sneltoetsen, profielen, updates en hulp.

Met het pijltje bovenaan of met Esc ga je terug.

Na een update met een nieuwe rondleiding vraagt Muted of je die wilt zien. Je kan ze altijd overslaan. Met het vraagteken bovenaan start je ze opnieuw of krijg je uitleg over één pagina. Het vierkantje naast het kruisje opent het kleine venster.

## Game, Everyday en Meeting

- Game is de lichte stand. Je game houdt de processor.
- Everyday klinkt het best voor één stem. Ruis, toetsenbord en galm gaan weg. Hiermee begin je.
- Meeting doet hetzelfde als Everyday en haalt ook één andere persoon in de kamer weg. Dat is te zwaar naast een game.

Voor Meeting downloadt Muted één keer ongeveer 110 MB, en je leest een korte tekst voor zodat Muted weet hoe jij klinkt.

Meeting heeft grenzen. Het werkt voor één andere persoon, en het best als die een andere stem heeft dan jij. Twee stemmen die op elkaar lijken of een tv met muziek komen er nog deels door. In een kamer met veel galm kan je eigen stem even zachter worden. Neem dus eerst een test op voor een belangrijke call.

Heeft je pc het te druk, dan schakelt Muted vanzelf even naar iets lichters. Op Home staat dat er dan bij.

Heb je een trage pc, zet dan onderaan bij Settings Minimal mode aan. Muted gebruikt dan de lichtste modellen en de cirkels staan stil. Ruis weghalen, muten, je sneltoetsen en de stemtest blijven werken. Meeting, Remove echo, profielen en de andere extra's staan uit. Muted start hiervoor opnieuw op, dus de anderen horen je een paar seconden niet. Zet je het weer uit, dan staat alles terug zoals je het had.

## Volume

Er is één doel voor je volume. Keep me equally loud zet je zachtjes luider of stiller terwijl je praat, zodat je altijd even luid klinkt. De balk op Home toont waar je zit.

Shout guard grijpt in als je te luid wordt. De ander hoort dan even niets, of hoort je 20 dB zachter als je dat kiest.

## Je stem afstellen

Tune to my voice is een korte meting. De eerste keer downloadt Muted ongeveer 95 MB aan spraakmodellen. Je blijft even stil, leest dan een zin voor en zegt daarna één keer iets luid. De zin is in het Engels. Alles gebeurt op je eigen pc. Je hoort het resultaat meteen en kiest Keep of Undo.

Zet je Only my voice aan, dan wordt je microfoon stiller als iemand anders praat en jij niet. Met Forget my voice wis je alles wat Muted over je stem bewaart.

## Praten zonder headset

Zet bij Adjust sound de schakelaar Remove echo aan en kies je speakers. De ander hoort zichzelf dan niet terug.

## Bediening

Je kan sneltoetsen instellen voor push to talk, push to mute, mute en starten of stoppen. Ze werken ook in games op volledig scherm en nemen geen toetsaanslag weg.

Het tray-icoon toont de status. In het menu kan je starten, stoppen, muten en van stand of profiel wisselen. Daar staat ook Quit. Er is een klein venster dat altijd bovenop blijft en een indicator die je in je game ziet.

Voor Stream Deck, OBS en scripts start je `Muted.exe` met een opdracht, bijvoorbeeld `Muted.exe --toggle-mute`.

## Profielen

Een profiel is je apparaten en je geluid onder één naam. Je kan profielen opslaan, importeren en exporteren. Een profiel kan vanzelf actief worden zolang een bepaald programma draait. Wisselen onderbreekt je geluid niet.

## Testen en controleren

Met Record a test op Home neem je jezelf op en hoor je wat anderen horen. Je kan een WAV bewaren met hetzelfde stukje zonder en met Muted.

Help and checks bij Settings kijkt de kabel, de samplefrequentie, je microfoon en de snelheid na. Met Report a problem open je een bugmelding die al ingevuld is.

Clean what you hear maakt ook het geluid van anderen schoon. Daarvoor heb je een tweede virtuele kabel nodig.

## Als er iets misloopt

Valt je microfoon weg, dan blijft Muted opnieuw verbinden. Je krijgt een melding vanuit de tray als hij wegvalt en als hij terug is.

Muted bewaart een reservekopie van je instellingen. Raakt het instellingenbestand beschadigd, dan gaat Muted terug naar die kopie.

Muted zoekt naar updates bij het starten en daarna om de zes uur. Het downloadt pas iets als jij dat goedkeurt.

## Wat je nodig hebt

Je hebt Windows 10 of 11 nodig in de x64-versie, en een virtuele audiokabel zoals het gratis VB-CABLE. De modellen voor Game en Everyday zitten in de installer. De modellen voor Meeting en Tune to my voice haalt Muted pas op als jij daarop klikt.

De installer is nog niet digitaal ondertekend. Windows toont daarom een blauw venster met "Windows protected your PC". Kies More info en dan Run anyway. In de [README](../../README.md#windows-protected-your-pc) staat hoe je eerst nakijkt dat het bestand echt van deze repository komt.

## Snel starten

1. Open Settings, Connect your call app. Muted opent de site van VB-CABLE, ziet wanneer de download klaar is en start de installatie.
2. Kies je echte microfoon op Home.
3. Druk op Start.
4. Kies in Discord, Teams, Zoom of je game `CABLE Output` als microfoon. Op Home zie je dan dat die app luistert.
5. Zet de ruisonderdrukking van de call-app uit, in Discord is dat Krisp. Anders wordt je stem twee keer gefilterd.

## Waar staan je gegevens?

| Wat | Waar |
|---|---|
| Instellingen | `%LOCALAPPDATA%\Muted\settings.json` |
| Reservekopie | `%LOCALAPPDATA%\Muted\settings.backup.json` |
| Logbestand | `%LOCALAPPDATA%\Muted\Muted.log` |
| Stemprofiel | 512 getallen in `settings.json` |
| Stemopname voor Meeting | een paar seconden in `voice-sample.wav`, enkel als je Meeting instelt |
| Opnames | alleen in het geheugen, tenzij je zelf een WAV opslaat |

## Licentie

Muted is open source onder de MIT-licentie. Je mag het overal gebruiken, ook voor je werk of op een stream waar je geld mee verdient.

## Meer lezen

- [README.md](../../README.md) over installeren, in het Engels
- [FEATURES.md](../FEATURES.md) met alles wat Muted doet en waar het staat, in het Engels
- [ARCHITECTURE.md](../ARCHITECTURE.md) over de technische opbouw, in het Engels
- [VIRTUELE-KABEL.md](VIRTUELE-KABEL.md) over de kabel instellen en problemen oplossen
