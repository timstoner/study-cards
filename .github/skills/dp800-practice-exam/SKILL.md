---
name: dp800-practice-exam
description: 'Create original DP-800 multiple-choice mock exams and practice quizzes. Use for SQL AI Developer exam preparation, single-select and multi-select questions, case studies, timed practice, and grading.'
license: Complete terms in LICENSE.txt
---

# DP-800 practice exam

Use this skill for mock exams and practice quizzes for Exam DP-800:
Developing AI-Enabled Database Solutions. Use realistic scenarios that test
decisions, not only definitions. The questions are unofficial and do not
predict the real exam.

## Set the scope

- Use the requested topic, question count, difficulty, format, and output path.
  If the user asks for an interactive quiz, present one question at a time.
- If the user asks for practice questions without a count, create five.
  If the user asks for a full mock exam without a count, create 40.
  If the user asks for a focused quiz, cover only the requested topics.
- Use only questions with labeled choices in a mock exam. Mix single-select
  questions (one answer) and multi-select questions (more than one answer).
  Use the same formats for questions within a case study. Include other
  formats only if the user requests them.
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

1. Read the [DP-800 study guide](https://learn.microsoft.com/en-us/credentials/certifications/resources/study-guides/dp-800)
   before writing questions. Use the outline in effect on the exam date.
   If the user gives no exam date, use today's date. Record the outline's
   effective date in the output. If the guide shows a future outline, look for
   the applicable version in official sources. If no applicable version is
   available, disclose the gap before using any other outline. Label any
   agreed fallback with its actual effective date.
2. Read [Microsoft exam duration and experience](https://learn.microsoft.com/en-us/credentials/support/exam-duration-exam-experience)
   for public examples of multiple-choice questions, case studies, and review.
   Use the [exam sandbox](https://aka.ms/examdemo) as an interface reference.
   Use the [DP-800 Practice Assessment](https://aka.ms/DP800-PA) only as an
   optional style reference. Do not assume its length, complexity, or mix of
   formats matches the exam.
3. Assign each question to one primary objective in the applicable outline.
   For a full mock exam, choose question counts that fit the published ranges
   and add up to the requested total. If rounding prevents that, report the
   difference. State the actual counts by skill area without exposing
   individual question mappings before submission.
4. Read a specific Microsoft Learn feature page for each answer. Make sure
   that it supports the answer for the stated product, version, and release
   status. Prefer generally available features. Use preview features only
   when relevant to the outline, and identify their status. If no source
   supports an item, replace it or disclose the gap. Use repository study
   material for topic ideas, not as the authority for product behavior.

## Write the questions

- Write original scenarios, options, and explanations. Do not use live or
  recalled exam items, unauthorized question collections, or copies or close
  rewrites of Microsoft practice or sandbox items.
- State the product, version, environment, requirements, and constraints when
  they affect the answer. Include enough SQL, schema, data, and ordering rules
  to make code or result questions unambiguous.
- Prefer practical choices about design, security, performance, deployment,
  search, embeddings, and AI integration when they fit the requested scope.
  Use plausible wrong options that fail a stated requirement.
- Use `Select one answer.` or state the exact number, such as
  `Select two answers.` For single-select items, provide one best answer.
  For multi-select items, make the required set the only one that fits.
- Test job decisions with constraints or evidence that affect the answer.
  Use sources such as short SQL snippets, schemas, plans, or requirements.
  Use wrong options that reflect realistic mistakes. Keep options similar
  in length and detail. Vary the position of correct choices.
- If the user requests ordering or matching, label it as a text simulation.
  State the expected response format and whether each option can be reused.
- Give each question a unique number. Keep shared case study facts visible for
  every related question. Do not reveal an answer in another question.
- Review every option against the scenario. Remove ambiguity, unintended
  correct answers, unsupported claims, and cues that reveal the answer.

## Deliver and grade

For each question, show its number, scenario, task, and labeled options.
Before delivery, record the final key against the displayed question numbers
and choice letters. For each item, include the correct choices, primary
objective, reason for each choice, and a direct Microsoft Learn source link.
For self-study, put the key after all questions. For a mock exam, keep it out
of the question output. Do not include hints, explanations, or links that
reveal answers before submission.

Before a mock exam starts, state the question count, review and scoring rules,
and response format, such as `1:B, 2:A,D, 3:skip`. If the user asks for timed
practice, give a self-managed time target. If simulating official breaks,
state that the timer continues and that previously viewed questions are no
longer eligible for review. Explain that chat cannot enforce either rule.
Default to one point per question, awarded only for a complete correct answer.
For multi-select items, require the exact set with no extra selections.
For ordering and matching, require the complete correct sequence or mapping.
Give no negative points. This is a practice rule, not Microsoft's scoring.
If the user requests partial credit, define the points for each component before
the exam and apply that rule consistently.

When the user submits answers, grade every submitted response against the
original key. Mark omitted answers as unanswered. Report earned and possible
practice points, the percentage, and results by objective for assessed areas.
Show the correct answer, explanation, and source for each missed or unanswered
question. Suggest study priorities based on those results. Do not infer readiness
or a pass or fail result from the practice score. Microsoft uses scaled scores,
and 700 on its scale does not necessarily mean 70 percent correct.

## Gotchas

- Do not imply Microsoft authored, approved, or disclosed these questions.
- Use this skill for practice only. Do not assist during a live exam.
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
- [Microsoft Certification Exam Candidate Agreement](https://learn.microsoft.com/en-us/credentials/support/certification-exam-candidate-agreement)
- [Microsoft practice assessments](https://learn.microsoft.com/en-us/credentials/certifications/practice-assessments-for-microsoft-certifications)
- [DP-800 Practice Assessment](https://aka.ms/DP800-PA)
- [Microsoft exam sandbox](https://aka.ms/examdemo)
