# Yapay Zekâ Maliyet Takip Sistemi — Masaüstü (Tokenmetre Kurumsal)

BSM 211 Veritabanı Yönetim Sistemleri · Proje Raporu taslağı

> Bu dosya Rapor.pdf'in içeriğidir; şartnamedeki a → f sırasını izler.
> Kapak: öğrenci no, ad, soyad, e-posta (B241210037 · Emre Zorlu · emre.zorlu@ogr.sakarya.edu.tr)

---

## a) Uygulamanın kısa tanıtımı ve iş kuralları

### Tanıtım

Tokenmetre Kurumsal, bir yazılım şirketinin yapay zekâ modeli kullanımını ve bunun maliyetini takip eden bir Windows masaüstü uygulamasıdır (C# Windows Forms). Şirkette birden çok takım vardır; takımlar projeler yürütür. Projeler hem API üzerinden ücretli modeller hem de şirketin kendi GPU sunucularında çalışan lokal modeller kullanır.

Her projenin aylık bir bütçesi ve tekrar kullanılan istem (prompt) şablonları vardır. Şablonlar değiştirildikçe yeni versiyonları oluşur. Kullanıcı "Yeni çağrı" ekranında bir şablon ve model seçip istem gönderir. Her gönderim bir **çağrı** olarak kaydedilir: hangi kullanıcı, hangi şablon versiyonu, hangi model, kaç girdi/çıktı token'ı, ne kadar sürdüğü ve ne kadara mal olduğu.

Maliyeti veritabanı hesaplar. API modellerinde token sayısı sağlayıcının token fiyatıyla çarpılır; lokal modellerde çalışma süresi sunucunun saatlik enerji maliyetiyle çarpılır. Bütçenin %80'i harcandığında uyarı oluşur, bütçe tükendiğinde yeni çağrılar reddedilir. Kullanıcılar yanıtları 1–5 arası puanlar; sistem bu puanlara bakarak aynı kaliteyi daha ucuza veren modeli önerir.

**Kavramlar**

- **Token:** Modelin metni işlerken böldüğü parçalar. API sağlayıcıları ücreti token sayısına göre alır.
- **Girdi / çıktı token'ı:** Modele gönderilen metin ile modelin ürettiği metin. Fiyatları genellikle farklıdır.
- **Bağlam penceresi:** Modelin tek seferde işleyebildiği en fazla token sayısı.
- **Lokal model:** Şirketin kendi sunucusunda çalışan açık ağırlıklı model. Token ücreti yoktur; maliyeti enerji ve donanımdır.
- **Quantization:** Model ağırlıklarını daha az bitle saklayarak bellek ihtiyacını düşürme (ör. Q4_K_M, FP16).
- **Prompt şablonu:** Bir görev için tekrar kullanılan talimat metni (sistem promptu) ve sıcaklık ayarı.

### İş kuralları

Köşeli parantez, kuralın veritabanında nasıl uygulandığını gösterir.

1. Takım adları tektir. Her kullanıcı tam olarak bir takıma aittir; bir takımda birden çok kullanıcı olabilir. [UNIQUE, FK]
2. Kullanıcıların e-posta adresi tektir. Rol geliştirici, analist veya yöneticidir. [UNIQUE, CHECK]
3. Bir takım birden çok proje yürütebilir; her proje tek bir takıma aittir. Bir takımda aynı adlı iki proje olamaz. [FK, UNIQUE]
4. Proje aktif ya da arşivdir. Arşivlenen projenin tüm API anahtarları otomatik olarak pasife alınır ve arşivdeki projede yeni çağrı yapılamaz. [Trigger 6, `cagri_kaydet`]
5. Bir projenin her ay için en fazla bir bütçesi olur; bütçe limiti sıfırdan büyüktür. [UNIQUE (proje, dönem), CHECK]
6. Her model tek bir sağlayıcıya aittir. Bir model ya API modelidir ya lokal modeldir; ikisi birden olamaz, hiçbiri olmadan da kalamaz. [Kalıtım: `tur` + bileşik FK + `model_ekle`]
7. Lokal model, şirketin sunucularından birinde çalışır. Üzerinde model çalışan sunucu silinemez. [FK]
8. API modelinin fiyatı değiştiğinde eski fiyat, değişim zamanıyla birlikte fiyat geçmişine yazılır. Geçmiş çağrıların maliyeti değişmez. [Trigger 4; `cagri.maliyet` saklanır]
9. Bir projenin bir sağlayıcı için aynı anda tek aktif API anahtarı olabilir. Anahtarın tamamı saklanmaz, yalnızca son dört hanesi saklanır. [kısmi UNIQUE index]
10. API modeliyle çağrı yapmak için projenin o sağlayıcıya ait aktif anahtarı olmalıdır; çağrı bu anahtara otomatik bağlanır. [Trigger 1]
11. Prompt şablonları projeye aittir ve versiyonlanır; yeni versiyonun numarası otomatik bir artar. [UNIQUE, Trigger 5]
12. Her çağrı tam olarak bir şablon versiyonu, bir model ve bir kullanıcı ile yapılır. Pasif bir modelle çağrı yapılamaz. [FK, `cagri_kaydet`]
13. Çağrının maliyetini veritabanı hesaplar; hatalı çağrıların maliyeti sıfırdır. [Trigger 1, `maliyet_hesapla`]
14. Çağrı ayına ait bütçesi olmayan ya da bütçesi tamamen harcanmış projede yeni çağrı yapılamaz. Limiti aşan son çağrı kaydedilir, sonrakiler reddedilir. [Trigger 2]
15. Her çağrının maliyeti projenin o ayki harcamasına eklenir. Harcama limitin %80'ini ve %100'ünü geçtiğinde her eşik için bir kez uyarı oluşur. [Trigger 3, UNIQUE (bütçe, eşik)]
16. Çağrılar denetim kaydıdır: değiştirilemez ve silinemez. [Trigger 7]
17. Bir çağrıyı bir kullanıcı en fazla bir kez puanlar (puanını güncelleyebilir). Puan 1–5 arasıdır. [UNIQUE, CHECK]
18. Kullanılmış şablon, çağrısı olan kullanıcı, kullanılmış anahtar ve kullanıcısı olan takım silinemez. Kullanılmamış şablon silinince versiyonları da silinir. [FK RESTRICT + CASCADE]

---

## b) Varlık bağıntı modeli ve ilişkisel şema

**ER diyagramı:** `docs/er_diagram.png` (düzenlenebilir hâli `docs/er_diagram.drawio`). Crow's Foot gösterimi kullanıldı.

**Genelleme (kalıtım):** `model` → `api_model`, `lokal_model`. Hiyerarşi **ayrık (d)** ve **tam** (çift çizgi). Ortak alanlar (ad, sağlayıcı, bağlam penceresi) üst tipte; API modeline özgü token fiyatları ve istek limiti `api_model`'de; lokal modele özgü sunucu, parametre sayısı ve quantization `lokal_model`'de tutulur.

**Kalıtımın gerçeklenmesi:** Ortak birincil anahtar yöntemi kullanıldı. Alt tablonun PK'sı aynı zamanda üst tabloya FK'dır. Üst tabloda bir `tur` alanı vardır; alt tablolarda da `tur` sütunu bulunur ve CHECK ile sabitlenir. FK, `(model_id, tur)` ikilisiyle üst tabloya bağlanır; böylece API türündeki bir model `lokal_model` tablosuna giremez (ayrıklık). Üst ve alt tip satırları yalnızca `model_ekle` fonksiyonuyla, tek işlem içinde eklenir (tamlık). PostgreSQL'in `INHERITS` özelliği tercih edilmedi, çünkü birincil anahtar, UNIQUE ve FK kısıtları alt tablolara miras geçmez; `cagri` tablosu tek bir FK ile iki tür modele güvenli biçimde bağlanamazdı.

### İlişkisel şema (metinsel gösterim)

Altı çizili = birincil anahtar, *italik* = yabancı anahtar.

- takim(<u>takim_id</u>, ad, aciklama, olusturma_tarihi)
- kullanici(<u>kullanici_id</u>, *takim_id*, ad_soyad, eposta, rol, kayit_tarihi)
- proje(<u>proje_id</u>, *takim_id*, ad, aciklama, durum, baslangic_tarihi)
- butce(<u>butce_id</u>, *proje_id*, donem, limit_tutar, harcanan)
- uyari(<u>uyari_id</u>, *butce_id*, esik, mesaj, olusturma_zamani, okundu_mu)
- saglayici(<u>saglayici_id</u>, ad, ulke, web_sitesi, api_destegi)
- sunucu(<u>sunucu_id</u>, ad, gpu_modeli, vram_gb, saatlik_enerji_maliyeti)
- model(<u>model_id</u>, *saglayici_id*, ad, tur, baglam_penceresi, aktif_mi)
- api_model(<u>*model_id*</u>, tur, girdi_fiyati_1m, cikti_fiyati_1m, rate_limit_rpm)
- lokal_model(<u>*model_id*</u>, tur, *sunucu_id*, parametre_milyar, quantization)
- fiyat_gecmisi(<u>fiyat_id</u>, *model_id*, girdi_fiyati_1m, cikti_fiyati_1m, degisim_zamani)
- api_anahtari(<u>anahtar_id</u>, *proje_id*, *saglayici_id*, etiket, son_dort_hane, olusturma_tarihi, aktif_mi)
- prompt_sablonu(<u>sablon_id</u>, *proje_id*, *olusturan_id*, ad, aciklama)
- sablon_versiyonu(<u>versiyon_id</u>, *sablon_id*, versiyon_no, sistem_promptu, sicaklik, olusturma_zamani)
- cagri(<u>cagri_id</u>, *versiyon_id*, *model_id*, *kullanici_id*, *anahtar_id*, zaman, girdi_token, cikti_token, gecikme_ms, maliyet, durum, istem, yanit)
- degerlendirme(<u>degerlendirme_id</u>, *cagri_id*, *degerlendiren_id*, puan, yorum, tarih)

`prompt_sablonu.olusturan_id` ve `degerlendirme.degerlendiren_id` → `kullanici`; `fiyat_gecmisi.model_id` → `api_model`.

**Toplam 16 tablo.** Not: `cagri.maliyet` ve `butce.harcanan` türetilebilir görünse de bilinçli olarak saklanır. Maliyet, fiyat sonradan değişebildiği için çağrı anındaki tutar olarak saklanmak zorundadır; harcanan alanı her çağrıda tabloyu yeniden toplamamak için tutulan bir özettir ve tutarlılığını Trigger 3 ile Trigger 7 sağlar.

---

## c) Veritabanını verilerle birlikte oluşturan SQL ifadeleri

Rapora aşağıdaki dosyaların tamamı bu sırayla eklenir:

1. `db/00_reset.sql` — şemayı temizler
2. `db/01_schema.sql` — 16 tablo, kısıtlar, indeksler
3. `db/02_functions.sql` — 8 fonksiyon / saklı yordam
4. `db/03_triggers.sql` — 7 tetikleyici ve tetikleyici fonksiyonları
5. `db/04_seed.sql` — örnek veriler (3 takım, 9 kullanıcı, 6 proje, 30 bütçe, 6 sağlayıcı, 3 sunucu, 12 model, 14 anahtar, 11 şablon, 17 versiyon, 236 çağrı, 97 değerlendirme)

---

## d) Saklı yordamlar / fonksiyonlar ve tetikleyiciler

### Fonksiyonlar ve saklı yordam (tetikleyici fonksiyonları hariç 8 adet)

| # | Ad | Ne yapar | Uygulamada kullanıldığı yer |
|---|---|---|---|
| 1 | `model_ekle(...)` | Model türüne göre zorunlu alanları denetler; `model` + `api_model`/`lokal_model` kayıtlarını tek işlemde ekler. | Modeller ve sunucular → Model ekle |
| 2 | `maliyet_hesapla(model, girdi, cikti, gecikme)` | API modelinde token × fiyat, lokal modelde süre × enerji maliyeti formülüyle maliyeti hesaplar. | Yeni çağrı → tahmini maliyet (ayrıca Trigger 1) |
| 3 | `CALL cagri_kaydet(...)` **(saklı yordam)** | Projenin arşivde olmadığını ve modelin aktif olduğunu denetler, ardından çağrıyı ekler. | Yeni çağrı → Gönder ve kaydet |
| 4 | `proje_maliyet_raporu(proje, donem)` | Projenin seçilen aydaki kullanımını model bazında özetler. | Panel → Model bazında rapor |
| 5 | `model_karsilastir(sablon)` | Aynı şablonla kullanılan modellerin ortalama puan, maliyet, süre ve puan başına maliyetini verir. | Model karşılaştırma |
| 6 | `tasarruf_onerisi(proje)` | Her şablonda en çok kullanılan modele karşı puanı en fazla 0,3 düşük ama daha ucuz bir model varsa önerir. | Panel → Verimlilik önerileri |
| 7 | `kalan_butce(proje)` | Projenin içinde bulunulan aydaki kalan bütçesini döndürür. | Panel sayacı, Yeni çağrı sonucu |
| 8 | `takim_harcama_raporu(donem)` | Her takımın o aydaki proje, çağrı, harcama ve bütçe kullanım yüzdesini verir. | Panel → Takımlar, Takımlar ve kullanıcılar |

### Tetikleyiciler (7 adet)

| # | Ad | Tablo / zaman | Ne yapar |
|---|---|---|---|
| 1 | `trg_cagri_01_hazirla` | cagri · BEFORE INSERT | API modelinde projenin o sağlayıcıya ait aktif anahtarını bulup çağrıya bağlar, yoksa reddeder. Maliyeti `maliyet_hesapla` ile hesaplar. |
| 2 | `trg_cagri_02_butce` | cagri · BEFORE INSERT | Projenin o ayki bütçesi yoksa veya tamamen harcanmışsa çağrıyı reddeder. |
| 3 | `trg_cagri_03_harcama` | cagri · AFTER INSERT | Maliyeti bütçenin harcanan alanına ekler; %80 ve %100 eşiklerinde uyarı kaydı oluşturur. |
| 4 | `trg_api_model_fiyat` | api_model · BEFORE UPDATE | Fiyat değiştiyse eski fiyatı `fiyat_gecmisi` tablosuna yazar. |
| 5 | `trg_versiyon_no` | sablon_versiyonu · BEFORE INSERT | Yeni versiyona şablonun son versiyon numarasının bir fazlasını verir. |
| 6 | `trg_proje_arsiv` | proje · AFTER UPDATE OF durum | Proje arşivlenince projenin tüm API anahtarlarını pasife alır. |
| 7 | `trg_cagri_degismez` | cagri · BEFORE UPDATE OR DELETE | Çağrı kayıtlarının değiştirilmesini ve silinmesini engeller. |

**Tetikleyici sırası:** PostgreSQL aynı tablo ve aynı zamanlamadaki tetikleyicileri ad sırasına göre çalıştırır. Bütçe kontrolünün maliyet hesaplandıktan sonra yapılması için `cagri` tetikleyicileri `01_`, `02_`, `03_` ön ekleriyle adlandırıldı.

---

## e) Ekran görüntüleri

| İşlem | Ekran | Ne gösterilecek |
|---|---|---|
| Arama | Çağrı geçmişi | Arama kutusuna "kargo" + durum filtresi; sonuç listesi ve toplam maliyet |
| Ekleme | Yeni çağrı | `cagri_kaydet` sonrası yanıt, token/süre/maliyet göstergeleri ve kalan bütçe |
| Ekleme | Modeller → Model ekle (Lokal seçili) | Kalıtım: türe göre değişen form, ardından listede yeni model |
| Ekleme | Takımlar ve kullanıcılar → Kullanıcı ekle | |
| Güncelleme | Modeller → Fiyatı güncelle | Fiyat geçmişine düşen eski fiyat (Trigger 4) |
| Güncelleme | Projeler → Bütçe tanımla / güncelle | Aynı ayın limitinin güncellenmesi |
| Güncelleme | Projeler → Arşivle | Projenin anahtarlarının pasife düşmesi (Trigger 6) |
| Silme | Projeler → Şablonu sil | Kullanılmamış şablon silinir; kullanılmış olanda hata mesajı |
| Silme | Takımlar ve kullanıcılar → Sil | Çağrısı olan kullanıcıda hata mesajı |
| Bonus | Panel | Bütçe sayacı, %80 uyarısı; bütçe dolunca Yeni çağrı ekranında reddedilen çağrı |

---

## f) Kaynak kodlar

GitHub deposu: `https://github.com/emrezorlu1239/<depo-adi>` (public olmalı)
