# Feature Task Template

Use for new gameplay/user-facing functionality. Adapt sections as needed — the goal is a complete, reviewer-ready design, not rigid adherence to every subsection.

---

````markdown
# [Feature Title - Specific and Implementation-Focused]

### 📝 Description

[Describe what needs to be implemented from a gameplay/user perspective. Be specific about the visible behavior.]

---

### ✅ Definition of Done

_Adapt the list below — add, remove, or reorder items to fit the task._

1. [Create specific file/component with exact path]
2. [Implement specific functionality]
3. [Add specific fields/properties]
4. [Write tests for specific scenarios]
5. [Profile and verify performance target]
6. `npm run check` and the EditMode suite pass (a clean Unity Console is not enough)
7. [The playtest scenario `<name>` passes: a dedicated server and two clients at 150 ms, measuring [what it measures], with the server rejecting invalid client requests — mechanics and networked work only]
8. [XML documentation stating the contract on exposed Simulation and Shared members]
9. Branch created following naming convention and link added to Notion task property "Branch"
10. PR created following PR template and link added to Notion task property "Pull Request"
11. Pull Request checks green, reviewed by an agent (`/code-review`) and merged by the author

---

### ⚙️ Technical Refinement

**Architecture:** _(recommended — establishes the pattern and assembly placement)_

[One-line pattern description. Example: "Server-authoritative split — dodge rules live in pure C# under `ProjectS.Simulation` (Combat), `ProjectS.Server` validates them, and `ProjectS.Client` only predicts and presents."]

**Core Scripts:** _(add when creating new files)_

- `Assets/_Project/Scripts/[Layer]/[Feature]/[FileName].cs` - [Script responsibility]

**Key Prefabs/Assets:** _(add when creating or modifying assets)_

- `Assets/_Project/Data/[Feature]/[Asset].asset` - [Immutable definition or presentation data]
- `Assets/_Project/Content/[Path]/PF_[Name].prefab` - [Prefab purpose]

**Inspector Values:** _(add when exposing fields in the Unity Inspector)_

- In `[Component].cs`, expose `[type] [FieldName] = [default]` (description)

**Implementation Notes:**

- Use `[specific API/pattern]` for [specific purpose]
- [Additional implementation guidance]

**Assembly Dependencies:** _(add when crossing assembly boundaries)_

```
ProjectS.[Layer]
├── references: ProjectS.Simulation, ProjectS.Shared  ([types used])
├── does NOT reference: [assemblies intentionally excluded]
└── InternalsVisibleTo: ProjectS.Tests.EditMode
```

**Network & Authority:** _(add when the feature touches networked state — the server is authoritative)_

| Aspect            | Decision                                                                                        |
| ----------------- | ----------------------------------------------------------------------------------------------- |
| Authority         | [What the server owns and validates; what the client may only request]                          |
| Replicated state  | [What is synchronized, to whom (owner, observers, everyone), and how often]                     |
| Messages          | [RPCs or broadcasts added under `ProjectS.Shared`, with their payload]                          |
| Client prediction | [What the client shows before the server confirms, and how it corrects a misprediction]         |
| Bandwidth         | [Estimated bytes per event or per tick, and the budget it fits (see GDD Technical Constraints)] |

**Tunable Parameters:** _(add when the feature introduces values a designer will tune — the GDD requires parameters as configuration)_

| Parameter         | Default   | Lives in                                                 | Controls                |
| ----------------- | --------- | -------------------------------------------------------- | ----------------------- |
| `[ParameterName]` | [default] | Server config `[file].[key]`; sent at login if predicted | [What changing it does] |

Never a hardcoded constant: a value that balance may change lives in server config, so it can be tuned without a client patch, and the client receives at login only the values prediction needs (`unity-architecture.md` Rule 4).

**Test Coverage:** _(add specific test files and scenarios)_

- `Assets/_Project/Scripts/Tests/EditMode/[Feature]/[TestFileName].cs` — [Specific scenario covered]

**Edge Cases:** _(optional — add if the feature has non-obvious scenarios)_

| Scenario                | Behavior            |
| ----------------------- | ------------------- |
| [Edge case description] | [Expected behavior] |

**Performance Budget:** _(optional — include when introducing runtime operations)_

| Metric                  | Target         | Rationale         |
| ----------------------- | -------------- | ----------------- |
| [Method/operation name] | [target value] | [why this target] |

**Telemetry:** _(add when the feature creates player behavior worth measuring — telemetry is required from M2)_

| Event         | Fields        | Question it answers            |
| ------------- | ------------- | ------------------------------ |
| `[EventName]` | [Fields sent] | [What the team learns from it] |

**Naming Convention:** _(optional — add when introducing new terms or conventions)_

| Term           | Meaning              | Notes                |
| -------------- | -------------------- | -------------------- |
| [Term in code] | [What it represents] | [Additional context] |

---

### ⚠️ Potential Risks

_List risks relevant to this task. Use categories appropriate to the work (performance, edge case, integration, testing, etc.). Risk count varies — some tasks have 1, others have 5._

_Choose the emoji color based on the risk: 🔴 critical (breaks builds/crashes), 🟠 high (degrades core flow), 🟡 medium (edge case or future concern), 🟢 low (cosmetic or unlikely), 🔵 informational (team knowledge, future-proofing)._

- 🔴 **[Risk Category]:** [Risk description]
  - Mitigation: [How to address]
- 🟡 **[Risk Category]:** [Risk description]
  - Mitigation: [How to address]

---

### 🔗 References

- **🎨 Design Files:**
  - [Behavior Flow Diagram](URL)
- **📚 GDD:** _(always `<mention-page>` — take the URL from the `read-gdd` skill)_
  - <mention-page url="https://app.notion.com/p/42b56d55129b81e1bb8dd7b2f5b420a0">Technical Constraints</mention-page> — [why this chapter matters to the task]
- **📐 Rules & Code:**
  - `.claude/rules/[rule-file].md` — [what it governs here]
  - `Assets/_Project/Scripts/[Layer]/[Feature]/[File].cs` — [what a reader should look at]
- **🌐 External Resources:**
  - [Unity 6 or package documentation](URL)
````

---

## Quality Checks

_These are guidelines, not hard gates. Use judgment._

- [ ] Description focuses on user-facing behavior
- [ ] Definition of Done adapted to fit the task (not copy-pasted from template)
- [ ] File paths are exact and follow project structure
- [ ] Technical Refinement starts with Architecture pattern
- [ ] Implementation Notes include algorithm choices and performance considerations
- [ ] Assembly Dependencies shown when crossing assembly boundaries
- [ ] Network & Authority filled for networked features: the server validates, the client only requests and predicts
- [ ] Values that balance may change are listed as Tunable Parameters in data, not as constants
- [ ] Telemetry events listed when the feature creates behavior worth measuring
- [ ] Mechanics and networked features close with a playtest scenario and what it measures; nothing asks the user to play
- [ ] Test Coverage lists specific files and scenarios
- [ ] Risks are implementation-specific (not generic) and categorized with emoji (🔴🟠🟡🟢🔵) matching severity
- [ ] Performance Budget included for performance-sensitive features
- [ ] PR workflow items (Branch, PR, Review) close the Definition of Done
- [ ] Sections marked optional are omitted when they don't apply
- [ ] Final document is self-contained — a reviewer can understand it without reading other task docs
