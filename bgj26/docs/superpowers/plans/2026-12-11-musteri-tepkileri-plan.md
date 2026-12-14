# Müşteri Tepkileri (sprite + anim + mutlak iksir + end-node görünürlüğü) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Arcweave'de yazılan `#sprite:`, `#anim:` ve mutlak `#iksir:<id>` etiketlerinin
kanonik JSON'a düşmesini, runtime'da müşteri sprite'ını/kısa hareketini oynatmasını ve
her `end` node'unun oyuncu onaylayana kadar ekranda kalmasını sağlamak.

**Architecture:** Mevcut üç katman korunur (Arcweave → `ArcweaveImporter` →
`Resources/Story/*.json` → `StoryDatabase.Parse` → `DialogueRuntime` → `ShopLoop` FSM →
UI). `StoryNode`'a iki yeni alan (`sprite`, `anim`) eklenir; `VerdictRoute.minCloseness`
kaldırılır (mutlak eşleşme). Yeni `CharacterStage` MonoBehaviour'u sprite sayfasını bir
kez yükler ve `ShopLoop`'un çağırdığı `Apply(node)` ile sahneyi günceller. `ShopLoop` ve
`DialogueView`, `Finished` durumunu `ChapterEnd`'e senkron geçiş yerine oyuncu onayı
bekleyen bir ara adıma çevirir.

**Tech Stack:** Unity 6000.0.71f1, URP 2D, `JsonUtility` (dictionary/polimorfizm yok,
public field-only `[Serializable]` sınıflar), editor-only `MiniJson.cs`, asmdef yok,
Newtonsoft yok.

**Spec:** `docs/superpowers/specs/2026-12-11-musteri-tepkileri-design.md`

## Global Constraints

- Runtime JSON yalnızca `JsonUtility` ile okunur: tüm yeni/değişen alanlar public field,
  düz dizi veya `string`/`float`/`int`; dictionary veya polimorfik tip yok.
- Import **all-or-nothing**: herhangi bir `ERROR` varsa hiçbir `.json` dosyası yazılmaz,
  bulgular `Logs/story-import.txt`'ye düşer (mevcut davranış, dokunulmuyor).
- `StoryValidator` bilinmeyen id'leri `ERROR`, erişilemeyen node/kullanılmayan flag'i
  `WARN` olarak raporlar — yeni kontroller aynı kalıba (`Err`/`Warn` + `Logs/story-
  validation.txt`) oturur.
- `characterId` şemaya **girmiyor** (tek karakter var, kapsam dışı — tasarım kararı).
- Kalite/yakınlık katmanı yok: iksir eşleşmesi mutlak, bir iksir → bir dal.
- Sprite adları dosya yolu değil, tek bir sayfadaki (`Assets/_Project/Story/Resources/
  Characters/*.png`) alt-sprite adlarıdır.
- Animasyon kümesi sabit ve kodda tanımlı: `titre`, `zipla`, `geri_cekil`, `solup_git`.
- `DialogueRuntime` ve `StoryFlags`'in genel sözleşmesi değişmiyor (yalnızca `PickRoute`
  karşılaştırması sadeleşiyor).

## Review Focus

- **Boş `#sprite:`/`#anim:` (etiket var, değer yok) veya tanınmayan ad:** import
  `ERROR` vermeli, sessizce boş sprite/anim yazmamalı.
- **`#iksir` çıkışında `#iksir:<id>` etiketi unutulmuş:** import `ERROR` vermeli (mevcut
  "no emotion component mention" mesajının yerini alıyor, davranış aynı kalmalı).
- **Bir `end` node'una art arda iki kez varılması** (ör. aynı bölüm tekrar oynatılamaz
  ama `Finished` durumunda yanlışlıkla `Advance()`/`Choose()` çağrılması): `DialogueRuntime`
  zaten `InvalidOperationException` fırlatıyor — yeni `OnContinueFromEnd` yolunun bu
  istisnayı tetiklemediği doğrulanmalı.
- **Sahnede `CharacterStage` yokken** (`demo_Scene` gibi) `ShopLoop`'un çökmemesi —
  `BrewView`'daki `?.` kalıbıyla aynı güvenlik.
- **`end` node'una iki farklı yoldan varmak** (düz `Choose`→`end` ve `brew`→`verdict`→
  `end`): ikisi de aynı "oyuncu onaylayana kadar ekranda kal" davranışını göstermeli —
  tek bir kod yolundan geçmediklerinde biri unutulabilir.

---

