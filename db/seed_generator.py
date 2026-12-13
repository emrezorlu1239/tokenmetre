"""
Generates db/04_seed.sql for the single-company desktop version (fixed random seed).

Run:  python db/seed_generator.py
The output is plain SQL INSERT statements, so the report can include it as-is.
Costs are NOT written into `cagri`; the triggers compute them. This script only
mirrors the cost formula to size the budgets so that inserts never get rejected.
"""
import random
from datetime import datetime, timedelta
from decimal import Decimal, ROUND_HALF_UP
from pathlib import Path

random.seed(2026)
OUT = Path(__file__).with_name("04_seed.sql")
lines: list[str] = []
w = lines.append


def q(s):
    if s is None:
        return "NULL"
    return "'" + str(s).replace("'", "''") + "'"


def d6(x) -> Decimal:
    return Decimal(x).quantize(Decimal("0.000001"), rounding=ROUND_HALF_UP)


w("-- =====================================================================")
w("--  04_seed.sql  —  Örnek veriler (seed_generator.py ile üretildi)")
w("--  Fiyatlar temsilidir. Çağrıların maliyetini ve bütçe harcamalarını")
w("--  TETİKLEYİCİLER hesaplar; bu dosyada maliyet yazılmaz.")
w("-- =====================================================================\n")

# ---------------------------------------------------------------- providers
providers = [
    ("OpenAI", "ABD", "https://openai.com", True),
    ("Anthropic", "ABD", "https://anthropic.com", True),
    ("Google", "ABD", "https://ai.google.dev", True),
    ("Mistral AI", "Fransa", "https://mistral.ai", True),
    ("Meta", "ABD", "https://llama.meta.com", False),
    ("Alibaba Cloud", "Çin", "https://qwenlm.github.io", True),
]
PID = {p[0]: i + 1 for i, p in enumerate(providers)}
w("-- Sağlayıcılar")
for p in providers:
    w(f"INSERT INTO saglayici (ad, ulke, web_sitesi, api_destegi) VALUES ({q(p[0])}, {q(p[1])}, {q(p[2])}, {str(p[3]).upper()});")

# ---------------------------------------------------------------- teams and users
w("\n-- Takımlar")
teams = [("Ürün", "Müşteriye dönük yapay zekâ özellikleri"), ("Veri", "Analitik ve içerik üretimi"),
         ("Platform", "Altyapı, kod inceleme ve iç araçlar")]
for ad, ac in teams:
    w(f"INSERT INTO takim (ad, aciklama, olusturma_tarihi) VALUES ({q(ad)}, {q(ac)}, '2026-08-10');")
TEAM = {t[0]: i + 1 for i, t in enumerate(teams)}

w("\n-- Kullanıcılar")
users = [
    ("Ürün", "Deniz Arslan", "deniz.arslan@lumen.test", "YONETICI"),
    ("Ürün", "Ece Korkmaz", "ece.korkmaz@lumen.test", "GELISTIRICI"),
    ("Ürün", "Can Öztürk", "can.ozturk@lumen.test", "GELISTIRICI"),
    ("Veri", "Burak Şahin", "burak.sahin@lumen.test", "YONETICI"),
    ("Veri", "Selin Kaya", "selin.kaya@lumen.test", "ANALIST"),
    ("Veri", "Mert Yılmaz", "mert.yilmaz@lumen.test", "ANALIST"),
    ("Platform", "Okan Tekin", "okan.tekin@lumen.test", "YONETICI"),
    ("Platform", "Ayşe Demir", "ayse.demir@lumen.test", "GELISTIRICI"),
    ("Platform", "Kerem Aydın", "kerem.aydin@lumen.test", "GELISTIRICI"),
]
MEMBERS = {}
for i, (t, ad, ep, rol) in enumerate(users):
    w(f"INSERT INTO kullanici (takim_id, ad_soyad, eposta, rol, kayit_tarihi) VALUES ({TEAM[t]}, {q(ad)}, {q(ep)}, {q(rol)}, '2026-08-12');")
    MEMBERS.setdefault(TEAM[t], []).append(i + 1)

