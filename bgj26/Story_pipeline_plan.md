# Potion Shop — Arcweave Story Pipeline & Two-Phase Loop

## Context

Unity game jam project at `H:/GitRepos/BGJ26/BGJ26/bgj26` (verified: Unity **6000.0.71f1**, URP 2D, `com.unity.ugui 2.0.0`, `com.unity.inputsystem 1.19.0`, `com.unity.test-framework 1.6.0`, **no Newtonsoft.Json**, `com.unity.modules.jsonserialize` present). `Assets/` currently holds only the 2D URP template (`Assets/Scenes/SampleScene.unity`, `Assets/Settings/*`) — there is **no gameplay code yet**, single commit `2c06d1c Initial commit`.

The game: a medieval witch's potion shop. Two alternating phases — **talking to a customer** and **brewing a potion** — where the potion handed over branches the story. Narrative is authored in **Arcweave** (web) and exported as JSON. The trial export was read in full this session:
`C:/Users/Win11/Downloads/bgj26-2026-12-09-083640-d8b1dfec-9fc7-4108-bd97-f503952000a6.json/project_settings.json` (14,936 bytes, `exportVersion: 1`, project name `BGJ26`).

End state: an **Arcweave importer** that converts an export into canonical story assets with no hand-editing, a **validator** that fails loudly on authoring mistakes, a **data-driven dialogue runtime**, a **potion evaluator**, and a **phase FSM** that plays the real exported chapter from the first line to all three endings.

---

## What the export actually contains (verified, line by line)

Top-level keys: `startingElement` (**null**), `boards`, `notes` (empty), `elements`, `jumpers` (empty), `connections`, `branches` (empty), `components`, `attributes` (empty), `assets`, `variables` (only a root node, no real variables), `conditions` (empty), `exportVersion: 1`, `name`, `cover`.

**Boards** — `2ad15ff6…` is `{"name":"Root","root":true,"children":["630fdb8a…"]}`; the real board is `630fdb8a…` with `"customId":"main_board"`, `"name":"Main Board"`, 13 `elements`, 14 `connections`.

**Elements** — `{theme, components[], outputs[], content, title}`. `content` and `title` are HTML strings (`<p>…</p>`) and `content` **can be `null`**. No `customId` on any element. `components[]` is empty on every element in this export.

**Connections** — `{sourceType, sourceid, targetid, targetType, type, theme, label, sourceFace?, targetFace?, labelLocation?}`. `label` is HTML or `null`.

**Components** — root `65005bda…` plus two real ones: `0f8c55dc…` = `{"customId":"power_elixir","name":"power elixir"}` and `7f32a36a…` = `{"customId":"wisdom_elixir","name":"wisdom elixir"}`.

The authored graph, traced end to end:

```mermaid
graph TD
  A["985520a7 · Her veda bir başlangıçtır<br/>(narration)"] --> B["39f1db1d · Hoşçakal<br/>-Usta: Sonunda zaman geldi Nihavend"]
  B -->|"Ama nasıl yapacağım…"| C["fd686963 · Sen yaparsın"]
  B -->|"Hiçbir intikam oğlununuzu geri getirmeyecek"| D["1b3cd9ca · Diğerleri için"]
  C --> E["07a5df8a · Korkmuş"]
  D --> E
  E --> F["72e828b4 · Uyarı"]
  F -->|"Elveda, baba."| G["9a74f540 · İlk müşteri<br/>Ahh, merhaba…."]
  G -->|"Yazık olmuş"| H["53757d14 · hayır"]
  G -->|"Savaş yaralarını gururla taşı asker!"| I["dc7f8033 · Ama neden"]
  H -->|"Son zamanda ormanda kılıçlı domuzlar geziyor…"| J["62f656a0 · evet"]
  J --> K["c8e8fa1b · #iksir yapımı<br/>content = null"]
  I -->|"bakalım sana ne yapabilirim"| K
  K -->|"@power elixir"| L["5ba18450 · Güç<br/>(no outputs)"]
  K -->|"@wisdom elixir"| M["9805e2c2 · Bilge<br/>(no outputs)"]
```

Four conventions are **already present in the author's data** and the pipeline is built on them rather than against them:

