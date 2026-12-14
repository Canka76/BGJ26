# Potion Shop — Story Schema

## Authoring contract (Arcweave)

Seven rules, all cheap to type in the board view:

| # | Rule |
|---|------|
| 1 | **One board per chapter/customer**, with the board's `customId` set (`prologue`, `customer_01_soldier`). The board `customId` becomes the story file name. |
| 2 | **Start = the one element with no incoming connection.** Nothing to tag. 0 or 2+ candidates → import error listing them. |
| 3 | **End = an element with no outgoing connections.** Tag the outcome in the title: `#end:good`, `#end:neutral`, `#end:bad`. Untagged → `neutral` + warning. |
| 4 | **Brew hand-off = `#brew` or `#iksir` in the title.** Every outgoing connection's label must mention exactly one **emotion component**, via `#iksir:<id>` (title-level marker accepts `#brew`/`#iksir` interchangeably, but the connection-label tag itself is always `#iksir:<id>` — there is no `#brew:<id>` label variant). Matching is absolute: `DialogueRuntime.PickRoute` walks `verdict.routes[]` in order and returns the first route whose `emotionId` equals `BrewResult.EmotionId` (ordinal, no weighting by closeness); a route with `emotionId: "*"` is the catch-all for an unmatched brew. |
| 5 | **Emotion components:** a component's `customId` must equal an `id` in `_brewing.json`'s `emotions` list (`korku`, `ofke`, `kibir`, `keder`, `sucluluk`, `cesaret`, `uyumsuz`). |
| 6 | **Flags:** `#flag:ad` in an element title sets a flag; `#if:ad` / `#ifnot:ad` in a **connection label** shows/hides that choice. Tags are stripped from displayed text. |
| 7 | **Speaker:** assign a character component to the element, or keep writing `-Usta: …` at the start of the content. The component wins when present. |

Automatic: a labelled connection is a choice button; an unlabelled one is a plain continue; mixed labelled/unlabelled outputs on one element is an error; two unlabelled outputs is an error; choice order is `outputs[]` order.

---

## Canonical chapter file

`Assets/_Project/Story/Resources/Story/<boardCustomId>.json`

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
      "text": "Ortaçağ döneminde bir cadıyız...", "nextId": "hoscakal_39f1db1d" },

    { "id": "hoscakal_39f1db1d", "kind": "choice", "speaker": "Usta",
      "text": "Sonunda zaman geldi Nihavend, artık burası sana emanet.",
      "choices": [
        { "text": "Ama nasıl yapacağım…", "nextId": "sen_yaparsin_fd686963" },
        { "text": "Hiçbir intikam oğlununuzu geri getirmeyecek", "nextId": "digerleri_icin_1b3cd9ca" }
      ] },

    { "id": "iksir_yapimi_c8e8fa1b", "kind": "brew", "speaker": "", "text": "",
      "targetEmotions": ["power_elixir", "wisdom_elixir"],
      "nextId": "iksir_yapimi_c8e8fa1b__verdict" },

    { "id": "iksir_yapimi_c8e8fa1b__verdict", "kind": "verdict",
      "routes": [
        { "emotionId": "power_elixir",  "nextId": "guc_5ba18450" },
        { "emotionId": "wisdom_elixir", "nextId": "bilge_9805e2c2" },
        { "emotionId": "*",             "nextId": "iksir_yapimi_c8e8fa1b__wrong" }
      ] },

    { "id": "guc_5ba18450", "kind": "end", "outcome": "neutral",
      "text": "Kendimi şimdiden çok güçlü hissediyorum!...", "setFlags": [] }
  ]
}
```

Node kinds: `line | choice | brew | verdict | end`. Unused fields may be omitted; the loader normalizes `null` arrays to empty ones.

Node ids: `Slug(titleWithoutTags) + "_" + elementUuid.Substring(0,8)`, where `Slug` lowercases, transliterates `ç→c ğ→g ı→i İ→i ö→o ş→s ü→u`, turns every other run of non-alphanumerics into one `_`, trims `_`, caps at 32 chars, and falls back to `node`.

---

## Settings files

### `_brewing.json`

Tunable simulation constants; changing these never requires a recompile.

| Key | Description |
|-----|-------------|
| `emotions[]` | Emotion target circles on the disk (`id`, `displayName`, `x`, `y`, `radius`, optional `recipe[]`). An emotion with `recipe` (two herb ids) gets its `x`/`y` **re-randomized every session** by `EmotionLayout.Randomize` (see `BREWING_DESIGN.md` §2B2) — the JSON values are only the pre-randomization fallback; omit `recipe` for a fixed-position emotion. |
| `herbs[]` | Herb definitions (`id`, `displayName`, `dirX`, `dirY`, `colorHex`). |
| `tuning` | All simulation constants (see **Brewing maths** below). |

### `_defaults.json`

| Key | Description |
|-----|-------------|
| `wrongPotionText` | Text shown when the served potion misses every target emotion. |
| `wrongPotionOutcome` | `good \| neutral \| bad` for the miss ending. |

---

## Brewing maths

All constants (`C` = grind concentration: fine 0.5, medium 1.0, powder 2.0).

| Operation | Formula |
|-----------|---------|
| Mobility | `M = T < crystallizeAt ? 0 : clamp(1 + (T−50) × heatMobilityPerDegree, 0, 2)` |
| Drop | `P += dir × dropStep × C × M`, then clamp `\|P\|` to `mapRadius`. While `T > overheatAt` add jitter `P += unit(rng) × jitterAmplitude`. |
| Heat delta | Clamp `T` to `[tempMin, tempMax]`. `delta>0 & \|P\|>1e-5` → push out: `P += normalize(P) × delta × hotPushPerDegree`, re-clamped. `delta<0` → pull in: `P = Lerp(P, 0, clamp01(−delta × coldPullPerDegree))`. |
| Cursor radius | `R = clamp(baseRadius + (T−50) × radiusPerDegree, minRadius, maxRadius)` |
| Flaw at serve | `T > overheatAt` → `Overheated`; `T < crystallizeAt` → `Crystallized`; else `None`. |
| Resolve | For each target emotion `d = dist(P, centre)`, `reach = radius + R`; overlaps when `d ≤ reach`, `closeness = clamp01(1 − d/reach)`. Highest closeness wins. No overlap → `BrewResult("", 0, flaw)`. |
| Reset | `P = (0,0)`, `T = 50`, rng reseeded to `Seed`. |

### Flags set by `SubmitPotion`

| Condition | Flag |
|-----------|------|
| No overlap | `brew_missed` |
| Flaw == Overheated | `brew_overheated` |
| Flaw == Crystallized | `brew_crystallized` |
| EmotionId non-empty | `brew_<emotionId>` |

---

## Unity menu items

| Menu | Action |
|------|--------|
| `Tools/BGJ26/Import Arcweave Export…` | Opens a file picker, imports `project_settings.json` → chapter files. |
| `Tools/BGJ26/Validate Story` | Validates all chapter files; writes `Logs/story-validation.txt`. |
| `Tools/BGJ26/Build Shop Scene` | Builds `Assets/_Project/Scenes/Shop.unity` from scratch. |
| `Tools/BGJ26/Run Story Smoke Test` | Headless walk-through; writes `Logs/story-smoke.txt`. |
