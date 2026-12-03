# Taste

## Workflow
- Prefers a stacked-branch workflow: start implementing new work on top of unmerged PR branches instead of waiting for reviews/merges to land (e.g. asked to begin Catalogue implementation before the pending Identity PR merged). Confidence: 0.7
- Wants a commit checkpoint after each completed backlog item, but never push to the remote — the user explicitly said "don't push again I will be doing that myself"; leave commits staged and let the user review and push. Confidence: 0.95
- Dislikes rushing: work must be fully implemented and verified (build + tests clean, no leftover duplicates) before reporting it done — user pushed back hard on moving fast with bugs present ("why are you rushing, there are bugs in this thing"). Confidence: 0.75

## Code Style
- Follows the Identity module's file separation convention exactly in all modules: every command, response, handler, validator, and domain entity lives in its own file (no fat multi-type files); each endpoint gets its own file containing only its route, handler method, and request record. Confidence: 0.9
- Avoid source-generator-dependent constructs like `[GeneratedRegex]` partial methods — the user's IDE/compiler flags them before generation runs and they surfaced as build errors the user had to report; prefer plain explicit code (e.g. simple character/length checks) unless the pattern is already established in the repo. Confidence: 0.7
