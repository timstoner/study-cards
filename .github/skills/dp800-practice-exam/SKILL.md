---
name: dp800-practice-exam
description: 'Create original Microsoft-style DP-800 practice questions, quizzes, and mock exams. Use for SQL AI Developer exam preparation, scenario questions, case studies, timed practice, grading, and study feedback.'
license: Complete terms in LICENSE.txt
---

# DP-800 practice exam

Create original practice questions for Exam DP-800: Developing AI-Enabled
Database Solutions. Use realistic scenarios that test decisions, not only
definitions. The questions are unofficial and do not predict the real exam.

## Set the scope

- Use the requested topic, question count, difficulty, format, and output path.
  If the user asks for an interactive quiz, present one question at a time.
- If the user asks for practice questions without a count, create five.
  If the user asks for a full mock exam without a count, create 40.
  If the user asks for a focused quiz, cover only the requested topics.
- Default to a self-study set with a separate answer key. In an interactive
  quiz, wait for the response before giving feedback and the next question.
  In a mock exam, withhold the answer key until the user submits answers or
  asks for it. Never claim that a chat interface enforces a timer.
- Answer in chat unless the user requests a file. If writing a file, use the
  requested format and location. Do not overwrite an existing file without
  permission. Do not create or import Anki cards unless the user requests them.
- If the user requests Anki cards, also follow the repository conventions and
  the SQL Server card skill when applicable. Keep exam scenarios distinct from
  short-recall cards unless the user explicitly requests scenario cards.

## Ground the exam

Read the current [DP-800 study guide](https://learn.microsoft.com/en-us/credentials/certifications/resources/study-guides/dp-800)
before creating questions. Record the guide's skills-effective date in the
output. Map every question to a specific current objective.
For a full mock exam, distribute questions across the current skill areas in
proportion to their published ranges. State the actual counts and any rounding.
Do not claim complete objective coverage from a small sample.

Read a specific Microsoft Learn feature page for each answer. Make sure that
the page supports the answer and any product, version, or preview limits.
Include a direct source link in each answer explanation. Use repository study
material for topic ideas, not as the sole authority for changing features.
If the guide or a required feature page is unavailable, state what could not be
checked. Do not label affected questions as current or verified.

## Write the questions

- Write new questions in your own words. Do not reproduce protected exam
  questions, dumps, or Microsoft practice assessment questions.
- State the product, version, environment, requirements, and constraints when
  they affect the answer. Include enough SQL, schema, data, and ordering rules
  to make code or result questions unambiguous.
- Prefer practical choices about design, security, performance, deployment,
  search, embeddings, and AI integration when they fit the requested scope.
  Use plausible wrong options that fail a stated requirement.
- State the task and number of choices to select. For single-choice items,
  provide one best answer. For multiple-choice items, state the exact number
  of correct choices. For ordering or matching, state the expected response
  format and whether each option can be reused.
- Use a mix of single-choice and multiple-choice questions when appropriate.
  Text-based ordering, matching, and shared-scenario case studies are also
  useful. Label these as approximations of interface interactions.
  Microsoft does not publish the exact formats for a specific exam.
- Give each question a unique number. Keep shared case study facts visible for
  every related question. Do not reveal an answer in another question.
- Review every option against the scenario. Remove ambiguity, unintended
  correct answers, unsupported claims, and cues that reveal the answer.

## Deliver and grade

For each question, show its number, scenario, task, and labeled options.
For a self-study set, put the answer key after all questions. In that key,
include the correct answer, the relevant objective, a short reason for the
answer, reasons the other options fail, and a supporting source link.

Before a mock exam starts, state the number of questions and the scoring rules.
Default to one point per question, awarded only for a complete correct answer.
For multi-select items, require the exact set with no extra selections.
For ordering and matching, require the complete correct sequence or mapping.
Give no negative points. This is a practice rule, not Microsoft's scoring.
If the user requests partial credit, define the points for each component before
the exam and apply that rule consistently.

When the user submits answers, grade every submitted response against the
original key. Mark omitted answers as unanswered. Report earned and possible
practice points, the percentage, and results by objective for attempted areas.
Show the correct answer, explanation, and source for each missed or unanswered
question. Suggest study priorities based on those results. Do not infer readiness
or a pass or fail result from the practice score. Microsoft uses scaled scores,
and 700 on its scale does not necessarily mean 70 percent correct.

## Gotchas

- Do not imply Microsoft authored, approved, or disclosed these questions.
- Do not promise specific exam question types, question counts, case studies,
  labs, timing, or topic distribution. Exam experiences can change.
- A proposed timer is a practice target, not an enforced exam clock. Use the
  current exam experience page when discussing official durations.
- Do not equate an unofficial percentage with the Microsoft scaled score.
- Never run SQL that changes data or objects without the user's permission.
- If source verification fails, disclose the gap rather than inventing a link.

## References

- [DP-800 study guide](https://learn.microsoft.com/en-us/credentials/certifications/resources/study-guides/dp-800)
- [Microsoft exam duration and experience](https://learn.microsoft.com/en-us/credentials/support/exam-duration-exam-experience)
- [Microsoft exam scoring](https://learn.microsoft.com/en-us/credentials/certifications/exam-scoring-reports)
- [Microsoft practice assessments](https://learn.microsoft.com/en-us/credentials/certifications/practice-assessments-for-microsoft-certifications)
- [Microsoft exam sandbox](https://aka.ms/examdemo)
