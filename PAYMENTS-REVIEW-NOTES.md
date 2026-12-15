# Payments review notes — revisit before charging real money

Date: 2026-12-14 (Chunk 8 final review, report only — no code changed for this review)
Branch at review time: `feature/payments-overdue-job` (stacked on `feature/payments-outbox-worker`)
Status: **NOT YET FIXED.** Revisit this list before launch / before taking real payments.

## Most serious first

1. **HIGH — Currency is never sent to Paystack.**
   `PaystackGateway.cs:52` sends amount/email/reference/metadata only, no `currency`.
   Catalogue accepts any 3-letter currency (`CreateCourseValidator.cs:24`), `Money.cs:38` accepts any.
   Example: USD 1,000 course → student charged NGN 1,000 (account default) → webhook currency mismatch → PaymentNeedsReview.
   Fix direction: reject non-NGN in Payments, or send `currency` to Paystack.
   First check: do non-NGN courses exist in production? **Not sure.**

2. **HIGH, not sure — Signing-secret header format assumption.**
   `PaystackSignatureVerifier.cs:77` ignores `v1` values without a `:` (expects `v1=<prefix>:<hex>`; tests mirror this).
   If Paystack sends plain hex, every signing-mode webhook fails 401 and saves nothing.
   Action before launch: one real Paystack test-mode webhook; defensively accept both formats.

3. **MEDIUM — Two payable links for one instalment can both be paid (double charge).**
   New reference per attempt (`PaymentReference.cs:21`); links are never invalidated.
   Second payment → `PaymentNeedsReview` row, money captured, manual refund only.
   Related: **no refund feature exists** (`IPaymentGateway` has no refund method).

4. **MEDIUM — PaymentNeedsReview rows cannot be viewed or resolved.**
   Repository has only `StoreAsync` (`PaymentNeedsReviewRepository.cs:13`); no list/resolve endpoints, status never transitions.
   Money in review is invisible except in DB/logs. Needs a small admin list + resolve flow.

5. **MEDIUM-LOW — Legacy webhook fallback has no timestamp.**
   If `WebhookSigningSecret` is empty, verification falls back to legacy HMAC with no replay window
   (`PaystackSignatureVerifier.cs:31`). Misconfig silently downgrades security.
   Not sure which header mode the real Paystack account sends (open since Chunk 5).
   Suggestion: require signing secret at startup in Production if account supports it.

6. **LOW — Concurrent double-start returns raw conflict.**
   Sequential reuse works; racing double-start: DB partial-unique index prevents duplicate plans
   (`InstalmentPlanConfiguration.cs:53`) but loser gets `SaveConflict` instead of the existing plan
   (`StartInstalmentPlanHandler.cs:31`). No concurrent-start test.

7. **LOW — Worker exe runs no jobs.** `SkillSync.Worker/Program.cs:4` is heartbeat only.
   Outbox/overdue jobs run inside the API host. Document this so ops doesn't run the wrong process.

8. **LOW — Growth/perf (measure first, not sure of impact):**
   - `GetMyInstalments` loads all student plans, no pagination (`InstalmentReadQueries.cs:15`).
   - No `Instalments(Status, DueDate)` index for overdue query; outbox has only `ProcessedOnUtc` index.
   - Dead outbox rows and review rows are never purged/archived.
   - Slow outbox listener holds row locks during dispatch; no per-message timeout (future listeners must set timeouts).
   - Overdue job processes entire backlog in first run after downtime.
   - Huge price (> numeric(18,2)) fails with generic 500 instead of validation (`Money.cs` has no max).
   - `Money.Create` silently rounds >2dp inputs (`Money.cs:34`) — low real risk (Catalogue price is whole units).

## Deploy checklist reminder

- Check `payments.__EFMigrationsHistory` on existing databases: the Initial migration was renamed in an early commit
  (`20261212091048_InitialPaymentsSchema` contains `RetryCount`; earlier name was `20261212085450` without it).
  History mismatch = migration failure at startup.
- Newer migrations are separate files (`AddPaymentNeedsReview`, `AddOutboxNextAttemptAtUtc`) and apply at API startup
  via `PaymentsModule.InitializeAsync` (`Program.cs:136`). Never edit an already-applied migration again.

## Areas confirmed fine (with tests)

- Money split sums exactly, last part takes remainder; zero-part refused (`InstalmentPlanTests.cs:36,302`).
- Kobo conversion + long-range guard (`PaystackGatewayTests.cs:21,147`).
- Same webhook twice sequential + concurrent pays once (integration `PaymentsWebhookTests.cs:100,122`).
- Completed plan payment refused / goes to review (domain `:103`, handler `:189`).
- Webhook: raw-body HMAC-SHA512 constant-time, ±300s timestamp, 1 MB body cap, rate limit 300/min;
  logs contain reference/plan/reason only — no secret, email, or card data stored or logged.
- Endpoints: student role required, ownership enforced (foreign plan = 404), safe generic errors.
- Config: Fake blocked in Production, missing Paystack secret fails startup, no real secrets in tracked files.
- Architecture tests cover Payments fully (92 tests): layers, boundaries, contracts, migrations internal, secrets.
- Background jobs: outbox (backoff, dead-letter log, SKIP LOCKED, clean shutdown, TimeProvider) and
  overdue job (batches, conflict-skip, self-healing status) — unit + integration tests pass.

## Verified not a problem

- Early payment of a later instalment is refused by design (`PaymentOutOfOrder`) — product decision, not a bug.
- Overdue instalments remain payable.

## Missing tests worth adding

1. Concurrent double-start of a plan.
2. Non-NGN currency end-to-end charge.
3. Legacy-mode webhook replay behaviour (decision test).
4. Webhook rate-limit 429 test.
5. Overdue job cancellation/shutdown test.
6. Price overflow + Money rounding boundary tests.

## Suggested fix chunks (small, in order)

- **A. Money safety:** currency guard or currency param + signature format tolerance + tests;
  verify once with a real Paystack test-mode webhook.
- **B. Review queue MVP:** admin list + resolve endpoints for PaymentNeedsReview + tests.
- **C. Refunds:** Paystack refund in gateway; auto-refund already-paid double payments, manual otherwise.
- **D. Hardening:** concurrent-start reuse on conflict; production signing-secret requirement (if decided);
  pagination; indexes only if EXPLAIN proves need.
- **E. Docs:** README Payments setup — env vars (`Payments__Provider`, `Payments__Paystack__SecretKey`,
  `Payments__Paystack__WebhookSigningSecret`, `Payments__OverdueJob__*`), webhook tunnel steps,
  migration-history check, "jobs run in the API host, not the Worker exe". Add the same vars to `.env.example`.

## Test state at review time

Architecture 92, Catalogue 190, Identity 67, Payments 136, Integration 62 — 547 passed, 0 failed.
Build with CI=true: 0 warnings, 0 errors.
