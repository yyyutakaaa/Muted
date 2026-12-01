# Virtuele audiokabel instellen

Dit is de Nederlandse versie. Bij twijfel geldt de Engelse [VIRTUAL-CABLE.md](../VIRTUAL-CABLE.md).

Een gewone Windows-app kan geen nieuwe microfoon aanmaken. Muted stuurt je opgeschoonde stem daarom naar de afspeelkant van een virtuele kabel die je zelf installeert. Je call-app gebruikt de opnamekant van die kabel als microfoon.

## VB-CABLE

1. Download het pakket van de officiële [VB-CABLE-pagina](https://vb-audio.com/Cable/).
2. Pak het hele archief uit en start de x64-setup als administrator.
3. Herstart Windows als de installer dat vraagt.
4. Kies in Muted je echte microfoon bij Microphone.
5. Kies `CABLE Input` of `CABLE In 16ch` bij Cable output.
6. Start Muted met de aan-knop.
7. Kies in Discord, Teams, Zoom of je game `CABLE Output` of `CABLE Out 16ch` als microfoon. De uitgang van je call-app blijft op je headset of speakers staan.

## 48 kHz

Muted werkt op 48 kHz. Zet daarom beide kanten van de kabel in Windows op 48.000 Hz. Staat een apparaat op een andere frequentie, dan zegt de setup-check in Muted dat.

## Tips

Zet eerst de ruisonderdrukking van je call-app uit. Twee filters na elkaar kunnen je stem laten pompen of vervormen.

Hoort de andere kant zichzelf terug via je speakers, zet dan Echo cancellation aan en kies de uitgang waarop je echt luistert.

## Problemen oplossen

Kijk in de Windows-instellingen bij Privacy en beveiliging na of desktop-apps de microfoon mogen gebruiken.

Heb je de kabel geïnstalleerd terwijl je call-app al open stond, start die app dan opnieuw.

Muted start alleen naar een virtuele kabel. Dat voorkomt feedback als een opgeslagen kabel ontbreekt en Windows terugvalt op je speakers. VB-CABLE, VoiceMeeter, Virtual Audio Cable en SteelSeries Sonar herkent Muted aan de naam. Heb je een andere kabel, kies die dan bij Cable output onder Devices in Settings en zet This is my virtual cable aan.

Valt je microfoon weg, dan blijft Muted opnieuw verbinden. Je krijgt een melding vanuit de tray als hij wegvalt en als hij terug is.

Je instellingen staan in `%LOCALAPPDATA%\Muted\settings.json` en het logbestand in `%LOCALAPPDATA%\Muted\Muted.log`. Met Reset everything bij Help in Settings begin je opnieuw.

Kom je er niet uit, gebruik dan Report a problem in de setup-check. Die vind je bij Help in Settings.

De kabeldriver zit niet bij Muted en valt onder de licentie van de maker ervan.
