# Catch-all "remaining choices" emotion knob — design

## Amaç / neden
Her brewing oturumunda (N hedef duygu) oyuncunun bilerek hedefleyebileceği,
"bunların hiçbiri değil / kalan her şey" anlamına gelen ekstra bir (N+1.)
daire olsun. Bu daire bir hikaye dalına (`#iksir:<id>` → verdict route) bağlı
olmalı, N'ye göre otomatik ölçeklenmeli ve tek bir ot ikilisinin oranına
bağlı olmamalı (aksi halde sadece "bir yanlış kombinasyon daha" olur,
"kalan her şey" olmaz).

## Kapsam dışı / değişmeyecekler
- `ArcweaveImporter`: hiçbir değişiklik yok. Catch-all dalı da gerçek
  tarifler gibi `#iksir:<id>` ile etiketlenir, importer zaten her etiketli
  dalı aynı şekilde `targetEmotions`'a ekliyor.
- `BrewSimulation.Resolve()` / Serve kilidi: değişmiyor. Oyuncu hâlâ N+1
  dairenin birine değmeden serve edemez. N+1 dairenin dışındaki boşluk
  (hiçbirine değmemiş olmak) kasıtlı olarak servis edilemez kalır — bu bir
  hata değil, "hedefe değmeden serve yok" kuralının doğal sonucu.
- Sabit (recipe'siz, flag'siz) demo düğümleri (`power_elixir`,
  `wisdom_elixir`): etkilenmiyor, konumları sabit kalıyor.

## Veri modeli değişikliği
`EmotionNode`'a yeni alan: `catchAll` (bool, varsayılan false).
- `recipe` dolu → mevcut tarif-tabanlı yerleştirme (değişmiyor).
- `catchAll: true` → yeni boşluk-arama yerleştirmesi (aşağıda).
- İkisi birden olmamalı; ileride StoryValidator/EmotionLayout bunu
  reddedebilir ama bu turda zorunlu değil (en basit versiyon).

`_brewing.json` örneği:
```json
{ "id": "uyumsuz", "displayName": "Uyumsuz Karışım", "radius": 0.16, "catchAll": true }
```
(`recipe` alanı kaldırılıyor.)

## Yerleştirme algoritması (`EmotionLayout.Randomize`)
İki aşamalı hale geliyor:
1. **Tarifli düğümler** — bugünkü algoritmayla aynı, değişmiyor.
2. **`catchAll` düğümleri** — her biri için:
   - Şimdiye kadar yerleştirilmiş tüm dairelerin merkez açıları (origin'e
     göre `atan2`) çıkarılır, açılar sıralanır, ardışık açılar arasındaki
     en büyük boşluk (`gapStart`..`gapEnd`) bulunur (hiç daire yoksa boşluk
     0°–360°'dir).
   - **Tek nokta (boşluğun ortası) denenmez.** Tarifli düğümlerdeki gibi
     bir deneme bütçesi (`MaxAttemptsPerNode`) içinde, boşluk aralığında
     rastgele bir açı ve `recipeMinDist`–`recipeMaxDist` arasında rastgele
     bir mesafe örneklenir; `ClearOfHerbRays` ve `MinClearance` ile
     elenir; en iyi-clearance aday saklanır; tam temiz bir yer bulunursa
     erken çıkılır, bulunamazsa en az çakışan aday kullanılır (tarifli
     düğümlerle birebir aynı fallback deseni — sadece aday üretimi
     "ot vektörü ağırlıklandırması" yerine "boşluk açısı örneklemesi").

## İçerik değişiklikleri
- `_brewing.json`: `uyumsuz`'dan `recipe` kaldırılır, `catchAll: true`
  eklenir.
- `customer_02_burokrat.json`: brew düğümünün `targetEmotions` dizisine
  `"uyumsuz"` eklenir (route zaten `burokrat_2aabd29a`'ya gidiyor,
  değişmiyor).

## Dokümantasyon
`DESIGNER_GUIDE.md`'ye eklenecek not: "kalan/diğer" dalını da gerçek
tariflerle aynı şekilde `#iksir:<id>` ile etiketle; `_brewing.json`'da ona
`recipe` değil `catchAll: true` ver.

## Test
Smoke test Case J'ye (200 seed, `dist + radius <= mapRadius` iddiası)
`catchAll` düğümü de dahil edilecek.

## Kapsam dışı bırakılanlar (bu turda)
- `StoryValidator` uyarısı (eksik catch-all tespiti) — kullanıcı isteğiyle
  bu turda atlandı, sadece `DESIGNER_GUIDE.md` ile belgeleniyor.
