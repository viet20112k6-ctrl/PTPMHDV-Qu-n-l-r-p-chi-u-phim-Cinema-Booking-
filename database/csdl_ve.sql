-- Cơ sở dữ liệu: csdl_ve. Không chứa thông tin đăng nhập hoặc dữ liệu khách hàng thật.
CREATE TABLE IF NOT EXISTS ve(ma uuid PRIMARY KEY DEFAULT gen_random_uuid(),ma_don_dat_ve uuid NOT NULL,
 ma_chi_tiet_dat_ve uuid NOT NULL UNIQUE,ma_suat_chieu uuid NOT NULL,ma_rap uuid NOT NULL,ma_ghe uuid NOT NULL,ky_hieu_ghe text NOT NULL,
 ma_chu_ve uuid NOT NULL, bat_dau_luc timestamptz NOT NULL,ket_thuc_luc timestamptz NOT NULL,
 chu_ky_qr text NOT NULL,trang_thai text NOT NULL CHECK(trang_thai IN ('ISSUED','CHECKED_IN','CANCELLED','REFUND_PENDING','EXCHANGE_PENDING')),
 phat_hanh_luc timestamptz NOT NULL DEFAULT now(),soat_ve_luc timestamptz,ten_phim text NOT NULL DEFAULT '',ten_rap text NOT NULL DEFAULT '',ten_phong text NOT NULL DEFAULT '',CHECK(ket_thuc_luc>bat_dau_luc));
ALTER TABLE ve ADD COLUMN IF NOT EXISTS ten_phim text NOT NULL DEFAULT '';
ALTER TABLE ve ADD COLUMN IF NOT EXISTS ten_rap text NOT NULL DEFAULT '';
ALTER TABLE ve ADD COLUMN IF NOT EXISTS ten_phong text NOT NULL DEFAULT '';
ALTER TABLE ve ADD COLUMN IF NOT EXISTS ma_yeu_cau_hoan_ve uuid;
ALTER TABLE ve ADD COLUMN IF NOT EXISTS ma_yeu_cau_doi_ve uuid;
ALTER TABLE ve DROP CONSTRAINT IF EXISTS ve_trang_thai_check;
ALTER TABLE ve ADD CONSTRAINT ve_trang_thai_check CHECK(trang_thai IN ('ISSUED','CHECKED_IN','CANCELLED','REFUND_PENDING','EXCHANGE_PENDING'));
CREATE TABLE IF NOT EXISTS nhat_ky_soat_ve(ma_ve uuid PRIMARY KEY REFERENCES ve(ma),ma_nhan_vien uuid NOT NULL,soat_ve_luc timestamptz NOT NULL DEFAULT now());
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
