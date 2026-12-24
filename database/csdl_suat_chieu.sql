-- Cơ sở dữ liệu: csdl_suat_chieu. Không chứa thông tin đăng nhập hoặc dữ liệu khách hàng thật.
CREATE EXTENSION IF NOT EXISTS btree_gist;
CREATE TABLE IF NOT EXISTS suat_chieu(ma uuid PRIMARY KEY DEFAULT gen_random_uuid(),
 ma_phim uuid NOT NULL, ma_phong uuid NOT NULL, bat_dau_luc timestamptz NOT NULL, ket_thuc_luc timestamptz NOT NULL,
 gia_co_ban numeric(12,0) NOT NULL CHECK(gia_co_ban>=0), dinh_dang text NOT NULL,
 trang_thai text NOT NULL DEFAULT 'OPEN' CHECK(trang_thai IN ('OPEN','CANCELLED','ENDED')),
 phien_ban integer NOT NULL DEFAULT 0, CHECK(ket_thuc_luc>bat_dau_luc),
 CONSTRAINT ex_suat_chieu_trung_gio EXCLUDE USING gist(ma_phong WITH =,tstzrange(bat_dau_luc,ket_thuc_luc,'[)') WITH &&) WHERE(trang_thai<>'CANCELLED'));
CREATE TABLE IF NOT EXISTS quy_tac_gia(ma uuid PRIMARY KEY DEFAULT gen_random_uuid(),ten text NOT NULL,
 loai_ghe text NOT NULL CHECK(loai_ghe IN ('STANDARD','VIP','COUPLE')),loai_ngay text NOT NULL CHECK(loai_ngay IN ('WEEKDAY','WEEKEND','HOLIDAY','ANY')),
 tu_gio time,den_gio time,dinh_dang text, he_so_gia numeric(8,4) NOT NULL CHECK(he_so_gia>0),
 phu_thu numeric(12,0) NOT NULL CHECK(phu_thu>=0),do_uu_tien integer NOT NULL DEFAULT 0,dang_hoat_dong boolean NOT NULL DEFAULT true,
 CHECK((tu_gio IS NULL)=(den_gio IS NULL)),CHECK(tu_gio IS NULL OR tu_gio<>den_gio));
CREATE TABLE IF NOT EXISTS ngay_le(ngay date PRIMARY KEY,ten text NOT NULL);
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