# ---------------------------------------------------------------- servers
w("\n-- Sunucular (lokal modellerin çalıştığı makineler)")
servers = [
    (0, "gpu-01", "NVIDIA RTX 4090", 24, "0.1200"),
    (0, "gpu-02", "NVIDIA RTX 4060", 8, "0.0500"),
    (0, "a100-01", "NVIDIA A100", 80, "1.1000"),
]
SID = {s[1]: i + 1 for i, s in enumerate(servers)}
for s in servers:
    w(f"INSERT INTO sunucu (ad, gpu_modeli, vram_gb, saatlik_enerji_maliyeti) VALUES ({q(s[1])}, {q(s[2])}, {s[3]}, {s[4]});")

# ---------------------------------------------------------------- models (via model_ekle)
w("\n-- Modeller: model_ekle() model + alt tip (api_model / lokal_model) ekler")
api_models = [
    # name, provider, ctx, in, out, rpm
    ("gpt-4o-mini", "OpenAI", 128000, "0.15", "0.60", 500),
    ("gpt-4.1", "OpenAI", 1000000, "2.00", "8.00", 500),
    ("claude-sonnet-4", "Anthropic", 200000, "3.00", "15.00", 400),
    ("claude-haiku-3.5", "Anthropic", 200000, "0.80", "4.00", 400),
    ("gemini-2.5-flash", "Google", 1000000, "0.30", "2.50", 1000),
    ("gemini-2.5-pro", "Google", 1000000, "1.25", "10.00", 300),
    ("mistral-large", "Mistral AI", 128000, "2.00", "6.00", 300),
    ("qwen-plus", "Alibaba Cloud", 131072, "0.40", "1.20", 600),
]
local_models = [
    # name, provider, ctx, server, params, quant
    ("llama-3.1-8b-instruct", "Meta", 131072, "gpu-01", "8.0", "Q4_K_M"),
    ("qwen2.5-14b-instruct", "Alibaba Cloud", 32768, "gpu-01", "14.8", "Q4_K_M"),
    ("mistral-7b-instruct", "Mistral AI", 32768, "gpu-02", "7.2", "Q4_K_M"),
    ("llama-3.1-70b-instruct", "Meta", 131072, "a100-01", "70.6", "FP8"),
]
MODEL = {}  # name -> dict
mid = 0
for name, prov, ctx, gin, gout, rpm in api_models:
    mid += 1
    MODEL[name] = dict(id=mid, tur="API", prov=prov, gin=Decimal(gin), gout=Decimal(gout))
    w(f"SELECT model_ekle({PID[prov]}, {q(name)}, 'API', {ctx}, {gin}, {gout}, {rpm});")
SERVER_COST = {s[1]: Decimal(s[4]) for s in servers}
SERVER_OWNER = {s[1]: s[0] for s in servers}
for name, prov, ctx, srv, params, quant in local_models:
    mid += 1
    MODEL[name] = dict(id=mid, tur="LOKAL", prov=prov, srv=srv)
    w(
        f"SELECT model_ekle({PID[prov]}, {q(name)}, 'LOKAL', {ctx}, NULL, NULL, NULL, "
        f"{SID[srv]}, {params}, {q(quant)});"
    )

