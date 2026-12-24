-- Khởi tạo 9 cơ sở dữ liệu tên tiếng Việt bằng psql.
-- Chỉ dùng cho môi trường mới; không phải script đổi tên dữ liệu đã tồn tại.
-- Chạy: psql -d postgres -f RapChieuPhim/cinema_booking_postgresql.sql
\set ON_ERROR_STOP on
SELECT 'CREATE DATABASE csdl_xac_thuc' WHERE NOT EXISTS (SELECT 1 FROM pg_database WHERE datname = 'csdl_xac_thuc') \gexec
\connect csdl_xac_thuc
\ir ../database/csdl_xac_thuc.sql
\connect postgres
SELECT 'CREATE DATABASE csdl_phim' WHERE NOT EXISTS (SELECT 1 FROM pg_database WHERE datname = 'csdl_phim') \gexec
\connect csdl_phim
\ir ../database/csdl_phim.sql
\connect postgres
SELECT 'CREATE DATABASE csdl_rap' WHERE NOT EXISTS (SELECT 1 FROM pg_database WHERE datname = 'csdl_rap') \gexec
\connect csdl_rap
\ir ../database/csdl_rap.sql
\connect postgres
SELECT 'CREATE DATABASE csdl_suat_chieu' WHERE NOT EXISTS (SELECT 1 FROM pg_database WHERE datname = 'csdl_suat_chieu') \gexec
\connect csdl_suat_chieu
\ir ../database/csdl_suat_chieu.sql
\connect postgres
SELECT 'CREATE DATABASE csdl_dat_ve' WHERE NOT EXISTS (SELECT 1 FROM pg_database WHERE datname = 'csdl_dat_ve') \gexec
\connect csdl_dat_ve
\ir ../database/csdl_dat_ve.sql
\connect postgres
SELECT 'CREATE DATABASE csdl_thanh_toan' WHERE NOT EXISTS (SELECT 1 FROM pg_database WHERE datname = 'csdl_thanh_toan') \gexec
\connect csdl_thanh_toan
\ir ../database/csdl_thanh_toan.sql
\connect postgres
SELECT 'CREATE DATABASE csdl_ve' WHERE NOT EXISTS (SELECT 1 FROM pg_database WHERE datname = 'csdl_ve') \gexec
\connect csdl_ve
\ir ../database/csdl_ve.sql
\connect postgres
SELECT 'CREATE DATABASE csdl_thong_bao' WHERE NOT EXISTS (SELECT 1 FROM pg_database WHERE datname = 'csdl_thong_bao') \gexec
\connect csdl_thong_bao
\ir ../database/csdl_thong_bao.sql
\connect postgres
SELECT 'CREATE DATABASE csdl_bao_cao' WHERE NOT EXISTS (SELECT 1 FROM pg_database WHERE datname = 'csdl_bao_cao') \gexec
\connect csdl_bao_cao
\ir ../database/csdl_bao_cao.sql
\connect postgres
