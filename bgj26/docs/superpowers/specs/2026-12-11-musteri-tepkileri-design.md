# Müşteri Tepkileri: sprite + animasyon + mutlak iksir eşleşmesi

**Tarih:** 2026-12-11
**Durum:** onay bekliyor
**Kapsam:** hikâye şeması, Arcweave importer, validator, diyalog runtime'ının sunum katmanı

---

## Niyet ve neden

Sahnede tezgâhtar (oyuncu) ve karşısına gelen müşteriler var. Müşteri iksiri teslim
aldığında yalnızca farklı bir replik vermiyor: **sprite'ı değişiyor** ve **küçük bir
animasyon** oynuyor. Şu anki sistem repliği dallandırabiliyor ama ekranda hiçbir şey
değişmiyor — `StoryNode` yalnızca `speaker`/`text` taşıyor, projede tek bir karakter
görseli, tek bir Animator yok.

Bu iş, tepkinin görsel kısmını **level designer'ın Arcweave'de yazabileceği veriye**
dönüştürür. Hedef: yeni bir müşteri ve onun tüm tepkileri, tek satır C# yazılmadan
eklenebilsin.

## Hedefler

- Her hikâye node'u hangi sprite'ın gösterileceğini ve hangi kısa hareketin oynayacağını
  söyleyebilsin.
- İksir → tepki eşleşmesi **mutlak** olsun: bir iksir, bir dal.
- Designer bir iksir dalını `#iksir:bilgelik` yazarak kursun; Arcweave component'i
  oluşturup bağlantıya iliştirmek zorunda kalmasın.
- Yanlış yazılmış her sprite/animasyon/iksir adı **import anında** hata versin, oyunda
  boş kare olarak değil.
- **Her `end` node'u, oyuncu onaylayana kadar ekranda kalsın** (metin + sprite + anim).
  Bugün çalışmıyor — kod doğrulandı, aşağıdaki "Runtime değişiklikleri" bölümünde
  zorunlu bir düzeltme olarak tarif edildi.

## Hedef olmayanlar

- İksirin ne kadar iyi demlendiğine göre dallanma (kalite/yakınlık katmanları). Açıkça
  elendi.
- Aynı anda sahnede birden fazla karakter. Tek karakter var; bu yüzden şemaya
  `characterId` **girmiyor**.
- Animator controller, timeline, kare kare animasyon pipeline'ı.
- Hikâye flag'lerinin kaydedilmesi (hâlâ bellekte, oyun kapanınca sıfırlanıyor).
- `Shop.unity`'deki `BrewView` eksiği (aşağıda "Bilinen açık" olarak not edildi).

## Anti-hedefler (teknik olarak çalışsa bile başarısızlık sayılacak durumlar)

- Designer'ın sprite adını yazması ama hatanın ancak oyunu oynarken fark edilmesi.
- Sprite'ların sahnede elle sürükleme ile bağlanması gereken bir listeye dönüşmesi.
- JSON'a dosya yolu (`"sprites/asker_mutlu.png"`) yazılması.
- `main_board.json`'ın elle düzenlenmesi gereken bir dosyaya dönüşmesi.

## Kısıtlar (doğrulanmış)

- Unity 6000.0.71f1, URP 2D, **asmdef yok**, **Newtonsoft.Json yok** → runtime JSON
  yalnızca `JsonUtility`: dictionary ve polimorfizm yok, düz diziler ve public field'lar.
- Arcweave export'u UUID anahtarlı olduğu için editor tarafında `MiniJson.cs` kullanılıyor;
  bu dosya editor-only, runtime maliyeti yok.
- Projede **hiç** `.png`/`.psd`/`.anim`/`.controller` yok. Tüm görseller bu işle birlikte gelecek.
- Mevcut sprite konvansiyonu "id veride, `Sprite` inspector'da" (`HerbLeaf.cs:14-16`);
  `Resources.Load<Sprite>` ile yol yükleyen hiçbir yer yok. Bu karar bunu bilinçli olarak
  değiştiriyor (aşağıda Yaklaşımlar).
- `StoryValidator` bilinmeyen `emotionId` için zaten ERROR veriyor (`StoryValidator.cs:215`);
  yeni doğrulamalar aynı kalıba oturacak.
- Import all-or-nothing: hata varsa hiçbir dosya yazılmaz, `Logs/story-import.txt`'ye düşer.

## Yaklaşımlar

### 1. Sprite adı → `Sprite` çözümü

