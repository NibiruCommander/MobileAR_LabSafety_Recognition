# Management Export Schema

Until a backend exists, the app can export a CSV progress snapshot for pilot
review. The Unity service `AdminTrainingExportService` writes:

```text
Application.persistentDataPath/SmartLabExports/smartlab_training_progress.csv
```

Current CSV columns:

| Column | Meaning |
|---|---|
| `laboratoryId` | Lab identifier from runtime catalog. |
| `laboratoryName` | Lab display name. |
| `studentDisplayName` | Mock or real student display name. |
| `studentIdentifier` | Mock or real student ID/login. |
| `equipmentId` | Stable equipment ID. |
| `equipmentNameCN` | Chinese equipment name. |
| `equipmentNameEN` | English equipment name. |
| `isReferenceOnly` | True when content is not scan-ready or not counted for admission. |
| `targetReady` | True when Vuforia target names exist. |
| `contentReviewStatus` | Draft/review status. |
| `overview` / `risk` / `operation` / `emergency` / `quiz` | Per-module completion state. |
| `completedRequired` | Completed required item count for that equipment. |
| `totalRequired` | Required item count. Reference-only entries use 0. |
| `progressPercent` | Equipment progress percentage. |
| `certificateEligible` | Overall certificate eligibility at export time. |

Future backend tables should preserve these concepts even if the field names
change.
