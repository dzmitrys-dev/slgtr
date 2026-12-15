# Deadlines — rescheduled time hidden by a sentence period

## Problem

A reviewer reproduced two cases in a single thread:

- `Нужны замечания по проекту договора к 17:00 сегодня.` then `Срок по замечаниям перенесли с 17:00 на 11:00.` — the summary kept **17:00** while the draft correctly used **11:00**.
- `с 12:00 на 16:00.` — the old deadline survived; deleting the final period made the new one appear.

The mismatch changed task priority and could make a legal team miss a deadline.

## Root Cause

`Deadlines.ClockTime` used the lookahead `(?![\d:.])` to avoid matching clock-like fragments inside longer numbers. That also rejected a perfectly normal clock time followed by sentence punctuation: in `на 11:00.` the next character is `.`, so `Mentioned()` returned only `[17:00]`.

`SummaryBuilder` passes the model's `DeadlineTime` (11:00) to `Deadlines.Resolve`. Because 11:00 was absent from the extracted mentions, `Resolve` treated it as invented and "corrected" it to the last visible mention — 17:00. The draft path never applies `Resolve`; the model read the sentence naturally and wrote 11:00. Hence the divergence between the two features with one shared root cause in the regex, not model variance.

A second gap surfaced during investigation: when the model reported any earlier mention after several reschedules, `Resolve` accepted it, so `17:00 → 11:00 → 16:00` could still yield 11:00.

## Solution

- The lookahead is now `(?![\d:]|\.\d)`: a dot is accepted as sentence punctuation and rejected only when it starts fractional seconds (`14:00.30`).
- `Resolve` gives priority to the last clock time in the sentence with an explicit move cue (`перенес…`, `moved`, `rescheduled`, `postponed`, …) from the last move email. That time wins even if the model reports an earlier mention; a meeting time in another sentence or another email does not override it.

## Files Changed

- `src/Slgtr/Slgtr/Mail/Deadlines.cs`
- `tests/Slgtr.Tests/DeadlinesTests.cs`
- `src/Slgtr/Slgtr/Agent/LlmOptions.cs` (primary model switched to `deepseek/deepseek-v4.1-flash-1214` after A/B testing)
- `README.md`

## Test Coverage

- Regression test: `tests/Slgtr.Tests/DeadlinesTests.cs::Trailing_period_after_rescheduled_time_does_not_hide_the_new_deadline`
- `Second_reported_case_keeps_the_new_deadline_after_a_period`
- `Mentioned_accepts_a_clock_time_before_sentence_punctuation` (dot, comma, `!`, `?`, `)`, `;`)
- `Mentioned_does_not_treat_a_clock_with_seconds_as_a_deadline`
- `Repeated_move_wins_over_an_earlier_time_reported_by_the_model` (RU and EN)
- `A_later_unrelated_time_does_not_override_the_rescheduled_deadline`
- `A_meeting_time_later_in_the_move_email_does_not_become_the_deadline`

Four failing cases were observed RED before their fixes; the full suite is GREEN (68 tests). The live API reproduced the original mismatch (summary 17:00 / draft "к 11:00") before the fix and agreed on 11:00 afterwards.

## Prevention

- Keep the punctuation matrix in the test suite; it is the exact class of input that escaped review.
- Deadline arithmetic stays in plain C# with real letters as input, so model changes cannot reintroduce it.
- Dates (`до 15 декабря`) are still not modelled — only time of day is. Treat date-bearing threads as a known limitation and extend the contract with an absolute deadline before relying on them.