| | Nasıl | Takas |
|---|---|---|
| A | Sahnedeki karakter objesinde `[SerializeField] Sprite[]`, `Awake`'te ada göre sözlük | Mevcut `HerbLeaf` kalıbı, sıfır yükleme maliyeti. Ama her yeni sprite sahneye elle sürüklenmeli ve validator sahneyi göremediği için yazım hatası ancak oyunda ortaya çıkar |
| **B (seçildi)** | Tek sayfa `Resources` altında dilimlenir, runtime `Resources.LoadAll<Sprite>` ile bir kez ada göre sözlüğe alır | Elle bağlama yok; sayfaya yeni parça eklenince anında kullanılabilir. **Asıl kazanç:** importer/validator aynı sayfayı `AssetDatabase` ile okuyup `#sprite:` adlarını doğrulayabilir |
| C | `SpriteAtlas` | Paketleme ayarı ve ek varlık; bu ölçekte karşılığı yok |

**Seçim: B.** Gerekçe, anti-hedeflerin ilki: adlar elle yazılacaksa yazım hatasını import
anında yakalayan tek seçenek bu.

### 2. İksir dalının yazımı

| | Nasıl | Takas |
|---|---|---|
| Mevcut | Arcweave component'i oluştur, bağlantıya iliştir, importer `customId`'yi çözer (`ArcweaveImporter.cs:455-488`) | Designer için üç adım; component yönetimi gerekiyor |
| **Seçildi** | Bağlantı etiketine `#iksir:bilgelik` | Tek adım, metin. Component çözümleme kodu tamamen siliniyor |

### 3. Kalite katmanları

Elendi (kullanıcı kararı). Sonuç: `VerdictRoute.minCloseness` ölü alan haline geliyor ve
**şemadan kaldırılıyor** — runtime, importer ve validator'dan birlikte. `BrewResult.Closeness`
simülasyonda kalmaya devam ediyor (isabet olup olmadığını belirleyen örtüşme hesabı ona bağlı),
yalnızca hikâye tarafı artık ona bakmıyor.

### 4. Animasyon

| | Nasıl | Takas |
|---|---|---|
| **Seçildi** | Kodda tanımlı sabit kısa hareket kümesi (titre / zipla / geri_çekil / solup_git), sprite değişimiyle birlikte oynar | Sanat gerektirmez, projede Animator yok. Küme sabit, validator adları doğrular |
| Kare dizisi | Sayfadaki `asker_ic_1..4` adlarını sırayla oynatan ufak oynatıcı | Kare kare çizim gerektirir; elde yok |
| Animator | Controller + state machine | Varlık ve wiring maliyeti, bu ölçekte gereksiz |

Bu benim kararım, kullanıcı açıkça seçmedi: elde kare kare animasyon olmadığı için kod
hareketleriyle başlıyoruz. Kareler gelirse ikinci seçenek sonradan eklenebilir.

---

## Kararlaştırılan tasarım

### Varlıklar ve yerleri

```
Assets/_Project/Story/Resources/Characters/<sayfa>.png   ← tek sprite sayfası, Sprite Editor'da dilimli
Assets/_Project/Story/Resources/Story/<bölüm>.json       ← importer çıktısı (değişmiyor)
Assets/_Project/Story/Resources/Story/_brewing.json      ← iksir/duygu id'leri (değişmiyor)
```

Sprite adları **sayfadaki alt-sprite adlarıdır** (dilimleme sırasında verilen adlar), dosya
yolu değil. Sayfa sayısı birden fazla olursa `Resources.LoadAll<Sprite>("Characters")`
hepsini toplar; ad çakışması import hatası olur.

### Şema değişiklikleri (`StoryDoc.cs`)

| Değişiklik | Alan | Tip | Anlamı |
|---|---|---|---|
| **eklendi** | `StoryNode.sprite` | `string` | Gösterilecek alt-sprite adı. Boşsa önceki sprite korunur (kalıcı durum) |
| **eklendi** | `StoryNode.anim` | `string` | Node'a girişte **bir kez** oynayan hareket. Boşsa hareket yok |
| **silindi** | `VerdictRoute.minCloseness` | `float` | Mutlak eşleşmeye geçildi |

Değişmeyenler: `id`, `kind`, `speaker`, `text`, `nextId`, `outcome`, `setFlags`,
`targetEmotions`, `choices`, `routes`. `characterId` **eklenmiyor**.

Normalizasyon (`StoryLoader.Normalize`): `sprite` ve `anim` için `null` → `""`.

### Yazım sözleşmesi (Arcweave'de ne yazılır)

Mevcut etiketlere ekleniyor; hepsi görünen metinden otomatik siliniyor.

