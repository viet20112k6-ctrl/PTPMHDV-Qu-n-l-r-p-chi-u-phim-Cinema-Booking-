-- Cơ sở dữ liệu: csdl_xac_thuc. Không chứa thông tin đăng nhập hoặc dữ liệu khách hàng thật.
CREATE TABLE IF NOT EXISTS nguoi_dung(
 ma uuid PRIMARY KEY DEFAULT gen_random_uuid(), email text NOT NULL UNIQUE CHECK(email=lower(email)),
 ho_ten text NOT NULL, mat_khau_bam text NOT NULL,
 vai_tro text NOT NULL CHECK(vai_tro IN ('ADMIN','STAFF','CUSTOMER')),
 ma_rap uuid, trang_thai text NOT NULL DEFAULT 'ACTIVE' CHECK(trang_thai IN ('ACTIVE','LOCKED','INACTIVE')),
 tao_luc timestamptz NOT NULL DEFAULT now(), CHECK(vai_tro<>'STAFF' OR ma_rap IS NOT NULL)
);
CREATE TABLE IF NOT EXISTS ma_lam_moi(
 ma uuid PRIMARY KEY DEFAULT gen_random_uuid(), ma_nguoi_dung uuid NOT NULL REFERENCES nguoi_dung(ma),
 ma_bam_token text NOT NULL UNIQUE, het_han_luc timestamptz NOT NULL, thu_hoi_luc timestamptz,
 tao_luc timestamptz NOT NULL DEFAULT now()
);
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
