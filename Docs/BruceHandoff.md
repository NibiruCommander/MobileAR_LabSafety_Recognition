# Bruce Handoff: AR AI Lab Safety Unity Project

This document is the collaboration entry point for Bruce. It explains the current
project architecture, where the important files live, and how to work without
breaking the Unity/Vuforia setup.

## Repository

- GitHub: `https://github.com/NibiruCommander/MobileAR_LabSafety_Recognition`
- Unity version: `2022.3.34f1`
- Main Unity project folder: repository root
- Do not commit Unity generated cache folders such as `Library/`, `Temp/`,
  `Obj/`, `Logs/`, `UserSettings/`, `Build/`, or `Builds/`.

## Current Product Scope

The project is an AR lab safety training prototype:

- Normal app home page for lab/user/progress entry points.
- AR training mode using Vuforia image targets.
- Equipment-specific safety detail modules and quiz.
- Training progress tracking across page/scene transitions.
- Emergency navigation scaffold, not a finalized real navigation system.
- Content library for real equipment safety knowledge, RAG chunks, teacher review,
  and Vuforia target assets.

The current goal is not yet a production backend app. Login, admission approval,
school SSO, real indoor positioning, and real emergency routing are still pending
mentor/senior-student confirmation.

## Scene Architecture

### `Assets/Scenes/AppHome.unity`

Normal app page. This scene does not use Vuforia/AR camera.

Responsibilities:

- Shows current lab, mock user, overall training progress, AI tutor hint, and
  entry buttons.
- Entry buttons load the AR scene in either AR training mode or emergency mode.
- Contains a normal `AppHomeCamera` so Unity does not show `Display 1 / No cameras rendering`.

Key scripts:

- `AppHomeBootstrap.cs`
- `LabHomeDashboardUI.cs`
- `LabSafetySceneFlow.cs`
- `TrainingProgressManager.cs`

### `Assets/Scenes/SampleScene.unity`

AR scene. This scene contains the Vuforia `ARCamera` and image targets.

Responsibilities:

- AR training mode: Vuforia target recognition, equipment marker cards, detail
  panel, quiz, and progress updates.
- Emergency navigation mode: camera view plus scaffold overlay for emergency UI.

Key scripts:

- `RecognitionManager.cs`
- `VuforiaRecognitionHandler.cs`
- `ARTargetInfoCard.cs`
- `SafetyDetailPanelUI.cs`
- `LabTrainingProgressHUD.cs`
- `EmergencyNavigationDemoUI.cs`

### `Assets/Scenes/RecognitionDemo.unity`

Older/special recognition test scene. Use only when specifically testing Vuforia
recognition behavior. Do not treat it as the main app flow unless the team agrees.

## Runtime Flow

```text
AppHome
  -> Enter AR Training
      -> SampleScene + ARTraining mode
      -> scan equipment target
      -> target info card
      -> detail panel / modules / quiz
      -> Home returns to AppHome

AppHome
  -> Emergency AR Navigation
      -> SampleScene + EmergencyNavigation mode
      -> camera view + emergency scaffold overlay
      -> Home returns to AppHome
```

The editor is configured through `Assets/Editor/LabSafetyPlayModeStartScene.cs`
so Play Mode starts from `AppHome`, even if another scene is currently open.
This prevents Vuforia from briefly opening the camera before the app home loads.

## Main Script Responsibilities

### App / Scene Flow

- `LabSafetySceneFlow.cs`
  - Stores pending mode: `Home`, `ARTraining`, `EmergencyNavigation`.
  - Loads `AppHome` or `SampleScene`.

- `RecognitionManager.cs`
  - Central mode controller in AR scene.
  - Pauses/resumes recognition.
  - Suppresses normal equipment cards in emergency mode.
  - Routes detail panel and emergency overlay state.

- `AppHomeBootstrap.cs`
  - Creates required home-scene services and dashboard.

### Home / Progress

- `LabHomeDashboardUI.cs`
  - Normal app home UI.
  - Reads overall progress from `TrainingProgressManager`.

- `TrainingProgressManager.cs`
  - Runtime singleton.
  - Uses `DontDestroyOnLoad`.
  - Stores completed learning items and quiz completion.
  - Saves to `PlayerPrefs` when enabled.

- `LabTrainingProgressHUD.cs`
  - AR training HUD.
  - Home button is top-left.
  - Progress is top-right.

### AR Training

- `VuforiaRecognitionHandler.cs`
  - Attached to Vuforia targets.
  - Maps Vuforia target names to equipment IDs.
  - Notifies `RecognitionManager`.

- `ARTargetInfoCard.cs`
  - Small AR equipment card shown after target recognition.

- `SafetyDetailPanelUI.cs`
  - Equipment detail page.
  - Modules: overview, risk, operation, emergency, quiz.
  - Quiz submit/next flow lives on the right side.
  - Completing modules updates `TrainingProgressManager`.

- `SafetyContentManager.cs`
  - Loads runtime equipment catalog.
  - Maps equipment records and target names.

### Emergency Navigation Scaffold

This is intentionally a scaffold, not final navigation.

- `EmergencyNavigationDemoUI.cs`
  - AR emergency overlay UI.
  - Right-side first-level entries: `Emergency`, `Facilities`.
  - Facilities drawer and facility detail card.

