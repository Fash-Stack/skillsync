-- Marks existing users as email-confirmed before the new
-- email-confirmation flow is enabled. Run once against the target database.
UPDATE identity."AspNetUsers"
SET "EmailConfirmed" = TRUE
WHERE "EmailConfirmed" = FALSE;
