-- Backfills the Student role for existing users that have no role at all.
-- Safe to run more than once: it only inserts the Student role when missing and
-- only links users that currently have zero roles (Admin/Instructor are kept).
-- Review this script before running it against a database.
BEGIN;

INSERT INTO identity."AspNetRoles" ("Id", "Name", "NormalizedName", "ConcurrencyStamp")
SELECT gen_random_uuid(), 'Student', 'STUDENT', gen_random_uuid()::text
WHERE NOT EXISTS (
    SELECT 1
    FROM identity."AspNetRoles"
    WHERE "NormalizedName" = 'STUDENT'
);

INSERT INTO identity."AspNetUserRoles" ("UserId", "RoleId")
SELECT users."Id", student_role."Id"
FROM identity."AspNetUsers" AS users
CROSS JOIN identity."AspNetRoles" AS student_role
WHERE student_role."NormalizedName" = 'STUDENT'
  AND NOT EXISTS (
      SELECT 1
      FROM identity."AspNetUserRoles" AS existing_role
      WHERE existing_role."UserId" = users."Id"
  );

COMMIT;
