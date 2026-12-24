-- Cơ sở dữ liệu: csdl_thanh_toan. Không chứa thông tin đăng nhập hoặc dữ liệu khách hàng thật.
CREATE TABLE IF NOT EXISTS thanh_toan(ma uuid PRIMARY KEY DEFAULT gen_random_uuid(),ma_don_dat_ve uuid NOT NULL,ma_nguoi_dung uuid NOT NULL,
 phuong_thuc text NOT NULL CHECK(phuong_thuc IN ('MOCK','VNPAY','CASH')),so_tien numeric(12,0) NOT NULL CHECK(so_tien>=0),
 trang_thai text NOT NULL CHECK(trang_thai IN ('PENDING','SUCCESS','FAILED','EXPIRED','REFUND_PENDING','REFUNDED')),
 ma_giao_dich_nha_cung_cap text UNIQUE,khoa_chong_xu_ly_lap text NOT NULL,tao_luc timestamptz NOT NULL DEFAULT now(),hoan_tat_luc timestamptz,het_han_luc timestamptz,
 UNIQUE(ma_nguoi_dung,khoa_chong_xu_ly_lap));
ALTER TABLE thanh_toan ADD COLUMN IF NOT EXISTS het_han_luc timestamptz;
CREATE UNIQUE INDEX IF NOT EXISTS ux_thanh_toan_cho_hoac_thanh_cong ON thanh_toan(ma_don_dat_ve) WHERE trang_thai IN ('PENDING','SUCCESS');
CREATE TABLE IF NOT EXISTS hoan_tien(ma uuid PRIMARY KEY,ma_thanh_toan uuid NOT NULL UNIQUE REFERENCES thanh_toan(ma),ma_don_dat_ve uuid NOT NULL,so_tien numeric(12,0) NOT NULL CHECK(so_tien>=0),trang_thai text NOT NULL CHECK(trang_thai IN ('PENDING','SUCCESS','FAILED')),tao_luc timestamptz NOT NULL DEFAULT now(),hoan_tat_luc timestamptz);
CREATE TABLE IF NOT EXISTS giao_dich_doi_ve(ma uuid PRIMARY KEY,ma_thanh_toan_cu uuid NOT NULL,ma_thanh_toan_moi uuid NOT NULL UNIQUE,ma_don_moi uuid NOT NULL,chenh_lech numeric(12,0) NOT NULL,phi_doi numeric(12,0) NOT NULL CHECK(phi_doi>=0),trang_thai text NOT NULL CHECK(trang_thai IN ('SUCCESS','FAILED','COMPENSATED')));
CREATE TABLE IF NOT EXISTS hoa_don(ma uuid PRIMARY KEY DEFAULT gen_random_uuid(),ma_don_dat_ve uuid NOT NULL UNIQUE,ma_thanh_toan uuid NOT NULL REFERENCES thanh_toan(ma),tong_tien numeric(12,0) NOT NULL CHECK(tong_tien>=0),phat_hanh_luc timestamptz NOT NULL DEFAULT now());
CREATE TABLE IF NOT EXISTS phan_hoi_thanh_toan(nha_cung_cap text NOT NULL,ma_phan_hoi text NOT NULL,ma_thanh_toan uuid NOT NULL REFERENCES thanh_toan(ma),nhan_luc timestamptz NOT NULL DEFAULT now(),PRIMARY KEY(nha_cung_cap,ma_phan_hoi));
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
