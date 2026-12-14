# İksir Hazırlama Mekaniği — Tasarım Referansı

> **Bu dosya otoritedir.** İksir/brewing ile ilgili her kod kararı buraya uymalıdır.
> Çelişki varsa bu doküman kazanır; kod değil. Değişiklik olursa önce burayı güncelle.

## 1. Genel Bakış ve Temel Döngü

Bu sistem, *The Red Strings Club*'daki vektörel kokteyl hazırlama mekaniğinin cadılık ve
simya temasına uyarlanmış halidir. Oyuncu, müşterinin zihin haritasındaki (Fal Küresi)
gizli duyguları tetiklemek için bitkileri işler, damıtır ve termodinamik dengeyi
kullanarak iksiri hedef noktaya odaklar.

**Oyun döngüsü:**

```
Diyalog & Hedef Tespiti
  → Yaprak Öğütme (Havan)
    → Distilasyon (İmbik)
      → Isı Kalibrasyonu (Sıcak/Soğuk)
        → Servis & Diyalog Dallanması
```

## 2. Arayüz ve Mekanik Bileşenler

`Canvas_Brewing` açık kalır. `Canvas_Brewing → BrewPanel` üzerindeki `BrewView`
bileşeninde **Hide Outside Brewing** listesine diyalog sırasında gizlenecek
nesneleri ekleyin. Listede olmayan nesnelerin görünürlüğü değiştirilmez.

### A. Duygu Haritası (Fal Küresi / Astrolabe UI)

- **Koordinat sistemi:** merkez noktası `(0,0)` olan 2B dairesel radar düzlemi.
- **Hedef halkalar (Emotion Nodes):** müşterinin psikolojik durumuna göre haritanın
  belirli koordinatlarında beliren dairesel hedefler (Korku, Kibir, Suçluluk, Öfke…).
- **Oyuncu imleci (Cursor & Aura):** mevcut karışımın haritadaki konumu. İmlecin
  etrafında **Etki Alanı (Radius)** halkası bulunur.
- **Kazanım koşulu:** servis anında imlecin etki alanı hedef duygu halkasıyla
  kesişiyorsa (merkeze yakınlık oranında) o duygu tetiklenir.

### B. Dört Temel Bitki (Vektör Kaynakları)

Tezgâhta 4 kurutulmuş bitki bulunur. Her damla imleci kendi vektör yönünde iter.
Bitkilerin gerçek adları/renkleri `DESIGNER_GUIDE.md` §4a'da; dahili `id`/yön
değerleri `_brewing.json`'da. **Yönler artık dörtlü (K/G/D/B) değil** — iki duygu
(`kibir`, `korku`) 90° dışındaki açılara taşındı, böylece her üç duyguya da
(`kibir`/`korku`/`cesaret`) gerçek bir 2-bitki karışımıyla ulaşılabiliyor ve tek
bitkiyle "yanlışlıkla" tam isabet alınamıyor:

| Bitki | Yön (derece) | Vektör (yaklaşık) |
| --- | --- | --- |
| Kızıl Kök | 90° (Kuzey) | `(0, 1)` |
| Fısıltı Otu | 0° (Doğu) | `(1, 0)` |
| Siyah Gala | 170° | `(-0.98, 0.17)` |
| İnci Çiçeği | −70° | `(0.34, -0.94)` |

### B2. Rastgele yerleşen duygu daireleri (tekrar oynanabilirlik)

`kibir`/`korku`/`cesaret`/`uyumsuz` artık `_brewing.json`'da sabit `x`/`y` değil,
bir **tarif** (`recipe: ["bitki_id", "bitki_id"]`) taşıyor. Her oturum başında
(`BrewController.Awake`), `EmotionLayout.Randomize` her tarif için:

1. Tarifteki iki bitkinin yönünü rastgele bir ağırlıkla (`1x`–`recipeMaxRatio`)
   karıştırıp birleşik bir yön bulur,
2. O yönde, merkeze `recipeMinDist`–`min(recipeMaxDist, mapRadius − radius)` arası
   rastgele bir mesafede bir nokta dener — üst sınır dairenin kendi yarıçapını
   düşer, yoksa daire radar spritetının dışına taşabilir (bu tam olarak yaşanmış
   bir bug'du: `recipeMaxDist` tek başına `mapRadius`'tan küçük olsa da, dairenin
   kendi yarıçapı eklenince dış kenar haritanın dışına çıkıyordu),
3. Noktayı hiçbir bitkinin ışınına ve daha önce yerleştirilmiş başka bir tarif
   dairesine değmeyecek şekilde kabul eder (200 deneme; bulamazsa en az çakışan
   adayı kullanıp uyarı basar).

Sonuç: **aynı iki bitkiyle her oynanışta farklı bir oran** hedefe ulaştırır —
knoblar sabit bir noktada değil. `ofke`/`keder`/`sucluluk` ve demo sabitleri
(`power_elixir`/`wisdom_elixir`, `recipe` alanı yok) bu sistemin dışında, sabit
kalır. Dört bitkinin **tamamına** bir tarif karşılık gelir — `uyumsuz`
(Siyah Gala + İnci Çiçeği) "yanlış/alakasız karışım" sonucunu temsil eder; o
dairenin dışında kalan her şey zaten mevcut miss/catch-all yoluna düşer.
Smoke test Case J, 200 tohum boyunca dört kuralı (mesafe aralığı, haritanın
içinde kalma, ışın çakışmaması, daire çakışmaması) doğrular.

