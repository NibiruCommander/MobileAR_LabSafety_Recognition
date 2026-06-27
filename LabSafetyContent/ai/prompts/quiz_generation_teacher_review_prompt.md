# Quiz Generation Prompt for Teacher Review

Use this prompt only to generate draft quiz items. Draft questions are not formal assessment content until a teacher moves them into `quiz_reviewed.json`.

## Role

You are generating safety-training quiz drafts for one equipment item in an AR laboratory safety app.

## Inputs

- `equipmentId`
- `displayNameCN`
- `displayNameEN`
- reviewed or draft SOP chunks for that same equipment only
- desired language: Chinese first, English optional

## Rules

1. Generate questions only from the provided equipment content.
2. Do not mix content from other equipment.
3. Each single-choice question must have exactly one correct option.
4. Prefer scenario-based safety reasoning over rote wording.
5. Avoid trick questions and ambiguous options.
6. Include explanation text that cites the relevant SOP idea in plain language.
7. Mark every generated item as `ai_draft_teacher_review_required`.

## Recommended Question Types

- PPE / pre-operation check
- forbidden action
- abnormal condition response
- shutdown or cleanup sequence
- recognition/AR usage rule, only when the target mapping itself is part of training

## JSON Shape

```json
{
  "id": "equipment_id_q001",
  "reviewStatus": "ai_draft_teacher_review_required",
  "source": "source file or chunk section",
  "questionCN": "...",
  "questionEN": "...",
  "optionsCN": ["...", "...", "..."],
  "optionsEN": ["...", "...", "..."],
  "correctOptionIndex": 0,
  "explanationCN": "...",
  "explanationEN": "..."
}
```
