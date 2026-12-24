-- Cơ sở dữ liệu: csdl_bao_cao. Không chứa thông tin đăng nhập hoặc dữ liệu khách hàng thật.
CREATE TABLE IF NOT EXISTS doanh_thu_phim_theo_ngay(ma_phim uuid NOT NULL,ngay date NOT NULL,ten_phim text NOT NULL,
 doanh_thu_gop numeric(12,0) NOT NULL DEFAULT 0,tien_da_hoan numeric(12,0) NOT NULL DEFAULT 0,so_ve_da_ban integer NOT NULL DEFAULT 0,
 PRIMARY KEY(ma_phim,ngay));
CREATE TABLE IF NOT EXISTS thong_ke_suat_chieu(ma_suat_chieu uuid PRIMARY KEY,ma_phim uuid NOT NULL,bat_dau_luc timestamptz NOT NULL,
 doanh_thu_gop numeric(12,0) NOT NULL DEFAULT 0,tien_da_hoan numeric(12,0) NOT NULL DEFAULT 0,so_ve_da_ban integer NOT NULL DEFAULT 0,
 tong_so_ghe integer NOT NULL DEFAULT 0 CHECK(tong_so_ghe>=0));
ALTER TABLE doanh_thu_phim_theo_ngay ADD COLUMN IF NOT EXISTS dieu_chinh_doi_ve numeric(12,0) NOT NULL DEFAULT 0;
ALTER TABLE thong_ke_suat_chieu ADD COLUMN IF NOT EXISTS dieu_chinh_doi_ve numeric(12,0) NOT NULL DEFAULT 0;
CREATE TABLE IF NOT EXISTS du_lieu_don_bao_cao(ma_don_dat_ve uuid PRIMARY KEY,ma_suat_chieu uuid NOT NULL,ma_phim uuid NOT NULL,ten_phim text NOT NULL,bat_dau_luc timestamptz NOT NULL,tong_tien numeric(12,0) NOT NULL,so_ve integer NOT NULL,tong_so_ghe integer NOT NULL);
CREATE TABLE IF NOT EXISTS but_toan_doanh_thu(ma_su_kien uuid PRIMARY KEY,khoa_nghiep_vu text NOT NULL UNIQUE,ma_don_dat_ve uuid NOT NULL,ma_suat_chieu uuid NOT NULL,ma_phim uuid NOT NULL,ten_phim text NOT NULL,xay_ra_luc timestamptz NOT NULL,ngay date NOT NULL,bat_dau_luc timestamptz NOT NULL,doanh_thu_gop numeric(12,0) NOT NULL,tien_da_hoan numeric(12,0) NOT NULL,dieu_chinh_doi_ve numeric(12,0) NOT NULL,so_ve_da_ban integer NOT NULL,tong_so_ghe integer NOT NULL);
CREATE INDEX IF NOT EXISTS ix_but_toan_doanh_thu_thoi_gian ON but_toan_doanh_thu(xay_ra_luc);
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
