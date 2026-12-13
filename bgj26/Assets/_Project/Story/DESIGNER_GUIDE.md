# Arcweave Yazım Rehberi — Potion Shop

Bu dosya, hikâyeyi Arcweave'de yazan kişi içindir. Kod yazmaya gerek yok; her şey
başlıklara ve bağlantı etiketlerine `#` ile yazılan kısa komutlarla kontrol edilir.
Import ettiğinde (`Tools/BGJ26/Import Arcweave Export…`) bu etiketler okunur, JSON'a
çevrilir ve ekrandaki metinden silinir — oyuncu hiçbirini görmez.

---

## 1. Bir bölüm/müşteri nasıl başlar

- Her müşteri/bölüm **ayrı bir board**'dur. Board'un `customId`'sini ayarla
  (`prologue`, `customer_01_soldier` gibi) — bu, çıkan dosyanın adı olur.
- Board'da **girişi olmayan tek bir element** olmalı; o otomatik olarak başlangıçtır,
  hiçbir şey tag'lemene gerek yok. İki tane varsa ya da hiç yoksa import hata verir.
- Bu müşterinin oyunda kaçıncı sırada geleceğini, başlangıç elementinin başlığına
  `#order:2` yazarak belirle. Sayı küçük olan önce oynanır.

## 2. Diyalog yazımı

- Her kutu (element) bir replik. İçine direkt konuşulan metni yaz.
- **Konuşmacı:** satırın başına `-Usta: ` yaz, kalan metin replik olur
  (`-Usta: Sonunda zaman geldi` → konuşmacı "Usta"). Karakter component'i atarsan o
  kazanır, ama tek karakter olduğu için genelde buna gerek yok.
- **Tek çıkışı olan** element → oyuncu "Devam" butonuna basar, otomatik ilerler.
- **Birden fazla etiketli çıkışı olan** element → her bağlantının **etiketi** (label)
  bir seçenek butonunun metni olur. Buton sırası, Arcweave'de çizdiğin bağlantı sırası.
  - Etiketli ve etiketsiz çıkışları aynı elementte karıştırma — import hatası verir.
- **Son (ending):** çıkışı olmayan element otomatik "son" sayılır. Başlığına mutlaka
  `#end:good`, `#end:neutral` veya `#end:bad` yaz. Yazmazsan `neutral` olur ama bir
  uyarı düşer — unutma.

## 3. Müşteri tepkisi: sprite ve animasyon

Her element'in başlığına şunları ekleyebilirsin (ikisi de opsiyonel):

| Etiket | Ne yapar |
|---|---|
| `#sprite:<ad>` | Müşterinin görünen sprite'ını değiştirir. **Kalıcıdır** — yazmazsan önceki sprite ekranda kalır. |
| `#anim:<ad>` | O repliğe girildiğinde **bir kez** oynayan kısa hareket. Sprite'tan bağımsız, aynı anda ikisi de olabilir. |

