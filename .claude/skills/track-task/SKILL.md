---
name: track-task
description: >-
  Look up and update Project S epics, stories, and tasks in Notion using PJSE/PJSS/PJST identifiers. Use whenever the user mentions a task ID, needs Notion task metadata for commits or PRs, asks to update task status, branch, or PR link in Notion, or wants to list what is open — even if they don't explicitly say "Notion."
---

# Project S: Track Task (Notion MCP)

This skill **reads from and writes to Notion**. When the user asks to update a task, actually call the Notion MCP update tool — do not just describe which properties should change. Report the updated page URL and the properties that changed.

This skill owns the database IDs below. Other skills (`create-commit`, `open-pull-request`, `refine-task`) resolve pages through it instead of keeping their own copy.

**Precondition:** this skill needs a connected Notion MCP server (the `notion` server in `.mcp.json`). If no Notion MCP tool is available in the session, say so, name what the user has to connect, and stop — never answer from memory or invent page data. Callers continue without tracker metadata rather than blocking.

## Databases

All three live in the Project S teamspace.

| Prefix | Database | Data source                                         | Database URL                                                |
| :----- | :------- | :-------------------------------------------------- | :---------------------------------------------------------- |
| `PJSE` | Epics    | `collection://42b56d55-129b-8148-b7a6-000be6addc4d` | `https://app.notion.com/p/42b56d55129b8197a574e03a10193edd` |
| `PJSS` | Stories  | `collection://42b56d55-129b-811b-bec1-000bfcc96a90` | `https://app.notion.com/p/42b56d55129b81c0ae01e99aca1557ea` |
| `PJST` | Tasks    | `collection://42b56d55-129b-8185-82b1-000bd1cab0a3` | `https://app.notion.com/p/42b56d55129b81fda97dc8537d08e355` |

The hierarchy is Epic → Stories → Tasks. Relations are two-way: setting `Story` on a task also lists the task under that story's `Tasks`.

### Properties

| Property        | Epics | Stories | Tasks | Type                                                        |
| :-------------- | :---: | :-----: | :---: | :---------------------------------------------------------- |
| `Name`          |   x   |    x    |   x   | Title                                                       |
| `ID`            |   x   |    x    |   x   | Auto-increment, read-only. Query key: `userDefined:ID`      |
| `Status`        |   x   |    x    |   x   | `Not started`, `In progress`, `Done`, `Cancelled`           |
| `Priority`      |   x   |    x    |   x   | `Low`, `Medium`, `High`, `Critical`                         |
| `Assignee`      |   x   |    x    |   x   | Person                                                      |
| `Type`          |       |         |   x   | `Feature`, `Tech`, `Bug`                                    |
| `Branch`        |       |    x    |   x   | Text                                                        |
| `Pull Request`  |       |    x    |   x   | URL                                                         |
| `Story`         |       |         |   x   | Relation to Stories                                         |
| `Epic`          |       |    x    |       | Relation to Epics                                           |
| `Tasks`         |       |    x    |       | Relation to Tasks                                           |
| `Stories`       |   x   |         |       | Relation to Stories                                         |
| `Documentation` |   x   |         |       | Relation to GDD pages in the Documentation wiki             |
| `Progress`      |   x   |    x    |       | Formula, read-only (share of children with `Status` = Done) |

Never write `ID`, `Progress`, or the hidden helpers (`Done`, `Completed Tasks`, `Completed Stories`, `Tasks Number`, `Stories Number`). They are computed.

## Execution Workflow

1. **Resolve the ID** — take the `PJSE`/`PJSS`/`PJST` ID from the user, the branch name (`feat/PJST-12`), or the commit footers. The prefix picks the database; the number is the `ID` value.
2. **Query the database by ID** — do not use Notion search. Search reads an index that lags behind edits and can return stale titles or miss new pages. Query the data source from the table above in rows mode:

   ```json
   {
     "data": {
       "mode": "rows",
       "data_source_url": "collection://42b56d55-129b-8185-82b1-000bd1cab0a3",
       "filter": {
         "type": "group",
         "operator": "and",
         "filters": [
           {
             "type": "property",
             "property": "userDefined:ID",
             "propertyType": "auto_increment_id",
             "operator": "number_equals",
             "value": { "type": "exact", "value": 12 }
           }
         ]
       },
       "limit": 1
     }
   }
   ```

   The filter property must be `userDefined:ID`; plain `ID` is rejected.

3. **Fetch the page** — when the body is needed (acceptance criteria, Definition of Done), fetch the row's `url`.
4. **Apply updates** — when the request involves a change (branch, PR link, status, priority), call the Notion MCP update tool with the property names exactly as listed above.
5. **Verify and report** — fetch the page again, confirm the values landed, and report the page name, URL, and the properties that were written. A setter's response is not proof.

## Common Operations

| Request             | How                                                                                                        |
| :------------------ | :--------------------------------------------------------------------------------------------------------- |
| Look up `PJST-12`   | Rows query on Tasks with `userDefined:ID` = 12                                                             |
| Tasks of a story    | Fetch the story and read its `Tasks` relation, or query Tasks with a `relation_contains` filter on `Story` |
| What is in progress | Rows query with a `status_is` filter on `Status` = `In progress`                                           |
| Start a task        | Set `Status` = `In progress` and `Assignee` (see below); set `Branch` once the branch exists               |
| PR opened           | Set `Branch` and `Pull Request` on the task (and on the story when the PR delivers the whole story)        |
| PR merged           | Set the task's `Status` = `Done` only when the user confirms the merge                                     |
| Create a page       | Only when explicitly requested; templates and structure belong to `refine-task`                            |

**Assignee on start.** Every write that sets `Status` = `In progress` on an epic, story or task also fills `Assignee` with the Notion user the MCP runs as (`notion-get-self`), in the same update. When `Assignee` already holds that user, leave it. When it holds someone else, keep them and report it instead of overwriting.

## Extractable Information

| Property                      | Use For                     |
| :---------------------------- | :-------------------------- |
| `Name`                        | Commit subject, PR body     |
| `Type`                        | PR task-type section        |
| `Priority`                    | PR labels                   |
| Page body, Definition of Done | PR Definition of Done       |
| `url`                         | PR references, commit links |

## Safety Rules

- Do not guess page IDs — always query by `userDefined:ID` first.
- Do not assume property names beyond the table above. If a write is rejected, fetch the data source schema again; the user may have renamed a property.
- If the query returns no row, say the ID does not exist; do not fall back to a fuzzy search and pick the closest title.
- If task metadata is unavailable, say that the PR or commit text is a draft missing synced Notion data rather than inventing it.
- Do not delete or archive Notion pages, and do not overwrite non-empty properties with unrelated values, without explicit user approval.
- If a Notion MCP write fails, report the failure explicitly instead of implying the task was updated.