# ---------------------------------------------------------------- projects, templates, versions
projects = [
    # (takim, ad, aciklama, durum)
    (1, "Müşteri Destek Asistanı", "Canlı destek sohbetlerine yanıt önerisi üretir.", "AKTIF"),
    (1, "Ürün Açıklaması Üretici", "Katalog için SEO uyumlu ürün açıklamaları yazar.", "AKTIF"),
    (1, "Eski Chatbot", "Yeni asistana geçildiği için arşivlendi.", "AKTIF"),
    (2, "Rapor Özetleyici", "İç raporları ve makaleleri özetler, kod açıklar.", "AKTIF"),
    (3, "Kod İnceleme Botu", "Pull request'leri inceleyip yorum yazar.", "AKTIF"),
    (2, "Blog Yazı Atölyesi", "Şirket blogu için taslak ve başlık önerileri.", "AKTIF"),
]
w("\n-- Projeler")
for h, ad, ac, du in projects:
    w(f"INSERT INTO proje (takim_id, ad, aciklama, durum, baslangic_tarihi) VALUES ({h}, {q(ad)}, {q(ac)}, {q(du)}, '2026-08-25');")
PROJ = {p[1]: i + 1 for i, p in enumerate(projects)}
PROJ_ACC = {i + 1: p[0] for i, p in enumerate(projects)}   # proje → takım

w("\n-- API anahtarları (projeye bağlı; yalnızca son 4 hane saklanır)")
keys = [
    ("Müşteri Destek Asistanı", "Anthropic", "Destek - üretim", "9b04", True),
    ("Müşteri Destek Asistanı", "Google", "Destek - Gemini", "e5d8", True),
    ("Müşteri Destek Asistanı", "OpenAI", "Destek - OpenAI", "7f3a", True),
    ("Müşteri Destek Asistanı", "OpenAI", "Eski test anahtarı", "c21e", False),
    ("Ürün Açıklaması Üretici", "OpenAI", "Katalog - OpenAI", "41ac", True),
    ("Ürün Açıklaması Üretici", "Google", "Katalog - Gemini", "08ff", True),
    ("Eski Chatbot", "OpenAI", "Chatbot", "aa19", True),
    ("Rapor Özetleyici", "Google", "Rapor - Gemini", "5c7e", True),
    ("Rapor Özetleyici", "OpenAI", "Rapor - OpenAI", "d0b2", True),
    ("Kod İnceleme Botu", "OpenAI", "CI pipeline", "3e61", True),
    ("Kod İnceleme Botu", "Mistral AI", "Kod inceleme", "f7c9", True),
    ("Kod İnceleme Botu", "Alibaba Cloud", "Deneme", "b5d1", True),
    ("Blog Yazı Atölyesi", "Anthropic", "Blog", "6a2f", True),
    ("Blog Yazı Atölyesi", "OpenAI", "Blog yedek", "90ce", True),
]
for pr, prov, et, son, aktif in keys:
    w(f"INSERT INTO api_anahtari (proje_id, saglayici_id, etiket, son_dort_hane, olusturma_tarihi, aktif_mi) "
      f"VALUES ({PROJ[pr]}, {PID[prov]}, {q(et)}, {q(son)}, '2026-08-26', {str(aktif).upper()});")