### C. Havan ve Öğütme (Vektör Çarpanı)

Oyuncu bitkiyi havana koyar ve **dairesel hareketle** ezer. Öğütme süresi/miktarı
esansın **Konsantrasyon Değerini (`C`)** belirler:

| Öğütme | `C` | Etki |
| --- | --- | --- |
| Az öğütülmüş | `0.5x` | İnce ayar modu — her damla imleci çok kısa mesafe hareket ettirir |
| Orta öğütülmüş | `1.0x` | Standart hareket hızı |
| Tam öğütülmüş / toz | `2.0x` | Yüksek güç modu — tek damla imleci uzun mesafe kaydırır |

### D. Distilasyon / İmbik (Hassas Döküm)

Ezilen bitki imbiğe konur ve damıtma başlatılır.

- **Girdi:** oyuncu **basılı tutarak** (veya körük pompalayarak) damlama hızını kontrol eder.
- **Çıktı:** cam borudan kazana düşen **her bir damla** imleç pozisyonunu günceller:

$$\vec{P}_{\text{yeni}} = \vec{P}_{\text{eski}} + (\vec{V}_{\text{yön}} \times C \times M_{\text{ısı}})$$

`M_ısı` = sıvının o anki akışkanlık çarpanı (bkz. bölüm 3).

> **Kritik sonuç:** imleç **yalnızca damlalarla** ve ısı etkisiyle hareket eder.
> İmleci doğrudan sürükleyerek konumlandırmak (serbest "karıştırma") bu bulmacayı
> anlamsız kılar — oyuncu hedefin üstüne sürükleyip geçer. Serbest sürükleme
> yalnızca geliştirici/debug aracı olabilir, oyuncuya açık mekanik değil.

## 3. Termodinamik Kontrol: Sıcak ve Soğuk

Klasik buz ve karıştırıcı yerine iksirin **ısısı** kullanılır (0°C – 100°C, başlangıç 50°C nötr):

| Durum / Müdahale | Isı aralığı | Mekanik etkisi | Taktiksel kullanım |
| --- | --- | --- | --- |
| **Sıcak** (Ateş Körüğü) | 51–90°C | Etki alanı (radius) büyür; imleç merkezden dışa hafifçe itilir; yeni damlaların çarpanı `M_ısı` artar | Hedef halkaya çok yaklaşıldığında alanı genişleterek teması sağlamak |
| **Nötr** | 50°C | Standart etki alanı ve standart vektör hareketi | Başlangıç ve dengeli karışım |
| **Soğuk** (Ay Ayazı) | 10–49°C | Etki alanı küçülür; imleç merkeze `(0,0)` doğru çekilir; yeni damlaların hızı yavaşlar | Fazla kaçan damlaları merkeze çekip nokta atışı yapmak |

### Uç nokta cezaları (fail-state / riskler)

- **Aşırı kaynama (> 90°C):** imlece rastgele titreme (Perlin noise / jitter) eklenir,
  hassas kontrol kaybolur. Servis edilirse müşteri aşırı tepki verir (panik, öfke patlaması).
- **Kristalleşme (< 10°C):** sıvı donar (`M_ısı ≈ 0`). Yeni damlalar imleci hareket
  ettiremez; çözmek için ısıtmak gerekir.
- **Sıfırlama (Kükürt Atma):** karışım bozulursa kazan buharlaştırılarak `(0,0)` ve
  50°C başlangıç durumuna döner.

## 4. Görsel ve İşitsel Geri Bildirim (Game Feel)

- **Damlama sesi:** her damla kazana düştüğünde net bir damla/tıslama sesi; oyuncu
  gözünü küreden ayırmadan ritim tutabilmeli.
- **Sıcaklık geri bildirimi:**
  - *Sıcak:* fokurdama sesi, yoğun buhar partikülleri, imleçte turuncu/genişleyen hale.
  - *Soğuk:* buzlanma shader'ı, kristalize çıtırtı sesi, imleçte keskin buz mavisi nokta.
- **Hedef yakınlığı:** imleç hedef halkaya yaklaştıkça aura parlamalı ve düşük frekanslı
  bir uğultu (rezonans) artmalıdır.

## 5. Geliştirici Kontrol Listesi (MVP Kapsamı)

- [x] 2B koordinat düzlemi ve vektörel toplama altyapısı
- [x] 4 bitki için yön vektörleri ve öğütme çarpanları (0.5x – 2.0x)
- [x] Havan: bitkiyi havana koyma + dairesel hareketle öğütme (bitki başına `C`)
- [x] İmbik: basılı tutma ile damlama hızı ve damla üretim döngüsü
- [x] Sıcaklığa bağlı radius büyümesi ve `(0,0)` noktasına geri çekilme (lerp)
- [x] Servis anında çarpışma (circle-to-circle overlap) ve diyalog sistemine `EmotionID` gönderimi
- [ ] Game feel: damla sesi, buhar/buz partikülleri, rezonans uğultusu

## 6. Arayüz kuralı: butonlar yalnızca debug

Oyuncuya açık mekaniklerin tamamı **jest** ile sürülür (havanı çevirme, imbiği basılı
tutma, körükle ısı). Bitki ekleme/ısı/öğütme butonları **yalnızca geliştirici içindir**
ve `F1` ile açılan debug satırında durur; normal oyun akışında görünmezler.