## Task 1: `StoryDoc` şema değişikliği — `sprite`/`anim` eklenir, `minCloseness` kaldırılır

**Files:**
- Modify: `Assets/_Project/Scripts/Story/StoryDoc.cs:20-44` (`VerdictRoute`, `StoryNode`)
- Modify: `Assets/_Project/Scripts/Story/StoryLoader.cs:113-170` (`Normalize`)
- Test: `Assets/_Project/Scripts/Editor/StorySmokeTest.cs` (mevcut dosyada yeni bir case
  olarak; bkz. Adım 3)

**Interfaces:**
- Produces: `StoryNode.sprite: string`, `StoryNode.anim: string` (her ikisi de
  `Normalize` sonrası asla `null`, boşsa `""`). `VerdictRoute` artık yalnızca
  `emotionId: string`, `nextId: string` taşır — `minCloseness` alanı **yok**.
- Consumes: Task 2 (importer) bu iki alanı yazar; Task 4 (`DialogueRuntime.PickRoute`)
  `VerdictRoute`'u `minCloseness` olmadan karşılaştırır; Task 6 (`CharacterStage`)
  `StoryNode.sprite`/`.anim`'i okur.

- [ ] **Step 1: `StoryDoc.cs`'de `VerdictRoute.minCloseness` alanını sil, `StoryNode`'a
  `sprite`/`anim` ekle**

```csharp
[Serializable] public class VerdictRoute {
    public string emotionId;
    public string nextId;
}
[Serializable] public class StoryNode {
    public string id, kind, speaker, text, nextId, outcome;
    public string sprite, anim;
    public string[] setFlags, targetEmotions;
    public StoryChoice[] choices;
    public VerdictRoute[] routes;
    [NonSerialized] public NodeKind kindEnum;
    [NonSerialized] public Outcome  outcomeEnum;
}
```

- [ ] **Step 2: `StoryLoader.Normalize`'da `sprite`/`anim`'i `null` → `""` yap, route
  normalizasyonundan `Mathf.Clamp01(route.minCloseness)` satırını sil**

`Normalize`'ın node döngüsünde (`StoryLoader.cs:134-138` civarı) `node.sprite ??=
string.Empty; node.anim ??= string.Empty;` ekle. Route döngüsünde (`StoryLoader.cs:159-
165` civarı) `route.minCloseness` satırını kaldır, `route.emotionId ??= string.Empty;
route.nextId ??= string.Empty;` kalsın.

- [ ] **Step 3: Projeyi derle, derleme hatalarının yalnızca beklenen üç dosyada
  olduğunu doğrula**

Bu adımdan sonra proje **derlenmez** — `VerdictRoute.minCloseness` alanı silindiği
için `ArcweaveImporter.cs:482,493`, `StoryValidator.cs:203,205` ve
`DialogueRuntime.cs:108` hâlâ bu alana referans veriyor. Beklenen: Unity konsolunda
(veya `dotnet build`/Unity'nin ürettiği derleme hata listesinde) **yalnızca** bu üç
dosyadan gelen "`minCloseness` does not exist" hataları görünür, başka hiçbir dosyada
hata yok. Bu, Task 2/3/4'ün üstleneceği değişikliklerin kapsamını doğrular; proje
Task 4 tamamlanana kadar derlenmeyecek durumda kalır (sıradaki task'lar bunu
düzeltir).

- [ ] **Step 4: Commit**

```bash
git add Assets/_Project/Scripts/Story/StoryDoc.cs Assets/_Project/Scripts/Story/StoryLoader.cs
git commit -m "feat(story): add sprite/anim to StoryNode, drop minCloseness"
```

---

## Task 2: Importer — `#sprite:`/`#anim:` etiketleri, mutlak `#iksir:<id>` dalları

**Files:**
- Modify: `Assets/_Project/Scripts/Editor/ArcweaveImporter.cs:606-644` (`TitleInfo`,
  `ParseTitleTags`)
- Modify: `Assets/_Project/Scripts/Editor/ArcweaveImporter.cs:323-432` (kind-decision
  bloğu: `end`/`choice`/`line` node üretimi, `sprite`/`anim` alanlarının node'lara
  yazılması)
- Modify: `Assets/_Project/Scripts/Editor/ArcweaveImporter.cs:433-525` (`EmitBrewNodes`)
- Modify: `Assets/_Project/Scripts/Editor/ArcweaveImporter.cs:693-699`
  (`ExtractComponentMention` — siliniyor) ve çağrıldığı `EmitBrewNodes:460`

