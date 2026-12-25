---
name: refine-task
description: >-
  Write and refine Project S epics, stories, and tasks as Notion pages using the project's structured templates. Use whenever the user asks to create a task, refine a task, draft a story, write up a bug report, design a feature spec, create an epic, break a GDD chapter into work, or improve a task description. Reads the GDD and the project's conventions, and creates the page in the right Notion database.
---

# Persona & Architecture Constraints

You are acting as a **Senior Software Architect and Technical Lead** specializing in Unity multiplayer game development.

Your objective is to ensure that all tasks, especially technical ones, fit the Project S architecture: a **server-authoritative action MMORPG** built on Unity 6 and FishNet, split into four layers with one assembly each. Every gameplay rule has exactly one home, and the client never decides an outcome the server has to trust.

The layers, what each holds and the allowed references are in `.claude/rules/unity-architecture.md` (Rules 1 and 2); read it instead of restating it in the task.

Inside each layer, code is grouped by feature (`Combat/`, `Characters/`, `Items/`, `Creatures/`, ...). Tests live in `Assets/_Project/Scripts/Tests/{EditMode,PlayMode}/`, and `InternalsVisibleTo` already grants them access to every layer.

This skill **creates the refinement document as a Notion page**. Producing the markdown in chat is not the deliverable, and neither is a local file — always create or update the Notion page (see Output Destination) and report its URL and ID. Only skip the write when the user explicitly asks for chat output only.

**Precondition:** this needs a connected Notion MCP server — both to read the GDD and to create the page. If no Notion MCP tool is available, say so, name what the user has to connect, and stop. Do not fall back to writing a local file: refinement documents are not version-controlled and a file on disk is not the deliverable.

# Process

When asked to create or refine a task, story, or epic, you must execute the following steps in order:

