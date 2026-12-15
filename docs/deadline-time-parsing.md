# Deadlines — language moved into the model, code verifies evidence

## Problem

The first reviewer case (`17:00` moved to `11:00.`) came from a regex that rejected a clock time before a sentence period. Fixing that exposed a deeper issue: a stress run on eight realistic formulations produced seven wrong deadlines.

- `12:00 PM → 3:00 PM` returned `03:00` while the draft said `3:00 PM`.
- `Срок перенесли с 12:00 на 15:00, а встречу — на 17:00` returned `17:00`.
- `Срок сдвинули на 16:00`, `Deadline pushed to 16:00` and `скорректирован` were missed by the move-cue word list.
- `до 22 декабря … того же дня` lost the absolute date.

Adding more regexes and cue words would chase an open-ended language space; a legal deadline error silently changes task priority.

## Root Cause

`Deadlines.Resolve` treated a list of `H:mm` tokens plus a list of move-cue words as an authority over the model's structured answer. That is language understanding implemented as rules: AM/PM markers, day parts, multiple clauses, dates and relative days were outside the rules, so the code overwrote a correct model answer with a wrong extracted number. The draft path never ran that code, which is why the draft and the card disagreed.

## Solution

- The analyst now returns `DeadlineTime`, `DeadlineDate` (ISO) and `DeadlineEvidence` — the exact words establishing the deadline currently in force.
- `OutputValidator` requires the quote to exist verbatim in the thread, to be short, to parse to the reported time (including `3:00 PM`, `11:00 вечера`, `12 AM`) and to carry a plausible date. Failures use the existing repair round and paid-model fallback.
- `Mail/DeadlineEvidence.cs` parses numbers only inside the quote; a meeting time after `, а встречу` is excluded. `Deadlines.Resolve` computes date + time and flags unconfirmed cases.
- The verified deadline is sent with the draft request, re-verified on the server and injected into the writer prompt, so the card and the draft cannot disagree.
- Sorting is by absolute `(DateOnly, TimeOnly)`; the UI shows a date when it is not today and an explicit «Проверить срок» badge when confidence is low.
- `microsoft/microsoft-decision-1.1` through OpenRouter's Decisions API classifies commitments in drafts and checks quote support in one batched request per summary. It returns calibrated probabilities, not text; regex lists were removed from this path. Thresholds: `<0.2` no flag, `0.2–0.8` review, `>0.8` block/rewrite. Failures surface as `502` with «Повторить».

## Files Changed

- `src/Slgtr/Slgtr/Agent/Analysis.cs`, `Prompts.cs`, `OutputValidator.cs`, `DecisionVerifier.cs`, `MailAgents.cs`, `LlmOptions.cs`
- `src/Slgtr/Slgtr/Mail/DeadlineEvidence.cs`, `Deadlines.cs`, `SummaryBuilder.cs`
- `src/Slgtr/Slgtr/Services/MailService.cs`, `Endpoints/ApiEndpoints.cs`, `Program.cs`
- `src/Slgtr/Slgtr.Client/Contracts/Contracts.cs`, `Pages/Home.razor`, `Components/TaskCard.razor`, `DraftPanel.razor`, `ReminderToasts.razor`, `Services/ReminderService.cs`, `wwwroot/app.css`
- `tests/Slgtr.Tests/*`, `README.md`

## Test Coverage

- `DeadlineEvidenceTests` — 24-hour, 12-hour, Russian day parts, seconds fragments, clause splitting, verbatim quotes.
- `DeadlinesTests` — reported reviewer cases, `12:00 PM → 3:00 PM`, repeated moves, ISO dates, unparseable evidence.
- `OutputValidatorTests` — missing/invented/mismatched evidence, implausible dates.
- `SummaryBuilderTests` — absolute-date ordering, low-confidence flag, original acceptance order.
- `DecisionVerifierTests` — thresholds, batch parsing, key isolation.
- Realistic API checks on the local and public deployments: the seven formerly failing formulations, the original ТЗ sample, drafts with the verified deadline, and the commitment-classifier probes.

## Prevention

- The language boundary is a typed contract with evidence, not a growing list of patterns.
- Every new deadline formulation goes into `DeadlineEvidenceTests` and a live API scenario before a model or provider change ships.
- Ambiguity is shown to the user; the code never silently guesses a date from an unsupported phrase.