1. `#iksir yapımı` — a `#`-prefixed title marks the brew hand-off; its `content` is `null` because nothing is spoken there.
2. Component mentions on the connections **out of** that node (`power elixir`, `wisdom elixir`) are the potion that routes each branch.
3. Elements with `outputs: []` are endings.
4. Speaker is written inline as a `-Usta: …` prefix in `content`.

---

## Authoring contract (what to do in Arcweave from now on)

This is the answer to "where does a conversation start and end". Six rules, all of them cheap to type in the board view:

| # | Rule | Why it works |
|---|---|---|
| 1 | **One board per chapter/customer.** Set the board's `customId` (`prologue`, `customer_01_soldier`). | Board `customId` becomes the story file name. `main_board` currently holds the prologue *and* the first customer; that imports fine as one chapter, but splitting is better from here on. |
| 2 | **Start = the one element in the board with no incoming connection.** Nothing to tag. | Verified unique in the export: `985520a7` is never a `targetid`. Import fails with a listing if a board has 0 or 2+ such elements. |
| 3 | **End = an element with no outgoing connections.** Tag the outcome in its title: `#end:good`, `#end:neutral`, `#end:bad`. | Untagged endings import as `neutral` with a warning, so the export never breaks. |
| 4 | **Brew hand-off = `#brew` (or `#iksir`) anywhere in the title.** Each outgoing connection's label must mention exactly one potion component. | Already how `c8e8fa1b` is authored. |
| 5 | **Flags:** `#flag:ad` in an element title sets a flag. `#if:ad` / `#ifnot:ad` in a **connection label** shows/hides that choice. Tags are stripped from displayed text. | Lets a later customer react to an earlier potion without variables/conditions, which the project does not use. |
| 6 | **Speaker:** either assign a character component to the element, or keep writing `-Usta: …` at the start of the content. | Both are supported; the component wins when present. |

Everything else follows automatically: a connection **with** a label is a player choice button; a connection **without** a label is a plain "continue"; two unlabeled outputs on one element is an authoring error.

### Canonical story file (what the importer writes)

`Assets/_Project/Story/Resources/Story/<boardCustomId>.json` — flat arrays only, because `JsonUtility` cannot deserialize dictionaries or polymorphic types:

```json
{
  "schemaVersion": 1,
  "chapterId": "main_board",
  "displayName": "Main Board",
  "order": 0,
  "entryNodeId": "her_veda_bir_baslangictir_985520a7",
  "requireFlags": [],
  "forbidFlags": [],
  "nodes": [
    { "id": "her_veda_bir_baslangictir_985520a7", "kind": "line", "speaker": "",
      "text": "Ortaçağ döneminde bir cadıyız. Ustamız savaşta X gidiyor ve kulübeyi bize bırakıyor...",
      "nextId": "hoscakal_39f1db1d" },

    { "id": "hoscakal_39f1db1d", "kind": "choice", "speaker": "Usta",
      "text": "Sonunda zaman geldi Nihavend, artık burası sana emanet.",
      "choices": [
        { "text": "Ama nasıl yapacağım, daha iksirlerin tariflerini bile bilmiyorum...", "nextId": "sen_yaparsin_fd686963" },
        { "text": "Hiçbir intikam oğlununuzu geri getirmeyecek", "nextId": "digerleri_icin_1b3cd9ca" }
      ] },

    { "id": "iksir_yapimi_c8e8fa1b", "kind": "brew", "speaker": "",
      "text": "", "requestTags": [], "nextId": "iksir_yapimi_c8e8fa1b__verdict" },

    { "id": "iksir_yapimi_c8e8fa1b__verdict", "kind": "verdict",
      "routes": [
        { "recipeId": "power_elixir",  "minQuality": "any", "nextId": "guc_5ba18450" },
        { "recipeId": "wisdom_elixir", "minQuality": "any", "nextId": "bilge_9805e2c2" },
        { "recipeId": "*",             "minQuality": "any", "nextId": "iksir_yapimi_c8e8fa1b__wrong" }
      ] },

    { "id": "guc_5ba18450", "kind": "end", "outcome": "neutral",
      "text": "Kendimi şimdiden çok güçlü hissediyorum! O domuzları yok edeceğim teşekkürler!!", "setFlags": [] }
  ]
}
```

Node kinds: `line | choice | brew | verdict | end`. Optional fields may be omitted entirely; the loader normalizes `null` arrays to empty ones.

