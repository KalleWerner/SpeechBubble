import json
import queue
import socket
import sys
import sounddevice as sd
from vosk import Model, KaldiRecognizer, SetLogLevel

# --- Configuration ---
MODEL_PATH = "vosk-model-small-en-us-0.15"
SAMPLE_RATE = 16000  # the Vosk model expects 16 kHz audio
BLOCK_SIZE = 4000  # 4000 samples @ 16 kHz = 0.25s per chunk
DEVICE_INDEX = None  # None = system default mic; set an int to pick a specific mic

COLORS = ["red", "blue", "green", "yellow"]
SHAPES = ["cube", "square", "sphere", "circle", "pyramid", "triangle", "donut", "cylinder"]
ACTIONS = ["reset", "clear"]

# "[unk]" lets Vosk map any non-keyword sound to a garbage word instead of
# forcing it onto the closest keyword.
KEYWORDS = COLORS + SHAPES + ACTIONS + ["[unk]"]

CATEGORY = (
    {w: "color" for w in COLORS}
    | {w: "shape" for w in SHAPES}
    | {w: "action" for w in ACTIONS}
)

# Words recognized with a confidence (0-1) below this value are discarded.
MIN_CONFIDENCE = 0.8
# Print every word Vosk heard with its confidence (to tune MIN_CONFIDENCE)
SHOW_CONFIDENCE = True

# Low latency: send a keyword as soon as it shows up in the partial result instead of
# waiting for the final result, which only comes after ~0.5-1 s of silence.
# A word is sent once it appears in PARTIAL_STABLE consecutive partials (one per chunk),
# so a word Vosk corrects right away is not sent. Partials carry no confidence:
# MIN_CONFIDENCE only applies to final results.
USE_PARTIALS = True
PARTIAL_STABLE = 2
CHUNK_SECONDS = 0.1  # audio chunk length; smaller = less delay per chunk

# Set to True later when Unity's UdpVoiceReceiver is running
ENABLE_UDP = True
UDP_IP = "127.0.0.1"
UDP_PORT = 5005

# --- Initialization ---
SetLogLevel(-1)

audio_queue = queue.Queue()


def audio_callback(indata, frames, time, status):
    """Runs on a separate high-priority audio thread whenever a chunk is recorded."""
    if status:
        print(f"[Audio Warning] {status}", file=sys.stderr)
    audio_queue.put(bytes(indata))


def select_commands(words):
    """Picks the commands to send from one recognized segment.

    `words` is Vosk's per-word result: [{"word": ..., "conf": ...}, ...].
    Drops "[unk]" and low-confidence words, then keeps only the last word of
    each category (color, shape, action), in the order they were spoken.
    E.g. "blue yellow blue cube" -> ["blue", "cube"].
    """
    last_index = {}
    for i, w in enumerate(words):
        if w["word"] in CATEGORY and w["conf"] >= MIN_CONFIDENCE:
            last_index[CATEGORY[w["word"]]] = i
    return [words[i]["word"] for i in sorted(last_index.values())]


def partial_commands(text):
    """Same as select_commands, for a partial result (plain text, no confidence)."""
    return select_commands([{"word": w, "conf": 1.0} for w in text.split()])


def print_segment(words):
    """Prints every word of a segment with its confidence; ✗ = rejected by confidence."""
    parts = []
    for w in words:
        rejected = w["word"] != "[unk]" and w["conf"] < MIN_CONFIDENCE
        parts.append(f"{w['word']}({w['conf']:.2f}{' ✗' if rejected else ''})")
    print("    heard:", " ".join(parts))


def handle_recognized_word(word, sock, source="final"):
    """Handles a confirmed keyword (prints locally and optionally sends to Unity)."""
    print(f"\n>>> FILTER COMMAND: '{word}' ({source})")
    if ENABLE_UDP and sock is not None:
        sock.sendto(word.encode("utf-8"), (UDP_IP, UDP_PORT))


def main():
    # 1. Detect the microphone's native sample rate (e.g., 44100 or 48000 Hz)
    device_info = sd.query_devices(DEVICE_INDEX, "input")
    samplerate = int(device_info["default_samplerate"])
    blocksize = int(samplerate * CHUNK_SECONDS)  # same chunk length regardless of sample rate

    # 2. Load acoustic model and let Vosk resample internally from `samplerate`
    print(
        f"Loading model from '{MODEL_PATH}' (Mic: {device_info['name']} @ {samplerate} Hz)..."
    )
    model = Model(MODEL_PATH)
    recognizer = KaldiRecognizer(model, samplerate, json.dumps(KEYWORDS))
    recognizer.SetWords(True)  # include per-word confidence in final results

    # 3. Prepare UDP socket if enabled
    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM) if ENABLE_UDP else None

    print("Ready! Speak one of:", ", ".join(w for w in KEYWORDS if w != "[unk]"))
    print("Press Ctrl+C to stop.\n")

    # Per segment (until the next final result):
    sent = {}  # category -> word already sent from a partial
    streak = {}  # word -> number of consecutive partials it appeared in

    # 4. Open microphone stream using the detected native sample rate
    try:
        with sd.RawInputStream(
            samplerate=samplerate,
            blocksize=blocksize,
            device=DEVICE_INDEX,
            dtype="int16",
            channels=1,
            callback=audio_callback,
        ):
            while True:
                data = audio_queue.get()

                if recognizer.AcceptWaveform(data):
                    # Only final results trigger commands: partials are provisional
                    # and often change when the segment closes.
                    result = json.loads(recognizer.Result())
                    words = result.get("result", [])
                    commands = select_commands(words)

                    if SHOW_CONFIDENCE and words:
                        print()  # end the "Listening..." line
                        print_segment(words)
                    for command in commands:
                        # skip what a partial already sent; send corrections and missed words
                        if sent.get(CATEGORY[command]) != command:
                            handle_recognized_word(command, sock, "final")
                    sent, streak = {}, {}
                else:
                    partial = (
                        json.loads(recognizer.PartialResult())
                        .get("partial", "")
                        .strip()
                    )
                    if partial and partial != "[unk]":
                        print(f"\rListening... ({partial})      ", end="", flush=True)

                    if USE_PARTIALS:
                        cmds = partial_commands(partial)
                        streak = {w: streak.get(w, 0) + 1 for w in cmds}
                        for w in cmds:
                            if streak[w] >= PARTIAL_STABLE and sent.get(CATEGORY[w]) != w:
                                sent[CATEGORY[w]] = w
                                handle_recognized_word(w, sock, "partial")

    except KeyboardInterrupt:
        print("\nStopped.")
    finally:
        if sock is not None:
            sock.close()


if __name__ == "__main__":
    main()