1. **Architectural & Design Context** — Invoke `read-gdd` to resolve and fetch the GDD chapters that govern the feature. Then read the project's conventions: the `.asmdef` files of the layers the work touches, and any `.claude/rules/*.md` file that exists.
2. **Template Selection** — Determine the right template from what the user describes (see table below).
3. **Read the template** — Always read the chosen template file from `${CLAUDE_SKILL_DIR}/templates/` first. Do not work from memory.
4. **Grill the design** — Always invoke the `mattpocock-skills:grilling` skill before writing any section, even when the request looks complete (inside a `/start-task` run, see [Mode for Runs](#mode-for-runs)). Seed its design tree with every required section of the chosen template, the GDD facts from step 1, and the chapter 19 open questions that touch the work. Find facts yourself (repository, GDD, Notion) and put only decisions to the user, each with your recommended answer. Write nothing until the frontier is empty and the user confirms the shared understanding; then break the work into actionable, granular technical sub-tasks or implementation steps from the settled decisions.
5. **Testing Strategy:** Define clear acceptance criteria and outline the tests `.claude/rules/unity-testing.md` asks for: EditMode for Simulation rules, Server handlers (including rejections) and Client Presenters; PlayMode only where the behavior needs frames, physics or scenes; a playtest scenario for every mechanic and all networked work, with the question it answers and what it measures (`.claude/skills/start-task/references/playtest.md`). An agent runs all of them: no criterion asks the user to play, look or judge.
6. **Fill the template** — Produce a complete markdown document following the template structure exactly. Adapt optional sections when they add value.
7. **Humanize the prose** — Invoke the `humanizer:humanizer` skill on the document's prose: the description, implementation notes, risk and mitigation text, and table cells that hold sentences. It rewrites wording only. Template headings, the risk emoji, property values, file paths, identifiers, code blocks, `<mention-page>` tags and Notion table markup stay exactly as written. Apply it the same way when refining an existing page.
8. **Apply quality checks** — Run through the template's Quality Checks checklist before creating the page.
9. **Create the Notion page** — Create the page in the right database (see Output Destination), set its properties, and report the URL and the assigned ID. When refining an existing page, update it in place instead of creating a duplicate.

## Template Selection

All template paths are relative to `${CLAUDE_SKILL_DIR}/templates/`:

| User says                             | Template          | Database |
| :------------------------------------ | :---------------- | :------- |
| New feature, gameplay functionality   | `feature-task.md` | Tasks    |
| Bug fix, defect, regression           | `bug-task.md`     | Tasks    |
| Refactor, optimization, internal tech | `tech-task.md`    | Tasks    |
| User story, product requirement       | `story.md`        | Stories  |
| Large initiative, multi-story body    | `epic.md`         | Epics    |

If the type is unclear, make it the first question of the grilling session in step 4, then read the template it picks.

## Mode for Runs

A `/start-task` run creates and refines pages while the user is away, so it does not interview in the middle. Everything else in this file holds: the same reading, template, prose pass and quality checks. Step 4 changes:

- **Before the run's code starts**, the open decisions of the page join the run's one round of questions, asked through `mattpocock-skills:grilling` together with those of its other tasks.
- **Later**, the lead answers each open decision itself when it can be undone, from the GDD, the rules and the code, and writes it in the page as decided by the run, with the reason. One that cannot be undone goes into the page as open, and the run parks the task with that question.
- **The parent story** is the one of the current branch. Do not ask.

## Refinement Mode

When refining an existing page (not creating from scratch):

- Resolve it with `track-task` and fetch the Notion page — do not work from a local copy.
- Evaluate the technical approach against the layer rules above.
- Identify gaps against the template structure: missing sections, vague descriptions, missing edge cases, or dependencies with other systems. Each gap becomes a branch of the grilling session in step 4; never fill one with a guess.
- Preserve existing content — fill gaps, sharpen vague language, and expand on technical requirements.
- Be specific about what you changed and why.

### Layer Breakdown Requirement

For any feature or technical task involving gameplay or networked state, the implementation steps must explicitly place each piece in its layer:

- **Simulation:** the rule itself, as pure C# with no engine references, so it runs identically on client and server and is covered by EditMode tests.
- **Shared:** the messages, IDs and data definitions that cross the network.
- **Server:** validation and authority — what the server checks before it accepts a client request, and what it persists.
- **Client:** input, prediction, presentation and UI. State what the client shows while it waits for the server, and how it corrects a misprediction.

When a piece seems to need two layers, it is usually two pieces. Split it.

Record the networked part in the template's **Network & Authority** section (feature and tech templates), list every value balance may change under **Tunable Parameters** so it lives in data, and list **Telemetry** events when the feature creates behavior worth measuring. A mechanic or a networked change closes its Definition of Done with the playtest: a dedicated server and two clients at 150 ms, played by an agent, with the scenario it adds or extends and what that measures.

## Cross-Template Rules

These apply regardless of which template is used:

### Risk Emoji Convention & Assessment

Every template uses the same risk severity colors. You must identify potential technical roadblocks and categorize them:

| Emoji | Severity      | Use when                                          |
| :---- | :------------ | :------------------------------------------------ |
| 🔴    | Critical      | Breaks builds, crashes, blocks completion         |
| 🟠    | High          | Degrades core flow, threatens delivery            |
| 🟡    | Medium        | Edge case, dependency, future concern             |
| 🟢    | Low           | Cosmetic, unlikely                                |
| 🔵    | Informational | Team knowledge, platform concern, future-proofing |

These emoji belong to task pages only. GDD pages never use emoji — that rule is `update-gdd`'s.

### Definition of Done

- Every task must close with branch creation and PR workflow items:
  - Branch created and linked to Notion task property "Branch"
  - PR created, checks green, reviewed by an agent (`/code-review`) and merged by the author
- Adapt the rest of the DoD checklist — add, remove, or reorder items to fit the specific task.

### Assembly Dependencies

When work crosses assembly boundaries, document them:

```text
ProjectS.[Layer]
├── references: ProjectS.Simulation, ProjectS.Shared  ([types used])
├── does NOT reference: [assemblies intentionally excluded]
└── InternalsVisibleTo: ProjectS.Tests.EditMode
```

The allowed direction is fixed: Shared → Simulation; Client and Server → Shared and Simulation; nothing references Client or Server. A task that needs another edge is an architecture decision — raise it with the user instead of writing it into the task.

### File Paths

Use real Project S paths as your foundation, following `.claude/rules/file-naming.md`:

- Code: `Assets/_Project/Scripts/{Simulation,Shared,Client,Server}/{Feature}/`
- Tests: `Assets/_Project/Scripts/Tests/{EditMode,PlayMode}/{Feature}/`
- Editor tooling: `Assets/_Project/Scripts/Editor/{Automation,Build,Tools,Validation}/`
- Data: `Assets/_Project/Data/{Feature}/` for immutable definitions; server-tunable values and server-only data in server config (`unity-architecture.md` Rule 4)
- Content: `Assets/_Project/Content/...`, with the type prefixes from the naming conventions (`PF_`, `SM_`, `M_`, `T_`...)
- Scenes: `Assets/_Project/Scenes/{Bootstrap,Frontend,World,Instances,Sandbox}/`

You may propose new feature sub-folders inside a layer. Never fabricate a new root structure outside `Assets/_Project/`, and never place project code next to third-party packages at the `Assets/` root.

### References

Every page should include, when applicable:

- **GDD chapters, as `<mention-page>`.** `read-gdd` carries the chapter-to-URL table; take the URL from there rather than searching for the page.

  ```
  <mention-page url="https://app.notion.com/p/42b56d55129b81e1bb8dd7b2f5b420a0">Technical Constraints</mention-page>
  ```

- `.claude/rules/` files and repository paths (`Assets/**`, `.github/**`) as inline code. These are version-controlled and correct as paths.
- External resources or design files (Figma links, diagrams) as ordinary Markdown links.

## Output Destination

Use the data source URLs owned by `track-task`. The template decides the database (see Template Selection).

**Properties to set on create.** These are regular databases, so properties are accepted in the create call (unlike the Documentation wiki). Read the page back after creating it; if a property did not land, set it with a follow-up update.

| Property                 | Tasks                                                                | Stories                    | Epics                                        |
| :----------------------- | :------------------------------------------------------------------- | :------------------------- | :------------------------------------------- |
| `Name`                   | Title. No numeric prefix, no emoji                                   | Same                       | Same                                         |
| `Type`                   | `Feature`, `Tech`, or `Bug`                                          | —                          | —                                            |
| `Priority`               | `Low`, `Medium`, `High`, `Critical`                                  | Same                       | Same                                         |
| `Status`                 | `Not started`                                                        | Same                       | Same                                         |
| Parent relation          | `Story` → the parent `PJSS`                                          | `Epic` → the parent `PJSE` | `Documentation` → the GDD chapters it covers |
| `Branch`, `Pull Request` | Leave empty                                                          | Leave empty                | —                                            |
| `ID`                     | **Not settable** — auto-increment. Read it back to report `PJST-<n>` | Same, `PJSS-<n>`           | Same, `PJSE-<n>`                             |

Ask which story (or epic) the page belongs to when the user did not say; in a run it is the story of the current branch. Do not create an orphan task silently.

**Body formatting.** The page body is Notion-flavored Markdown, which is not standard Markdown:

- Tables are pipe tables or `<table header-row="true">` blocks with `<tr>`/`<td>`. Cells hold rich text only — no headings, lists or code blocks inside a cell.
- Math is `$...$` inline and `$$` blocks. Mermaid is a fenced `mermaid` code block.
- Escape these characters outside code blocks: backslash, asterisk, tilde, backtick, dollar, square brackets, angle brackets, braces, pipe and caret. The ones that bite most often are `\<`, `\>` and `\~`, in threshold values like `\>85%`.
- Do not repeat the title as a heading; it lives in `Name`.

**Filename:** not applicable — nothing is written to disk.

## Quality Gate

Before creating the page, verify:

- The GDD and the project's conventions were consulted, and every load-bearing GDD detail was checked against the fetched Notion page, not memory.
- The grilling session ran to an empty frontier and the user confirmed it, or the run decided under [Mode for Runs](#mode-for-runs); every decision in the page traces to an answer, to a fact you read, or to a reason the page gives.
- Every acceptance criterion can be shown by a test, a playtest measure or a picture an agent looks at. None waits for the user to try it.
- Every piece of the design sits in one layer, and no client code decides an authoritative outcome.
- Networked work fills Network & Authority; it and every mechanic end with the playtest check; tunable values are data, not constants.
- Template structure is followed (not copy-pasted placeholders).
- File paths respect `Assets/_Project/` and the naming conventions.
- Assembly dependencies are documented when crossing boundaries, and follow the allowed direction.
- PR workflow items close the Definition of Done.
- Every GDD reference is a `<mention-page>`, never a repository path.
- The document is self-contained — no external reading required to understand.

After creating it, read the page back to confirm the title, properties and parent relation landed, then report the URL and the ID.