**Interfaces:**
- Consumes: Task 1'in `StoryNode.sprite`/`.anim`/`VerdictRoute` (iki alanlı) şekli.
- Produces: `TitleInfo.Sprite: string`, `TitleInfo.Anim: string` (her ikisi de boş =
  etiket yok); her üretilen `StoryNode`'un `sprite`/`anim` alanları doldurulmuş olarak
  `nodes` listesine eklenir. `EmitBrewNodes` artık bir bağlantı etiketindeki
  `#iksir:<id>` regex'ini okuyarak `VerdictRoute.emotionId`'yi doğrudan üretir; component
  çözümlemesi yok.

- [ ] **Step 1: `TitleInfo`'ya `Sprite`/`Anim` ekle, `ParseTitleTags`'a `#sprite:`/
  `#anim:` ayrıştırmasını ekle**

```csharp
private sealed class TitleInfo {
    public bool IsBrew;
    public string EndOutcome = "";
    public List<string> Flags = new List<string>();
    public int? Order;
    public string Sprite = "";
    public string Anim = "";
    public string CleanTitle = "";
}
```

`ParseTitleTags` içinde (`ArcweaveImporter.cs:621-644`), `orderMatch` bloğunun hemen
altına:

```csharp
var spriteMatch = Regex.Match(rawTitle, @"#sprite:([A-Za-z0-9_]+)", RegexOptions.IgnoreCase);
if (spriteMatch.Success) info.Sprite = spriteMatch.Groups[1].Value;

var animMatch = Regex.Match(rawTitle, @"#anim:([A-Za-z0-9_]+)", RegexOptions.IgnoreCase);
if (animMatch.Success) info.Anim = animMatch.Groups[1].Value;
```

`clean` üreten `Regex.Replace(rawTitle, @"#(end|flag|order):\S+", ...)` satırını
(`:639`) `@"#(end|flag|order|sprite|anim):\S+"` olacak şekilde genişlet — aksi halde
`#sprite:asker_kizgin` temizlenmiş başlıkta kalır ve slug'a karışır.

- [ ] **Step 2: Node üretiminin üç yerinde (`end`, `choice`, `line`) `sprite`/`anim`
  alanlarını `info.Sprite`/`info.Anim`'den doldur**

`ArcweaveImporter.cs:323-432` aralığında `end` (satır ~330), `choice` (satır ~380) ve
tek-çıkışlı `line` node'u üreten üç `new StoryNode { ... }` literalinin her birine
`sprite = info.Sprite, anim = info.Anim,` ekle. Diğer tüm alanlar değişmez.

- [ ] **Step 3: `EmitBrewNodes` imzasına `TitleInfo` ekle, component çözümlemesini
  `#iksir:<id>` regex'iyle değiştir**

`EmitBrewNodes` imzasına `TitleInfo info` parametresi ekle (çağrı yerinde
`ArcweaveImporter.cs:379` civarında `info` zaten scope'ta, geçir). `foreach (var conn in
outputConns)` döngüsü içinde (`:455-465` civarı):

```csharp
string rawLabel = StrField(conn, "label");
var idMatch = Regex.Match(HtmlToText(rawLabel), @"#iksir:([A-Za-z0-9_]+)", RegexOptions.IgnoreCase);
if (!idMatch.Success)
{
    findings.Add(Err(file, nodeId, "brew branch label has no #iksir:<id> tag"));
    continue;
}
string emotionId = idMatch.Groups[1].Value;
```

`ExtractComponentMention` çağrısı ve `components`/fallback-uuid bloğu (`:456-477`
civarı, eski `compUuid`/`components.TryGetValue` satırları) **silinir**. `routes.Add`
satırından `minCloseness = 0f` kaldırılır (Task 1 sonrası zaten derlenmez, burada
sadece literal temizleniyor). Trailing catch-all (`:493`) aynı kalır, `minCloseness`
olmadan: `routes.Add(new VerdictRoute { emotionId = "*", nextId = nodeId + "__wrong" });`

Brew node'u üreten literal'e (`EmitBrewNodes` içindeki `kind = "brew"` bloğu) `sprite =
info.Sprite, anim = info.Anim,` ekle; `__verdict` ve `__wrong` node'ları boş kalır
(`sprite = "", anim = ""`), tasarımda belirtildiği gibi.

- [ ] **Step 4: Artık kullanılmayan `ExtractComponentMention` ve `MentionRegex`'i sil**

`ArcweaveImporter.cs:685-699` civarındaki `MentionRegex` ve `ExtractComponentMention`
metodunu kaldır — başka hiçbir çağıranı yok (Step 3 ile tek kullanım yeri silindi).

- [ ] **Step 5: Unity Editor'da `Tools/BGJ26/Import Arcweave Export…` ile mevcut
  Arcweave export dosyasını yeniden import et (component bağlantıları henüz
  `#iksir:<id>` etiketine çevrilmediği için bu adımda `ERROR` beklenir)**

