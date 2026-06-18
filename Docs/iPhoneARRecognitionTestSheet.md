# iPhone AR Recognition Test Sheet

Unity version: 2022.3.34f1  
Test scene: `Assets/Scenes/RecognitionDemo.unity`  
Device: iPhone model / iOS version: TBD

| Target | Equipment ID | Lighting | Max stable distance | Stable angle range | Two-target spacing | Tracking loss notes | Pass |
| --- | --- | --- | --- | --- | --- | --- | --- |
| book_face | centrifuge_01 | Indoor normal | TBD | TBD | TBD | TBD | TBD |
| book_back | centrifuge_01 | Indoor normal | TBD | TBD | TBD | TBD | TBD |
| bottle_face | bottle_01 | Indoor normal | TBD | TBD | TBD | TBD | TBD |
| bottle_back | bottle_01 | Indoor normal | TBD | TBD | TBD | TBD | TBD |

## Test Rules

- Test on iPhone, not only in Unity Editor.
- Record the farthest distance where the target is recognized and the info card remains stable for at least 3 seconds.
- Test front-facing, angled, low-light, reflective, and two-target cases.
- Note if multiple targets cause wrong equipment mapping or unstable card switching.
- Confirm Vuforia database size and target count limits before adding real lab assets.