# templates: project, name, desc, versions [(prompt, temp)], models pool [(name, weight, quality)], tokens (in range, out range)
templates = [
    ("Müşteri Destek Asistanı", "Sık Sorulan Sorular", "Müşteri sorularına kısa ve nazik yanıt.",
     [("Sen bir e-ticaret destek asistanısın. Kısa ve nazik yanıt ver.", 0.4),
      ("Sen bir e-ticaret destek asistanısın. Yanıtı en fazla 3 cümle tut, iade politikasını hatırlat.", 0.3)],
     [("claude-sonnet-4", 6, 4.4), ("gemini-2.5-flash", 3, 4.3), ("llama-3.1-8b-instruct", 2, 3.4)],
     (300, 900), (120, 380)),
    ("Müşteri Destek Asistanı", "Şikâyet Sınıflandırma", "Şikâyeti kategoriye ve aciliyete ayırır.",
     [("Gelen metni KARGO, ÜRÜN, ÖDEME, DİĞER olarak sınıflandır ve aciliyeti 1-3 arası ver.", 0.0)],
     [("gpt-4o-mini", 5, 4.2), ("qwen2.5-14b-instruct", 3, 3.9), ("claude-haiku-3.5", 2, 4.3)],
     (200, 600), (10, 40)),
    ("Müşteri Destek Asistanı", "Kampanya E-postası (taslak)", "Henüz kullanılmadı.",
     [("Kampanya duyurusu için samimi bir e-posta yaz.", 0.8)], [], (0, 0), (0, 0)),
    ("Ürün Açıklaması Üretici", "SEO Ürün Açıklaması", "Ürün özelliklerinden 150 kelimelik açıklama.",
     [("Verilen ürün özelliklerinden 150 kelimelik, SEO uyumlu bir açıklama yaz.", 0.7),
      ("Verilen özelliklerden 150 kelimelik açıklama yaz; 3 anahtar kelimeyi doğal biçimde kullan.", 0.7),
      ("Ürün açıklaması yaz. Başlık, 2 paragraf ve madde işaretli 4 özellik içersin.", 0.6)],
     [("gpt-4.1", 4, 4.5), ("gemini-2.5-pro", 3, 4.4), ("gemini-2.5-flash", 3, 4.0)],
     (400, 1200), (350, 900)),
    ("Ürün Açıklaması Üretici", "Başlık Kısaltma", "Uzun ürün başlıklarını 60 karaktere indirir.",
     [("Ürün başlığını anlamı bozmadan en fazla 60 karaktere indir.", 0.2)],
     [("gpt-4o-mini", 5, 4.1), ("llama-3.1-8b-instruct", 3, 3.7)],
     (60, 200), (15, 40)),
    ("Eski Chatbot", "Karşılama Mesajı", "Arşivlenmiş projenin şablonu.",
     [("Kullanıcıyı karşıla ve nasıl yardımcı olabileceğini sor.", 0.9)],
     [("gpt-4o-mini", 1, 3.8)],
     (50, 120), (40, 90)),
    ("Rapor Özetleyici", "Makale Özeti", "Akademik makaleyi Türkçe özetler.",
     [("Aşağıdaki makale özetini Türkçe ve 5 madde halinde özetle.", 0.3),
      ("Makaleyi Türkçe özetle: amaç, yöntem, bulgular, sınırlılıklar başlıklarıyla.", 0.3)],
     [("gemini-2.5-flash", 5, 4.3), ("mistral-7b-instruct", 3, 3.5), ("gpt-4o-mini", 2, 4.0)],
     (1500, 4000), (250, 600)),
    ("Rapor Özetleyici", "Kod Açıklama", "Python kodunu satır satır açıklar.",
     [("Verilen Python kodunu bir öğrenciye anlatır gibi açıkla.", 0.4)],
     [("gpt-4o-mini", 4, 4.2), ("mistral-7b-instruct", 3, 3.3)],
     (300, 1500), (300, 800)),
    ("Kod İnceleme Botu", "PR İncelemesi", "Diff'i inceleyip hata ve stil yorumları yazar.",
     [("Sen kıdemli bir yazılımcısın. Diff'teki hataları ve riskleri madde madde yaz.", 0.2),
      ("Diff'i incele. Önce kritik hatalar, sonra öneriler; her maddeye satır numarası ekle.", 0.2)],
     [("gpt-4.1", 4, 4.6), ("mistral-large", 3, 4.2), ("llama-3.1-70b-instruct", 3, 4.0), ("qwen-plus", 2, 3.9)],
     (2000, 8000), (300, 1200)),
    ("Blog Yazı Atölyesi", "Blog Taslağı", "Konu ve anahtar kelimelerden taslak.",
     [("Verilen konuda 800 kelimelik, samimi tonda bir blog taslağı yaz.", 0.9),
      ("800 kelimelik blog taslağı yaz; giriş, 3 alt başlık ve sonuç olsun.", 0.8)],
     [("claude-sonnet-4", 5, 4.6), ("gpt-4o-mini", 3, 3.9), ("claude-haiku-3.5", 3, 4.4)],
     (200, 500), (900, 1600)),
    ("Blog Yazı Atölyesi", "Başlık Önerisi", "Yazı için 5 başlık önerir.",
     [("Bu blog yazısı için 5 dikkat çekici başlık öner.", 1.0)],
     [("gpt-4o-mini", 5, 4.0), ("claude-haiku-3.5", 2, 4.2)],
     (400, 1200), (60, 120)),
]

