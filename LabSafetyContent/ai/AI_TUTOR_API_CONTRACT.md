# AI Tutor API Contract

This file defines the Unity-facing API contract for the lab safety AI tutor service.

## Current Unity Status

- Unity now has an HTTP adapter in `Assets/LabSafety/Scripts/AIChatService.cs`.
- The AI panel calls this adapter from `Assets/LabSafety/Scripts/SafetyDetailPanelUI.cs`.
- If no backend endpoint is configured, Unity automatically falls back to the local mock response.
- The API key must not be placed in Unity. The OpenAI key should stay on the backend/agent service.

## Endpoint

Recommended endpoint:

```http
POST /api/ai/lab-safety-tutor
```

For local development, any full URL is acceptable, for example:

```text
http://localhost:8000/api/ai/lab-safety-tutor
```

On iPhone, `localhost` means the phone itself. Use the Mac/server LAN IP instead, for example:

```text
http://192.168.1.20:8000/api/ai/lab-safety-tutor
```

## Unity Endpoint Configuration

Unity reads the endpoint from:

```text
PlayerPrefs key: LabSafety.AITutor.Endpoint
```

It can also be set in code:

```csharp
AIChatService.EnsureInstance().SetBackendEndpoint("http://192.168.1.20:8000/api/ai/lab-safety-tutor");
```

If the endpoint is empty, Unity uses the existing local mock. This keeps the AR training demo usable before the backend is ready.

## Request

Unity sends JSON:

```json
{
  "labId": "lab_001_main_lab",
  "activeEquipmentId": "machining_center_001",
  "activeEquipmentName": "加工中心",
  "question": "开机前要检查什么？",
  "language": "zh-CN",
  "mentionedEquipmentIds": [],
  "availableEquipmentIds": [
    "machining_center_001",
    "cncengraving_001",
    "lathe_001",
    "beltsanding_001",
    "bench_drill_001",
    "shearing_machine_001",
    "press_brake_001",
    "die_cutting_machine_001",
    "laser_marking_machine_001",
    "dust_collector_001",
    "tapping_drilling_machine_001",
    "angle_grinder_001"
  ],
  "clientContext": {
    "scene": "ARTraining",
    "source": "equipment_detail_panel"
  }
}
```

Field meanings:

| Field | Meaning |
| --- | --- |
| `labId` | Current lab content library ID. |
| `activeEquipmentId` | The equipment currently scanned/selected in Unity. This is the required default RAG filter. |
| `activeEquipmentName` | Localized display name shown in the app. |
| `question` | Student question from the AI Tutor input box. |
| `language` | `zh-CN` or `en-US`. |
| `mentionedEquipmentIds` | Other equipment explicitly detected from the user question by Unity. Backend may also run its own alias detection. |
| `availableEquipmentIds` | Current runtime equipment catalog IDs. |
| `clientContext` | UI context for logging/debugging. |

## Response

Backend should return JSON:

```json
{
  "answer": "开机前应检查防护门、急停按钮、刀具、夹具、工件固定和工作区域状态。确认无异常后，再按实验室规定流程启动设备。",
  "usedEquipmentIds": ["machining_center_001"],
  "citations": [
    {
      "equipmentId": "machining_center_001",
      "sourceDocument": "operation manmual.pdf",
      "page": 107,
      "section": "Operation Flow"
    }
  ],
  "needsClarification": false,
  "safetyEscalation": false,
  "blockedBySafety": false,
  "safetyCategory": "",
  "moderationAction": "",
  "error": ""
}
```

Unity currently displays `answer`. The remaining fields are kept for logging, future citation UI, teacher/debug mode, and safety escalation UI.

## Content Safety and Moderation

The backend must run content safety checks. Do not rely on a Unity-side keyword list as the main safety layer.

Recommended backend flow:

1. Moderate the student question before retrieval/model generation.
2. Reject or redirect harmful, abusive, sexual, self-harm, extremist, illegal, or clearly off-domain political/ideological content according to the deployment policy.
3. If the input is allowed, run equipment-scoped RAG and model generation.
4. Moderate the generated answer before sending it back to Unity.
5. Return a safe refusal or redirection message if either input or output is blocked.

