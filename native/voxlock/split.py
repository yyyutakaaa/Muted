"""Makes Muted's two VoxLock files from the one its author publishes.

The released chunk model works out your voice again for every 40 ms of sound. Muted moves
that part into a file of its own that runs once, which saves a quarter of the computing and
changes nothing about the result. Nothing is trained or converted; nodes only move.

    python -m pip install onnx==1.24.0
    python native/voxlock/split.py <folder>

downloads the released files into the folder (or uses the ones already there), checks them
against pins.json, writes voxlock-learn.onnx, voxlock-voice.onnx and voxlock-chunk.onnx next
to them and checks those too.
"""
import hashlib, json, pathlib, shutil, sys, urllib.request

import onnx
from onnx import TensorProto, helper

HERE = pathlib.Path(__file__).resolve().parent
PINS = json.loads((HERE / "pins.json").read_text())
FROM_VOICE = {"enroll_mag", "context"}
FROM_SOUND = {"wav", "h", "c"}


def sha256(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def check(path, expected):
    actual = sha256(path)
    if actual != expected:
        sys.exit(f"{path.name}: expected SHA-256 {expected}, got {actual}")
    print(f"{path.name}: {actual}")


def inputs_of(node):
    """Everything a node reads, including what its If and Loop bodies read."""
    names = list(node.input)
    for attribute in node.attribute:
        if attribute.HasField("g"):
            for inner in attribute.g.node:
                names += inputs_of(inner)
    return names


def split(source, voice_path, chunk_path):
    model = onnx.load(source)
    graph = model.graph

    # What a value depends on: nothing (a constant), the voice sample, or the live sound.
    origin = {name: "voice" for name in FROM_VOICE} | {name: "sound" for name in FROM_SOUND}
    kinds = []
    for node in graph.node:
        origins = {origin.get(name) for name in inputs_of(node) if name}
        kind = "sound" if "sound" in origins else "voice" if "voice" in origins else None
        kinds.append(kind)
        for name in node.output:
            origin[name] = kind
    voice_nodes = [node for node, kind in zip(graph.node, kinds) if kind != "sound"]
    chunk_nodes = [node for node, kind in zip(graph.node, kinds) if kind != "voice"]

    learned = []
    for node, kind in zip(graph.node, kinds):
        if kind == "sound":
            for name in inputs_of(node):
                if origin.get(name) == "voice" and name not in learned:
                    learned.append(name)

    inputs = {value.name: value for value in graph.input}
    describe = lambda name: inputs.get(name) or helper.make_tensor_value_info(name, TensorProto.FLOAT, None)

    def write(path, nodes, wanted, graph_inputs, graph_outputs):
        wanted, kept = set(wanted), []
        for node in reversed(nodes):
            if any(name in wanted for name in node.output):
                kept.append(node)
                wanted |= set(inputs_of(node))
        kept.reverse()
        weights = [weight for weight in graph.initializer if weight.name in wanted]
        part = helper.make_model(
            helper.make_graph(kept, path.stem, graph_inputs, graph_outputs, weights),
            opset_imports=model.opset_import,
            producer_name="muted",
        )
        part.ir_version = model.ir_version
        for entry in model.metadata_props:
            part.metadata_props.add(key=entry.key, value=entry.value)
        path.write_bytes(part.SerializeToString(deterministic=True))

    computed = [name for name in learned if name not in inputs]
    write(voice_path, voice_nodes, computed, [describe(name) for name in sorted(FROM_VOICE)], [describe(name) for name in computed])
    write(
        chunk_path,
        chunk_nodes,
        [value.name for value in graph.output],
        [describe(name) for name in ("wav", "h", "c")] + [describe(name) for name in learned],
        list(graph.output),
    )


def main():
    folder = pathlib.Path(sys.argv[1]).resolve()
    folder.mkdir(parents=True, exist_ok=True)
    for name, pin in PINS["upstream"].items():
        path = folder / name
        if not path.exists():
            with urllib.request.urlopen(pin["url"]) as response, open(path, "wb") as file:
                shutil.copyfileobj(response, file)
        check(path, pin["sha256"])
    shutil.copyfile(folder / "voxlock_enroll.onnx", folder / "voxlock-learn.onnx")
    split(folder / "voxlock_chunk_int8.onnx", folder / "voxlock-voice.onnx", folder / "voxlock-chunk.onnx")
    for name, expected in PINS["muted"].items():
        if "--repin" in sys.argv:
            PINS["muted"][name] = sha256(folder / name)
        else:
            check(folder / name, expected)
    if "--repin" in sys.argv:
        (HERE / "pins.json").write_text(json.dumps(PINS, indent=2) + "\n")


if __name__ == "__main__":
    main()