w("\n-- Prompt şablonları")
TPL_ID = {}
for i, t in enumerate(templates):
    proj, name, desc = t[0], t[1], t[2]
    acc = PROJ_ACC[PROJ[proj]]
    creator = MEMBERS[acc][1]
    w(f"INSERT INTO prompt_sablonu (proje_id, olusturan_id, ad, aciklama) VALUES ({PROJ[proj]}, {creator}, {q(name)}, {q(desc)});")
    TPL_ID[name] = i + 1

w("\n-- Şablon versiyonları (versiyon_no'yu trg_versiyon_no atar)")
VERS = {}  # template name -> list of (versiyon_id, created datetime)
vid = 0
for t in templates:
    name, versions = t[1], t[3]
    VERS[name] = []
    n = len(versions)
    for k, (prompt, temp) in enumerate(versions):
        vid += 1
        created = datetime(2026, 8, 28) + timedelta(days=int(k * 80 / max(n, 1)))
        VERS[name].append((vid, created))
        w(
            f"INSERT INTO sablon_versiyonu (sablon_id, sistem_promptu, sicaklik, olusturma_zamani) "
            f"VALUES ({TPL_ID[name]}, {q(prompt)}, {temp}, '{created:%Y-%m-%d %H:%M:%S}');"
        )

# ---------------------------------------------------------------- calls (generated, chronological)
START, END = datetime(2026, 9, 1, 8), datetime(2026, 11, 26, 20)
CALLS_PER_TEMPLATE = {
    "Sık Sorulan Sorular": 46, "Şikâyet Sınıflandırma": 30, "SEO Ürün Açıklaması": 34,
    "Başlık Kısaltma": 16, "Karşılama Mesajı": 6, "Makale Özeti": 24, "Kod Açıklama": 14,
    "PR İncelemesi": 30, "Blog Taslağı": 22, "Başlık Önerisi": 14,
}
ARCHIVE_END = datetime(2026, 9, 30, 20)

PROMPTS = {
    "Sık Sorulan Sorular": ["Siparişim ne zaman kargoya verilir?", "İade süresi kaç gün?", "Kapıda ödeme var mı?",
                            "Faturamı nasıl indiririm?", "Ürün stokta görünmüyor, ne zaman gelir?"],
    "Şikâyet Sınıflandırma": ["Kargom 6 gündür gelmedi.", "Ürün kırık geldi.", "Kartımdan iki kez çekim yapıldı.",
                              "Kupon kodu çalışmıyor."],
    "SEO Ürün Açıklaması": ["Paslanmaz çelik termos, 750 ml, 24 saat sıcak tutar.", "Kablosuz kulaklık, ANC, 30 saat pil.",
                            "Bambu kesme tahtası seti, 3 parça."],
    "Başlık Kısaltma": ["Erkek Slim Fit Pamuklu Uzun Kollu Oxford Gömlek Açık Mavi Yeni Sezon"],
    "Karşılama Mesajı": ["Merhaba"],
    "Makale Özeti": ["Attention Is All You Need özeti", "LoRA: Low-Rank Adaptation özeti", "Türkçe NLP için BPE karşılaştırması"],
    "Kod Açıklama": ["def fib(n): ...", "class LinkedList: ...", "pandas groupby örneği"],
    "PR İncelemesi": ["feat: ödeme servisine retry eklendi", "fix: null pointer in user mapper", "refactor: auth middleware"],
    "Blog Taslağı": ["Evde kahve demleme rehberi", "Sakarya'da bisiklet rotaları", "Freelance çalışırken zaman yönetimi"],
    "Başlık Önerisi": ["Minimalist çalışma masası yazısı", "Yapay zekâ ile içerik üretimi yazısı"],
}