Recipes, authored by hand once at `Assets/_Project/Story/Resources/Story/_recipes.json`:

```json
{ "recipes": [
  { "id": "power_elixir",  "displayName": "Güç İksiri",   "ingredientIds": ["boar_tusk","ember_salt","honey"],        "process": "simmer", "tags": ["strength"] },
  { "id": "wisdom_elixir", "displayName": "Bilgelik İksiri","ingredientIds": ["sage_leaf","moon_dew","raven_feather"], "process": "stir",   "tags": ["insight"] }
] }
```

`ingredientIds` is a **multiset** — duplicates matter, order does not. `process` ∈ `stir | simmer | shake`.

Project defaults, authored by hand at `Assets/_Project/Story/Resources/Story/_defaults.json`:

```json
{ "wrongPotionText": "Müşteri şişeye bakıyor, yüzü düşüyor. Bu... istediğim şey değil.",
  "wrongPotionOutcome": "bad" }
```

---

## Approach

The project compiles after every step. Steps 2→3→4 are a chain; 5 and 6 depend only on step 2 and are independent of each other; 7 needs 5 and 6; 8 needs everything.

### 1. Create the folder skeleton and the hand-authored data

- `Assets/_Project/Scripts/{Story,Potion,Game,UI,Editor}/`, `Assets/_Project/Story/Resources/Story/`, `Assets/_Project/Scenes/`.
- Write `_recipes.json` and `_defaults.json` exactly as listed above.
- Write `Assets/_Project/Story/SCHEMA.md` containing the **Authoring contract** table and the **canonical story file** sample from this plan verbatim — this is the document the author reads before every future Arcweave export.
- Files beginning with `_` are skipped by the chapter loader (`StoryLoader.LoadAll` filters `name[0] == '_'`), so recipes and defaults can share the one `Resources/Story` folder.

### 2. Serializable DTOs + loader

`Assets/_Project/Scripts/Story/StoryDoc.cs` — `[Serializable]` classes, **public fields only**:

```csharp
namespace BGJ26.Story {
  public enum NodeKind { Line, Choice, Brew, Verdict, End }
  public enum Outcome { Good, Neutral, Bad }
  public enum PotionQuality { None = 0, Wrong = 1, Flawed = 2, Perfect = 3 }

  [Serializable] public class StoryChoice {
    public string text, nextId;
    public string[] requireFlags, forbidFlags, setFlags;
  }
  [Serializable] public class VerdictRoute {
    public string recipeId, minQuality, nextId;
    [NonSerialized] public PotionQuality minQualityEnum;
  }
  [Serializable] public class StoryNode {
    public string id, kind, speaker, text, nextId, outcome;
    public string[] setFlags, requestTags;
    public StoryChoice[] choices;
    public VerdictRoute[] routes;
    [NonSerialized] public NodeKind kindEnum;
    [NonSerialized] public Outcome outcomeEnum;
  }
  [Serializable] public class StoryDoc {
    public int schemaVersion, order;
    public string chapterId, displayName, entryNodeId;
    public string[] requireFlags, forbidFlags;
    public StoryNode[] nodes;
    [NonSerialized] public Dictionary<string, StoryNode> index;
  }
  public sealed class StoryFormatException : Exception {
    public StoryFormatException(string source, string nodeId, string message);  // "{source}:{nodeId}: {message}"
  }
}
```

`Assets/_Project/Scripts/Story/StoryLoader.cs`:

```csharp
public static class StoryDatabase {           // in StoryLoader.cs
  public static StoryDoc Parse(string json, string sourceName);
  public static List<StoryDoc> LoadChapters();          // Resources.LoadAll<TextAsset>("Story"), skips "_*"
  public static RecipeBook LoadRecipes();               // Resources.Load<TextAsset>("Story/_recipes")
  public static StoryDefaults LoadDefaults();           // Resources.Load<TextAsset>("Story/_defaults")
}
```

`Parse` runs `JsonUtility.FromJson<StoryDoc>` then a private `Normalize` that does exactly three things: replaces every `null` array with `Array.Empty<T>()`; parses `kind`, `outcome` and `minQuality` case-insensitively into the enums (`"any"` → `PotionQuality.None`, empty `outcome` → `Neutral`); builds `index`. Unknown literals throw `StoryFormatException`.

### 3. Validator

