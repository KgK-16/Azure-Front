# Azure Front shared workspace

Publish a version and its documentation to [Azure Front on GitHub](https://github.com/KgK-16/Azure-Front) only when the user explicitly requests publication of that version. Each new upload requires a fresh request. Never push, publish tags or create releases automatically.

Use English for all project content, including code, comments, file names, game text, tests, tools and documentation. Discuss planning in the user's language. Write execution briefs, Executor reports and all project records in English. For continuations, use solution-recall and a focused `python -B -X utf8 C:/Assistant/search.py "Azure Front topic" --solutions` query. Verify results against the project. Avoid loading entire chat histories.

## Start every task

Read the [Planner and Executor workflow](Docs/START.md) before acting. Both accounts support both roles for visual and technical work. The user's request determines your role. A request to prepare a prompt means Planner. An instruction to implement or resume an approved task means Executor. Keep the assigned role until the user changes it. If the intent is unclear, ask before editing.

## Project rules

1. Read [the index](Docs/START.md) and the relevant Docs/Areas/NN.md. Follow only the dependencies you need. Check the current files each time. Code, settings and reproducible tests establish behavior. Distinguish approved design from proposals.
2. Before editing, run `git status --short` and `python -B -X utf8 Tools/CheckDocs.py`. All chats share this directory. Preserve other edits, reread shared files before writing and avoid concurrent Unity instances on this project. Leave the separate My project/ directory alone. Stage only intentional changes.
3. Check both ends of any changed contract and report dependencies. Pause only the conflicting part of incompatible concurrent edits. Do not automatically assign work to other chats.
4. Update affected area notes and verification after behavior changes. Update Docs/Design.md for rules, README.md for controls or launch, Docs/START.md for scope and version. Keep comments short. For non-obvious tradeoffs, link the relevant Docs/Decisions/*.md from the code using a repository-relative path. Record rationale, test conditions, results and remaining uncertainty.
5. Review the diff and new files. Confirm only reviewed areas as described in Docs/START.md. For advice without edits, leave documentation and fingerprints unchanged. After substantive work retain only verified reusable findings in the existing topical record in C:/Assistant/Solutions.
6. For game changes deliver Builds/Windows/Azure Front.exe with companion files using LabBuild.Windows. Documentation-only changes need no build.
7. Do not prescribe or run routine tests, playthroughs, benchmarks or captures. Test only on explicit request or to diagnose a concrete failure. Test procedures in area notes and older briefs are optional. Report only what was actually observed.
