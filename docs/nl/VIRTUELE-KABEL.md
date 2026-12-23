# Virtuele audiokabel instellen

Dit is de Nederlandse versie. Bij twijfel geldt de Engelse [VIRTUAL-CABLE.md](../VIRTUAL-CABLE.md).

Een gewone Windows-app kan geen nieuwe microfoon aanmaken. Muted stuurt je opgeschoonde stem daarom naar de afspeelkant van een virtuele kabel die je zelf installeert. Je call-app gebruikt de opnamekant van die kabel als microfoon.

## VB-CABLE

De snelle manier: open in Muted Settings, Connect your call app en kies Get VB-CABLE. Muted opent de site, ziet wanneer de ZIP in je map Downloads staat, kijkt na wie de setup ondertekend heeft en start ze.

Zelf doen:

1. Download het pakket van de officiële [VB-CABLE-pagina](https://vb-audio.com/Cable/).
2. Pak het hele archief uit en start de x64-setup als administrator.
3. Herstart Windows als de installer dat vraagt of als je de kabel niet ziet.

Daarna:

1. Kies in Muted je echte microfoon. Muted vindt `CABLE Input` zelf. Je kan dat aanpassen bij Settings, Devices.
2. Druk op Start.
3. Kies in Discord, Teams, Zoom of je game `CABLE Output` of `CABLE Out 16ch` als microfoon. De uitgang van je call-app blijft op je headset of speakers staan.

## 48 kHz

Muted werkt op 48 kHz. Zet daarom beide kanten van de kabel in Windows op 48.000 Hz. Staat een apparaat op een andere frequentie, dan zegt de controle bij Help and checks dat.

## Tips

Zet eerst de ruisonderdrukking van je call-app uit. Twee filters na elkaar kunnen je stem laten pompen of vervormen.

Hoort de andere kant zichzelf terug via je speakers, zet dan bij Adjust sound Take my speakers out of my microphone aan en kies je speakers.

## Problemen oplossen

Kijk in de Windows-instellingen bij Privacy en beveiliging na of desktop-apps de microfoon mogen gebruiken.

Heb je de kabel geïnstalleerd terwijl je call-app al open stond, start die app dan opnieuw.

Muted start alleen naar een virtuele kabel. Dat voorkomt feedback als een opgeslagen kabel ontbreekt en Windows terugvalt op je speakers. VB-CABLE, VoiceMeeter, Virtual Audio Cable en SteelSeries Sonar herkent Muted aan de naam. Heb je een andere kabel, kies die dan bij Virtual cable onder Devices in Settings en zet This is my virtual cable aan.

Valt je microfoon weg, dan blijft Muted opnieuw verbinden. Je krijgt een melding vanuit de tray als hij wegvalt en als hij terug is.

Je instellingen staan in `%LOCALAPPDATA%\Muted\settings.json` en het logbestand in `%LOCALAPPDATA%\Muted\Muted.log`. Met Start over bij Help and checks in Settings begin je opnieuw.

Kom je er niet uit, gebruik dan Report a problem. Dat staat bij Help and checks in Settings.

De kabeldriver zit niet bij Muted en valt onder de licentie van de maker ervan.
