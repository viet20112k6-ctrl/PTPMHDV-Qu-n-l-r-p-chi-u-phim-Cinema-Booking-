-- Cơ sở dữ liệu: csdl_phim. Không chứa thông tin đăng nhập hoặc dữ liệu khách hàng thật.
CREATE TABLE IF NOT EXISTS the_loai(ma uuid PRIMARY KEY DEFAULT gen_random_uuid(), ten text NOT NULL UNIQUE);
CREATE UNIQUE INDEX IF NOT EXISTS ux_the_loai_ten_khong_phan_biet ON the_loai(lower(ten));
CREATE TABLE IF NOT EXISTS phim(ma uuid PRIMARY KEY DEFAULT gen_random_uuid(), ten_phim text NOT NULL, mo_ta text NOT NULL DEFAULT '',
 thoi_luong_phut integer NOT NULL CHECK(thoi_luong_phut BETWEEN 30 AND 400), phan_loai_do_tuoi text NOT NULL, ngay_cong_chieu date,
 duong_dan_poster text, trang_thai text NOT NULL DEFAULT 'ACTIVE' CHECK(trang_thai IN ('ACTIVE','HIDDEN','RETIRED')),
 phien_ban integer NOT NULL DEFAULT 0, cap_nhat_luc timestamptz NOT NULL DEFAULT now());
CREATE TABLE IF NOT EXISTS the_loai_phim(ma_phim uuid NOT NULL REFERENCES phim(ma), ma_the_loai uuid NOT NULL REFERENCES the_loai(ma), PRIMARY KEY(ma_phim,ma_the_loai));
CREATE TABLE IF NOT EXISTS su_kien_cho_gui (
 ma_su_kien uuid PRIMARY KEY, ma_doi_tuong uuid NOT NULL, loai_su_kien text NOT NULL,
 phien_ban integer NOT NULL CHECK(phien_ban>0), noi_dung jsonb NOT NULL,
 ma_tuong_quan uuid NOT NULL, xay_ra_luc timestamptz NOT NULL DEFAULT now(),
 gui_luc timestamptz, so_lan_thu integer NOT NULL DEFAULT 0 CHECK(so_lan_thu>=0), thu_lai_luc timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS ix_su_kien_cho_gui ON su_kien_cho_gui(thu_lai_luc) WHERE gui_luc IS NULL;
CREATE TABLE IF NOT EXISTS su_kien_da_xu_ly (
 ma_su_kien uuid PRIMARY KEY, xu_ly_luc timestamptz NOT NULL DEFAULT now()
);