Beklenen: `Logs/story-import.txt` içinde `iksir_yapimi_...` dalları için "brew branch
label has no #iksir:<id> tag" hataları. Bu, Step 6'nın ön koşulunun doğrulanmasıdır —
import gerçekten eski component-mention etiketini artık kabul etmiyor.

- [ ] **Step 6: Arcweave'de `power elixir`/`wisdom elixir` bağlantı etiketlerine
  `#iksir:power_elixir` / `#iksir:wisdom_elixir` ekle (export dosyasını elden geçir
  veya aynı session'da düzenlenmiş export'u kullan), yeniden import et**

Beklenen: `Logs/story-import.txt` sonunda `0 errors`, `main_board.json` yazılır.

- [ ] **Step 7: Commit**

```bash
git add Assets/_Project/Scripts/Editor/ArcweaveImporter.cs
git commit -m "feat(import): #sprite/#anim tags, absolute #iksir:<id> brew routing"
```

---

## Task 3: Validator — sprite/anim/iksir id doğrulaması

**Files:**
- Modify: `Assets/_Project/Scripts/Editor/StoryValidator.cs:44-138` (`RunFromCli`,
  sprite-sayfası adlarının toplanması)
- Modify: `Assets/_Project/Scripts/Editor/StoryValidator.cs:142-265` (`ValidateDoc`)

**Interfaces:**
- Consumes: Task 1'in `StoryNode.sprite`/`.anim` alanları, Task 2'nin ürettiği
  `main_board.json`.
- Produces: her node için sprite/anim adı doğrulaması; `routes[].emotionId` kontrolünden
  `minCloseness` ile ilgili son-route kontrolü sadeleşir.

- [ ] **Step 1: `RunFromCli` içinde sprite sayfasındaki tüm alt-sprite adlarını topla**

`RunFromCli`'nin brew-config yükleme adımının (`:91-99` civarı) hemen altına:

```csharp
var spriteNames = new HashSet<string>(StringComparer.Ordinal);
foreach (string guid in AssetDatabase.FindAssets("t:Sprite", new[] { "Assets/_Project/Story/Resources/Characters" }))
{
    string path = AssetDatabase.GUIDToAssetPath(guid);
    foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path))
        if (obj is Sprite s) spriteNames.Add(s.name);
}
var animNames = new HashSet<string>(StringComparer.Ordinal) { "titre", "zipla", "geri_cekil", "solup_git" };
```

`ValidateDoc` çağrısına (`:124` civarı) `spriteNames, animNames` parametrelerini ekle.

- [ ] **Step 2: `ValidateDoc` imzasına `spriteNames`/`animNames` ekle, her node için
  doğrula**

`ValidateDoc`'un `foreach (var node in doc.nodes)` döngüsünün en başına (switch'ten
önce, `:155` civarı, her `kindEnum` için ortak):

```csharp
if (!string.IsNullOrEmpty(node.sprite) && !spriteNames.Contains(node.sprite))
    findings.Add(Err(file, node.id, $"unknown sprite '{node.sprite}'"));
if (!string.IsNullOrEmpty(node.anim) && !animNames.Contains(node.anim))
    findings.Add(Err(file, node.id, $"unknown anim '{node.anim}'"));
```

- [ ] **Step 3: `Verdict` case'indeki son-route kontrolünü `minCloseness`'sız yap**

`:203-206` civarındaki `if (last.emotionId != "*" || last.minCloseness != 0f)`
satırını `if (last.emotionId != "*")` olarak sadeleştir.

- [ ] **Step 4: Negatif test — bilinmeyen sprite/anim adının `ERROR` verdiğini
  doğrula**

