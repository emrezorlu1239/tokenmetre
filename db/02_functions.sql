-- =====================================================================
--  02_functions.sql  —  Fonksiyonlar ve saklı yordamlar
--  (Tetikleyici fonksiyonları 03_triggers.sql dosyasındadır.)
--  Her biri masaüstü uygulamasında bir ekrandan çağrılır.
-- =====================================================================

-- ---------------------------------------------------------------------
-- 1) model_ekle  →  Modeller ekranı (EKLEME)
--    Türe göre zorunlu alanları denetler; model + alt tip tek işlemde.
-- ---------------------------------------------------------------------
CREATE OR REPLACE FUNCTION model_ekle(
    p_saglayici_id     INT,
    p_ad               VARCHAR,
    p_tur              VARCHAR,
    p_baglam_penceresi INT,
    p_girdi_fiyati_1m  NUMERIC DEFAULT NULL,   -- API
    p_cikti_fiyati_1m  NUMERIC DEFAULT NULL,   -- API
    p_rate_limit_rpm   INT     DEFAULT NULL,   -- API
    p_sunucu_id        INT     DEFAULT NULL,   -- LOKAL
    p_parametre_milyar NUMERIC DEFAULT NULL,   -- LOKAL
    p_quantization     VARCHAR DEFAULT NULL    -- LOKAL
) RETURNS INT
LANGUAGE plpgsql AS $$
DECLARE
    v_id INT;
BEGIN
    IF p_tur = 'API' AND (p_girdi_fiyati_1m IS NULL OR p_cikti_fiyati_1m IS NULL) THEN
        RAISE EXCEPTION 'API modeli için girdi ve çıktı fiyatı zorunludur.';
    END IF;
    IF p_tur = 'LOKAL' AND (p_sunucu_id IS NULL OR p_parametre_milyar IS NULL OR p_quantization IS NULL) THEN
        RAISE EXCEPTION 'Lokal model için sunucu, parametre sayısı ve quantization zorunludur.';
    END IF;

    INSERT INTO model (saglayici_id, ad, tur, baglam_penceresi)
    VALUES (p_saglayici_id, p_ad, p_tur, p_baglam_penceresi)
    RETURNING model_id INTO v_id;

    IF p_tur = 'API' THEN
        INSERT INTO api_model (model_id, girdi_fiyati_1m, cikti_fiyati_1m, rate_limit_rpm)
        VALUES (v_id, p_girdi_fiyati_1m, p_cikti_fiyati_1m, p_rate_limit_rpm);
    ELSE
        INSERT INTO lokal_model (model_id, sunucu_id, parametre_milyar, quantization)
        VALUES (v_id, p_sunucu_id, p_parametre_milyar, p_quantization);
    END IF;

    RETURN v_id;
END;
$$;

-- ---------------------------------------------------------------------
-- 2) maliyet_hesapla  →  "Yeni çağrı" ekranındaki tahmini maliyet
--    API:   (girdi × girdi_fiyatı + çıktı × çıktı_fiyatı) / 1.000.000
--    LOKAL: gecikme_ms / 3.600.000 × sunucunun saatlik enerji maliyeti
--    (Trigger 1 de bu fonksiyonu kullanır.)
-- ---------------------------------------------------------------------
CREATE OR REPLACE FUNCTION maliyet_hesapla(
    p_model_id INT, p_girdi_token INT, p_cikti_token INT, p_gecikme_ms INT
) RETURNS NUMERIC
LANGUAGE plpgsql STABLE AS $$
DECLARE
    v_tur    VARCHAR;
    v_sonuc  NUMERIC;
BEGIN
    SELECT tur INTO v_tur FROM model WHERE model_id = p_model_id;
    IF v_tur IS NULL THEN
        RAISE EXCEPTION 'Model bulunamadı: %', p_model_id;
    END IF;

    IF v_tur = 'API' THEN
        SELECT (p_girdi_token * a.girdi_fiyati_1m + p_cikti_token * a.cikti_fiyati_1m) / 1000000.0
          INTO v_sonuc
          FROM api_model a WHERE a.model_id = p_model_id;
    ELSE
        SELECT p_gecikme_ms / 3600000.0 * s.saatlik_enerji_maliyeti
          INTO v_sonuc
          FROM lokal_model l JOIN sunucu s USING (sunucu_id)
         WHERE l.model_id = p_model_id;
    END IF;

    RETURN round(v_sonuc, 6);
END;
$$;

-- ---------------------------------------------------------------------
-- 3) cagri_kaydet  (SAKLI YORDAM)  →  "Yeni çağrı" ekranı (EKLEME)
--    İş kurallarını denetler, ardından çağrıyı ekler.
--    Ekleme sırasında Trigger 1-2-3 devreye girer.
-- ---------------------------------------------------------------------
CREATE OR REPLACE PROCEDURE cagri_kaydet(
    p_versiyon_id  INT,
    p_model_id     INT,
    p_kullanici_id INT,
    p_girdi_token  INT,
    p_cikti_token  INT,
    p_gecikme_ms   INT,
    p_durum        VARCHAR,
    p_istem        TEXT,
    p_yanit        TEXT,
    INOUT p_cagri_id BIGINT DEFAULT NULL
)
LANGUAGE plpgsql AS $$
DECLARE
    v_proje  RECORD;
    v_aktif  BOOLEAN;
