-- =====================================================================
--  05_tests.sql  —  Tetikleyici ve kısıt testleri (her şey geri alınır)
--  Çalıştırma: psql -d yz_maliyet_masaustu -f db/05_tests.sql
-- =====================================================================
\set ON_ERROR_STOP 0
\echo '--- T1/T2/T3: Ürün Açıklaması Üretici bütçesi dolana kadar çağrı ---'
BEGIN;
-- bu ayın limitini test için 0,02 $'a indir (ROLLBACK ile geri alınır)
UPDATE butce SET limit_tutar = 0.02 WHERE proje_id=2 AND donem=date_trunc('month', now())::date;
SELECT round(harcanan,4) AS harcanan_once, limit_tutar FROM butce WHERE proje_id=2 AND donem=date_trunc('month', now())::date;
CALL cagri_kaydet(7, 2, 1, 6000, 1500, 4000, 'BASARILI', 'test', 'test', NULL);
SELECT round(harcanan,4) AS harcanan_sonra, limit_tutar FROM butce WHERE proje_id=2 AND donem=date_trunc('month', now())::date;
SELECT esik, mesaj FROM uyari WHERE butce_id = (SELECT butce_id FROM butce WHERE proje_id=2 AND donem=date_trunc('month', now())::date);
\echo '>> Beklenen: "Bütçe doldu" hatası'
CALL cagri_kaydet(7, 2, 1, 1000, 100, 1000, 'BASARILI', 'test', 'test', NULL);
ROLLBACK;

\echo '--- T1: projenin o sağlayıcı için aktif anahtarı yok (Rapor Özetleyici -> Anthropic) ---'
CALL cagri_kaydet(11, 3, 5, 1000, 100, 1000, 'BASARILI', 'x', 'y', NULL);

\echo '--- cagri_kaydet: arşivlenmiş projede çağrı ---'
CALL cagri_kaydet(9, 1, 1, 1000, 100, 1000, 'BASARILI', 'x', 'y', NULL);

\echo '--- cagri_kaydet: pasif model ---'
BEGIN;
UPDATE model SET aktif_mi = FALSE WHERE model_id = 5;
CALL cagri_kaydet(11, 5, 5, 1000, 100, 1000, 'BASARILI', 'x', 'y', NULL);
ROLLBACK;

\echo '--- T6: proje arşivlenince anahtarları pasife alınır ---'
BEGIN;
SELECT count(*) FILTER (WHERE aktif_mi) AS aktif_anahtar_once FROM api_anahtari WHERE proje_id = 6;
UPDATE proje SET durum = 'ARSIV' WHERE proje_id = 6;
SELECT count(*) FILTER (WHERE aktif_mi) AS aktif_anahtar_sonra FROM api_anahtari WHERE proje_id = 6;
ROLLBACK;

\echo '--- T7: çağrı değiştirilemez / silinemez ---'
UPDATE cagri SET maliyet = 0 WHERE cagri_id = 1;
DELETE FROM cagri WHERE cagri_id = 1;

\echo '--- Kalıtım ayrıklığı: API türündeki model lokal_model tablosuna giremez ---'
INSERT INTO lokal_model (model_id, sunucu_id, parametre_milyar, quantization) VALUES (1, 1, 7, 'Q4');
\echo '--- Kalıtım ayrıklığı: tur alanı elle değiştirilemez ---'
INSERT INTO lokal_model (model_id, tur, sunucu_id, parametre_milyar, quantization) VALUES (1, 'API', 1, 7, 'Q4');
\echo '--- model_ekle: lokal model için sunucu zorunlu ---'
SELECT model_ekle(1, 'eksik-model', 'LOKAL', 4096);

\echo '--- Kısmi unique index: aynı projede aynı sağlayıcıya ikinci aktif anahtar ---'
INSERT INTO api_anahtari (proje_id, saglayici_id, etiket, son_dort_hane) VALUES (1, 2, 'ikinci', 'abcd');

\echo '--- FK RESTRICT: kullanılmış şablon / çağrısı olan kullanıcı silinemez ---'
DELETE FROM prompt_sablonu WHERE sablon_id = 1;
DELETE FROM kullanici WHERE kullanici_id = 1;
\echo '--- Kullanılmamış şablon silinir, versiyonları CASCADE ile gider ---'
BEGIN;
DELETE FROM prompt_sablonu WHERE sablon_id = 3;
SELECT count(*) AS kalan_versiyon FROM sablon_versiyonu WHERE sablon_id = 3;
ROLLBACK;

\echo '--- T5: versiyon numarası otomatik ---'
BEGIN;
INSERT INTO sablon_versiyonu (sablon_id, sistem_promptu) VALUES (1, 'yeni') RETURNING sablon_id, versiyon_no;
ROLLBACK;

\echo '--- T4: fiyat güncellemesi geçmişe yazılır ---'
BEGIN;
UPDATE api_model SET girdi_fiyati_1m = 0.10 WHERE model_id = 1;
SELECT model_id, girdi_fiyati_1m, cikti_fiyati_1m FROM fiyat_gecmisi WHERE model_id = 1;
ROLLBACK;