- `NavigationManager.cs`
  - Demo navigation state.
  - Placeholder exit marker logic.
  - Future replacement point for real route/heading data.

- `MiniMapController.cs`
  - Map placeholder UI.
  - Future replacement point for real lab floor plan.

- `LabMapData.cs`, `NavigationService.cs`, `PathfindingService.cs`,
  `UserPoseProvider.cs`, `LocationAnchorHandler.cs`
  - Navigation/data abstractions for later real map and location integration.

## Content And Data

### Unity Runtime Catalog

- `Assets/LabSafety/Data/Resources/LabSafetyEquipmentCatalog.json`

This is the runtime equipment catalog that Unity loads. It should contain only
runtime-ready, reviewed data.

Important:

- Keep equipment IDs stable once training progress depends on them.
- Keep Vuforia target names mapped to the correct equipment IDs.
- Mark placeholder/demo records clearly if they are not real reviewed content.

### Source Content Library

- `LabSafetyContent/`

This folder is the source library for real lab rollout. It contains:

- teacher/review materials
- per-equipment knowledge chunks
- RAG and AI prompt contracts
- Vuforia source uploads and database archives
- smart lab planning/checklists

Start here:

- `LabSafetyContent/README.md`
- `LabSafetyContent/ai/README.md`
- `LabSafetyContent/vuforia/README.md`
- `LabSafetyContent/smartlab/README.md`

Only selected runtime assets should be copied into `Assets/`.

### AI / RAG

Important files:

- `LabSafetyContent/ai/AI_TUTOR_API_CONTRACT.md`
- `LabSafetyContent/ai/AGENT_INTEGRATION_NOTES.md`
- `LabSafetyContent/ai/prompts/equipment_scoped_tutor_system_prompt.md`
- `LabSafetyContent/rag/RAG_POLICY.md`
- `LabSafetyContent/rag/lab_001_main_lab_knowledge.jsonl`

Current principle:

- AI tutor must be equipment-scoped.
- When a student scans/selects equipment, that `equipmentId` defines the
  retrieval boundary.
- Formal quiz/admission answers should be reviewed by teacher/mentor, not
  generated freely by AI.

### Vuforia

Runtime files:

- `Assets/StreamingAssets/Vuforia/*.dat`
- `Assets/StreamingAssets/Vuforia/*.xml`

Source/archive files:

- `LabSafetyContent/vuforia/`

Do not casually rename target names. Target names connect Vuforia recognition to
equipment IDs through the runtime catalog and recognition handlers.

## Good Tasks For Bruce

Good first tasks:

- Read this handoff document and run the project locally.
- Verify Unity version and Vuforia package import.
- Inspect `AppHome -> ARTraining -> Home` and confirm progress persistence.
- Help clean up emergency navigation UI flow while keeping it scaffold-based.
- Help review `LabSafetyEquipmentCatalog.json` schema and target mappings.
- Help connect AI API behind `AIChatService.cs` after API/account/network choices
  are confirmed.
- Help design backend/export schema for training progress only after admission
  rules are confirmed.

## Things To Avoid For Now

- Do not move or delete `.meta` files.
- Do not commit `Library/`, `Temp/`, `Obj/`, `Logs/`, or local build folders.
- Do not rename Vuforia targets without updating equipment mappings.
- Do not hardcode real student identity fields until mentor confirms login rules.
- Do not build final emergency route logic until we have at least a real floor
  plan, exits, facility coordinates, and a location/heading strategy.
- Do not make AI answer across the whole lab library by default; keep answers
  scoped to active equipment.

## Open Decisions

Need confirmation from mentor/senior student:

- Login identity: student ID, phone, national ID, school SSO, or guest mode.
- What counts as lab admission/pass.
- Whether training progress needs teacher approval or backend export.
- Official equipment list and required training modules.
- Official quiz bank and passing threshold.
- Real lab floor plan, exits, emergency facilities, and whether indoor location
  is required.
- AI provider/account/budget/VPN/network rules.

## Suggested Collaboration Workflow

Bruce should:

1. Clone the GitHub repo.
2. Open with Unity `2022.3.34f1`.
3. Let Unity import packages and assets.
4. Open `Assets/Scenes/AppHome.unity`.
5. Press Play from `AppHome`.
6. Check Console errors before editing.
7. Create a Git branch for any task.
8. Keep changes focused: one feature/fix per branch.
9. Before sending changes back, share what files changed and what was tested.

Recommended Git branch names:

- `bruce/emergency-ui-flow`
- `bruce/ai-service-integration`
- `bruce/catalog-schema-cleanup`
- `bruce/navigation-data-model`

## Current Stable Test Path

Basic app test:

1. Start Play Mode.
2. Confirm Home page appears without camera overlay or `Display 1` warning.
3. Click `Enter AR Training`.
4. Confirm AR camera opens.
5. Scan a target and open detail panel.
6. Complete one learning item or quiz.
7. Return Home.
8. Confirm Home progress updates and remains non-zero.
9. Enter AR Training again and confirm progress is preserved.
10. Return Home, then open Emergency AR Navigation.

If camera is black in Unity Editor:

- Check macOS camera permission for Unity.
- Close apps that may use the webcam.
- Restart Unity if Vuforia failed to initialize once.
- Test on iPhone before making final AR judgement.