| Nerede | Etiket | Sonuç |
|---|---|---|
| Element başlığı | `#sprite:asker_aglak` | `node.sprite` |
| Element başlığı | `#anim:titre` | `node.anim` |
| Element başlığı | `#brew` / `#iksir` (iki nokta **yok**) | node `brew` olur |
| Brew elementinin çıkış bağlantısı | `#iksir:bilgelik` (iki nokta **var**) | o dalın `emotionId`'si |
| Element başlığı | `#end:good\|neutral\|bad`, `#flag:x`, `#order:N` | mevcut davranış |
| Bağlantı etiketi | `#if:x`, `#ifnot:x` | mevcut davranış |

`#iksir` ile `#iksir:<id>` ayrımı iki noktayla yapılır ve iki farklı yerde okunur (başlık vs
bağlantı etiketi), çakışma yok. Mevcut `ParseTitleTags` başlıktaki `#` işaretini silip
kelimeyi slug'da bıraktığı için `iksir_yapimi_...` id üretimi aynı kalır.

### Importer değişiklikleri (`ArcweaveImporter.cs`)

1. `ParseTitleTags`: `#sprite:<ad>` ve `#anim:<ad>` okunur ve başlıktan tamamen silinir
   (mevcut colon-tag davranışı).
2. `EmitBrewNodes`: component çözümlemesi (`ExtractComponentMention` + `components[...]
   ["customId"]`, satır 455-488) **silinir**; `emotionId` doğrudan bağlantı etiketindeki
   `#iksir:<id>`'den gelir. Etiketi olmayan brew çıkışı ERROR (mevcut mesajın yerini
   "brew branch label has no #iksir: tag" alır).
3. `minCloseness` yazımı kaldırılır. Catch-all route (`emotionId: "*"`, hedef `__wrong`)
   aynen kalır ve sonda olmaya devam eder.
4. Üretilen her node'a `sprite`/`anim` alanları yazılır; brew genişletmesinde oluşan
   `__verdict` ve `__wrong` node'ları için boş (`__wrong`'un metni ve outcome'ı yine
   `_defaults.json`'dan).
5. Import, bilinen sprite ve anim adlarını **AssetDatabase üzerinden** toplar ve
   doğrular; bilinmeyen ad ERROR, import hiçbir dosya yazmaz.

### Validator değişiklikleri (`StoryValidator.cs`)

Mevcut `unknown emotion` kontrolünün yanına:

- `node.sprite` dolu ve sayfada böyle bir alt-sprite yok → **ERROR**.
- `node.anim` dolu ve kodun tanıdığı hareket kümesinde yok → **ERROR**.
- `minCloseness` ile ilgili catch-all kontrolü sadeleşir: son route `emotionId == "*"`.

### Runtime değişiklikleri

**Yeni:** `Assets/_Project/Scripts/UI/CharacterStage.cs` (MonoBehaviour)

- `Awake`: `Resources.LoadAll<Sprite>("Characters")` → `Dictionary<string, Sprite>`
  (Ordinal). Bir kez; node başına yükleme veya ayırma yok.
- `Apply(StoryNode node)` her çağrıda **kesin sırayla** çalışır:
  1. Aktif hareket varsa anında iptal edilir ve pozisyon/renk ofseti **hard reset**
     (interpolasyonsuz) ile başlangıç değerine döner. Yarım kalmış bir önceki hareket
     asla sonraki node'a taşınmaz.
  2. `node.sprite` doluysa `SpriteRenderer.sprite` değişir ve değer saklanır (boş
     gelirse dokunulmaz — kalıcı durum budur).
  3. `node.anim` doluysa yeni hareket, adım 1'de sıfırlanmış temiz halden başlar.
- Bu sıralama üç somut edge case'i kapatır: (a) bir hareket bitmeden sıradaki node'a
  geçilirse ofsetlerin birikmesi, (b) `anim` olmadan tek başına `sprite` gelirse önceki
  node'dan kalma ofsetin yeni sprite'ın üstünde görünmesi, (c) `Hide()` sırasında
  `Update` durduğu için yarım kalan ofsetin donup kalması — `Hide()` da `Apply`'ın
  1. adımındaki reset'i çağırır.
- Hareketler kodda, coroutine değil `Update` içinde süre sayan tek bir aktif hareket
  olarak: `titre`, `zipla`, `geri_cekil`, `solup_git`. Sprite'ın yerel pozisyon/renk
  ofsetini sürer, hareket doğal olarak bitince de aynı hard-reset'e döner.