**`<ad>` nereden gelir:** tüm karakter sprite'ları tek bir sayfada (`Assets/_Project/
Story/Resources/Characters/*.png`), Sprite Editor'da parçalara ayrılmış halde durur.
`<ad>`, o parçaya Sprite Editor'da verdiğin isimdir — ayrı dosya değil, aynı sayfanın
bir dilimi. Yeni bir yüz ifadesi gerekiyorsa önce sayfaya eklenip dilimlenmesi gerekir,
sonra adını buraya yazabilirsin.

**`<ad>` için `#anim`'de kullanılabilecekler** (kodda sabit, büyütülmesi geliştirici
işi):

| Ad | Ne hissettirir |
|---|---|
| `titre` | ufak, hızlı titreme — öfke, şaşkınlık |
| `zipla` | yukarı sıçrama — sevinç, heyecan |
| `geri_cekil` | geriye doğru kayma — korku, tiksinti |
| `solup_git` | soluklaşıp eski haline dönme — hayal kırıklığı, üzüntü |

Örnek: müşteri yanlış iksiri alınca sinirlenip geri çekiliyor →

```
Başlık: Olmaz böyle şey #sprite:asker_kizgin #anim:geri_cekil
İçerik: -Asker: Bu da ne böyle?! Ben bunu istemedim!
```

**Dikkat:** sprite ve animasyon adını yanlış yazarsan (sayfada olmayan bir isim,
listede olmayan bir hareket) import **durmaz ve dosyayı yine de yazar** — hatayı
importun ardından otomatik çalışan `Tools/BGJ26/Validate Story` yakalar, konsolda
ve `Logs/story-validation.txt`'de görürsün (import'un kendi hataları — eksik
`#iksir:<id>`, karışık etiketli/etiketsiz çıkış gibi — ayrı bir kategoridir ve
gerçekten dosya yazılmasını engeller; sprite/anim bu kategoride değil).

### 3a. Gazete: tam ekran, tek görsel

Bir element'in başlığına `#gazete:<ad>` yazarsan, o replik oyuncuya normal diyalog
kutusu yerine **tam ekran bir gazete görseli** olarak gösterilir — konuşmacı/portre
yok, sadece görsel ve sağ altta küçük bir "Geçmek için tıklayın →" ipucu. Ekranın
**herhangi bir yerine** tıklamak bir sonraki node'a geçer (normal "Devam" butonu
gibi çalışır, sadece tüm ekran tıklanabilir).

- `<ad>`: gazete görseli `Assets/_Project/Story/Resources/Newspapers/` klasöründeki
  bir `Sprite`'ın adıdır — metin **görselin içine zaten yazılmış** olmalı (dinamik
  TMP metni yok, element'in içerik alanı ekranda gösterilmez). Designer hazır
  tasarlanmış gazete görselini bu klasöre PNG olarak koyar, `<ad>` o dosyanın adı
  olur.
- `#gazete:<ad>` etiketli element **tam olarak 1 çıkışa** sahip olmalı — birden
  fazla/sıfır çıkış import hatası verir (konuşmacı/seçenek olmadığı için dallanma
  yok, düz bir sonraki node'a geçer).
- Yanlış `<ad>` yazarsan (klasörde olmayan bir isim) import durmaz, yine sprite/anim
  gibi `Tools/BGJ26/Validate Story` bunu yakalar.

Genelde günün en başında (giriş elementi) kullanılır, ama herhangi bir yerde de
olabilir.

### 3b. Ses: bitince otomatik ilerler

Ses çalmak için ayrı bir element aç ve başlığına `#sound:Male_Good` gibi bir
etiket yaz. İçeriği boş bırak ve sonraki repliğe **tam olarak bir bağlantı** çiz.
Ses bir kez çalar; bu sırada "Devam" butonu görünmez. Ses bitince oyun bağlantıyı
otomatik izler.

- Klip adları: `Male_Good`, `Male_Bad`, `Female_Good`, `Female_Bad`. Büyük/küçük
  harfleri aynen yaz, `.wav` uzantısını ekleme.
- Ses elementine birden fazla `#sound:` etiketi veya `#brew`, `#iksir`, `#end:`,
  `#gazete:`, `#sprite:`, `#anim:` ekleme. Gerekirse `#flag:` kullanabilirsin.
- Klip adı `Assets/_Project/Audio/Resources/ShopAudio/Story/` altındaki bir ses
  dosyasıyla eşleşmezse `Tools/BGJ26/Validate Story` hata bildirir.

## 4. İksir teslimi

Bir müşteriye iksir verdirmek istediğin elementin başlığına `#iksir` (ya da `#brew`)
yaz — içeriği boş bırakabilirsin, oyuncuya gösterilmez.

Bu elementten çıkan her bağlantı, **bir iksire karşılık gelir**. Bağlantı etiketine
`#iksir:<id>` yaz; `<id>`, `_brewing.json`'da tanımlı bir iksir/duygu kimliğidir
(`ofke`, `keder`, `kibir`, `korku`, `sucluluk`, `cesaret` — ya da proje ilerledikçe
eklenen yenileri). Eşleşme **mutlaktır**: bir iksir → tek bir dal. "Ne kadar iyi
demlendi" diye bir ayrım yok.

```
[#iksir elementi] --#iksir:ofke--> [asker öfkeyle tepki verir]
                  --#iksir:keder--> [asker üzülür]
```

- `#iksir:other` ile bir **diğer karışımlar** çıkışı ekleyebilirsin. Özel iksir
  dalları önce değerlendirilir; kalan sonuçlar bu bağlantıyı izler. Radar,
  bunun için **Uyumsuz Karışım** hedefini gösterir. Aynı demleme elementinde
  en fazla bir `#iksir:other` kullan; ayrıca `#iksir:uyumsuz` ekleme.
- `#iksir:other` yoksa eşleşmeyen sonuç `_defaults.json`'daki genel
  "yanlış iksir" repliğine düşer.

**Etiketi olmayan `#iksir` çıkışı import hatasıdır** — her dalın hangi iksire ait
olduğunu mutlaka yaz.

### 4a. Temel bitkiler (demleme minigame'inde kullanılan 4 ot)

Bunlar `_brewing.json`'daki gerçek bitkilerdir (`herbs[]`) — oyuncu tezgahtaki
kavanozlardan bunları alıp havanda/imbikte demliyor. Dahili `id`'leri (kod içinde,
hâlâ eski placeholder isimler — `ejderha_nefesi` vb.) oyuncuya hiç gösterilmez;
gösterilen isim/renk aşağıdaki tablodaki gibidir. Hikâye metninde bu bitkilerden
bahsederken Türkçe adlarını kullan.

| Ad | Renk | Olumlu etki | Olumsuz etki |
|---|---|---|---|
| **Kızıl Kök** | kırmızı | Aşırı enerji ve jilet gibi zihin açıklığı verir. | Sosyal filtreyi kapatır; kişi aklından geçen her şeyi patır patır söyler. (Göz bebekleri büyür, ağız açık/sürekli konuşur, yanaklar kızarır.) |
| **İnci Çiçeği** | camgöbeği | Cilt lekelerini ve fiziksel kusurları anında siler. | Vücutta neon parlama ve his kaybı yaratır. |
| **Siyah Gala** | mor | Stresi, korkuyu ve fiziksel ağrıyı tamamen sıfırlar. | Kısa süreli hafıza kaybı ve aşırı duygusal donukluk (robotlaşma) yaratır. (Surat donuk ve hissiz olur.) |
| **Fısıltı Otu** | turuncu | Duyuları ve algıyı insanüstü seviyeye çıkarır. | Olmayan şeyleri gösterir, paranoyayı ve halüsinasyonları tetikler. (Gözler sağa sola kayar/şaşılaşır, etrafta hayalet partiküller belirir.) |

**Not:** `customer_02_burokrat`'taki "Bana öyle bir karışım yap ki..." isteği
gerçek bir `#iksir` node'u — hedef duyguları `kibir`/`korku`/`cesaret`.
**Hangi bitki kombinasyonunun hangi duyguyu ürettiği artık tanımlı**: Kızıl
Kök+Fısıltı Otu → cesaret, Kızıl Kök+İnci Çiçeği → kibir, Kızıl Kök+Siyah
Gala → korku (bkz. `BREWING_DESIGN.md` §2B2). Tutturulacak tam konum her
oynanışta rastgele değişir — oyuncu doğru çifti bulmalı, ama sabit bir
noktaya ezberle gidemez.

Dördüncü dal, `uyumsuz`, "bunların hiçbiri değil" demek — **belirli bir
bitki ikilisine karşılık gelmiyor**. Diğer dallarla aynı şekilde `#iksir:
uyumsuz` etiketlenir ve `targetEmotions`'a eklenir, ama `_brewing.json`'da
ona `recipe` değil `catchAll: true` verilir. Konumu kod tarafından otomatik
hesaplanır: `kibir`/`korku`/`cesaret` dairelerinin bıraktığı en geniş boş
açıya yerleşir — bu yüzden "bir yanlış kombinasyon daha" değil, "hiçbiri"
anlamına geliyor. Oyuncu yine de serve etmek için bu daireye (ya da gerçek
üçünden birine) **bilerek** girmek zorunda; dairelerin dışında kalan boşluk
servis edilemez durumda kalmaya devam ediyor.

Bu dönüşüm şu an **yalnızca JSON dosyasında elle yapıldı, Arcweave kaynağında
yok** — kaynak board'da bu element hâlâ düz 4 seçenekli bir diyalog. Bir
sonraki `Tools/BGJ26/Import Arcweave Export…` bu elle yapılan değişikliği
sessizce ezer; kalıcı olması için Arcweave'de de aynı etiketler eklenmeli
(başlığa `#iksir`, dört bağlantıya `#iksir:kibir` / `#iksir:korku` /
`#iksir:cesaret` / `#iksir:uyumsuz`). **Dördüncü dalı silme/etiketsiz
bırakma:** öyle yaparsan importer onu `targetEmotions`'a eklemez, radarda
görünür bir daire olmaz — sadece arka planda sessiz, otomatik `"*"` →
`_defaults.json`'daki genel "yanlış iksir" repliğine düşülür (bkz. bölüm 4).
Görünür, bilerek hedeflenebilen bir "kalan her şey" dairesi istiyorsan
dördüncü dalı mutlaka etiketle ve `_brewing.json`'da `catchAll: true` ver.

## 5. Flag'ler: müşteriler birbirini hatırlasın

- Bir elemente `#flag:asker_kizdi` yazarsan, oyuncu o node'a vardığında bu flag
  set edilir — kalıcıdır (bölüm boyunca, oyun kapanana kadar; oyun yeniden
  başlarsa sıfırlanır).
- Bir bağlantının etiketine `#if:asker_kizdi` eklersen, o seçenek sadece flag
  set edilmişse görünür. `#ifnot:asker_kizdi` tam tersi — flag set **değilse**
  görünür.
- Demlemeyle ilgili flag'ler otomatik gelir, ayrıca yazmana gerek yok:
  `brew_missed` (iksir hiçbir duyguya değmedi), `brew_overheated`,
  `brew_crystallized`, `brew_<id>` (hangi duygu isabet ettiyse).

Örnek: ilk müşteriye öfke iksiri verdiysen ikinci müşteri bunu bilsin —

```
Müşteri 1, öfke dalı → başlık: #flag:ilk_musteri_ofkeli
Müşteri 2, bir seçenek bağlantısı → etiket: Duydum ki komşunu kızdırmışsın #if:ilk_musteri_ofkeli
```

### 5a. Gün geçişi gibi "oyuncu seçmiyor" dallanmalar

Bazen dallanma oyuncunun seçimi değil, önceki günün sonucudur (örn. iki olası
gazete açılışından biri). Bunu **tam olarak 2+ etiketli çıkışı olan bir element**
yaparsın, ama her bağlantının etiketine **sadece** `#if:`/`#ifnot:` yaz, başka
hiçbir görünür metin ekleme (`#ifnot:brew_uyumsuz` gibi, tire/metin yok). Oyun,
flag'lere göre görünür seçenek sayısı **tam olarak 1**'e düştüğünde ve o
seçeneğin görünür metni boşsa, hiçbir buton göstermeden otomatik o dala geçer —
oyuncu bir karar vermediği bir ekranda tıklamak zorunda kalmaz.

**Dikkat:** bu sadece etiketi tamamen boş bırakınca çalışır. Gerçek, oyuncunun
okuyup tıklaması gereken tek-seçenekli bir node'a (ör. sadece "Devam" diyen bir
buton) bu otomatik geçiş **uygulanmaz** — metni olan her seçenek normal şekilde
gösterilir.

## 6. Sık yapılan hatalar (import bunları yakalar, oyun değil)

| Hata | Ne olur |
|---|---|
| Board'da 0 veya 2+ "girişsiz" element | import durur, element adlarını listeler |
| Bir elementte hem etiketli hem etiketsiz çıkış karışık | import hatası |
| `#end:` etiketi unutulmuş son | `neutral` + uyarı, import durmaz |
| `#iksir:` çıkışında etiket yok | import hatası |
| `#sprite:`/`#anim:` sayfada/listede olmayan bir ad | import durmaz, `Validate Story` hatası (`Logs/story-validation.txt`) |
| `#if:x` yazılmış ama `x` hiçbir yerde `#flag:x` ile set edilmiyor | uyarı (muhtemel yazım hatası) |

Her import'tan sonra `Tools/BGJ26/Validate Story` çalıştırıp `Logs/story-
validation.txt`'i kontrol etmek faydalı — import geçse bile erişilemeyen node gibi
uyarılar orada çıkar.

## 7. Yeni bir müşteri eklerken izlenecek sıra

1. Yeni board aç, `customId` ver.
2. Girişi olmayan tek elementi yaz, `#order:N` ekle.
3. Diyaloğu kur: replikler, seçenekler, gerekiyorsa `#sprite:`/`#anim:`.
4. `#iksir` elementini ekle, her çıkışına `#iksir:<id>` ile bir duygu bağla.
5. Her dalın sonuna `#end:good|neutral|bad`, istersen son sprite/anim.
6. Önceki müşterilerle bağ kuracaksa `#flag:`/`#if:`/`#ifnot:` ekle.
7. `Tools/BGJ26/Import Arcweave Export…` → hatasız bitene kadar düzelt.
8. `Tools/BGJ26/Validate Story` ile uyarıları gözden geçir.

Bu adımların hiçbirinde kod dosyası açmana gerek yok.
