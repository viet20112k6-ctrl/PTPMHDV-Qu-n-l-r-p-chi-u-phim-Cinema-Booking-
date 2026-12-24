-- Cơ sở dữ liệu: csdl_dat_ve. Không chứa thông tin đăng nhập hoặc dữ liệu khách hàng thật.
CREATE TABLE IF NOT EXISTS don_dat_ve(ma uuid PRIMARY KEY DEFAULT gen_random_uuid(),ma_nguoi_dung uuid NOT NULL,ma_suat_chieu uuid NOT NULL,
 trang_thai text NOT NULL CHECK(trang_thai IN ('HELD','PENDING_PAYMENT','CONFIRMED','EXPIRED','CANCELLED','REFUND_PENDING','REFUNDED','EXCHANGE_PENDING','EXCHANGED')),
 kenh text NOT NULL CHECK(kenh IN ('ONLINE','COUNTER')),tong_tien numeric(12,0) NOT NULL CHECK(tong_tien>=0),
 tao_luc timestamptz NOT NULL DEFAULT now(),het_han_luc timestamptz NOT NULL,phien_ban integer NOT NULL DEFAULT 0,
 ma_don_goc uuid REFERENCES don_dat_ve(ma),ma_thanh_toan uuid);
ALTER TABLE don_dat_ve ADD COLUMN IF NOT EXISTS ma_thanh_toan uuid;
CREATE UNIQUE INDEX IF NOT EXISTS ux_don_dat_ve_thanh_toan ON don_dat_ve(ma_thanh_toan) WHERE ma_thanh_toan IS NOT NULL;
CREATE UNIQUE INDEX IF NOT EXISTS ux_mot_don_giu_truc_tuyen ON don_dat_ve(ma_nguoi_dung,ma_suat_chieu) WHERE kenh='ONLINE' AND trang_thai IN ('HELD','PENDING_PAYMENT');
CREATE TABLE IF NOT EXISTS chi_tiet_dat_ve(ma uuid PRIMARY KEY DEFAULT gen_random_uuid(),ma_don_dat_ve uuid NOT NULL REFERENCES don_dat_ve(ma),
 ma_ghe uuid NOT NULL,ky_hieu text NOT NULL,gia_da_chot numeric(12,0) NOT NULL CHECK(gia_da_chot>=0),
 UNIQUE(ma_don_dat_ve,ma_ghe));
CREATE TABLE IF NOT EXISTS giu_ghe_hieu_luc(ma_suat_chieu uuid NOT NULL,ma_ghe uuid NOT NULL,ma_don_dat_ve uuid NOT NULL REFERENCES don_dat_ve(ma),
 trang_thai text NOT NULL CHECK(trang_thai IN ('HELD','SOLD')),het_han_luc timestamptz,
 PRIMARY KEY(ma_suat_chieu,ma_ghe),CHECK((trang_thai='HELD' AND het_han_luc IS NOT NULL) OR (trang_thai='SOLD' AND het_han_luc IS NULL)));
CREATE INDEX IF NOT EXISTS ix_giu_ghe_het_han ON giu_ghe_hieu_luc(het_han_luc) WHERE trang_thai='HELD';
CREATE TABLE IF NOT EXISTS chinh_sach_hoan_ve(ma integer PRIMARY KEY CHECK(ma=1),so_gio_hoan_toan_bo integer NOT NULL CHECK(so_gio_hoan_toan_bo>=0),
 so_gio_hoan_mot_phan integer NOT NULL CHECK(so_gio_hoan_mot_phan>=0),phan_tram_hoan_mot_phan numeric(5,2) NOT NULL CHECK(phan_tram_hoan_mot_phan BETWEEN 0 AND 100),
 phi_doi_ve numeric(12,0) NOT NULL CHECK(phi_doi_ve>=0),CHECK(so_gio_hoan_toan_bo>so_gio_hoan_mot_phan));
INSERT INTO chinh_sach_hoan_ve(ma,so_gio_hoan_toan_bo,so_gio_hoan_mot_phan,phan_tram_hoan_mot_phan,phi_doi_ve) VALUES(1,24,2,50,10000) ON CONFLICT DO NOTHING;
CREATE TABLE IF NOT EXISTS yeu_cau_hoan_ve(ma uuid PRIMARY KEY DEFAULT gen_random_uuid(),ma_don_dat_ve uuid NOT NULL REFERENCES don_dat_ve(ma),
 so_tien numeric(12,0) NOT NULL CHECK(so_tien>=0),trang_thai text NOT NULL CHECK(trang_thai IN ('PENDING','SUCCESS','FAILED')),
 tao_luc timestamptz NOT NULL DEFAULT now());
CREATE TABLE IF NOT EXISTS yeu_cau_doi_ve(ma uuid PRIMARY KEY,ma_don_cu uuid NOT NULL REFERENCES don_dat_ve(ma),ma_don_moi uuid NOT NULL UNIQUE REFERENCES don_dat_ve(ma),chenh_lech numeric(12,0) NOT NULL,phi_doi numeric(12,0) NOT NULL CHECK(phi_doi>=0),trang_thai text NOT NULL CHECK(trang_thai IN ('PENDING','SUCCESS','FAILED')),noi_dung jsonb NOT NULL,tao_luc timestamptz NOT NULL DEFAULT now());
CREATE UNIQUE INDEX IF NOT EXISTS ux_doi_ve_dang_cho ON yeu_cau_doi_ve(ma_don_cu) WHERE trang_thai='PENDING';
CREATE TABLE IF NOT EXISTS khoa_chong_lap(ma_nguoi_dung uuid NOT NULL,thao_tac text NOT NULL,ma_khoa text NOT NULL,
 ma_bam_yeu_cau text NOT NULL,ma_ket_qua uuid NOT NULL,tao_luc timestamptz NOT NULL DEFAULT now(),PRIMARY KEY(ma_nguoi_dung,thao_tac,ma_khoa));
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
