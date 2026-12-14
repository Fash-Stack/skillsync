# Manual test: real Mux upload (Development)

Goal: upload one small video file and see the lesson become `Ready`.
Time: about 10 minutes. You need a Mux account (free/test mode is fine).

## 1. Start the database

```powershell
docker compose up -d db
```

Postgres is on host port 5433.

## 2. Set secrets (never in appsettings.json)

Use user-secrets for the API project:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5433;Database=skillsync;Username=skillsync;Password=skillsync" --project src/SkillSync.Api
dotnet user-secrets set "Jwt:SecretKey" "<your base64 secret, at least 32 bytes>" --project src/SkillSync.Api
dotnet user-secrets set "Video:Provider" "Mux" --project src/SkillSync.Api
dotnet user-secrets set "Video:TokenId" "<from Mux dashboard > Access Tokens>" --project src/SkillSync.Api
dotnet user-secrets set "Video:TokenSecret" "<from Mux dashboard>" --project src/SkillSync.Api
dotnet user-secrets set "Video:CorsOrigin" "http://localhost:3000" --project src/SkillSync.Api
dotnet user-secrets set "Video:UseTestAssets" "true" --project src/SkillSync.Api
```

`Video:WebhookSigningSecret` comes in step 4 (the tunnel prints it).

## 3. Apply the migration

Just start the API once. Startup runs the Catalogue migration
(`20261213120000_AddRealMuxVideoIds`). Note: it drops the old Guid
`VideoAssetId` column, so old dev asset IDs are lost — expected.

```powershell
dotnet run --project src/SkillSync.Api
```

API runs at `http://localhost:5156` (Swagger at `/swagger`).
Check the log: no "Video:TokenId is missing" error.

## 4. Start the webhook tunnel (second terminal)

```powershell
mux webhooks listen --forward-to http://localhost:5156/video/webhook
```

It prints a signing secret. Set it and restart the API:

```powershell
dotnet user-secrets set "Video:WebhookSigningSecret" "<secret printed by the tunnel>" --project src/SkillSync.Api
```

Restart the API from step 3. Keep both terminals open.

## 5. Log in as instructor and prepare a lesson

In Swagger (`http://localhost:5156/swagger`):

1. `POST /auth/login` with the seeded dev instructor
   (`instructor@skillsync.local` / `Password1!`, unless you changed the
   `Seed:` config). Copy the access token.
2. Click **Authorize** and paste the token.
3. Create a draft course, add a section, add a **Video** lesson.
   Note the `courseId` and `lessonId`.

## 6. Create the upload link and upload the file

Call `POST /courses/{courseId}/lessons/{lessonId}/video/upload-link`:

```json
{ "fileType": "video/mp4", "fileSizeBytes": 1048576 }
```

Response contains `uploadId` and `uploadUrl`. Upload the file bytes
directly to that URL (this is what the browser will do later):

```powershell
curl.exe -X PUT --data-binary "@test.mp4" "<uploadUrl>"
```

Expect `200` from Mux.

## 7. See the lesson become Ready

1. The tunnel terminal shows `video.upload.asset_created`, then
   `video.asset.ready` events being forwarded.
2. Check the database:

```powershell
docker exec -it skillsync-db-1 psql -U skillsync -d skillsync -c 'SELECT "VideoStatus", "VideoUploadId", "VideoAssetId", "VideoPlaybackId", "VideoLengthSeconds" FROM catalogue."Lessons";'
```

`VideoStatus = 3` means **Ready**. Asset/playback IDs are real Mux IDs.
`VideoSizeBytes` stays empty — Mux does not provide a reliable size.

If the webhook tunnel was closed during upload, wait for the
reconciliation job (it checks by upload ID / asset ID periodically)
or restart the API and wait for the next cycle.

## Troubleshooting

| Symptom | Fix |
|---|---|
| API fails at startup naming `Video:TokenId` | Secret not set (step 2) or set on the wrong project |
| `401` in tunnel log | Wrong `Video:WebhookSigningSecret` — use the tunnel/Dashboard secret for this endpoint |
| Upload `PUT` fails with CORS in browser | `Video:CorsOrigin` must equal your UI origin exactly |
| Lesson stuck `Uploading` (1) | Tunnel not running, or file never arrived at Mux |
| Lesson stuck `Processing` (2) | Check the asset in the Mux dashboard; webhook `video.asset.errored` means Mux rejected the file |
