---
name: read-gdd
description: >-
  Resolve a Project S Game Design Document chapter to its Notion page and fetch it. Use whenever design intent is needed — combat, progression, Uniques, crafting, economy, PvP zones, Guilds, endgame, the Aegis, social systems, art and audio, monetization, technical constraints, live ops and compliance, roadmap, risks, backlog, or a term's meaning — or whenever a task, PR, or commit needs to cite a chapter. Carries the chapter-to-URL table so a lookup costs one fetch instead of a search.
---

# Project S: Read the GDD

The Game Design Document is **23 Notion pages** in the Documentation wiki, one per chapter, numbered by the `Order` property (00 to 20, then 98 and 99). It is the design source of truth. It is written in English; the wiki has a Portuguese tab, but the English pages are canonical.

There is no copy in the repository. Every read is a fetch against the URL below, and every citation is a link to it.

## Chapter Table

Pick the chapter that **governs** the question, fetch it, and stop. Fetching every chapter to answer one question wastes a large amount of context.

| #   | Chapter                             | Governs                                                                                                                                                                         | Notion URL                                                  |
| :-- | :---------------------------------- | :------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ | :---------------------------------------------------------- |
| 00  | Overview                            | Logline, elevator pitch, key facts, the document map and how to read the GDD                                                                                                    | `https://app.notion.com/p/42b56d55129b81f3915fe5ced1dd7fa5` |
| 01  | Vision, Pillars and Non-Goals       | Vision, the design pillars, what the game deliberately is not, design principles. The tie-breaker when two chapters pull in different directions                                | `https://app.notion.com/p/42b56d55129b812bbfb3e6623b3df8cd` |
| 02  | World, Lore and Narrative           | Premise, the God, one world of sealed Domains, the three Guilds as factions, narrative delivery, IP boundaries                                                                  | `https://app.notion.com/p/42b56d55129b8156aab7c0efca8e71c7` |
| 03  | Core Loops                          | Moment-to-moment, session, daily, weekly, seasonal and emergent loops                                                                                                           | `https://app.notion.com/p/42b56d55129b81d582c4c2f579fb86d1` |
| 04  | Combat                              | Combat model, roles from weapons, action states, enemy and boss design rules, death and penalties, open-world kill credit, combat validation                                    | `https://app.notion.com/p/42b56d55129b81b9b756c17070327201` |
| 05  | Character Progression               | Accounts and characters, the three progression tracks (Adventurer Rank F to S, one per Domain), weapon families, armor, Guild reputation, anti-exploit rules, secure bag growth | `https://app.notion.com/p/42b56d55129b8113ae2de01e475d74ab` |
| 06  | Uniques: Weapons, Armor and Skills  | Unique rules, types, acquisition, affinity, lifecycle and loss, the God's announcements, Inquisitor rank                                                                        | `https://app.notion.com/p/42b56d55129b814fbd2dd6f5343147f1` |
| 07  | Crafting and Masterworks            | Crafting flow, materials, Masterworks, crafting balance intent                                                                                                                  | `https://app.notion.com/p/42b56d55129b8164b73ce663aef42515` |
| 08  | Economy and Market                  | Currency, market, tradability rules, bank, sinks and faucets                                                                                                                    | `https://app.notion.com/p/42b56d55129b81ec8211f7ca92ef6084` |
| 09  | PvP and Zones                       | The four zone colors, frontier camps and respawn, hunt bag and pending XP, logout rules, channels, anti-griefing, Unique holders in PvP, travel and mounts                      | `https://app.notion.com/p/42b56d55129b818392efc3f97f69719b` |
| 10  | Guilds, Contracts and Mysteries     | The Guilds, contracts, mysteries, dungeons and raids, content production approach                                                                                               | `https://app.notion.com/p/42b56d55129b8193afb5e4b1f829d7ab` |
| 11  | Endgame and Domain Progression      | Endgame layers, Domain progression, settlement projects, what is out of scope for 1.0                                                                                           | `https://app.notion.com/p/42b56d55129b814ebcfce93ae06f95b5` |
| 12  | Aegis Guardian                      | Aegis discovery, dormant state, alliances, door queue, the fight, reward, the repeatable raid, recalibration policy, the MVP Aegis Trial                                        | `https://app.notion.com/p/42b56d55129b8158931ed6428275e8ba` |
| 13  | Social Systems                      | Terminology (Guild vs Clan vs Alliance), Clans, Alliances, chat and interaction, protection of minors (ECA Digital)                                                             | `https://app.notion.com/p/42b56d55129b81db8fefeb7a41e9a4cb` |
| 14  | Art Direction and Audio             | Visual direction, outsourcing plan, AI-generated content policy, audio, combat feel checklist                                                                                   | `https://app.notion.com/p/42b56d55129b814cb36aedb438690a4b` |
| 15  | Monetization and Business           | Business model, premium subscription, what is never sold, pricing, data carry-over, market positioning                                                                          | `https://app.notion.com/p/42b56d55129b81b28fb2fc0be9854661` |
| 16  | Technical Constraints               | Stack, world architecture, combat netcode approach, large-fight optimizations, the unique ledger, parameters as configuration, telemetry                                        | `https://app.notion.com/p/42b56d55129b81e1bb8dd7b2f5b420a0` |
| 17  | Live Ops, Anti-Cheat and Compliance | Solo operations plan, server policy, account security and client cheats, names in public records, anti-bot and anti-RMT, Brazilian legal compliance                             | `https://app.notion.com/p/42b56d55129b81e1b722e5b5be43280c` |
| 18  | Production Roadmap and Budget       | Feasibility summary, milestones M0 to 1.0, budget to Early Access, go or no-go metrics, Plan B                                                                                  | `https://app.notion.com/p/42b56d55129b8130b09cd7f5ee5bc4e0` |
| 19  | Risks and Open Questions            | Ranked risks and every open design question. Check here before treating something as decided                                                                                    | `https://app.notion.com/p/42b56d55129b8184ab2aeaa54ab5553a` |
| 20  | Systems Backlog                     | Systems every MMO needs that are not designed yet (stamina, hotbar, inventory, character creation, party finder...), each with the milestone it is due by                       | `https://app.notion.com/p/42b56d55129b817a9bd3de0cf9ff4b9e` |
| 98  | Glossary                            | The canonical meaning and spelling of every term. The naming authority for the whole GDD and for identifiers in code                                                            | `https://app.notion.com/p/42b56d55129b81489f44c8018d4d97b4` |
| 99  | References                          | GDD writing practices, MMO precedents, technology, market and business cases, art and AI, Brazilian law and taxes                                                               | `https://app.notion.com/p/42b56d55129b813e8726df98fcf35d28` |