BEGIN
    SELECT p.* INTO v_proje
      FROM sablon_versiyonu v
      JOIN prompt_sablonu s USING (sablon_id)
      JOIN proje p          USING (proje_id)
     WHERE v.versiyon_id = p_versiyon_id;
    IF NOT FOUND THEN
        RAISE EXCEPTION 'Şablon versiyonu bulunamadı: %', p_versiyon_id;
    END IF;
    IF v_proje.durum = 'ARSIV' THEN
        RAISE EXCEPTION 'Arşivlenmiş "%" projesinde yeni çağrı yapılamaz.', v_proje.ad;
    END IF;

    SELECT aktif_mi INTO v_aktif FROM model WHERE model_id = p_model_id;
    IF v_aktif IS NULL OR NOT v_aktif THEN
        RAISE EXCEPTION 'Pasif veya tanımsız bir modelle çağrı yapılamaz.';
    END IF;

    INSERT INTO cagri (versiyon_id, model_id, kullanici_id, girdi_token, cikti_token,
                       gecikme_ms, durum, istem, yanit)
    VALUES (p_versiyon_id, p_model_id, p_kullanici_id, p_girdi_token, p_cikti_token,
            p_gecikme_ms, coalesce(p_durum, 'BASARILI'), p_istem, p_yanit)
    RETURNING cagri_id INTO p_cagri_id;
END;
$$;

-- ---------------------------------------------------------------------
-- 4) proje_maliyet_raporu  →  Panel ekranı (rapor tablosu + grafik)
-- ---------------------------------------------------------------------
CREATE OR REPLACE FUNCTION proje_maliyet_raporu(p_proje_id INT, p_donem DATE)
RETURNS TABLE (
    model_ad        VARCHAR,
    tur             VARCHAR,
    cagri_sayisi    BIGINT,
    toplam_girdi    BIGINT,
    toplam_cikti    BIGINT,
    toplam_maliyet  NUMERIC,
    ort_gecikme_ms  NUMERIC
)
LANGUAGE sql STABLE AS $$
    SELECT m.ad, m.tur,
           count(*),
           sum(c.girdi_token)::BIGINT,
           sum(c.cikti_token)::BIGINT,
           round(sum(c.maliyet), 4),
           round(avg(c.gecikme_ms), 0)
    FROM cagri c
    JOIN model m            ON m.model_id = c.model_id
    JOIN sablon_versiyonu v ON v.versiyon_id = c.versiyon_id
    JOIN prompt_sablonu s   ON s.sablon_id = v.sablon_id
    WHERE s.proje_id = p_proje_id
      AND date_trunc('month', c.zaman) = date_trunc('month', p_donem::timestamp)
    GROUP BY m.ad, m.tur
    ORDER BY 6 DESC;
$$;

-- ---------------------------------------------------------------------
-- 5) model_karsilastir  →  Model karşılaştırma ekranı
--    Aynı şablonda kullanılmış modellerin puan / maliyet / hız özeti.
-- ---------------------------------------------------------------------
CREATE OR REPLACE FUNCTION model_karsilastir(p_sablon_id INT)
RETURNS TABLE (
    model_ad             VARCHAR,
    tur                  VARCHAR,
    cagri_sayisi         BIGINT,
    ort_puan             NUMERIC,
    ort_maliyet          NUMERIC,
    ort_gecikme_ms       NUMERIC,
    puan_basina_maliyet  NUMERIC
)
LANGUAGE sql STABLE AS $$
    WITH c AS (
        SELECT c.cagri_id, c.model_id, c.maliyet, c.gecikme_ms
        FROM cagri c
        JOIN sablon_versiyonu v ON v.versiyon_id = c.versiyon_id
        WHERE v.sablon_id = p_sablon_id AND c.durum = 'BASARILI'
    ), puan AS (
        SELECT c.model_id, avg(d.puan) AS ort_puan
        FROM c JOIN degerlendirme d ON d.cagri_id = c.cagri_id
        GROUP BY c.model_id
    )
    SELECT m.ad, m.tur,
           count(*),
           round(p.ort_puan, 2),
           round(avg(c.maliyet), 6),
           round(avg(c.gecikme_ms), 0),
           round(avg(c.maliyet) / nullif(p.ort_puan, 0), 6)
    FROM c
    JOIN model m     ON m.model_id = c.model_id
    LEFT JOIN puan p ON p.model_id = c.model_id
    GROUP BY m.ad, m.tur, p.ort_puan
    ORDER BY 7 ASC NULLS LAST;
$$;

