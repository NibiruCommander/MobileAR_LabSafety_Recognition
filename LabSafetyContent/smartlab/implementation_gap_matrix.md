# Smart Lab Implementation Gap Matrix

| Proposal Module | Current Project State | Gap | Next Implementation Step |
|---|---|---|---|
| AR equipment learning | Runtime detail panels, quiz, progress, and target-ready records exist for `machining_center_001`, `beltsanding_001`, and `cncengraving_001`. | First rollout content is still draft/review pending; most remaining devices still have no Vuforia target mapping. | Teacher-review the first three devices, then continue target capture for the next equipment batch. |
| AR safety facility recognition | Emergency facility framework exists. | Real AED, extinguishers, first-aid kits, eyewash, emergency stop, and exits are not mapped. | Fill `templates/safety_facilities.csv`, photograph each facility, and add usage text. |
| AR escape navigation | Mock map, route arrows, hazard marking, and ground route demo exist. | No real workshop floor plan, coordinates, route policy, or emergency scenarios. | Fill `templates/map_nodes.csv`, `templates/map_edges.csv`, and confirm standard escape routes. |
| AI lab tutor | Equipment-scoped prompt, RAG files, and local mock AI exist. | No backend/API retrieval; teacher-reviewed content boundary is not enforced by a server. | Add an API adapter that retrieves by `activeEquipmentId` and explicitly mentioned equipment IDs. |
| Smart admission certificate | Local progress and certificate overlay exist. | No real student identity, database, QR verification endpoint, or administrator approval. | Use local certificate payload first; later replace QR payload with backend verification URL. |
| Management platform | CSV export service scaffold exists. | No admin UI, database, authentication, or school platform API. | Export CSV for pilot review, then design backend schema and school integration. |

Priority rule: real lab data quality comes before visual polish. A smaller set of
accurate devices is better than many unreviewed or unstable targets.
