# Video endpoints contract (for the UI)

Base URL is the API origin. JSON bodies. Error shape for normal
endpoints: RFC 9457 Problem with `title` = error code and `detail` =
message (see `ResultExtensions`).

## 1. Create upload link (instructor uploads a lesson video)

`POST /courses/{courseId}/lessons/{lessonId}/video/upload-link`

- Who: logged-in user with the **Instructor** role, and only the
  course owner. Course must be Draft.
- Request: `{ "fileType": "video/mp4", "fileSizeBytes": 123456 }`
  - `fileType` must be allowed (`video/mp4`, `video/quicktime`, `video/webm` by default)
  - `fileSizeBytes` must be > 0 and ≤ the server max (default 512 MB)
- Response `200`: `{ "uploadId": "...", "uploadUrl": "..." }`
  - The browser then uploads the file bytes with `PUT` directly to
    `uploadUrl` (Mux direct upload). Show progress from that PUT.
- Errors: `400` invalid file type/size (`Catalogue.InvalidVideoFileType`,
  `Catalogue.VideoFileTooLarge`), `401` no/invalid token, `403` not owner,
  `404` course/lesson not found or lesson is not a video lesson,
  `409` course not Draft, or video is `Processing` or `Ready`.
- You can call this again while the video is `Uploading` (for example after
  the user cancelled or left the page), and after `Failed`.
  - The new `uploadId` replaces the old one on the lesson, and the old
    asset/playback ids are cleared.
  - Webhook events that belong to an older upload id are ignored
    (`200`, no change). For asset events without an upload id, an event
    whose asset id differs from the lesson's asset id is ignored too.
    Limit: if the lesson has no asset id yet and the event has neither an
    upload id nor a known asset id, an old event cannot be told apart.
  - The API tries to cancel the old Mux upload after saving the new one.
    Cancelling only works while the old upload is still waiting; if it
    fails (for example `403`), you still get the new link.

## 2. Lesson video status (for the upload UI)

Status is part of the existing course detail response:
`GET /courses/{courseId}`. Access rules are listed below.

Each lesson now also has:

| Field | Type | Meaning |
|---|---|---|
| `videoStatus` | string or null | `None`, `Uploading`, `Processing`, `Ready`, `Failed`. Video lesson with no upload yet = `None`. Non-video lesson = `null` |
| `durationSeconds` | number or null | Video length in seconds. Set when Ready |
| `failureReason` | string or null | Only when `Failed`: `"Video processing failed."` |

Access rules:

- Only the course **owner** and **Admin** see real values.
- Everyone else (anonymous, student, other instructor): all three
  fields are `null`.
- The response never contains asset, upload, or playback IDs.
- Owner/Admin can read a **Draft** course detail (editor flow).
  Anonymous gets `404` for a draft.
- The endpoint sends `Cache-Control: no-store`. Never cache this
  response in the browser/app cache.

UI polling note:

- Poll `GET /courses/{courseId}` **every 5 seconds only while** a
  lesson is `Uploading` or `Processing`.
- Stop polling when the lesson is `Ready`, `Failed`, or `None`.
- Never expect `Ready` to go backwards.
- After `Failed`, or when a lesson stays `Uploading` with nobody
  uploading, the owner can request a new upload link (step 1) to restart.
- A lesson that stays `Uploading` is checked by the reconciliation job
  after 30 minutes: if Mux no longer knows the upload (`404`) or the upload
  timed out (Mux default: 1 hour), the lesson becomes `Failed`.

## 3. Free preview playback (public)

`GET /courses/{courseId}/lessons/{lessonId}/video/preview-play`

- Who: **anyone** (anonymous). Course must be Published.
- Response `200`: `{ "playUrl": "https://stream.mux.com/{playbackId}.m3u8" }`
  - Public playback URL. Play it with an HLS player (`<video>` +
    hls.js, or a Mux/React player).
- Errors: `404` course/lesson not found, `409`
  `Catalogue.CourseNotPublished`, `Catalogue.LessonNotFreePreview`
  (lesson is not a free preview — the API never returns a play URL
  or playback ID for paid lessons), `Catalogue.VideoNotReady`
  (video not Ready yet).
- The API exposes **no** playback ID field anywhere else. Paid-lesson
  playback (signed/entitled) is a separate future endpoint.

## 4. Mux webhook (not for the UI)

`POST /video/webhook` — called only by Mux. No JWT.
The UI must never call it. Responses (for Mux retries):
`200` ok/unknown/duplicate, `401` bad signature or timestamp older
than 24 hours, `413` body over 1 MB, `429` rate limited,
`500` other failure, `503` temporary failure (Mux retries).

## Error mapping (normal endpoints)

| HTTP | Meaning |
|---|---|
| 400 | Validation (bad file type/size) |
| 401 | Missing/invalid token |
| 403 | Authenticated but not allowed (not the owner) |
| 404 | Course/lesson/video not found |
| 409 | Wrong state (not Draft, not Published, not free preview, video not ready) |
| 500 | Everything else |
