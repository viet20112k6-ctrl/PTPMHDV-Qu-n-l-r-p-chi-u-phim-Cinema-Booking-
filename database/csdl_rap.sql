-- Cơ sở dữ liệu: csdl_rap. Không chứa thông tin đăng nhập hoặc dữ liệu khách hàng thật.
CREATE TABLE IF NOT EXISTS rap_chieu(ma uuid PRIMARY KEY DEFAULT gen_random_uuid(), ten text NOT NULL, dia_chi text NOT NULL);
CREATE TABLE IF NOT EXISTS mau_so_do_ghe(ma uuid PRIMARY KEY DEFAULT gen_random_uuid(),ten text NOT NULL, so_do jsonb NOT NULL,phien_ban integer NOT NULL DEFAULT 0);
CREATE TABLE IF NOT EXISTS phong_chieu(ma uuid PRIMARY KEY DEFAULT gen_random_uuid(),ma_rap uuid NOT NULL REFERENCES rap_chieu(ma),ma_mau uuid REFERENCES mau_so_do_ghe(ma),ten text NOT NULL,dinh_dang text NOT NULL DEFAULT '2D',dang_hoat_dong boolean NOT NULL DEFAULT true, UNIQUE(ma_rap,ten));
CREATE TABLE IF NOT EXISTS ghe(ma uuid PRIMARY KEY DEFAULT gen_random_uuid(),ma_phong uuid NOT NULL REFERENCES phong_chieu(ma),
 so_hang integer NOT NULL CHECK(so_hang>0),so_cot integer NOT NULL CHECK(so_cot>0),ky_hieu text NOT NULL,
 loai_ghe text NOT NULL CHECK(loai_ghe IN ('STANDARD','VIP','COUPLE')),ma_cap_ghe_doi uuid,
 UNIQUE(ma_phong,so_hang,so_cot),UNIQUE(ma_phong,ky_hieu));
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