`main_board.json`'daki herhangi bir node'un `"sprite"` alanına geçici olarak
`"yok_boyle_bir_sprite"` yaz, `Tools/BGJ26/Validate Story` çalıştır,
`Logs/story-validation.txt`'de `ERROR main_board.json:<nodeId>: unknown sprite
'yok_boyle_bir_sprite'` satırını doğrula. Aynısını `"anim": "yok_boyle_bir_hareket"`
ile tekrarla (`unknown anim` mesajı). İki testten sonra `main_board.json`'ı geri al
(bu dosya importer çıktısıdır, elle kalıcı değişiklik bırakılmaz).

- [ ] **Step 5: `Tools/BGJ26/Validate Story` çalıştır, `Logs/story-validation.txt`'in
  `0 errors` ile bittiğini doğrula**

Task 2 Step 6'da import edilmiş temiz `main_board.json` üzerinde beklenen: `sprite`/
`anim` alanları henüz boş olduğu için (designer'ın `#sprite:`/`#anim:` eklediği bir
örnek board henüz yok) bu kontroller tetiklenmez, `0 errors` beklenir.

- [ ] **Step 6: Commit**

```bash
git add Assets/_Project/Scripts/Editor/StoryValidator.cs
git commit -m "feat(validator): check sprite/anim ids, simplify verdict catch-all rule"
```

---

## Task 4: `DialogueRuntime.PickRoute` — mutlak eşleşme

**Files:**
- Modify: `Assets/_Project/Scripts/Story/DialogueRuntime.cs:101-112` (`PickRoute`)
- Modify: `Assets/_Project/Scripts/Editor/StorySmokeTest.cs` (Case A/B/C beklentileri —
  bkz. Step 2)

**Interfaces:**
- Consumes: Task 1'in iki-alanlı `VerdictRoute`.
- Produces: `PickRoute(StoryNode verdict, BrewResult result): VerdictRoute` — imza
  değişmez, yalnızca gövde `minCloseness` karşılaştırmasını kaybeder.

- [ ] **Step 1: `PickRoute` gövdesini sadeleştir**

```csharp
private static VerdictRoute PickRoute(StoryNode verdict, BrewResult result)
{
    for (int i = 0; i < verdict.routes.Length; i++)
    {
        var route = verdict.routes[i];
        if (route.emotionId == "*" ||
            string.Equals(route.emotionId, result.EmotionId, StringComparison.Ordinal))
            return route;
    }
    return null;
}
```

