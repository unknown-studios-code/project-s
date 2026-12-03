---
name: update-gdd
description: >-
  Edit the Project S Game Design Document in the Notion Documentation wiki — change a chapter's design, add or rename a Glossary term, record a risk or open question, move a system out of the backlog, bump the GDD version, add a chapter, or check a chapter for drift against the repository. Use whenever the user asks to change, fix, extend, review or version the GDD, or when a decision made in conversation should be written into it.
---

# Project S: Update the GDD

This skill **edits the Notion pages**. A proposed diff in chat is not the deliverable: make the change through the Notion MCP, read it back, and report what changed. Only stop at a proposal when the user asks for one.

The GDD is 23 pages in the Documentation wiki. `read-gdd` carries the chapter table (number, what each chapter governs, URL); resolve pages through it rather than searching.

**Precondition:** this needs a connected Notion MCP server. Without one, say the GDD is unreachable and stop. Do not stage the change as a local file to upload later — there is no copy in the repository, and a file on disk is not the deliverable.

## Where a Change Belongs

Every fact has one owning chapter. Put it there and cross-reference it from elsewhere with a mention, never by copying it.

| The change is                                | It goes to                                                                                   |
| :------------------------------------------- | :------------------------------------------------------------------------------------------- |
| A rule or parameter of a designed system     | The chapter that governs it (Governs column in `read-gdd`)                                   |
| A new term, or a renamed one                 | **98 Glossary** first, then every chapter that uses it. The Glossary is the naming authority |
| An unresolved decision or a new risk         | **19 Risks and Open Questions**                                                              |
| A system that is needed but not designed yet | **20 Systems Backlog**, with its intent and the milestone it is due by                       |
| A backlog system that is now designed        | Its governing chapter, and remove the row from 20 in the same pass                           |
| An answered open question                    | The governing chapter, and remove or close the question in 19 in the same pass               |
| A source or precedent                        | **99 References**                                                                            |
| A change to scope, milestones or budget      | **18 Production Roadmap and Budget**                                                         |
| Something that contradicts a pillar          | Stop and ask. **01 Vision, Pillars and Non-Goals** wins until the user changes it            |

Numbers, costs and balance values come from the user or from the chapter that already owns them. Never invent one to fill a gap; leave it as an open question in 19 instead.

## Writing Rules

- **English only.** The English pages are canonical. If a Portuguese page covers the same chapter, say it is now out of date; translate it only when asked.
- **No emoji anywhere in the GDD.** Not in headings, tables, callouts or diagrams. The document's tone is deliberately sober. (Task pages and PR templates use emoji; the GDD does not.)
- **Diagrams are Mermaid** fences, plain, with no theme init block — match the diagrams already in the GDD. Keep node labels in double quotes.
- **Cross-references are mentions**: `<mention-page url="…">Chapter Title</mention-page>`. Never a repository path, never a bare URL in prose.
- **Mark intent as intent.** Something planned but not decided is written as a hypothesis or listed in 19, not stated as a rule.
- **Keep the author's voice and structure.** Prefer a targeted `update_content` search-and-replace over replacing the whole page. Keep heading depth, table layout and the order of sections.
- **Humanize new prose** with the `humanizer:humanizer` skill before writing it. It rewrites wording only; terms, numbers, mentions, tables and diagrams stay exactly as they are.

### Notion-Flavored Markdown

- Keep the table format the page already uses; the GDD pages use pipe tables. Cells hold rich text only — no headings, lists or code blocks inside a cell.
- Escape these characters outside code blocks: backslash, asterisk, tilde, backtick, dollar, square brackets, angle brackets, braces, pipe and caret. The ones that bite most often are `\<`, `\>` and `\~`, in values like `\>85%` and `\~30 days`.
- Do not repeat the chapter title as a heading; it lives in the page's `Page` property.

## Page Header

Every chapter starts with the same header table:

| Field         | Value                                     |
| :------------ | :---------------------------------------- |
| Status        | `Draft v0.3` — the GDD version, see below |
| Last updated  | The date of the last edit, `YYYY-MM-DD`   |
| Related pages | Mentions of the chapters it depends on    |

On every edit, set **Last updated** to today's date on each page you changed, and add a mention to **Related pages** when the edit creates a new dependency.

## Versioning

The GDD has **one version for the whole document**. It appears in two places, and they must always agree:

- The `Status` row of all 23 pages (`Draft v0.3`).
- The callout at the top of the wiki home page (`GDD draft v0.3 · ... · Last reviewed <date>`), at `https://app.notion.com/p/42b56d55129b806db8dfd39762b1d5eb`.

Rules:

- An ordinary edit does not change the version.
- Bump it only when the user asks, usually at the end of a revision round. Bump the minor number (`v0.3` → `v0.4`) unless the user names another.
- A bump updates **all 23 pages and the home page in the same pass**, plus the home page's `Last reviewed` date. A GDD with two versions in it is a defect.
- After a bump, fetch every page and the home page and confirm each shows the new version before reporting it done.

## Adding, Renaming or Removing a Chapter

The chapter set is fixed. Extend an existing chapter before proposing a new one, and create, rename or remove a chapter only when the user approves it.

When the user approves a **new chapter**:

1. Create the page with the wiki page URL as its parent page (`https://app.notion.com/p/42b56d55129b806db8dfd39762b1d5eb`), not the data source. Properties sent in the create call are silently dropped in this wiki.
2. Set the properties in a follow-up update: `Page` (title), `Tags` (existing options only — ask before adding a new option), `Language` = `English`, `Order` = the next free number from 21 up. 98 and 99 stay reserved for Glossary and References.
3. Start the body with the page header table, using the current version.
4. Add the chapter to the wiki home page: the matching area callout, and the "Page list (sidebar order)" toggle in `Order` position.
5. Add it to `00 Overview`'s document map and to the chapter table in `read-gdd` (`.claude/skills/read-gdd/SKILL.md` in the repository).

A **rename** updates the `Page` property, every mention text that names the old title, the home page, the Overview's document map and `read-gdd`. Never delete a chapter; ask the user.

Do not change the wiki's views or the visibility of `Order` — it is hidden on purpose.

## Drift Against the Repository

**16 Technical Constraints** describes the stack and the code architecture, so it is the chapter most likely to drift. When asked to check it, compare it against:

- `Packages/manifest.json` — the package set and versions.
- The `.asmdef` files under `Assets/_Project/Scripts/` — the layers (`Simulation`, `Shared`, `Client`, `Server`) and their references.
- `.claude/rules/file-naming.md` — asset and file naming rules.
- `.github/workflows/` — the build targets (Windows and macOS clients, Linux dedicated server).

Report every mismatch before fixing anything, with a recommendation for each: update the chapter, or flag the code as not conforming to the design. Do not edit code from this skill.

## Approach

1. Resolve the owning chapter with `read-gdd` and fetch it. Fetch neighbours when the change touches a boundary, and the Glossary when it touches a term.
2. For anything beyond a typo, show the user the intended change (chapter, section, before and after) and get a yes before writing.
3. Make targeted edits, following the Writing Rules above.
4. Update cross-references in both directions when content moves, and the paired chapters (19, 20, 98) the routing table names.
5. Set **Last updated** on each changed page.
6. Read every edited section back. A setter's response is not proof.

## Output

- The URL of every page edited.
- A **Changes** list: chapter → what changed → why.
- A **Drift report**, when checking against the repository: documented vs actual, per mismatch, with a recommendation.
- An **Open questions** list for design decisions only the user can make.
