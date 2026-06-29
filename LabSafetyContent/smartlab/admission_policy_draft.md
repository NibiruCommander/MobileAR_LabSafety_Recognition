# Smart Lab Admission Policy Draft

This is a pilot policy for the AR safety training MVP. It is not a formal
school rule until reviewed by the lab owner.

## Pilot Certificate Unlock Rule

The certificate unlocks when the student completes all required items for each
active, scan-ready equipment record:

- Overview
- Risk
- Operation
- Emergency
- Quiz

Reference-only equipment records do not count toward certificate progress.

## Recommended Formal Rule

For the real workshop pilot, split admission into three groups:

1. **General workshop admission**
   - Lab rules
   - Safety facilities
   - Emergency exit route
   - Basic quiz
2. **Equipment awareness**
   - View core equipment risks and PPE requirements
   - No independent operation permission
3. **Equipment operation authorization**
   - Requires teacher/lab owner approval
   - Requires reviewed SOP and device-specific quiz

The app should avoid implying that passing the AR module alone authorizes a
student to operate high-risk equipment independently.

## Certificate Content

Minimum certificate fields:

- Certificate ID
- Lab ID and lab name
- Student display name and student identifier
- Completion percentage
- Completion timestamp
- Covered equipment IDs
- Verification payload or QR code

The current Unity version generates a local verification payload. A backend
verification URL should replace it before formal deployment.