`PickRoute`'un hemen üstündeki XML doc-comment'i (`DialogueRuntime.cs:100`,
"First route whose emotion matches (or is the catch-all '*') and whose minCloseness
is met.") de güncelle — `minCloseness` ibaresini sil: `/// First route whose emotion
matches (or is the catch-all '*').`

- [ ] **Step 2: `StorySmokeTest.cs`'deki Case A/B/C'nin beklenen route seçimini
  gözden geçir**

Case A (`power_elixir` merkezinde, `Closeness` yüksek) ve Case B (`wisdom_elixir`
merkezinde) zaten `minCloseness: 0` route'larına denk düştüğü için sonuç değişmez; bu
adım yalnızca `StorySmokeTest.cs`'in `VerdictRoute` literalı varsa (yoktur — smoke test
yalnızca `DialogueRuntime`'ı sürüyor) derlenebilirliğini doğrulamaktır.

- [ ] **Step 3: `Tools/BGJ26/Run Story Smoke Test` çalıştır, `SMOKE OK 8/8` çıktığını
  doğrula**

- [ ] **Step 4: Commit**

```bash
git add Assets/_Project/Scripts/Story/DialogueRuntime.cs
git commit -m "feat(runtime): absolute emotion matching in PickRoute"
```

---

## Task 5: `end` node'u oyuncu onaylayana kadar ekranda kalır

**Files:**
- Modify: `Assets/_Project/Scripts/Story/DialogueRuntime.cs:38` (`CanAdvance`)
- Modify: `Assets/_Project/Scripts/UI/DialogueView.cs:88-113` (`Render`)
- Modify: `Assets/_Project/Scripts/Game/ShopLoop.cs:152-189` (`OnAdvance`,
  `AfterDialogueStep`, `OnBrewed`)

**Interfaces:**
- Produces: `DialogueRuntime.CanAdvance` artık `Line` **veya** `Finished` için true.
  `ShopLoop`'a yeni private `OnContinueFromEnd()` eklenir; `AfterDialogueStep` ve
  `OnBrewed`'in `Finished` dalları `SetPhase(ChapterEnd)`'e doğrudan gitmek yerine
  `Render` çağırıp `Dialogue` fazında kalır, oyuncunun devam butonuna basması
  `OnContinueFromEnd`'i tetikler.
- Consumes: Task 6, `CharacterStage.Apply`'ı bu aynı render noktalarına ekleyecek —
  bu task'ın `Render`/`Apply` çağrı sıralamasını bozmaması gerekir (sıra: önce `Apply`,
  sonra `Render` ya da tersi önemsiz, ikisi de aynı node üzerinde okur).

- [ ] **Step 1: `DialogueRuntime.CanAdvance`'i `Finished`'ı da kapsayacak şekilde
  genişlet**

```csharp
public bool CanAdvance => Current != null &&
    (Current.kindEnum == NodeKind.Line || Current.kindEnum == NodeKind.End);
```

- [ ] **Step 2: `DialogueView.Render`'da davranış değişmez** (zaten `CanAdvance`'e
  bakıyor — `:89-113`), ama `end` node'unda devam butonunun metni karışmasın diye
  kontrol et: `_continueButton` zaten "▶ Devam" sabit metniyle oluşturuluyor
  (`DialogueView.cs:66`), değişiklik gerekmiyor.

- [ ] **Step 3: `ShopLoop`'a `OnContinueFromEnd` ekle, `OnAdvance`'i `Finished`
  durumuna göre dallandır**

`ShopLoop.cs:152-156`'daki `OnAdvance`'i değiştir:

```csharp
private void OnAdvance()
{
    if (_runtime.Finished) { OnContinueFromEnd(); return; }
    _runtime.Advance();
    AfterDialogueStep();
}

private void OnContinueFromEnd()
{
    SetPhase(ShopPhase.ChapterEnd);
}
```

- [ ] **Step 4: `AfterDialogueStep`'in `Finished` dalını `ChapterEnd`'e geçmeden
  render'da bırak**

`ShopLoop.cs:164-179`:

```csharp
private void AfterDialogueStep()
{
    if (_runtime.AwaitingBrew)
    {
        SetPhase(ShopPhase.Brewing);
    }
    else
    {
        _dialogueView.Render(_runtime);
    }
}
```

(`Finished` dalı ayrıca ele alınmıyor artık: `Render` zaten `CanAdvance`
`true` olduğu için devam butonunu gösterir; oyuncu bastığında `OnAdvance` →
`OnContinueFromEnd` devreye girer.)

- [ ] **Step 5: `OnBrewed`'i aynı şekilde düzelt — `Finished` ise `ChapterEnd`'e
  atlamadan önce `Render` çağır**

`ShopLoop.cs:181-189`:

```csharp
private void OnBrewed(BrewResult result)
{
    _runtime.SubmitPotion(result);

    if (_runtime.Finished)
    {
        _dialogueView.Show();
        _dialogueView.Render(_runtime);
        SetPhase(ShopPhase.Dialogue);   // valid transition: Brewing→Dialogue (SetPhase.cs:56-60)
    }
    else
    {
        SetPhase(ShopPhase.Dialogue);
    }
}
```

`SetPhase`'in geçiş tablosunda (`ShopLoop.cs:52-75`) `Brewing→ChapterEnd` zaten geçerli
bir geçiş olarak tanımlı duruyordu; `end` node'unun artık her zaman `Dialogue` fazında
gösterilip oradan `ChapterEnd`'e geçmesiyle bu satır fiilen kullanılmaz hale gelir —
`switch` ifadesinden **silinmez** (geçersiz bir durumu erken reddetmek zarar vermez),
ama davranışın artık hep `Brewing→Dialogue→(OnContinueFromEnd)→ChapterEnd` yolundan
geçtiği yorum olarak not edilir.

- [ ] **Step 6: İki yoldan da `end`'e varmanın aynı davrandığını doğrula**

(a) **Düz diyalog yolu:** Unity Editor'da Play Mode'a gir, bir `Choose`/`Advance`
zinciriyle doğrudan bir `end` node'una var (brew'e hiç uğramadan — `main_board.json`'da
böyle bir dal yoksa `korkmus_07a5df8a` → ... yerine geçici olarak herhangi bir `line`
node'un `nextId`'sini bir `end` node'una çevirip test et, sonra geri al). Devam
butonuna basmadan bölümün geçmediğini, bastıktan sonra `ChapterEnd`'e geçtiğini
gözle. (b) **Brew yolu:** `iksir_yapimi_...` node'una kadar oyna, bir iksir teslim et,
`__wrong` veya `guc_.../bilge_...` node'una düş; aynı şekilde devam butonu basılana
kadar ekranın donduğunu doğrula. İki yol da aynı `OnContinueFromEnd` metodundan
geçtiği için (Task 5 Step 3-5) tek bir kod yolu test edilmiş olur, ama görsel
doğrulama her iki tetikleyiciyi (`OnAdvance`/`OnChoose` zinciri ve `OnBrewed`) ayrı
ayrı kapsamalı.

Beklenen: her iki yolda da `end` node'unun metni ekranda kalıcı görünür, devam butonu
aktif, basınca `ShopLoop.Phase` `ChapterEnd`'e geçer (Console'da `[ShopLoop] Chapter
ended: ...` logu). Hiçbir adımda `InvalidOperationException` konsola düşmez —
`OnContinueFromEnd` `_runtime.Advance()`/`.Choose()`'u hiç çağırmadığı için
(`DialogueRuntime`'ın `Finished` durumunda bunları reddetmesi tetiklenmez) bu
yapısal olarak garanti, ayrıca test edilmesi gereken bir dal değil — yalnızca
Console'da hata olmadığını gözlemlemek yeterli.

- [ ] **Step 7: Commit**

```bash
git add Assets/_Project/Scripts/Story/DialogueRuntime.cs Assets/_Project/Scripts/Game/ShopLoop.cs
git commit -m "fix(shoploop): end nodes stay visible until the player confirms"
```

---

## Task 6: `CharacterStage` — sprite sayfası + kısa hareketler

**Files:**
- Create: `Assets/_Project/Scripts/UI/CharacterStage.cs`
- Modify: `Assets/_Project/Scripts/Game/ShopLoop.cs:28-45` (`Awake` — `_stage`'i bul),
  `:85-89` ve `:164-179` ve `:181-189` (Task 5'in render noktalarına `Apply` ekle)

**Interfaces:**
- Consumes: Task 1'in `StoryNode.sprite`/`.anim`; Task 5'in render noktaları.
- Produces: `CharacterStage.Apply(StoryNode node): void`, `CharacterStage.Hide(): void`.
  `ShopLoop` bu ikisini `BrewView` ile aynı null-güvenli kalıpla (`_stage?.Apply(...)`)
  çağırır.

- [ ] **Step 1: `CharacterStage.cs` — sprite sözlüğü ve hard-reset/apply sırası**

```csharp
namespace BGJ26.UI
{
    public sealed class CharacterStage : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer _renderer;
        private Dictionary<string, Sprite> _sprites;
        private Vector3 _basePos;
        private Color _baseColor;
        private string _activeAnim;
        private float _animT;

        private void Awake()
        {
            _sprites = new Dictionary<string, Sprite>(StringComparer.Ordinal);
            foreach (var s in Resources.LoadAll<Sprite>("Characters"))
                _sprites[s.name] = s;
            if (_renderer != null) { _basePos = _renderer.transform.localPosition; _baseColor = _renderer.color; }
        }

        public void Apply(StoryNode node)
        {
            if (_renderer == null || node == null) return;
            ResetTransform();
            if (!string.IsNullOrEmpty(node.sprite) && _sprites.TryGetValue(node.sprite, out var sp))
                _renderer.sprite = sp;
            if (!string.IsNullOrEmpty(node.anim)) { _activeAnim = node.anim; _animT = 0f; }
        }

        public void Hide() => ResetTransform();

        private void ResetTransform()
        {
            _activeAnim = null;
            if (_renderer == null) return;
            _renderer.transform.localPosition = _basePos;
            _renderer.color = _baseColor;
        }

        private void Update() { /* Step 2 */ }
    }
}
```

Not: `Update`'in gövdesi Step 2'de `_activeAnim`'e göre dallanan switch/if olarak
yazılır; burada yalnızca dosyanın derlenebilir iskeleti var.

- [ ] **Step 2: `Update` içinde dört sabit hareketi uygula (coroutine değil, süre
  sayan tek aktif hareket)**

Her hareket `_animT` 0→1 arası ilerlerken `_renderer.transform.localPosition`/`.color`'ı
`_basePos`/`_baseColor`'dan türetilmiş bir ofsetle değiştirir, `_animT >= 1` olunca
`ResetTransform()` çağrılır. Süre/genlik değerleri builder'a bırakılmıştır (tasarımda
belirtildiği gibi); dört hareketin görsel niyeti: `titre` ufak yüksek frekanslı
pozisyon sarsıntısı, `zipla` tek seferlik yukarı-aşağı pozisyon eğrisi, `geri_cekil`
geriye doğru pozisyon kayması, `solup_git` alfa'yı düşürüp geri getiren renk eğrisi.

- [ ] **Step 3: `ShopLoop.Awake`'de `CharacterStage`'i bul**

`ShopLoop.cs:28-45` içindeki `_brewView = FindFirstObjectByType<BrewView>(...)`
satırının yanına: `_stage = FindFirstObjectByType<CharacterStage>(FindObjectsInactive.Include);`
(uyarı loglamaya gerek yok — `BrewView` zaten `Debug.LogError` basıyor, `CharacterStage`
için sessiz `?.` yeterli, tasarımda "inert" olarak belirtildi). `private CharacterStage
_stage;` alanını diğer private field'ların yanına ekle.

- [ ] **Step 4: Task 5'in üç render noktasına `_stage?.Apply(_runtime.Current)` ekle**

`OnEnterPhase(Dialogue)` (`:85-89`), `AfterDialogueStep`'in `else` dalı (`:164-179`,
Task 5 Step 4 sonrası hali) ve `OnBrewed`'in `Finished` dalı (Task 5 Step 5 sonrası
hali) — her birinde `_dialogueView.Render(_runtime)` çağrısının hemen yanına
`_stage?.Apply(_runtime.Current)` eklenir. Brewing fazına girişte (`:91-95`) `_stage`'e
dokunulmaz — karakter sahnede kalır (tasarımın açık kararı).

- [ ] **Step 5: Boş bir `CharacterStage` GameObject'ini `Shop.unity`'ye ekle (sprite
  sayfası henüz yoksa `_renderer` boş bırakılabilir — `Apply` null-check ile no-op
  kalır)**

Editor'da elle: `ShopLoop` GameObject'inin yanına `CharacterStage` bileşeni taşıyan bir
child obje ekle, `SceneBuilder.cs:59-67`'deki yorumla aynı mantıkla (BrewView gibi elle
sahneye konur) — bu adım `SceneBuilder.cs`'yi **değiştirmez**, yalnızca sahneye elle
ekleme talimatıdır.

- [ ] **Step 6: Play Mode'da bir node'da `#sprite:`/`#anim:` etiketli test verisiyle
  (Task 7'de gerçek veri gelecek; bu adımda `main_board.json`'a elle geçici bir test
  değeri yazılıp Play sonrası geri alınabilir) sprite değişimini ve hareketi gözle
  doğrula**

