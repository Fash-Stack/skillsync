# SkillSync

.NET 10 API. Solution: `SkillSync.slnx`.

## Video (Mux)

Lesson videos use direct uploads to Mux. The API creates an upload URL,
the browser uploads the file straight to Mux, and Mux tells us the result
with webhooks. Real provider IDs are stored on the lesson
(`VideoUploadId`, `VideoAssetId`, `VideoPlaybackId`) — nothing is hashed.

Status flow (a lesson never moves backwards):

```text
None/Failed -> Uploading -> Processing -> Ready
                         \-> Ready        (ready webhook arrived first)
                         \-> Failed
Ready is terminal for webhook events.
```

Free-preview playback is public:
`https://stream.mux.com/{playbackId}.m3u8`. The API only returns that
URL for lessons marked as free previews. File size is stored only when
Mux provides it (currently it does not, so size stays `null`).

### Configuration

Fake is the default provider and is blocked in production. Use Mux via
environment variables or user-secrets. Never put secrets in
`appsettings*.json` or source code.

| Setting | Env var | Notes |
|---|---|---|
| `Video:Provider` | `Video__Provider` | `Fake` (default) or `Mux` |
| `Video:TokenId` | `Video__TokenId` | Mux token ID |
| `Video:TokenSecret` | `Video__TokenSecret` | Mux token secret (Basic auth is built as `base64(tokenId:tokenSecret)`) |
| `Video:WebhookSigningSecret` | `Video__WebhookSigningSecret` | Per-endpoint signing secret from the Mux dashboard |
| `Video:CorsOrigin` | `Video__CorsOrigin` | Required for Mux direct uploads |
| `Video:UseTestAssets` | `Video__UseTestAssets` | Development only: sends `test: true` on uploads; rejected in production |

Mux mode fails at startup with a clear error when any required setting
above is missing.

### Webhook

- Endpoint: `POST /video/webhook`, no JWT, rate limited, 1 MB body limit.
- Signature: `Mux-Signature: t=...,v1=...`, HMAC-SHA256 over
  `"{t}.{rawBody}"`, compared in constant time.
- Timestamp: Mux SDKs allow 5 minutes, but Mux retries deliveries for
  24 hours and its docs do not say retries are re-signed. We verify the
  signature always and log stale timestamps instead of rejecting them,
  so a late retry after a temporary error is not lost.
- Responses: bad signature `401`, temporary database error `503`
  (Mux retries), unknown lesson/event/duplicate `200`, anything else
  `500`.
- Handled events: `video.upload.asset_created`, `video.asset.ready`
  (also saves asset/playback IDs and works if it arrives first),
  `video.asset.errored`, `video.upload.errored`.

### Local development with Mux

1. Set the env vars above (see `.env.example`).
2. Expose your local API to Mux, for example:
   `mux webhooks listen --forward-to http://localhost:XXXX/video/webhook`
   or any tunnel (ngrok/cloudflared) that forwards to the API port.
   Use the signing secret printed by the tunnel/CLI flow for
   `Video__WebhookSigningSecret` in local development.
3. In the Mux dashboard, create a webhook for this endpoint URL in the
   matching environment. Copy its signing secret into
   `Video__WebhookSigningSecret` (dashboard secrets and CLI secrets differ).

### Docker

`docker compose up api` passes `Video__*` values through from `.env`
(see `.env.example`); they default to the Fake provider.