-- ---------------------------------------------------------------------
-- 6) tasarruf_onerisi  →  Panel ekranındaki "Verimlilik önerileri"
--    Her şablonda en çok kullanılan modeli bulur; puanı en fazla 0,3
--    düşük olup ortalama maliyeti daha ucuz bir model varsa önerir.
-- ---------------------------------------------------------------------
CREATE OR REPLACE FUNCTION tasarruf_onerisi(p_proje_id INT)
RETURNS TABLE (
    sablon_ad            VARCHAR,
    mevcut_model         VARCHAR,
    onerilen_model       VARCHAR,
    mevcut_puan          NUMERIC,
    onerilen_puan        NUMERIC,
    mevcut_ort_maliyet   NUMERIC,
    onerilen_ort_maliyet NUMERIC,
    tasarruf_yuzde       NUMERIC
)
LANGUAGE sql STABLE AS $$
    WITH istatistik AS (
        SELECT s.sablon_id, s.ad AS sablon_ad, c.model_id,
               count(*)          AS adet,
               avg(c.maliyet)    AS ort_maliyet,
               avg(d.puan)       AS ort_puan
        FROM cagri c
        JOIN sablon_versiyonu v  ON v.versiyon_id = c.versiyon_id
        JOIN prompt_sablonu s    ON s.sablon_id = v.sablon_id
        LEFT JOIN degerlendirme d ON d.cagri_id = c.cagri_id
        WHERE s.proje_id = p_proje_id AND c.durum = 'BASARILI'
        GROUP BY s.sablon_id, s.ad, c.model_id
        HAVING count(*) >= 3
    ), mevcut AS (
        SELECT DISTINCT ON (sablon_id) *
        FROM istatistik
        ORDER BY sablon_id, adet DESC
    ), aday AS (
        SELECT DISTINCT ON (m.sablon_id)
               m.sablon_ad, m.model_id AS mevcut_id, a.model_id AS aday_id,
               m.ort_puan AS m_puan, a.ort_puan AS a_puan,
               m.ort_maliyet AS m_mal, a.ort_maliyet AS a_mal
        FROM mevcut m
        JOIN istatistik a ON a.sablon_id = m.sablon_id
                         AND a.model_id <> m.model_id
                         AND a.ort_maliyet < m.ort_maliyet
                         AND a.ort_puan >= m.ort_puan - 0.3
        ORDER BY m.sablon_id, a.ort_maliyet ASC
    )
    SELECT x.sablon_ad, mm.ad, ma.ad,
           round(x.m_puan, 2), round(x.a_puan, 2),
           round(x.m_mal, 6), round(x.a_mal, 6),
           round((1 - x.a_mal / x.m_mal) * 100, 1)
    FROM aday x
    JOIN model mm ON mm.model_id = x.mevcut_id
    JOIN model ma ON ma.model_id = x.aday_id
    ORDER BY 8 DESC;
$$;

-- ---------------------------------------------------------------------
-- 7) kalan_butce  →  Panel ekranındaki bütçe göstergesi
--    İçinde bulunulan ayın bütçesi tanımlı değilse NULL döner.
-- ---------------------------------------------------------------------
CREATE OR REPLACE FUNCTION kalan_butce(p_proje_id INT)
RETURNS NUMERIC
LANGUAGE sql STABLE AS $$
    SELECT round(limit_tutar - harcanan, 4)
    FROM butce
    WHERE proje_id = p_proje_id
      AND donem = date_trunc('month', CURRENT_DATE)::DATE;
$$;

-- ---------------------------------------------------------------------
-- 8) takim_harcama_raporu  →  Panel ekranındaki "Takımlar" tablosu
--    Bir ayda her takımın proje, çağrı, harcama ve toplam bütçe özeti.
-- ---------------------------------------------------------------------
CREATE OR REPLACE FUNCTION takim_harcama_raporu(p_donem DATE)
RETURNS TABLE (
    takim_ad       VARCHAR,
    proje_sayisi   BIGINT,
    cagri_sayisi   BIGINT,
    harcanan       NUMERIC,
    toplam_limit   NUMERIC,
    kullanim_yuzde NUMERIC
)
LANGUAGE sql STABLE AS $$
    SELECT t.ad,
           count(DISTINCT p.proje_id),
           (SELECT count(*) FROM cagri c
              JOIN sablon_versiyonu v USING (versiyon_id)
              JOIN prompt_sablonu s USING (sablon_id)
              JOIN proje p2 USING (proje_id)
             WHERE p2.takim_id = t.takim_id
               AND date_trunc('month', c.zaman) = date_trunc('month', p_donem::timestamp)),
           round(coalesce(sum(b.harcanan), 0), 4),
           coalesce(sum(b.limit_tutar), 0),
           round(coalesce(sum(b.harcanan), 0) / nullif(sum(b.limit_tutar), 0) * 100, 1)
    FROM takim t
    LEFT JOIN proje p ON p.takim_id = t.takim_id
    LEFT JOIN butce b ON b.proje_id = p.proje_id
                     AND b.donem = date_trunc('month', p_donem::timestamp)::DATE
    GROUP BY t.takim_id, t.ad
    ORDER BY 4 DESC;
$$;
