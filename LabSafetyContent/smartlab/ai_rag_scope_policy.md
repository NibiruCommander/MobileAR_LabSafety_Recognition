# AI / RAG Scope Policy

This policy keeps the AI tutor useful without allowing it to mix unrelated
equipment procedures.

## Default Scope

When a student opens the AI tutor from an equipment detail panel, the retrieval
scope is:

```text
activeEquipmentId only
```

The answer must be based on that equipment's reviewed or draft-marked knowledge
files. If the source content is draft, the answer must say that the content is
pending teacher review.

## Explicitly Mentioned Extra Equipment

If the student clearly names another equipment item in the question, retrieval
may expand to:

```text
activeEquipmentId + explicitlyMentionedEquipmentIds
```

Examples that may expand scope:

- "How is the belt sander different from the CNC engraving machine?"
- "Can I use the four-axis equipment after learning the CNC engraving machine?"
- "Compare the emergency stop procedure for the belt sander and four-axis equipment."

Examples that should not expand scope:

- "How is this different from another machine?"
- "What about other devices?"
- "Can I use something else instead?"

For unclear references, ask the student to name the equipment instead of
searching the whole lab knowledge base.

## Answer Boundary

The AI tutor should not invent:

- operating authorization rules
- machine parameters not present in the source
- emergency procedures not reviewed by the lab owner
- school policy or admission requirements

When the question asks for formal permission, the answer should redirect to the
teacher/lab owner approval rule.

## Recommended Answer Shape

For equipment questions:

1. Direct answer
2. Safety risk or limitation
3. Required PPE / pre-check if relevant
4. Emergency note if relevant
5. Source status: reviewed or draft pending review

For questions involving another named device:

1. Point-by-point distinction using only the named devices
2. Do not mention unrelated equipment
3. Mark draft or unreviewed sections clearly
