# Test fixtures

- `speech-48k-mono.wav`: a short clean speech sample for the model tests.
- `dnsmos-sig_bak_ovr.onnx`: DNSMOS P.835 by Microsoft, from
  https://github.com/microsoft/DNS-Challenge/tree/master/DNSMOS/DNSMOS, licensed
  CC-BY-4.0. Used only by the experiments in the tests; it is not shipped with
  Muted. Reddy, Gopal and Cutler, "DNSMOS P.835: A non-intrusive perceptual objective
  speech quality metric to evaluate noise suppressors", ICASSP 2022.

## quality/

The recordings of the sound test (`SoundTests.cs`), all 48 kHz mono, cut and brought to one
level by us. None of this is shipped with Muted.

- `speech-1.wav` to `speech-5.wav`: from the CSTR VCTK Corpus 0.92 (Yamagishi, Veaux and
  MacDonald, University of Edinburgh), licensed CC-BY-4.0, by way of the demo page of
  https://github.com/yxlu-0102/AP-BWE.
- `speech-6.wav`: from Hi-Fi TTS (Bakhturina, Lavrukhin, Ginsburg and Zhang, NVIDIA),
  licensed CC-BY-4.0, by way of the same page.
- `whisper-1.wav` and `whisper-2.wav`: made from `speech-2.wav` and `speech-5.wav` by
  replacing the voice with breath noise. Not real whispering, but the models react to it in
  the same way: the standard noise removal deletes half of it.
- `noise-*.wav`: from Freesound by way of ESC-50 (https://github.com/karolpiczak/ESC-50),
  all CC0: keyboards by bsumusictech, Ryding and krissyeliot, mice by MegaPenguin13 and
  esperri, rain by cognito perceptu and Walter_Odington, a washing machine by
  Walter_Odington and a dog by Heigh-hoo.
- `expected.json`: what each setting scores. A change that is meant to move these numbers
  updates this file in the same commit.
