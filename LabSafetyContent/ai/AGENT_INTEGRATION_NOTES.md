# Agent Integration Notes

This document summarizes the current AI tutor / RAG logic in the Unity AR Lab Safety project. It defines the product boundary, data files, Unity integration point, retrieval rules, and recommended API contract for the agent service.

## Current Status

- The Unity app currently uses a local mock service: `Assets/LabSafety/Scripts/AIChatService.cs`.
- No real API call, vector database, embeddings, backend, login, or student record sync is implemented yet.
- The content pipeline is already structured for equipment-scoped RAG.
- Current lab ID: `lab_001_main_lab`.
- Current equipment count: 12.
- Current RAG chunk count: 84, with 7 chunks per equipment.
- Student-facing product rule: do not show `draft`, `review pending`, `teacher review required`, or other internal review labels in the app answer.

## Product Intent

The AI tutor is not a general laboratory chatbot. It should behave as a contextual tutor bound to the equipment that the student has scanned or selected in AR.

Default behavior:

1. Student scans or selects one equipment.
2. Unity opens that equipment detail panel.
3. The active `equipmentId` becomes the hard retrieval boundary.
4. The AI answer uses only RAG chunks with that `equipmentId`.

Only exception:

- If the user explicitly names another equipment in the question, retrieval may include the active equipment plus the named equipment only.
- Do not expose a separate broad "comparison mode".
- Do not search the full lab library.
- If the user says only "another device", "that one", "另一台", or similar vague language, ask them to name the equipment.

## Unity Integration Point

Current UI call site:

- `Assets/LabSafety/Scripts/SafetyDetailPanelUI.cs`
- Method: `SendAIQuestion(...)`
- Current call:

```csharp
StartCoroutine(aiChatService.AskAsync(currentEquipment, question, availableEquipments, OnComplete));
```

Current service:

- `Assets/LabSafety/Scripts/AIChatService.cs`
- Unity-facing async method:

```csharp
public IEnumerator AskAsync(
    EquipmentData equipmentData,
    string question,
    IReadOnlyList<EquipmentData> availableEquipments,
    Action<AiTutorResponse> onComplete)
```

Current behavior:

- If `AIChatService.backendEndpoint` is empty, Unity uses the existing local mock response.
- If `backendEndpoint` is set, Unity sends a POST request to the backend agent service.
- Endpoint can be configured with:

```csharp
AIChatService.EnsureInstance().SetBackendEndpoint("http://SERVER_IP:8000/api/ai/lab-safety-tutor");
```

See `AI_TUTOR_API_CONTRACT.md` for request and response JSON.

## Source-of-Truth Files

Agent / RAG rules:

- `LabSafetyContent/ai/AI_TUTOR_API_CONTRACT.md`
- `LabSafetyContent/ai/prompts/equipment_scoped_tutor_system_prompt.md`
- `LabSafetyContent/ai/rag_runtime_contract.json`
- `LabSafetyContent/ai/rag_metadata_schema.md`
- `LabSafetyContent/rag/RAG_POLICY.md`

RAG data:

- `LabSafetyContent/rag/lab_001_main_lab_knowledge.jsonl`
- `LabSafetyContent/rag/lab_001_main_lab_knowledge_manifest.json`

Unity runtime catalog:

- `Assets/LabSafety/Data/Resources/LabSafetyEquipmentCatalog.json`

Content authoring source:

- `LabSafetyContent/labs/lab_001_main_lab/equipment/*/equipment.json`
- `LabSafetyContent/labs/lab_001_main_lab/equipment/*/knowledge/chunks.md`
- `LabSafetyContent/labs/lab_001_main_lab/equipment/*/quiz/quiz_draft.json`
- `LabSafetyContent/labs/lab_001_main_lab/equipment/*/quiz/quiz_reviewed.json`

Content generator:

- `LabSafetyContent/tools/build_content_indexes.py`

Run after content edits:

```bash
python3 LabSafetyContent/tools/build_content_indexes.py
```

## Equipment IDs

Use these stable IDs for retrieval and Unity mapping:

| equipmentId | CN name | EN name |
| --- | --- | --- |
| `machining_center_001` | 加工中心 | Machining Center |
| `cncengraving_001` | 数控雕刻机 | CNC Engraving Machine |
| `lathe_001` | 数控车床 | CNC Lathe |
| `beltsanding_001` | 砂带机 | Belt Sander |
| `bench_drill_001` | 台钻 | Bench Drill |
| `shearing_machine_001` | 剪板机 | Shearing Machine |
| `press_brake_001` | 折弯机 | Press Brake |
| `die_cutting_machine_001` | 模切机 | Die Cutting Machine |
| `laser_marking_machine_001` | 激光刻印机 | Laser Marking Machine |
| `dust_collector_001` | 工业集尘器/吸尘器 | Industrial Dust Collector |
| `tapping_drilling_machine_001` | 攻钻一体机 | Tapping and Drilling Machine |
| `angle_grinder_001` | 角磨机 | Angle Grinder |

## RAG JSONL Shape

Each row in `LabSafetyContent/rag/lab_001_main_lab_knowledge.jsonl` contains fields like:

```json
{
  "chunkId": "angle_grinder_001::main_risks",
  "labId": "lab_001_main_lab",
  "equipmentId": "angle_grinder_001",
  "displayNameCN": "角磨机",
  "displayNameEN": "Angle Grinder",
  "riskLevel": "high",
  "status": "draft_teacher_review_required",
  "section": "Main Risks",
  "sourceDocuments": ["设备SOP/角磨机/角磨机的基础知识、砂轮、安全使用方法和应用.mp4"],
  "language": "zh-CN",
  "text": "...",
  "retrievalPolicy": {
    "mustFilterByEquipmentId": true,
    "allowCrossEquipmentFallback": false,
    "teacherReviewRequired": true
  }
}
```

Important:

- `equipmentId` is the required filter.
- `status` and `teacherReviewRequired` are internal metadata. Do not expose them in normal student answers.
- `sourceDocuments` can be used for citation or teacher/debug mode. For students, cite source names/pages only when useful.

## Retrieval Logic

Required runtime algorithm:

1. Receive `activeEquipmentId` from Unity.
2. Detect whether the question explicitly names other equipment.
3. Build allowed retrieval scope:
   - Default: `[activeEquipmentId]`
   - Explicit mention: `[activeEquipmentId, ...mentionedEquipmentIds]`
4. Retrieve only chunks whose `equipmentId` is in the allowed scope.
5. Answer only from retrieved chunks.
6. If chunks do not support the answer, say the relevant equipment record does not contain that information and ask the student to consult the lab owner/teacher.

Do not:

- Search all equipment.
- Infer another machine from vague wording.
- Mix SOP steps from different machines.
- Invent machine parameters, permissions, PPE rules, or emergency procedures.

## Mention Detection

The current Unity mock does simple string matching against:

- `equipmentId`
- English display name
- Chinese display name
- legacy `deviceName`

This can be replaced with a more complete alias table. Recommended alias source:

- `Assets/LabSafety/Data/Resources/LabSafetyEquipmentCatalog.json`
- Equipment folder metadata under `LabSafetyContent/labs/lab_001_main_lab/equipment/*/equipment.json`

Recommended behavior:

- If the question clearly names "砂带机", add `beltsanding_001`.
- If it says "数控雕刻机", add `cncengraving_001`.
- If it says "这台和另一台有什么区别" without a name, ask the user to name the second device.

## Student Answer Style

Preferred answer structure:

- Direct answer first.
- Explain why it matters.
- Give short action/checklist points.
- For operations, use short numbered steps.
- For emergencies/abnormal events, tell the student to stop if safe, keep distance, and notify the lab owner/teacher.

Do not provide:

- Unverified operating parameters.
- Ways to bypass guards/interlocks.
- Instructions to continue after abnormal noise, smoke, sparks, odor, collision, leak, or uncontrolled motion.
- Student-visible review status text.
- Off-domain political, ideological, sexual, hateful, violent, illegal, extremist, self-harm, or otherwise unsafe content.

## Suggested Backend API

Recommended endpoint:

```http
POST /api/ai/lab-safety-tutor
```

Request:

```json
{
  "labId": "lab_001_main_lab",
  "activeEquipmentId": "machining_center_001",
  "activeEquipmentName": "加工中心",
  "question": "开机前要检查什么？",
  "language": "zh-CN",
  "clientContext": {
    "scene": "ARTraining",
    "source": "equipment_detail_panel"
  }
}
```

Response:

```json
{
  "answer": "开机前应先确认防护门、急停按钮、刀具/夹具、工件固定和工作区域状态...",
  "usedEquipmentIds": ["machining_center_001"],
  "citations": [
    {
      "equipmentId": "machining_center_001",
      "sourceDocument": "operation manmual.pdf",
      "page": 107,
      "section": "Operation Flow"
    }
  ],
  "safetyEscalation": false,
  "needsClarification": false
}
```

If the user asks an ambiguous cross-equipment question:

```json
{
  "answer": "我当前只使用加工中心的资料。你想对比哪一台设备？请说出设备名称，例如砂带机或数控雕刻机。",
  "usedEquipmentIds": ["machining_center_001"],
  "citations": [],
  "safetyEscalation": false,
  "needsClarification": true
}
```

## Current Implementation Gap

The main missing piece is the real agent service:

- Embeddings/vector store or equivalent retrieval over `lab_001_main_lab_knowledge.jsonl`.
- Equipment alias detection.
- Prompt assembly using `equipment_scoped_tutor_system_prompt.md`.
- API integration back into Unity `AIChatService`.
- Optional teacher/debug mode with chunk citations and review metadata.
- Normal student mode without internal review labels.

## Implementation Checklist

1. Read `LabSafetyContent/rag/RAG_POLICY.md`.
2. Load `LabSafetyContent/rag/lab_001_main_lab_knowledge.jsonl` into the retrieval layer.
3. Implement strict `equipmentId` filtering.
4. Add equipment alias detection for Chinese names, English names, and stable IDs.
5. Assemble prompts with `equipment_scoped_tutor_system_prompt.md`.
6. Replace or wrap `Assets/LabSafety/Scripts/AIChatService.cs` with the API adapter.
7. Test:
   - Ask current-device-only questions.
   - Ask a question that explicitly names another equipment.
   - Ask "这台和另一台有什么区别" and confirm it asks for the other equipment name.
   - Ask for missing parameters and confirm it refuses to invent.