- Sahnede obje yoksa sistem sessizce çalışmaya devam eder — `BrewView`'daki `if (!_wired)
  return` kalıbının aynısı, `Awake`'te tek bir uyarı.

**Değişen:** `ShopLoop` — iki ayrı değişiklik, ikisi de zorunlu (aşağıdaki açık olmadan
bu işin amacı boşa gider):

1. `BrewView` gibi sahneden bulunur (`FindFirstObjectByType`). Node değiştiren her
   yerde `DialogueView.Render(_runtime)` ile **aynı noktada** `_stage?.Apply(_runtime.Current)`
   çağrılır: `OnEnterPhase(Dialogue)` ve `AfterDialogueStep`. Brew fazında diyalog
   gizlenirken karakter sahnede kalır.
2. **`end` node'u görünür kalmadan geçiliyor — zorunlu düzeltme.** Bugün doğrulandı:
   `DialogueRuntime.CanAdvance` yalnızca `Line` için true, `VisibleChoices` yalnızca
   `Choice` için dolar (`DialogueRuntime.cs:38`) → bir `end` node'una nasıl varılırsa
   varılsın `DialogueView.Render` ne devam butonu ne seçenek çizer. Üstüne
   `SetPhase` zinciri senkron: `AfterDialogueStep`'teki `Finished` dalı `Render()`'ı
   çağırsa da hemen ardından `SetPhase(ChapterEnd)` → `EnterChapterEnd` bir sonraki
   bölümü/`Done`'ı senkron olarak tetikliyor (`ShopLoop.cs:123-131`), metin ekranda
   hiç kare almıyor; `OnBrewed`'in `Finished` dalı ise `Render()`'ı hiç çağırmıyor
   (`ShopLoop.cs:181-189`). Sonuç: bu işin asıl hedeflediği sahnelerin çoğu — iksir
   sonrası tepki çoğunlukla bir `end` node'unda bitiyor — hiçbir yoldan ekranda
   görünmüyor.
   - **Düzeltme:** `DialogueView`, `rt.Finished` olduğunda da devam butonunu göstersin
     (bugün yalnızca `CanAdvance` için gösteriliyor). `ShopLoop`, `Finished` algılandığında
     `SetPhase(ChapterEnd)`'e **doğrudan geçmesin**; `Dialogue` fazında kalıp oyuncunun
     o son devam butonuna basmasını beklesin, ardından `SetPhase(ChapterEnd)`'i tetikleyen
     ayrı bir handler (`OnContinueFromEnd` gibi) çağırsın. Bu hem `AfterDialogueStep`
     hem `OnBrewed`'in `Finished` dallarını aynı tek noktadan geçirir.
   - Tam buton/olay adı builder'a bırakılmıştır; davranış zorunlu: **her `end` node'unun
     metni, sprite'ı ve anim'i, oyuncu onaylayana kadar ekranda kalmalı.**

### Veri göçü

`main_board.json` importer çıktısıdır, elle düzenlenmez: importer değiştikten sonra
Arcweave export'u yeniden import edilir. Mevcut board'daki iki component (`power elixir`,
`wisdom elixir`) bağlantı etiketlerinde `#iksir:power_elixir` / `#iksir:wisdom_elixir`
biçimine çevrilmeli. `_brewing.json`'daki `power_elixir` / `wisdom_elixir` girdileri
"(geçici)" olarak duruyor ve `cesaret` / `sucluluk` ile aynı koordinatta — gerçek duygu
id'lerine geçiş bu işin kapsamında değil, ayrı bir karar.

### Bilinen açık (bu işin kapsamı dışında)

`Shop.unity` (build index 0) `ShopLoop` + `DialogueView` + `BrewController` taşıyor ama
**`BrewView` yok**; `demo_Scene.unity` ise `BrewView` + `BenchStation` taşıyor ama
`ShopLoop` yok. Bu haliyle brew node'una gelindiğinde döngü kilitleniyor. `CharacterStage`
aynı tuzağa düşmesin diye sahneden bulunamadığında inert davranıyor, ama iki sahnenin
birleştirilmesi ayrı bir iş.

## Builder'a bırakılanlar

- Hareketlerin süre/genlik değerleri ve easing'i.
- Karakterin sahnedeki yerleşimi (world-space `SpriteRenderer` mı, canvas `Image` mı) —
  mevcut sahne düzenine hangisi oturuyorsa; sprite sayfası ikisinde de aynı şekilde çözülür.
- Sprite sözlüğünün `CharacterStage` içinde mi yoksa ayrı bir statik yardımcıda mı
  tutulacağı.
- `Logs/story-import.txt`'deki yeni hata satırlarının tam metni.
