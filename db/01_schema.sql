-- =====================================================================
--  Yapay Zekâ Maliyet Takip Sistemi — Masaüstü (tek şirket) sürümü
--  01_schema.sql  —  Tablolar ve kısıtlar (Database-First)
--  BSM 211 Veritabanı Yönetim Sistemleri · PostgreSQL 16
-- =====================================================================

-- ---------------------------------------------------------------------
--  Takımlar, kullanıcılar, projeler
-- ---------------------------------------------------------------------
CREATE TABLE takim (
    takim_id          SERIAL PRIMARY KEY,
    ad                VARCHAR(80)  NOT NULL UNIQUE,
    aciklama          TEXT,
    olusturma_tarihi  DATE         NOT NULL DEFAULT CURRENT_DATE
);

CREATE TABLE kullanici (
    kullanici_id  SERIAL PRIMARY KEY,
    takim_id      INT          NOT NULL REFERENCES takim,
    ad_soyad      VARCHAR(100) NOT NULL,
    eposta        VARCHAR(120) NOT NULL UNIQUE,
    rol           VARCHAR(12)  NOT NULL CHECK (rol IN ('GELISTIRICI','ANALIST','YONETICI')),
    kayit_tarihi  DATE         NOT NULL DEFAULT CURRENT_DATE
);

CREATE TABLE proje (
    proje_id          SERIAL PRIMARY KEY,
    takim_id          INT          NOT NULL REFERENCES takim,
    ad                VARCHAR(100) NOT NULL,
    aciklama          TEXT,
    durum             VARCHAR(6)   NOT NULL DEFAULT 'AKTIF' CHECK (durum IN ('AKTIF','ARSIV')),
    baslangic_tarihi  DATE         NOT NULL DEFAULT CURRENT_DATE,
    UNIQUE (takim_id, ad)
);

CREATE TABLE butce (
    butce_id     SERIAL PRIMARY KEY,
    proje_id     INT           NOT NULL REFERENCES proje ON DELETE CASCADE,
    donem        DATE          NOT NULL CHECK (EXTRACT(DAY FROM donem) = 1),   -- ayın ilk günü
    limit_tutar  NUMERIC(10,2) NOT NULL CHECK (limit_tutar > 0),             -- USD
    harcanan     NUMERIC(12,6) NOT NULL DEFAULT 0 CHECK (harcanan >= 0),      -- Trigger 3 günceller
    UNIQUE (proje_id, donem)
);

CREATE TABLE uyari (
    uyari_id          SERIAL PRIMARY KEY,
    butce_id          INT       NOT NULL REFERENCES butce ON DELETE CASCADE,
    esik              SMALLINT  NOT NULL CHECK (esik IN (80, 100)),
    mesaj             TEXT      NOT NULL,
    olusturma_zamani  TIMESTAMP NOT NULL DEFAULT now(),
    okundu_mu         BOOLEAN   NOT NULL DEFAULT FALSE,
    UNIQUE (butce_id, esik)                                               -- her eşik için tek uyarı
);

-- ---------------------------------------------------------------------
--  Sağlayıcı, sunucu ve modeller
--  KALITIM:  model  →  api_model / lokal_model   (ayrık, tam)
-- ---------------------------------------------------------------------
CREATE TABLE saglayici (
    saglayici_id  SERIAL PRIMARY KEY,
    ad            VARCHAR(60)  NOT NULL UNIQUE,
    ulke          VARCHAR(40),
    web_sitesi    VARCHAR(120),
    api_destegi   BOOLEAN NOT NULL DEFAULT TRUE
);

CREATE TABLE sunucu (
    sunucu_id                SERIAL PRIMARY KEY,
    ad                       VARCHAR(60)  NOT NULL UNIQUE,
    gpu_modeli               VARCHAR(60)  NOT NULL,
    vram_gb                  INT          NOT NULL CHECK (vram_gb > 0),
    saatlik_enerji_maliyeti  NUMERIC(8,4) NOT NULL CHECK (saatlik_enerji_maliyeti >= 0)  -- USD/saat
);

CREATE TABLE model (
    model_id          SERIAL PRIMARY KEY,
    saglayici_id      INT         NOT NULL REFERENCES saglayici,
    ad                VARCHAR(80) NOT NULL UNIQUE,
    tur               VARCHAR(5)  NOT NULL CHECK (tur IN ('API','LOKAL')),
    baglam_penceresi  INT         NOT NULL CHECK (baglam_penceresi > 0),
    aktif_mi          BOOLEAN     NOT NULL DEFAULT TRUE,
    UNIQUE (model_id, tur)                                                -- alt tiplerin bileşik FK'sı için
);

CREATE TABLE api_model (
    model_id         INT PRIMARY KEY,
    tur              VARCHAR(5)    NOT NULL DEFAULT 'API' CHECK (tur = 'API'),
    girdi_fiyati_1m  NUMERIC(10,4) NOT NULL CHECK (girdi_fiyati_1m >= 0),   -- 1M token başına USD
    cikti_fiyati_1m  NUMERIC(10,4) NOT NULL CHECK (cikti_fiyati_1m >= 0),
    rate_limit_rpm   INT CHECK (rate_limit_rpm > 0),
    FOREIGN KEY (model_id, tur) REFERENCES model (model_id, tur) ON DELETE CASCADE
);