The wiki home page is `https://app.notion.com/p/42b56d55129b806db8dfd39762b1d5eb`. It shows the GDD version and links every chapter, but holds no design content.

## How to Read

1. **Match the question to one chapter** using the Governs column. When two look plausible, the more specific one wins: the Unique holder's PvP rules are chapter 09 even though Uniques as a system are chapter 06.
2. **Fetch that page** with the Notion MCP fetch tool, passing the URL from the table.
3. **Follow the mentions.** Chapters cross-link each other with mentions, and each page's header table lists its related pages. A fetched page's mentions carry the URLs, so a follow-up read needs no lookup here.
4. **Check the open state.** A rule in a chapter can still be listed as an open question in chapter 19, or a system can be only an intent in chapter 20. When the answer is load-bearing for a task, check both before calling it decided.
5. **Check the term.** When a question hinges on what a word means (Domain, Aegis, Unique, Guild, Clan), the Glossary decides.

**A page ID that fails to resolve is not a reason to guess.** Re-resolve it against the wiki's data source (`collection://e6456d55-129b-825c-b076-0797f3b6ec46`) with a rows query sorted by `Order`, rather than searching by name: search reads an index that lags behind edits, and the database's title (**Documentation**) differs from the `ancestor-path` name a fetched page reports (**Engineering Wiki**). Report the new URL so this table can be corrected. A recreated page gets a new ID.

**Precondition:** this needs a connected Notion MCP server. Without one, say the GDD is unreachable and what has to be connected — never answer a design question from memory, and never invent a number, a cost, or a rule.

## How to Cite

Where the citation lands decides its form. Both render as dead text in the wrong place:

| Writing into                            | Use                                                                 |
| :-------------------------------------- | :------------------------------------------------------------------ |
| A Notion page (task, story, epic, GDD)  | `<mention-page url="…">Chapter Title</mention-page>`                |
| A PR body, commit message, code comment | An ordinary Markdown link or bare URL                               |
| Chat, when the user asked a question    | The chapter title plus the specific claim — a link only if it helps |

Never cite a chapter by a repository path. The GDD is not in the repository, and a path resolves to nothing for anyone reading a task or a PR.

## How to Update

Design changes are edits to the **Notion page**, through the Notion MCP. The `update-gdd` skill owns that work and its rules: the version kept in step across every page and the home page, no emoji, the Glossary as naming authority, and new chapters only with the user's approval.

Do not create a local copy of a chapter to edit and re-upload. Update the page.