Recommended OpenAI moderation model:

```text
omni-moderation-latest
```

Official references:

- `https://developers.openai.com/api/docs/guides/moderation`
- `https://developers.openai.com/api/docs/guides/safety-best-practices`

This app is a lab safety training product, so normal student answers should stay inside:

- equipment safety
- SOP explanation
- PPE and pre-operation checks
- emergency response
- quiz/explanation
- source material clarification

For unrelated political, ideological, sexual, hateful, violent, illegal, or unsafe requests, return a short refusal and redirect back to lab safety learning.

Example blocked response:

```json
{
  "answer": "这个问题与实验室安全培训无关，我不能继续回答。你可以询问当前设备的风险、操作流程、PPE、应急处置或 Quiz 解析。",
  "usedEquipmentIds": ["machining_center_001"],
  "citations": [],
  "needsClarification": false,
  "safetyEscalation": false,
  "blockedBySafety": true,
  "safetyCategory": "off_domain_or_policy_risk",
  "moderationAction": "refuse_and_redirect",
  "error": ""
}
```

## Error Response

If the backend cannot answer:

```json
{
  "answer": "当前设备资料中没有包含这个参数，请查看原始手册或咨询实验室负责人。",
  "usedEquipmentIds": ["machining_center_001"],
  "citations": [],
  "needsClarification": false,
  "safetyEscalation": false,
  "blockedBySafety": false,
  "safetyCategory": "",
  "moderationAction": "",
  "error": ""
}
```

If the user asks an ambiguous cross-equipment question:

```json
{
  "answer": "我当前只使用加工中心的资料。你想同时参考哪一台设备？请说出设备名称，例如砂带机或数控雕刻机。",
  "usedEquipmentIds": ["machining_center_001"],
  "citations": [],
  "needsClarification": true,
  "safetyEscalation": false,
  "blockedBySafety": false,
  "safetyCategory": "",
  "moderationAction": "",
  "error": ""
}
```

## Required RAG Boundary

Default:

```text
equipmentId == activeEquipmentId
```

Explicit mention expansion:

```text
equipmentId IN [activeEquipmentId, mentionedEquipmentIds...]
```

Do not:

- Search the full lab library by default.
- Infer another equipment from vague phrases like "另一台", "那个设备", or "other machine".
- Mix SOP steps from unrelated equipment.
- Invent machine parameters, permissions, PPE rules, or emergency procedures.
- Show `draft`, `review pending`, `teacher review required`, or similar internal labels in student-facing answers.
- Answer off-domain political, ideological, sexual, hateful, violent, illegal, extremist, self-harm, or otherwise unsafe content.

## RAG Files

Use:

```text
LabSafetyContent/rag/lab_001_main_lab_knowledge.jsonl
LabSafetyContent/rag/lab_001_main_lab_knowledge_manifest.json
LabSafetyContent/rag/RAG_POLICY.md
LabSafetyContent/ai/prompts/equipment_scoped_tutor_system_prompt.md
LabSafetyContent/ai/rag_runtime_contract.json
```

## Unity Code Files

HTTP adapter:

```text
Assets/LabSafety/Scripts/AIChatService.cs
```

AI panel call site:

```text
Assets/LabSafety/Scripts/SafetyDetailPanelUI.cs
```

Integration notes:

```text
LabSafetyContent/ai/AGENT_INTEGRATION_NOTES.md
```

## Minimal Backend Behavior

1. Receive request.
2. Validate `activeEquipmentId`.
3. Detect explicit equipment mentions again if needed.
4. Retrieve chunks from `lab_001_main_lab_knowledge.jsonl` using the allowed `equipmentId` filter.
5. Assemble prompt with `equipment_scoped_tutor_system_prompt.md`.
6. Call the model.
7. Return `answer`, `usedEquipmentIds`, optional `citations`, `needsClarification`, and `safetyEscalation`.
