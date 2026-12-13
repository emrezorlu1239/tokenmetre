-- =====================================================================
--  00_reset.sql  —  Temiz başlangıç: şemadaki her şeyi siler.
--  Kurulum sırası: 00_reset → 01_schema → 02_functions → 03_triggers → 04_seed
-- =====================================================================
DROP SCHEMA IF EXISTS public CASCADE;
CREATE SCHEMA public;
