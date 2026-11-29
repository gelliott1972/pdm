"""Desk voice (Grant, APEX-A194, 29 Nov): speech to text on this PC only, with faster-whisper. The Desk runs it once per
push-to-talk clip; it loads the model, transcribes, prints JSON and exits, so no model stays in memory (Admin: the PC
ran out of memory on 28 Nov). Nothing goes to any online service: the models are local (local_files_only).

  python -I voice.py <16-bit PCM .wav> [--prompt <words>]   -> one line of JSON:
     {"ok": true, "text": "...", "model": "...", "device": "cuda|cpu", "seconds": n, "peakMB": n}
     or {"ok": false, "error": "..."}

Model: large-v3-turbo on the GPU when it has at least 3 GB free (int8_float16), else small on the CPU (int8).
Models live in <this folder>\\models (downloaded once, with Grant's OK).
"""
import ctypes, json, os, subprocess, sys, time

HERE = os.path.dirname(os.path.abspath(__file__))
MODELS = os.path.join(HERE, "models")
VOCAB = ("SHS, RHS, HST3-R, PROFIS, M12, M10, hef, S2K, SAP2000, SOLIDWORKS, LS-08A-04, LS-08B-11, LS-08X-06, "
         "GNRIC-BRA-01, 08X11-HBA-04, Kevin, Eddy, Fiona, James, Grant, Disney, WDI, PDM, Desk.")


def gpu_free_mb():
    try:
        out = subprocess.run(["nvidia-smi", "--query-gpu=memory.free", "--format=csv,noheader,nounits"],
                             capture_output=True, text=True, timeout=5, creationflags=0x08000000).stdout
        return max(int(x) for x in out.split() if x.strip().isdigit())
    except Exception:
        return 0


def peak_mb():
    # This process's peak private memory (PeakPagefileUsage), for the log.
    class PMC(ctypes.Structure):
        _fields_ = [("cb", ctypes.c_ulong), ("PageFaultCount", ctypes.c_ulong)] + [(n, ctypes.c_size_t) for n in (
            "PeakWorkingSetSize", "WorkingSetSize", "QuotaPeakPagedPoolUsage", "QuotaPagedPoolUsage",
            "QuotaPeakNonPagedPoolUsage", "QuotaNonPagedPoolUsage", "PagefileUsage", "PeakPagefileUsage")]
    try:
        c = PMC(); c.cb = ctypes.sizeof(PMC)
        k = ctypes.windll.kernel32
        k.GetCurrentProcess.restype = ctypes.c_void_p
        k.K32GetProcessMemoryInfo.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_ulong]
        k.K32GetProcessMemoryInfo(k.GetCurrentProcess(), ctypes.byref(c), c.cb)
        return round(c.PeakPagefileUsage / 1048576)
    except Exception:
        return None


def cuda_dlls():
    # The CUDA libraries come as pip packages (nvidia-cublas-cu12, nvidia-cudnn-cu12); Windows finds their DLLs only
    # when their bin folders are on the DLL search path.
    import importlib.util
    for pkg in ("nvidia.cublas", "nvidia.cudnn", "nvidia.cuda_nvrtc"):
        try:
            spec = importlib.util.find_spec(pkg)
            for d in (spec.submodule_search_locations or []) if spec else []:
                b = os.path.join(d, "bin")
                if os.path.isdir(b):
                    os.add_dll_directory(b)
                    os.environ["PATH"] = b + os.pathsep + os.environ.get("PATH", "")
        except Exception:
            pass


def run(model, pcm, prompt):
    segments, _ = model.transcribe(pcm, language="en", initial_prompt=prompt, vad_filter=True, beam_size=5)
    return " ".join(s.text.strip() for s in segments).strip()


def read_wav(path):
    # The page sends 16-bit PCM WAV; read it here (no ffmpeg/PyAV needed) as 16 kHz mono float32, as Whisper wants.
    import wave, numpy as np
    with wave.open(path, "rb") as w:
        rate, ch, width, n = w.getframerate(), w.getnchannels(), w.getsampwidth(), w.getnframes()
        raw = w.readframes(n)
    if width != 2:
        raise ValueError("only 16-bit WAV is read")
    a = np.frombuffer(raw, dtype=np.int16).astype(np.float32) / 32768.0
    if ch > 1:
        a = a.reshape(-1, ch).mean(axis=1)
    if rate != 16000:  # plain linear resampling is enough for speech
        a = np.interp(np.arange(0, len(a), rate / 16000), np.arange(len(a)), a).astype(np.float32)
    return a


def main():
    audio = sys.argv[1]
    prompt = VOCAB
    if "--prompt" in sys.argv:
        prompt = sys.argv[sys.argv.index("--prompt") + 1] + " " + VOCAB
    os.environ["HF_HUB_OFFLINE"] = "1"
    cuda_dlls()
    from faster_whisper import WhisperModel
    t0 = time.time()
    use_gpu = os.environ.get("DESK_VOICE_DEVICE") != "cpu" and gpu_free_mb() >= 3000
    name, device, ctype = ("large-v3-turbo", "cuda", "int8_float16") if use_gpu else ("small", "cpu", "int8")
    try:
        model = WhisperModel(name, device=device, compute_type=ctype, download_root=MODELS, local_files_only=True)
    except Exception as ex:
        if device != "cuda":
            raise
        name, device, ctype = "small", "cpu", "int8"  # GPU libraries missing or busy: fall back to the CPU
        model = WhisperModel(name, device=device, compute_type=ctype, download_root=MODELS, local_files_only=True)
    pcm = read_wav(audio)
    try:
        text = run(model, pcm, prompt)
    except Exception:
        if device != "cuda":
            raise
        name, device, ctype = "small", "cpu", "int8"  # the GPU failed mid-way: do it on the CPU
        model = WhisperModel(name, device=device, compute_type=ctype, download_root=MODELS, local_files_only=True)
        text = run(model, pcm, prompt)
    print(json.dumps({"ok": True, "text": text, "model": name, "device": device,
                      "seconds": round(time.time() - t0, 1), "peakMB": peak_mb()}))


try:
    main()
except Exception as ex:  # noqa: BLE001 - one plain line for the page
    print(json.dumps({"ok": False, "error": f"{type(ex).__name__}: {ex}"[:300]}))
sys.exit(0)
