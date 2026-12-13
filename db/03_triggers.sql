-- =====================================================================
--  03_triggers.sql  —  Tetikleyiciler
--  NOT: PostgreSQL aynı tablo + aynı zamanlamadaki tetikleyicileri
--  AD SIRASINA göre çalıştırır. Bu yüzden cagri tetikleyicileri
--  01_, 02_, 03_ ön ekleriyle adlandırıldı.
-- =====================================================================

-- ---------------------------------------------------------------------
-- TRIGGER 1: trg_cagri_01_hazirla   (cagri · BEFORE INSERT)
--   • API modelinde projenin o sağlayıcıya ait AKTİF anahtarını bulup
--     anahtar_id'ye yazar; yoksa çağrıyı reddeder.
--   • Maliyeti maliyet_hesapla() ile hesaplar (elle girileni ezer).
--     HATA durumundaki çağrının maliyeti 0'dır.
-- ---------------------------------------------------------------------
CREATE OR REPLACE FUNCTION tf_cagri_hazirla() RETURNS TRIGGER
LANGUAGE plpgsql AS $$
DECLARE
    v_tur        VARCHAR;
    v_saglayici  INT;
    v_proje      INT;
BEGIN
    SELECT tur, saglayici_id INTO v_tur, v_saglayici FROM model WHERE model_id = NEW.model_id;
    SELECT s.proje_id INTO v_proje
      FROM sablon_versiyonu v JOIN prompt_sablonu s USING (sablon_id)
     WHERE v.versiyon_id = NEW.versiyon_id;

    IF v_tur = 'API' THEN
        SELECT anahtar_id INTO NEW.anahtar_id
          FROM api_anahtari
         WHERE proje_id = v_proje AND saglayici_id = v_saglayici AND aktif_mi;
        IF NEW.anahtar_id IS NULL THEN
            RAISE EXCEPTION 'Bu projenin, modelin sağlayıcısı için aktif bir API anahtarı yok.';
        END IF;
    ELSE
        NEW.anahtar_id := NULL;                       -- lokal modelde anahtar kullanılmaz
    END IF;

    IF NEW.durum = 'HATA' THEN
        NEW.maliyet := 0;
    ELSE
        NEW.maliyet := maliyet_hesapla(NEW.model_id, NEW.girdi_token, NEW.cikti_token, NEW.gecikme_ms);
    END IF;
    RETURN NEW;
END;
$$;

CREATE TRIGGER trg_cagri_01_hazirla
BEFORE INSERT ON cagri
FOR EACH ROW EXECUTE FUNCTION tf_cagri_hazirla();

-- ---------------------------------------------------------------------
-- TRIGGER 2: trg_cagri_02_butce   (cagri · BEFORE INSERT)
--   Projenin çağrı ayına ait bütçesi yoksa ya da bütçe tamamen
--   harcanmışsa çağrıyı reddeder. (Limiti aşan son çağrı kabul edilir.)
-- ---------------------------------------------------------------------
CREATE OR REPLACE FUNCTION tf_cagri_butce_kontrol() RETURNS TRIGGER
LANGUAGE plpgsql AS $$
DECLARE
    v_proje  INT;
    v_butce  RECORD;
BEGIN
    SELECT s.proje_id INTO v_proje
      FROM sablon_versiyonu v JOIN prompt_sablonu s USING (sablon_id)
     WHERE v.versiyon_id = NEW.versiyon_id;

    SELECT * INTO v_butce
      FROM butce
     WHERE proje_id = v_proje
       AND donem = date_trunc('month', NEW.zaman)::DATE;

    IF NOT FOUND THEN
        RAISE EXCEPTION 'Projenin % dönemi için tanımlı bir bütçesi yok.',
                        to_char(NEW.zaman, 'MM/YYYY');
    END IF;
    IF v_butce.harcanan >= v_butce.limit_tutar THEN
        RAISE EXCEPTION 'Bütçe doldu: bu ay % $ limitin tamamı harcandı. Yeni çağrı yapılamaz.',
                        v_butce.limit_tutar;
    END IF;
    RETURN NEW;
END;
$$;

CREATE TRIGGER trg_cagri_02_butce
BEFORE INSERT ON cagri
FOR EACH ROW EXECUTE FUNCTION tf_cagri_butce_kontrol();

-- ---------------------------------------------------------------------
-- TRIGGER 3: trg_cagri_03_harcama   (cagri · AFTER INSERT)
--   Çağrının maliyetini bütçenin harcanan alanına ekler. Harcama
--   limitin %80'ini / %100'ünü geçerse uyari tablosuna kayıt düşer
--   (UNIQUE + ON CONFLICT sayesinde her eşik için yalnızca bir kez).
-- ---------------------------------------------------------------------
CREATE OR REPLACE FUNCTION tf_cagri_harcama_guncelle() RETURNS TRIGGER
LANGUAGE plpgsql AS $$
DECLARE
    v_butce  RECORD;
    v_oran   NUMERIC;