`Assets/_Project/Scripts/Editor/StoryValidator.cs`, menu `Tools/BGJ26/Validate Story`, plus `public static int RunFromCli()` for `-executeMethod`. It loads every chapter and checks:

- duplicate node ids within a chapter and duplicate `chapterId` across files;
- `entryNodeId` resolves; every `nextId`, `choices[].nextId`, `routes[].nextId` resolves inside the same chapter;
- per-kind requirements — `line`/`brew` need `nextId`; `choice` needs ≥1 choice; `verdict` needs ≥1 route **and** its last route must be `recipeId == "*"` with `minQuality == "any"`; `end` needs a valid `outcome`;
- every node reachable from `entryNodeId` by BFS (unreachable → `WARN`);
- every route `recipeId` is `*` or exists in `_recipes.json` (`ERROR`, message names the missing id);
- every flag in `requireFlags`/`forbidFlags` is set by some `setFlags` somewhere (`WARN`, catches typos).

Writes `Logs/story-validation.txt`, one line per finding as `ERROR file.json:nodeId: message`, last line `N errors, M warnings`. Logs `Debug.LogError` when `N > 0`.

### 4. Arcweave importer

`Assets/_Project/Scripts/Editor/ArcweaveImporter.cs`, menu `Tools/BGJ26/Import Arcweave Export…` → `EditorUtility.OpenFilePanel("Arcweave export", "", "json")`.

Because the export's `elements`/`connections`/`boards`/`components` are **UUID-keyed objects**, `JsonUtility` cannot read it. Parse it with a small purpose-built reader in `Assets/_Project/Scripts/Editor/MiniJson.cs` (recursive-descent over `string` → `object`, producing `Dictionary<string,object>` / `List<object>` / `string` / `double` / `bool` / `null`; ~150 lines, editor-only, no runtime cost). This is the one place a general JSON reader is unavoidable and no equivalent exists in the project.

Conversion, per non-root board (skip boards with `root == true` or without an `elements` key):