calls = []
for t in templates:
    name, pool, tin, tout = t[1], t[4], t[5], t[6]
    if not pool:
        continue
    proj_id = PROJ[t[0]]
    acc = PROJ_ACC[proj_id]
    end = ARCHIVE_END if t[0] == "Eski Chatbot" else END
    names, weights = [p[0] for p in pool], [p[1] for p in pool]
    quality = {p[0]: p[2] for p in pool}
    for _ in range(CALLS_PER_TEMPLATE[name]):
        span = (end - START).total_seconds()
        when = START + timedelta(seconds=random.random() * span)
        when = when.replace(microsecond=0)
        valid_versions = [v for v in VERS[name] if v[1] <= when] or [VERS[name][0]]
        version_id = valid_versions[-1][0]
        model = random.choices(names, weights)[0]
        m = MODEL[model]
        # konuşma geçmişi + bağlam dokümanları nedeniyle girdi token'ları büyük
        gin = random.randint(*tin) * 12
        gout = int(random.randint(*tout) * 2.5)
        if m["tur"] == "API":
            lat = random.randint(450, 3800) + gout * 2
        else:
            lat = random.randint(1500, 4000) + gout * 9
        durum = "HATA" if random.random() < 0.04 else "BASARILI"
        member = random.choice(MEMBERS[acc])
        prompt = random.choice(PROMPTS[name])
        if durum == "HATA":
            gout, answer = 0, None
        else:
            answer = f"[{model}] yanıtı: {prompt[:40]}… için üretilen içerik."
        if m["tur"] == "API":
            cost = d6((gin * m["gin"] + gout * m["gout"]) / Decimal(1_000_000))
        else:
            cost = d6(Decimal(lat) / Decimal(3_600_000) * SERVER_COST[m["srv"]])
        if durum == "HATA":
            cost = Decimal(0)
        rating = None
        if durum == "BASARILI" and random.random() < 0.45:
            rating = max(1, min(5, round(random.gauss(quality[model], 0.55))))
        calls.append(dict(when=when, version=version_id, model=model, member=member, gin=gin, gout=gout,
                          lat=lat, durum=durum, prompt=prompt, answer=answer, cost=cost, proj=proj_id,
                          acc=acc, rating=rating))

calls.sort(key=lambda c: c["when"])

# ---------------------------------------------------------------- budgets sized from the generated spend
spend = {}
for c in calls:
    key = (c["proj"], c["when"].strftime("%Y-%m-01"))
    spend[key] = spend.get(key, Decimal(0)) + c["cost"]

months = ["2026-09-01", "2026-10-01", "2026-11-01", "2026-12-01", "2027-01-01"]
DEMO_PROJECT = PROJ["Ürün Açıklaması Üretici"]
w("\n-- Aylık bütçeler (Eylül 2026 – Ocak 2027). 'harcanan' alanını tetikleyiciler doldurur.")
w("-- Ürün Açıklaması Üretici'nin Kasım ve Aralık bütçeleri demo için dar tutuldu.")
for pid in range(1, len(projects) + 1):
    for mo in months:
        s = spend.get((pid, mo), Decimal(0))
        if pid == DEMO_PROJECT and mo == "2026-11-01":
            # demo: %80 uyarısı hazır, birkaç Playground çağrısıyla %100'e ulaşır
            limit = (s / Decimal("0.93")).quantize(Decimal("0.01"), rounding="ROUND_UP")
        elif pid == DEMO_PROJECT and mo == "2026-12-01":
            limit = Decimal("0.60")
        elif s > 0:
            raw = s * Decimal(random.uniform(1.25, 2.2))
            limit = max(Decimal("0.10"), (raw * 10).quantize(Decimal("1"), rounding="ROUND_UP") / 10)
        else:
            limit = Decimal(random.choice(["0.50", "1.00", "2.00"]))
        w(f"INSERT INTO butce (proje_id, donem, limit_tutar) VALUES ({pid}, '{mo}', {limit});")