BEGIN
    UPDATE butce b
       SET harcanan = b.harcanan + NEW.maliyet
      FROM sablon_versiyonu v
      JOIN prompt_sablonu s ON s.sablon_id = v.sablon_id
     WHERE v.versiyon_id = NEW.versiyon_id
       AND b.proje_id = s.proje_id
       AND b.donem = date_trunc('month', NEW.zaman)::DATE
    RETURNING b.* INTO v_butce;

    v_oran := v_butce.harcanan / v_butce.limit_tutar * 100;

    IF v_oran >= 80 THEN
        INSERT INTO uyari (butce_id, esik, mesaj, olusturma_zamani)
        VALUES (v_butce.butce_id, 80,
                format('Bütçe kullanımı %%%s seviyesine ulaştı (%s $ / %s $).',
                       round(v_oran), round(v_butce.harcanan, 2), v_butce.limit_tutar),
                NEW.zaman)
        ON CONFLICT (butce_id, esik) DO NOTHING;
    END IF;
    IF v_oran >= 100 THEN
        INSERT INTO uyari (butce_id, esik, mesaj, olusturma_zamani)
        VALUES (v_butce.butce_id, 100,
                format('Bütçe tükendi (%s $ / %s $). Bu ay yeni çağrı yapılamaz.',
                       round(v_butce.harcanan, 2), v_butce.limit_tutar),
                NEW.zaman)
        ON CONFLICT (butce_id, esik) DO NOTHING;
    END IF;
    RETURN NULL;
END;
$$;

CREATE TRIGGER trg_cagri_03_harcama
AFTER INSERT ON cagri
FOR EACH ROW EXECUTE FUNCTION tf_cagri_harcama_guncelle();

-- ---------------------------------------------------------------------
-- TRIGGER 4: trg_api_model_fiyat   (api_model · BEFORE UPDATE)
--   Fiyat gerçekten değiştiyse ESKİ fiyatı fiyat_gecmisi'ne yazar.
-- ---------------------------------------------------------------------
CREATE OR REPLACE FUNCTION tf_fiyat_gecmisi() RETURNS TRIGGER
LANGUAGE plpgsql AS $$
BEGIN
    IF (OLD.girdi_fiyati_1m, OLD.cikti_fiyati_1m)
       IS DISTINCT FROM (NEW.girdi_fiyati_1m, NEW.cikti_fiyati_1m) THEN
        INSERT INTO fiyat_gecmisi (model_id, girdi_fiyati_1m, cikti_fiyati_1m)
        VALUES (OLD.model_id, OLD.girdi_fiyati_1m, OLD.cikti_fiyati_1m);
    END IF;
    RETURN NEW;
END;
$$;

CREATE TRIGGER trg_api_model_fiyat
BEFORE UPDATE OF girdi_fiyati_1m, cikti_fiyati_1m ON api_model
FOR EACH ROW EXECUTE FUNCTION tf_fiyat_gecmisi();

-- ---------------------------------------------------------------------
-- TRIGGER 5: trg_versiyon_no   (sablon_versiyonu · BEFORE INSERT)
--   Yeni versiyona şablonun en büyük versiyon numarasının bir fazlasını atar.
-- ---------------------------------------------------------------------
CREATE OR REPLACE FUNCTION tf_versiyon_no() RETURNS TRIGGER
LANGUAGE plpgsql AS $$
BEGIN
    SELECT coalesce(max(versiyon_no), 0) + 1 INTO NEW.versiyon_no
      FROM sablon_versiyonu WHERE sablon_id = NEW.sablon_id;
    RETURN NEW;
END;
$$;

CREATE TRIGGER trg_versiyon_no
BEFORE INSERT ON sablon_versiyonu
FOR EACH ROW EXECUTE FUNCTION tf_versiyon_no();

-- ---------------------------------------------------------------------
-- TRIGGER 6: trg_proje_arsiv   (proje · AFTER UPDATE OF durum)
--   Proje arşivlenince o projenin tüm API anahtarlarını pasife alır;
--   böylece arşivdeki projenin anahtarı kullanılmaya devam etmez.
-- ---------------------------------------------------------------------
CREATE OR REPLACE FUNCTION tf_proje_arsiv() RETURNS TRIGGER
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.durum = 'ARSIV' AND OLD.durum <> 'ARSIV' THEN
        UPDATE api_anahtari SET aktif_mi = FALSE
         WHERE proje_id = NEW.proje_id AND aktif_mi;
    END IF;
    RETURN NULL;
END;
$$;

CREATE TRIGGER trg_proje_arsiv
AFTER UPDATE OF durum ON proje
FOR EACH ROW EXECUTE FUNCTION tf_proje_arsiv();

-- ---------------------------------------------------------------------
-- TRIGGER 7: trg_cagri_degismez   (cagri · BEFORE UPDATE OR DELETE)
--   Çağrılar denetim kaydıdır: değiştirilemez ve silinemez.
--   (Bütçedeki 'harcanan' toplamının tutarlı kalmasını da garanti eder.)
-- ---------------------------------------------------------------------
CREATE OR REPLACE FUNCTION tf_cagri_degismez() RETURNS TRIGGER
LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION 'Çağrı kayıtları değiştirilemez veya silinemez (denetim kaydı).';
END;
$$;

CREATE TRIGGER trg_cagri_degismez
BEFORE UPDATE OR DELETE ON cagri
FOR EACH ROW EXECUTE FUNCTION tf_cagri_degismez();
