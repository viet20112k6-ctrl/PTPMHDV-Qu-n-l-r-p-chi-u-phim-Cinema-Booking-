-- Cơ sở dữ liệu: csdl_thong_bao. Không chứa thông tin đăng nhập hoặc dữ liệu khách hàng thật.
CREATE TABLE IF NOT EXISTS cong_viec_thong_bao(ma uuid PRIMARY KEY DEFAULT gen_random_uuid(),ma_su_kien uuid NOT NULL UNIQUE,
 ma_don_dat_ve uuid NOT NULL,nguoi_nhan text NOT NULL,mau_thong_bao text NOT NULL,noi_dung jsonb NOT NULL,
 trang_thai text NOT NULL DEFAULT 'PENDING' CHECK(trang_thai IN ('PENDING','SENT','FAILED')),
 tao_luc timestamptz NOT NULL DEFAULT now(),gui_thanh_cong_luc timestamptz,so_lan_thu integer NOT NULL DEFAULT 0,thu_lai_luc timestamptz NOT NULL DEFAULT now());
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