CREATE TABLE lokal_model (
    model_id          INT PRIMARY KEY,
    tur               VARCHAR(5)   NOT NULL DEFAULT 'LOKAL' CHECK (tur = 'LOKAL'),
    sunucu_id         INT          NOT NULL REFERENCES sunucu,
    parametre_milyar  NUMERIC(6,1) NOT NULL CHECK (parametre_milyar > 0),
    quantization      VARCHAR(12)  NOT NULL,                                 -- ör. Q4_K_M, FP16
    FOREIGN KEY (model_id, tur) REFERENCES model (model_id, tur) ON DELETE CASCADE
);

CREATE TABLE fiyat_gecmisi (
    fiyat_id         SERIAL PRIMARY KEY,
    model_id         INT           NOT NULL REFERENCES api_model ON DELETE CASCADE,
    girdi_fiyati_1m  NUMERIC(10,4) NOT NULL,                                -- ESKİ fiyat
    cikti_fiyati_1m  NUMERIC(10,4) NOT NULL,
    degisim_zamani   TIMESTAMP     NOT NULL DEFAULT now()
);

-- ---------------------------------------------------------------------
--  API anahtarları — projeye bağlı; yalnızca son 4 hane saklanır
-- ---------------------------------------------------------------------
CREATE TABLE api_anahtari (
    anahtar_id        SERIAL PRIMARY KEY,
    proje_id          INT         NOT NULL REFERENCES proje ON DELETE CASCADE,
    saglayici_id      INT         NOT NULL REFERENCES saglayici,
    etiket            VARCHAR(60) NOT NULL,
    son_dort_hane     CHAR(4)     NOT NULL,
    olusturma_tarihi  DATE        NOT NULL DEFAULT CURRENT_DATE,
    aktif_mi          BOOLEAN     NOT NULL DEFAULT TRUE
);
-- Bir projenin bir sağlayıcı için aynı anda tek aktif anahtarı olabilir.
CREATE UNIQUE INDEX ux_tek_aktif_anahtar ON api_anahtari (proje_id, saglayici_id) WHERE aktif_mi;

-- ---------------------------------------------------------------------
--  Prompt şablonları ve versiyonları
-- ---------------------------------------------------------------------
CREATE TABLE prompt_sablonu (
    sablon_id     SERIAL PRIMARY KEY,
    proje_id      INT          NOT NULL REFERENCES proje ON DELETE CASCADE,
    olusturan_id  INT          NOT NULL REFERENCES kullanici,
    ad            VARCHAR(100) NOT NULL,
    aciklama      TEXT,
    UNIQUE (proje_id, ad)
);

CREATE TABLE sablon_versiyonu (
    versiyon_id       SERIAL PRIMARY KEY,
    sablon_id         INT          NOT NULL REFERENCES prompt_sablonu ON DELETE CASCADE,
    versiyon_no       INT          NOT NULL,                                -- Trigger 5 atar
    sistem_promptu    TEXT         NOT NULL,
    sicaklik          NUMERIC(3,2) NOT NULL DEFAULT 0.70 CHECK (sicaklik BETWEEN 0 AND 2),
    olusturma_zamani  TIMESTAMP    NOT NULL DEFAULT now(),
    UNIQUE (sablon_id, versiyon_no)
);

-- ---------------------------------------------------------------------
--  Çağrılar (denetim kaydı — silinmez, değiştirilmez)
-- ---------------------------------------------------------------------
CREATE TABLE cagri (
    cagri_id      BIGSERIAL PRIMARY KEY,
    versiyon_id   INT           NOT NULL REFERENCES sablon_versiyonu,   -- RESTRICT: kullanılmış şablon silinemez
    model_id      INT           NOT NULL REFERENCES model,
    kullanici_id  INT           NOT NULL REFERENCES kullanici,
    anahtar_id    INT           REFERENCES api_anahtari,               -- API modelinde Trigger 1 atar
    zaman         TIMESTAMP     NOT NULL DEFAULT now(),
    girdi_token   INT           NOT NULL CHECK (girdi_token >= 0),
    cikti_token   INT           NOT NULL CHECK (cikti_token >= 0),
    gecikme_ms    INT           NOT NULL CHECK (gecikme_ms > 0),
    maliyet       NUMERIC(12,6) NOT NULL DEFAULT 0,                       -- Trigger 1 hesaplar
    durum         VARCHAR(8)    NOT NULL DEFAULT 'BASARILI' CHECK (durum IN ('BASARILI','HATA')),
    istem         TEXT,
    yanit         TEXT
);
CREATE INDEX ix_cagri_zaman ON cagri (zaman);
CREATE INDEX ix_cagri_model ON cagri (model_id);

CREATE TABLE degerlendirme (
    degerlendirme_id  SERIAL PRIMARY KEY,
    cagri_id          BIGINT    NOT NULL REFERENCES cagri ON DELETE CASCADE,
    degerlendiren_id  INT       NOT NULL REFERENCES kullanici,
    puan              SMALLINT  NOT NULL CHECK (puan BETWEEN 1 AND 5),
    yorum             TEXT,
    tarih             TIMESTAMP NOT NULL DEFAULT now(),
    UNIQUE (cagri_id, degerlendiren_id)
);