w(f"\n-- Çağrılar ({len(calls)} adet, kronolojik). maliyet, anahtar_id ve bütçe güncellemesi tetikleyicilerden gelir.")
for c in calls:
    w(
        "INSERT INTO cagri (versiyon_id, model_id, kullanici_id, zaman, girdi_token, cikti_token, gecikme_ms, durum, istem, yanit) "
        f"VALUES ({c['version']}, {MODEL[c['model']]['id']}, {c['member']}, '{c['when']:%Y-%m-%d %H:%M:%S}', "
        f"{c['gin']}, {c['gout']}, {c['lat']}, {q(c['durum'])}, {q(c['prompt'])}, {q(c['answer'])});"
    )

w("\n-- Değerlendirmeler (1–5 puan)")
YORUMLAR = {5: "Çok iyi, olduğu gibi kullanılabilir.", 4: "İyi, küçük düzeltme gerekti.", 3: "İdare eder.",
            2: "Eksik ve yer yer hatalı.", 1: "Kullanılamaz."}
n_rated = 0
for idx, c in enumerate(calls, start=1):
    if c["rating"] is None:
        continue
    rater = random.choice(MEMBERS[c["acc"]])
    t = c["when"] + timedelta(minutes=random.randint(2, 180))
    w(
        f"INSERT INTO degerlendirme (cagri_id, degerlendiren_id, puan, yorum, tarih) "
        f"VALUES ({idx}, {rater}, {c['rating']}, {q(YORUMLAR[c['rating']])}, '{t:%Y-%m-%d %H:%M:%S}');"
    )
    n_rated += 1

w("\n-- Fiyat değişiklikleri: trg_api_model_fiyat eski fiyatları fiyat_gecmisi'ne yazar")
w("-- (Eski çağrıların maliyeti değişmez: çağrı anındaki tutar cagri.maliyet'te saklıdır.)")
w(f"UPDATE api_model SET girdi_fiyati_1m = 1.80, cikti_fiyati_1m = 7.20 WHERE model_id = {MODEL['gpt-4.1']['id']};")
w(f"UPDATE api_model SET cikti_fiyati_1m = 2.00 WHERE model_id = {MODEL['gemini-2.5-flash']['id']};")
w("UPDATE fiyat_gecmisi SET degisim_zamani = '2026-11-26 21:00:00';")

w("\n-- Eski Chatbot arşivlenir: trg_proje_arsiv anahtarlarını pasife alır")
w("UPDATE proje SET durum = 'ARSIV' WHERE ad = 'Eski Chatbot';")
w("\n-- Eylül uyarıları okunmuş sayılsın")
w("UPDATE uyari SET okundu_mu = TRUE WHERE olusturma_zamani < '2026-10-01';")



def group_inserts(src: list[str]) -> list[str]:
    """Merge consecutive single-row INSERTs into one multi-row INSERT (one row per line)."""
    out, head, rows = [], None, []

    def flush():
        nonlocal head, rows
        if head:
            out.append(head + " VALUES")
            out.extend("  " + r + ("," if i < len(rows) - 1 else ";") for i, r in enumerate(rows))
        head, rows = None, []

    for ln in "\n".join(src).split("\n"):
        if ln.startswith("INSERT INTO ") and " VALUES (" in ln and ln.endswith(");"):
            h, v = ln.split(" VALUES ", 1)
            if h != head:
                flush()
                head = h
            rows.append(v[:-1])
        else:
            flush()
            out.append(ln)
    flush()
    return out


OUT.write_text("\n".join(group_inserts(lines)) + "\n", encoding="utf-8")
print(f"wrote {OUT} — {len(calls)} calls, {n_rated} ratings")
