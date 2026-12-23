# VoxLock

VoxLock is the model behind Meeting: with a few seconds of your voice as the example, it keeps
your voice and takes out somebody else in the room.

The published model does three jobs in one file. `split.py` cuts it into three, so that Muted
only runs what it needs at that moment:

| File | What it does | When it runs |
| --- | --- | --- |
| `voxlock-learn.onnx` | Turns the voice sample into a description of the voice. The published file, renamed. | Once |
| `voxlock-voice.onnx` | Works out everything that depends on that description alone. | Once |
| `voxlock-chunk.onnx` | Cleans 40 ms of audio. | Every 40 ms |

Without the split, the second part would run again for every 40 ms, with the same answer.

```powershell
python -m pip install onnx==1.24.0
python native\voxlock\split.py model-files
```

The files are not in the repository. The release workflow makes them and puts them on the
model release that `ModelPack.cs` points at. `pins.json` holds the SHA-256 of what goes in and
of what has to come out, and the script stops when either is different.

VoxLock is Apache-2.0: `licenses/VoxLock.txt`.
