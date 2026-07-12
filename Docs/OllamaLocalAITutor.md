# Ollama Local AI Tutor

The prototype runs MiniCPM-V 4.6 on a development computer and lets the Unity iPhone app call it over the same local network.

## Runtime

- Ollama model: `minicpm-v4.6:q4_0`
- Ollama endpoint: `POST /api/chat`
- Unity configuration: `Assets/LabSafety/Data/Resources/AITutor/OllamaConfig.json`
- Unity provider: `Assets/LabSafety/Scripts/OllamaChatClient.cs`

## Mac setup

```bash
brew install --cask ollama
launchctl setenv OLLAMA_HOST "0.0.0.0:11434"
open -a Ollama
ollama pull minicpm-v4.6:q4_0
```

Ollama binds to localhost by default. `OLLAMA_HOST=0.0.0.0:11434` is required for an iPhone on the same network to connect.

## Test the model locally

```bash
curl http://127.0.0.1:11434/api/chat \
  -H "Content-Type: application/json" \
  -d '{
    "model": "minicpm-v4.6:q4_0",
    "stream": false,
    "think": false,
    "messages": [{"role": "user", "content": "用一句话说明实验室护目镜的作用。"}]
  }'
```

## Connect the iPhone

1. Put the Mac and iPhone on the same personal hotspot or local WiFi.
2. Find the Mac address with `ipconfig getifaddr en0`.
3. Set `deviceApiUrl` in `OllamaConfig.json`, for example `http://192.168.10.64:11434/api/chat`.
4. Confirm the address from the Mac with `curl http://192.168.10.64:11434/api/version`.
5. Rebuild the iOS app after changing a committed Resources configuration file.
6. Accept the iOS local-network permission prompt when the app first contacts Ollama.

The Mac IP can change when switching networks. `127.0.0.1` only works in the Unity Editor on the same Mac and never points from an iPhone to the Mac.

## Production boundary

Direct Ollama access has no application authentication and should only be used for the isolated prototype network. The production HKUST(GZ) deployment should expose FastAPI to Unity and keep Ollama behind FastAPI. FastAPI will own authentication, RAG/knowledge-base retrieval, moderation, audit logging, rate limits, and the stable response contract.

MiniCPM-V 4.6 handles text and vision. The Unity runtime loads the generated 84-chunk knowledge export from `Resources/AITutor/Lab001Knowledge.json`. Retrieval is restricted to the active recognized equipment plus equipment names explicitly mentioned in the question. With no active or named equipment, the tutor answers general laboratory-safety questions without claiming a local citation.

The generated runtime export comes from `LabSafetyContent/rag/lab_001_main_lab_knowledge.jsonl`. Rebuild both indexes with:

```bash
python3 LabSafetyContent/tools/build_content_indexes.py
```

Camera snapshot/image upload can be added to the same provider later. Speech transcription is not supplied by MiniCPM-V 4.6 and remains a separate ASR/FastAPI concern. Automatic web fallback is also not enabled: a production backend must perform the search, apply source and safety policy, and return explicit `network` citations rather than letting the model pretend it searched the web.

## Local speech recognition

The microphone now sends recorded WAV audio to a local FastAPI service backed by `faster-whisper`; no OpenAI key is required.

```bash
PYTHON_BIN=/path/to/python3.12 Backend/setup_local.sh
Backend/start_local.sh
```

Unity Editor uses `http://127.0.0.1:8000/api/transcribe`. The iPhone uses the hotspot address configured in `Assets/LabSafety/Data/Resources/AITutor/SpeechConfig.json`. Keep the backend process running while testing voice input.