- [ ] **Step 7: `CharacterStage` GameObject'ini sahneden geçici olarak devre dışı
  bırakıp (`SetActive(false)` ya da sil) Play Mode'da oyna, `ShopLoop`'un hiçbir
  `NullReferenceException` fırlatmadan normal çalıştığını doğrula, sonra objeyi geri
  getir**

Beklenen: Console'da hata yok; diyalog ve brew fazları `CharacterStage` yokmuş gibi
sprite/anim uygulanmadan ama aksamadan ilerler — `BrewView` için zaten kurulu olan
`?.` güvenlik kalıbının `_stage` için de geçerli olduğunun kanıtı.

- [ ] **Step 8: Commit**

```bash
git add Assets/_Project/Scripts/UI/CharacterStage.cs Assets/_Project/Scripts/Game/ShopLoop.cs Assets/_Project/Scenes/Shop.unity
git commit -m "feat(ui): CharacterStage plays node sprite/anim during dialogue"
```

---

## Task 7: Designer rehberini ve SCHEMA.md'yi gerçek duruma güncelle

**Files:**
- Modify: `Assets/_Project/Story/DESIGNER_GUIDE.md` (başlıktaki "henüz çalışmıyor"
  notları ve `end`-node uyarıları kaldırılır)
- Modify: `Assets/_Project/Story/SCHEMA.md` (kural 4 ve 5 — `#iksir:<id>` mutlak
  eşleşmeye, `VerdictRoute` örneği iki alanlı şemaya güncellenir)

**Interfaces:**
- Consumes: Task 1-6'nın tamamlanmış, doğrulanmış hali.

- [ ] **Step 1: `DESIGNER_GUIDE.md`'deki iki "Not" bloğunu (dosya başı ve madde 5) sil
  — artık doğru çalışıyor**

- [ ] **Step 2: `SCHEMA.md` kural 4/5'i ve canonical chapter örneğindeki
  `VerdictRoute` JSON'unu (`minCloseness` alanı olmadan, `#iksir:<id>` ile) güncelle**

- [ ] **Step 3: `Tools/BGJ26/Validate Story` ve `Tools/BGJ26/Run Story Smoke Test`'i
  son kez çalıştırıp ikisinin de temiz geçtiğini doğrula**

- [ ] **Step 4: Commit**

```bash
git add Assets/_Project/Story/DESIGNER_GUIDE.md Assets/_Project/Story/SCHEMA.md
git commit -m "docs(story): update designer guide and schema for shipped behavior"
```