1. **Ids.** `nodeId = Slug(TitleWithoutTags) + "_" + elementUuid.Substring(0,8)`. `Slug` lowercases, transliterates Turkish letters (`ç→c, ğ→g, ı→i, İ→i, ö→o, ş→s, ü→u`), maps every other non-alphanumeric run to a single `_`, trims `_`, caps at 32 chars, and falls back to `node` when empty.
2. **Text.** `HtmlToText`: `</p><p>` and `<br>`/`<br/>` → `\n`; `<span …>inner</span>` keeps `inner`; strip all remaining tags; decode `&amp; &lt; &gt; &quot; &#39; &nbsp;`; trim. `null` content → `""`.
3. **Speaker.** If `elements[].components[]` is non-empty, use `components[thatId].name`. Otherwise apply `^\s*-\s*([^:\n]{1,24})\s*:\s*` to the first line; on a match the capture becomes `speaker` and the matched prefix is removed from `text`. (`"-Usta: Sonunda zaman geldi…"` → speaker `Usta`.)
4. **Title tags**, parsed from the raw title before slugging and then stripped: `#brew`/`#iksir`, `#end:good|neutral|bad`, `#flag:<name>` (→ `setFlags`), `#order:<int>` (→ the chapter's `order`, taken from the entry element).
5. **Kind**, decided in this exact order:
   - has a brew tag → `brew`;
   - `outputs.Count == 0` → `end` (outcome from `#end:` tag, else `neutral` + `WARN`);
   - any output has a non-null label → `choice`, one option per output **in `outputs[]` order** (this fixes choice indices; mixed labeled/unlabeled outputs on one element is an `ERROR`);
   - exactly one unlabeled output → `line` with `nextId`;
   - 2+ unlabeled outputs → `ERROR` naming the element.
6. **Brew expansion.** A brew element emits three nodes: the `brew` node itself pointing at `<id>__verdict`; the `verdict` node whose routes come from the brew element's outputs — `recipeId` is the `customId` of the component referenced by the label's `data-id`, `minQuality` is `"any"` — plus a trailing catch-all `{"*","any","<id>__wrong"}`; and `<id>__wrong`, an `end` node whose `text` is `_defaults.json`'s `wrongPotionText` and whose `outcome` is `wrongPotionOutcome`. A brew output whose label has no component mention is an `ERROR`.
7. **Choice conditions.** `#if:x` / `#ifnot:x` in a connection label fill `requireFlags` / `forbidFlags` and are stripped from the button text.
8. **Entry.** The element of the board that is never a `targetid`; `startingElement` wins if non-null and on this board. 0 or 2+ candidates → `ERROR` listing their titles.

The import is **all-or-nothing**: errors are collected, written to `Logs/story-import.txt`, logged via one `Debug.LogError`, and no file is written. On success it writes one `<boardCustomId>.json` per board (pretty-printed, 2-space indent, UTF-8 **without** BOM so `JsonUtility` accepts it), overwriting only after an `EditorUtility.DisplayDialog` that lists the affected file names — declining aborts everything. `Logs/story-import.txt` also lists every potion `customId` used in a route so the author knows what `_recipes.json` still needs. Finishes with `AssetDatabase.Refresh()` then `StoryValidator.RunFromCli()`.

### 5. Dialogue runtime

`Assets/_Project/Scripts/Story/StoryFlags.cs` — `HashSet<string>` wrapper: `bool Has(string)`, `void Set(string)`, `void SetAll(string[])`, `bool Passes(string[] require, string[] forbid)` (empty/null arrays pass), `IReadOnlyCollection<string> All`, `void Clear()`.

`Assets/_Project/Scripts/Story/DialogueRuntime.cs` — plain C#, no `MonoBehaviour`, so the smoke test can drive it without a scene:

```csharp
public sealed class DialogueRuntime {
  public DialogueRuntime(StoryDoc doc, StoryFlags flags);
  public StoryNode Current { get; }
  public IReadOnlyList<StoryChoice> VisibleChoices { get; }
  public bool AwaitingBrew { get; }     // Current.kindEnum == NodeKind.Brew
  public bool Finished { get; }         // Current.kindEnum == NodeKind.End
  public Outcome FinalOutcome { get; }
  public void Advance();                // line only; throws InvalidOperationException otherwise
  public void Choose(int visibleIndex);
  public void SubmitPotion(PotionResult result);   // legal only while AwaitingBrew
}
```

`Enter(node)` applies `setFlags` on entry (so an `end` node's flags land before `Finished` is observed) and refills `VisibleChoices`, a reused `List<StoryChoice>` cleared per entry — no per-frame or per-node allocation. `SubmitPotion` walks to `brew.nextId` (the verdict), then picks the **first** route where `recipeId == result.RecipeId || recipeId == "*"` **and** `result.Quality >= route.minQualityEnum`; the guaranteed trailing catch-all makes a miss impossible. A `verdict` node is never surfaced to the UI — the runtime passes straight through to its target.

### 6. Potion phase

`Assets/_Project/Scripts/Potion/PotionData.cs` — `[Serializable] Recipe { id, displayName, ingredientIds[], process, tags[] }`, `[Serializable] RecipeBook { Recipe[] recipes }`, `[Serializable] StoryDefaults { wrongPotionText, wrongPotionOutcome }`, and `readonly struct PotionResult { public readonly string RecipeId; public readonly PotionQuality Quality; }`.

`Assets/_Project/Scripts/Potion/PotionEvaluator.cs`:

```csharp
public sealed class PotionEvaluator {
  public PotionEvaluator(RecipeBook book);
  public PotionResult Evaluate(IReadOnlyList<string> ingredients, string process);
}
```

The constructor precomputes, per recipe, a sorted-multiset key (`string.Join("|", sortedIds)`) into a `Dictionary<string, Recipe>`. `Evaluate` copies the ingredients into a reused `List<string>`, sorts it, builds the key, and does one lookup — no LINQ. Exact multiset hit **and** matching `process` → `Perfect`; exact hit with the wrong `process` → `Flawed`; no hit → `new PotionResult("", PotionQuality.Wrong)`.

`Assets/_Project/Scripts/Potion/BrewController.cs` (`MonoBehaviour`) — a `List<string> _cauldron` allocated with capacity 8 in `Awake`; `bool AddIngredient(string id)` returns false at capacity; `void Clear()`; `void Brew(string process)` evaluates and raises `event Action<PotionResult> Brewed`.

### 7. Phase FSM + UI

`Assets/_Project/Scripts/Game/ShopLoop.cs` (`MonoBehaviour`):

```csharp
public enum ShopPhase { Boot, ChapterStart, Dialogue, Brewing, ChapterEnd, Done }
```

All transitions go through one `SetPhase(ShopPhase next)` whose `switch` permits exactly: `Boot→ChapterStart`, `ChapterStart→Dialogue`, `Dialogue→Brewing` (when `AwaitingBrew`), `Brewing→Dialogue` (after `SubmitPotion` leaves `Finished == false`), `Brewing→ChapterEnd` / `Dialogue→ChapterEnd` (when `Finished`), `ChapterEnd→ChapterStart`, `ChapterEnd→Done`. Anything else logs `Debug.LogError` and is ignored.

Chapter selection is deterministic: among chapters not yet played whose document `requireFlags`/`forbidFlags` pass, take the lowest `order`, ties broken by `string.CompareOrdinal(chapterId)`. No randomness.

`Assets/_Project/Scripts/UI/DialogueView.cs` — uGUI: speaker `Text`, body `Text`, a continue button, and a pool of **4 choice buttons created in `Awake`** and only enabled/disabled afterwards (never instantiated at runtime). `Assets/_Project/Scripts/UI/BrewView.cs` — a button per ingredient id calling `AddIngredient`, three process buttons calling `Brew`, and a clear button.

`Assets/_Project/Scenes/Shop.unity` — one `ShopLoop` GameObject also carrying `BrewController`, plus a Canvas holding both views. Scene added to Build Settings as index 0.

### 8. Smoke test

`Assets/_Project/Scripts/Editor/StorySmokeTest.cs`, menu `Tools/BGJ26/Run Story Smoke Test` and `public static void RunFromCli()`. It builds `DialogueRuntime` over the imported `main_board` chapter plus a `PotionEvaluator` over `_recipes.json`, and writes a transcript to `Logs/story-smoke.txt`.

Unity Test Framework is deliberately **not** used: the game code lives in the predefined `Assembly-CSharp`, which an `.asmdef` test assembly cannot reference, and introducing assembly definitions mid-jam costs more than it returns. The `-executeMethod` entry point is the proof instead.

The three cases walk the real graph: `Advance` → `Choose(0)` → `Advance` → `Advance` → `Choose(0)` → `Choose(0)` → `Choose(0)` → `Advance` reaches `iksir_yapimi_c8e8fa1b` with `AwaitingBrew == true`, then each case submits a different potion. Expected results are listed in **Verification**.

---

## Critical files & anchors

| Path | Why |
|---|---|
| `C:/Users/Win11/Downloads/bgj26-…-f503952000a6.json/project_settings.json` | The import fixture; the mapping in step 4 was derived from exactly this file |
| `Assets/_Project/Scripts/Editor/ArcweaveImporter.cs` | The only place UUID graphs become story nodes; brew expansion and entry detection live here |
| `Assets/_Project/Story/Resources/Story/` | `Resources.LoadAll<TextAsset>("Story")` depends on this exact path; `_`-prefixed files are not chapters |
| `Assets/_Project/Story/SCHEMA.md` | What the author reads before the next Arcweave export |
| `Assets/Scenes/SampleScene.unity` | Template scene, untouched; the game scene is the new `Assets/_Project/Scenes/Shop.unity` |

---

## Verification

Unity: `C:/Program Files/Unity/Hub/Editor/6000.0.71f1/Editor/Unity.exe` (the `6000.0.71f1` folder is confirmed present; confirm the `Editor/Unity.exe` leaf before the first batch run). Working directory `H:/GitRepos/BGJ26/BGJ26/bgj26`. The Editor must be **closed** during batchmode runs — it holds the project lock.

**1. Import the real export.** Menu `Tools/BGJ26/Import Arcweave Export…`, pick the trial export. Expected: `Assets/_Project/Story/Resources/Story/main_board.json` is created with **15 nodes** (13 elements + the synthesized `iksir_yapimi_c8e8fa1b__verdict` and `iksir_yapimi_c8e8fa1b__wrong`), `entryNodeId == "her_veda_bir_baslangictir_985520a7"`, and `Logs/story-import.txt` lists `power_elixir` and `wisdom_elixir` as required recipes. Spot-check that `hoscakal_39f1db1d` is a `choice` with exactly 2 options whose first `text` is `Ama nasıl yapacağım, daha iksirlerin tariflerini bile bilmiyorum...` and whose `speaker` is `Usta`.

**2. Validator.**
```
"C:/Program Files/Unity/Hub/Editor/6000.0.71f1/Editor/Unity.exe" -batchmode -quit -projectPath . -executeMethod BGJ26.Editor.StoryValidator.RunFromCli -logFile Logs/unity-validate.log
```
Expected `Logs/story-validation.txt` ends with `0 errors, 2 warnings` (the two untagged endings `Güç` and `Bilge` default to `neutral`). Then temporarily repoint `hoscakal_39f1db1d`'s first choice `nextId` to `yok_123`, rerun, and expect `ERROR main_board.json:hoscakal_39f1db1d: choice 0 nextId 'yok_123' not found`; restore the file afterwards.

**3. Runtime smoke test — the new behavior.**
```
"C:/Program Files/Unity/Hub/Editor/6000.0.71f1/Editor/Unity.exe" -batchmode -quit -projectPath . -executeMethod BGJ26.Editor.StorySmokeTest.RunFromCli -logFile Logs/unity-smoke.log
```
`Logs/story-smoke.txt` must contain, after the shared 8-step walk to the brew node:

| Case | Input to `Evaluate` | Expected `PotionResult` | Expected ending node | Expected text / flags |
|---|---|---|---|---|
| A | `["boar_tusk","ember_salt","honey"]`, `simmer` | `power_elixir`, `Perfect` | `guc_5ba18450` | text starts `Kendimi şimdiden çok güçlü hissediyorum!`, `FinalOutcome == Neutral` |
| B | `["sage_leaf","moon_dew","raven_feather"]`, `stir` | `wisdom_elixir`, `Perfect` | `bilge_9805e2c2` | text starts `Sadece kan dökerek nereye kadar gideceğiz` |
| C | `["honey"]`, `shake` | `""`, `Wrong` | `iksir_yapimi_c8e8fa1b__wrong` | text equals `_defaults.json`'s `wrongPotionText`, `FinalOutcome == Bad` |

A fourth case asserts quality degradation without touching the story: `Evaluate(["boar_tusk","ember_salt","honey"], "stir")` → `power_elixir`, `Flawed`. File must end with `SMOKE OK 4/4`; a mismatch prints `SMOKE FAIL <case>: expected <x> got <y>` and calls `EditorApplication.Exit(1)`.

**4. Playable proof.** Open `Assets/_Project/Scenes/Shop.unity`, press Play: the prologue narration appears, the two `Hoşçakal` options are clickable, `Elveda, baba.` renders as a single-option button, the first customer's two replies branch, the brew panel becomes interactive at `#iksir yapımı`, and submitting `boar_tusk + ember_salt + honey / simmer` returns to dialogue showing the `Güç` ending, after which `ShopLoop` reaches `Done`.

**5. Allocation check.** Profiler recorded ~5 s while idle in `Dialogue`: `GC Alloc` per frame reads 0 B.

---

## Assumptions & contingencies

- **`JsonUtility` for runtime, `MiniJson` for the editor import.** Newtonsoft is absent from `Packages/manifest.json` and is not added; the canonical schema is flat arrays precisely so the built-in serializer suffices. *If `com.unity.nuget.newtonsoft-json` later appears in the manifest*, keep `JsonUtility` at runtime and only replace `MiniJson` in the importer — mixing parsers at runtime is the worse outcome.
- **The export is Arcweave `exportVersion: 1`.** The importer reads `exportVersion` and, *if it is not 1*, aborts with `Debug.LogError` naming the version rather than guessing, so a tool update can never corrupt story files silently.
- **`main_board` imports as a single chapter** containing both the prologue and the first customer, because that is how it is authored today. No code change is needed when the author splits it into per-customer boards — each board simply becomes its own chapter file.
- **Endings in the trial export carry no `#end:` tag**, so they import as `neutral`. *If the author tags them before implementation starts*, update the case A/B expectations in Verification step 3 to the tagged outcome; the warning count in step 2 drops accordingly.
- **Potion quality is produced by the brewing minigame, not by Arcweave.** Imported routes always use `minQuality: "any"`, so quality never blocks a branch until the brewing design asks for it; `minQuality` can then be hand-raised to `flawed`/`perfect` on a route, or tagged in Arcweave later.
