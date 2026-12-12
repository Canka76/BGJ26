# Arcweave export snapshots

These are **hand-patched** raw Arcweave exports, kept here because the live Arcweave
project does not yet carry all the tags/fixes applied below. **Do not re-export from
Arcweave and import that file directly** — it will silently lose every fix listed here
and the import will fail (or worse, succeed with wrong content) the same way it did
before these were applied.

## `2026-12-12-tagged.json`

Hand-patched on top of the raw `untitled-project-2026-12-12-122259-...` export
(1.gün/2.gün/3.gün — burokrat, aristokrat, "emekli müfettiş"/dedektif). Fixes applied,
none of which exist in the Arcweave source yet:

- `customId`: `1.gün`→`customer_02_burokrat`, `2.gün`→`customer_03_aristokrat`,
  `3.gün`→`customer_04_dedektif` (all three boards had placeholder/colliding ids).
- `#order:0/1/2` on each board's entry element.
- `#iksir:<id>` on every brew branch (14 total) — the designer tagged these with
  Arcweave component-mention labels ("Kızılkök + İnci çiçeği" etc.) or left the
  catch-all branch unlabeled instead of using our tag convention.
- `#gazete:<ad>` on the 5 newspaper elements (4 original + 1 new one inserted after
  `emekli_mufettis_8a273ba0`, see below). Sprites for these don't exist yet —
  `Resources/Newspapers/` is empty until the designer delivers the PNGs; `Validate
  Story` will report "unknown gazete sprite" until then, expected.
- 2 new technical "gün kapısı" elements (one in 2.gün, one in 3.gün): Arcweave has no
  single entry element per board (each day opens with one of two alternate
  newspapers depending on the previous day's brew outcome) — these pick the right one
  via `#if:brew_uyumsuz` / `#ifnot:brew_uyumsuz` and `#if:brew_karisik_aristokrat` /
  `#ifnot:brew_karisik_aristokrat` (DialogueRuntime auto-resolves a textless
  single-visible-choice node without showing a button).
- The day-3 "iç ses" branch used Arcweave's **native** Branch/Condition feature
  (`itiraf_etti.itiraf_etti == true/false`) instead of our tag convention — replaced
  with two plain `#ifnot:brew_uyumsuz` / `#if:brew_uyumsuz` connections carrying the
  same meaning.
- `#end:good|neutral|bad` on burokrat's two endings and all of aristokrat's/
  dedektif's result lines, which only had **jumper** connections (Arcweave's "long
  line" shortcut) pointing across board boundaries into the *next day's* newspaper —
  our chapter model can't follow a `nextId` across chapter files, so those jumper
  connections were cut and the lines turned into proper endings in their own chapter;
  the actual day-to-day transition is the gate elements above, driven by the same
  `brew_<id>` flags.
  - Burokrat: `itiraf_etti=false` (uyumsuz/bad) → `#end:bad`; confession (good) →
    `#end:good`. **The newspaper this unlocks is the opposite of what the name
    suggests** — bad (no confession, nothing happens) → "Gazete (Olaysız yol)";
    good (confession/gossip) → "Gazete (İntihar son)", since revealing the corruption
    secret is what triggers the suicide. Verified against the designer's own jumper
    wiring, not guessed.
  - Aristokrat: "Doğru iksir" → `good`, both "yarısı doğru" → `neutral`, "yanlış
    iksir" → `bad` — **this tier mapping was our call, not the designer's**; flag
    it for confirmation.

## If the Arcweave project changes before these land upstream

Re-apply the same tags/fixes to the new export by hand (or ask whoever maintains the
import pipeline to redo it) — importing a fresh, untagged export directly will fail
the same way the original did.
