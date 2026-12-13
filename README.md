# Tokenmetre Kurumsal — AI Model Usage & Cost Tracking (Desktop)

BSM 211 Database Management Systems course project (Sakarya University, Fall 2026) — single-company desktop edition.
A Windows Forms app where a company's teams track AI model usage, API keys and monthly project budgets.
Most business rules live in **PostgreSQL** (functions, a stored procedure and triggers); the app is a thin layer over hand-written SQL (Database-First, no ORM, no Entity Framework).

**Stack:** PostgreSQL 16–18 · C# 12 / .NET 8 Windows Forms · Npgsql 8

📄 Full course report (Turkish): [`docs/Rapor.pdf`](docs/Rapor.pdf)
All visuals (budget meter, charts, the token-flow start screen) are custom GDI+ controls; no chart or UI libraries.

## What's inside

| Path | Content |
|---|---|
| `db/00_reset.sql` … `db/04_seed.sql` | Schema (16 tables, `model → api_model / lokal_model` inheritance), 8 functions/procedure, 7 triggers, sample data |
| `db/05_tests.sql` | Constraint and trigger tests (everything rolls back) |
| `db/seed_generator.py` | Regenerates `04_seed.sql` deterministically |
| `src/Tokenmetre/` | The Windows Forms application (`Tokenmetre.sln` at the root) |
| `docs/er_diagram.drawio` / `er_diagram_drawio.png` | Crow's Foot ER diagram (draw.io) |
| `docs/screenshots/` | Screenshots of every screen, including trigger and constraint behaviour |
| `baslat.cmd` | One-click start: creates the database if missing, builds and runs the app |
| `kurulum.cmd` | One-click reset: recreates the database with the sample data |
| `testleri_calistir.cmd` | Runs `db/05_tests.sql` and saves the output to `db/05_tests_cikti.txt` |
| `docs/RAPOR_TASLAGI.md` | Report text in Turkish (business rules, relational schema, function/trigger list) |

## Setup (Windows)

1. Install **PostgreSQL 16 or newer** and **Visual Studio 2022** (".NET desktop development" workload).
2. Create and load the database from PowerShell in the project folder:

   ```powershell
   .\kurulum.ps1
   ```

   It asks for the `postgres` password, creates `yz_maliyet_masaustu` and loads every SQL file.
   Run it again any time to reset the sample data (useful right before the defense).
3. Put the same password into `src/Tokenmetre/ayarlar.json`.
4. Open `Tokenmetre.sln` in Visual Studio and press **F5**. NuGet restores Npgsql automatically.

On the start screen pick who you are; calls you make are recorded under that user.

## The "Yeni çağrı" screen and LM Studio

Local models answer for real if LM Studio's server is running (`LmStudioUrl` in `ayarlar.json`) and the model name matches. Otherwise, and always for API models, the answer is simulated — the system keeps only the last four characters of an API key, so it never holds a usable secret. Either way the call is stored with `CALL cagri_kaydet(...)` and the triggers compute its cost.

Prices in the sample data are representative, not official.

## Screenshots

| | |
|---|---|
| ![Panel](docs/screenshots/02_panel.jpg) | ![Budget trigger](docs/screenshots/12_tetik_butce_red.jpg) |
| Dashboard: budget meter (`kalan_butce`), per-model report (`proje_maliyet_raporu`), team report and savings suggestions | `trg_cagri_02_butce` rejects a call once the monthly budget is used up |
| ![Model comparison](docs/screenshots/11_karsilastirma.jpg) | ![Archive trigger](docs/screenshots/15_tetik_arsiv_anahtar.jpg) |
| `model_karsilastir`: quality vs. cost of every model used with a template | Archiving a project: `trg_proje_arsiv` deactivates its API keys |

### Database tests in Valentina Studio

The steps of `db/05_tests.sql` were also run in the Valentina Studio 18 SQL editor; every test that changes data runs inside `BEGIN … ROLLBACK`.

| | |
|---|---|
| ![Schema](docs/screenshots/valentina_v_schema.jpg) | ![Budget warnings](docs/screenshots/valentina_v27_butce_uyari.jpg) |
| 16 tables, 15 functions (8 + 7 trigger functions), 20 relationships | `trg_cagri_03_harcama` writes the 80% and 100% budget warnings |
| ![Constraint errors](docs/screenshots/valentina_t7_11_hatalar.jpg) | ![Version and price triggers](docs/screenshots/valentina_t14_15_versiyon_fiyat.jpg) |
| Immutable calls, inheritance FK/CHECK, `model_ekle`, partial unique index | `trg_versiyon_no` and `trg_api_model_fiyat` |

## ER diagram

![ER diagram](docs/er_diagram_drawio.png)
