# Từ điển dữ liệu tiếng Việt

Tất cả tên cơ sở dữ liệu, bảng, cột và chỉ mục dùng tiếng Việt không dấu, chữ thường, nối bằng `_` (snake_case). `ma` là khóa chính chung; `ma_...` là mã tham chiếu. `email`, `token`, `QR`, `URL`, các kiểu SQL và tên công nghệ là thuật ngữ kỹ thuật.

## 1. Cơ sở dữ liệu và bảng

| Dịch vụ giữ nguyên trên API | Cơ sở dữ liệu | Tệp SQL |
|---|---|---|
| auth | `csdl_xac_thuc` | [csdl_xac_thuc.sql](../database/csdl_xac_thuc.sql) |
| movie | `csdl_phim` | [csdl_phim.sql](../database/csdl_phim.sql) |
| cinema | `csdl_rap` | [csdl_rap.sql](../database/csdl_rap.sql) |
| showtime | `csdl_suat_chieu` | [csdl_suat_chieu.sql](../database/csdl_suat_chieu.sql) |
| booking | `csdl_dat_ve` | [csdl_dat_ve.sql](../database/csdl_dat_ve.sql) |
| payment | `csdl_thanh_toan` | [csdl_thanh_toan.sql](../database/csdl_thanh_toan.sql) |
| ticket | `csdl_ve` | [csdl_ve.sql](../database/csdl_ve.sql) |
| notification | `csdl_thong_bao` | [csdl_thong_bao.sql](../database/csdl_thong_bao.sql) |
| report | `csdl_bao_cao` | [csdl_bao_cao.sql](../database/csdl_bao_cao.sql) |

| Bảng cũ | Bảng tiếng Việt |
|---|---|
| users | `nguoi_dung` |
| refresh_tokens | `ma_lam_moi` |
| outbox_events | `su_kien_cho_gui` |
| processed_events | `su_kien_da_xu_ly` |
| reservations | `don_dat_ve` |
| reservation_items | `chi_tiet_dat_ve` |
| active_seat_claims | `giu_ghe_hieu_luc` |
| refund_policies | `chinh_sach_hoan_ve` |
| refund_requests | `yeu_cau_hoan_ve` |
| idempotency_keys | `khoa_chong_lap` |
| cinemas | `rap_chieu` |
| seat_templates | `mau_so_do_ghe` |
| auditoriums | `phong_chieu` |
| seats | `ghe` |
| genres | `the_loai` |
| movies | `phim` |
| movie_genres | `the_loai_phim` |
| notification_jobs | `cong_viec_thong_bao` |
| payments | `thanh_toan` |
| invoices | `hoa_don` |
| payment_callbacks | `phan_hoi_thanh_toan` |
| revenue_by_movie_daily | `doanh_thu_phim_theo_ngay` |
| showtime_stats | `thong_ke_suat_chieu` |
| showtimes | `suat_chieu` |
| price_rules | `quy_tac_gia` |
| holidays | `ngay_le` |
| tickets | `ve` |
| checkin_logs | `nhat_ky_soat_ve` |

## 2. Cột của từng bảng

### csdl_xac_thuc

| Bảng | Tên cột tiếng Việt (theo thứ tự trong SQL) |
|---|---|
| `nguoi_dung` | `ma`, `email`, `ho_ten`, `mat_khau_bam`, `vai_tro`, `ma_rap`, `trang_thai`, `tao_luc` |
| `ma_lam_moi` | `ma`, `ma_nguoi_dung`, `ma_bam_token`, `het_han_luc`, `thu_hoi_luc`, `tao_luc` |
| `su_kien_cho_gui` | `ma_su_kien`, `ma_doi_tuong`, `loai_su_kien`, `phien_ban`, `noi_dung`, `ma_tuong_quan`, `xay_ra_luc`, `gui_luc`, `so_lan_thu`, `thu_lai_luc` |
| `su_kien_da_xu_ly` | `ma_su_kien`, `xu_ly_luc` |

### csdl_phim

| Bảng | Tên cột tiếng Việt (theo thứ tự trong SQL) |
|---|---|
| `the_loai` | `ma`, `ten` |
| `phim` | `ma`, `ten_phim`, `mo_ta`, `thoi_luong_phut`, `phan_loai_do_tuoi`, `ngay_cong_chieu`, `duong_dan_poster`, `trang_thai`, `phien_ban`, `cap_nhat_luc` |
| `the_loai_phim` | `ma_phim`, `ma_the_loai` |
| `su_kien_cho_gui` | `ma_su_kien`, `ma_doi_tuong`, `loai_su_kien`, `phien_ban`, `noi_dung`, `ma_tuong_quan`, `xay_ra_luc`, `gui_luc`, `so_lan_thu`, `thu_lai_luc` |
| `su_kien_da_xu_ly` | `ma_su_kien`, `xu_ly_luc` |

### csdl_rap

| Bảng | Tên cột tiếng Việt (theo thứ tự trong SQL) |
|---|---|
| `rap_chieu` | `ma`, `ten`, `dia_chi` |
| `mau_so_do_ghe` | `ma`, `ten`, `so_do`, `phien_ban` |
| `phong_chieu` | `ma`, `ma_rap`, `ma_mau`, `ten`, `dinh_dang`, `dang_hoat_dong` |
| `ghe` | `ma`, `ma_phong`, `so_hang`, `so_cot`, `ky_hieu`, `loai_ghe`, `ma_cap_ghe_doi` |
| `su_kien_cho_gui` | `ma_su_kien`, `ma_doi_tuong`, `loai_su_kien`, `phien_ban`, `noi_dung`, `ma_tuong_quan`, `xay_ra_luc`, `gui_luc`, `so_lan_thu`, `thu_lai_luc` |
| `su_kien_da_xu_ly` | `ma_su_kien`, `xu_ly_luc` |

### csdl_suat_chieu

| Bảng | Tên cột tiếng Việt (theo thứ tự trong SQL) |
|---|---|
| `suat_chieu` | `ma`, `ma_phim`, `ma_phong`, `bat_dau_luc`, `ket_thuc_luc`, `gia_co_ban`, `dinh_dang`, `trang_thai`, `phien_ban` |
| `quy_tac_gia` | `ma`, `ten`, `loai_ghe`, `loai_ngay`, `tu_gio`, `den_gio`, `dinh_dang`, `he_so_gia`, `phu_thu`, `do_uu_tien`, `dang_hoat_dong` |
| `ngay_le` | `ngay`, `ten` |
| `su_kien_cho_gui` | `ma_su_kien`, `ma_doi_tuong`, `loai_su_kien`, `phien_ban`, `noi_dung`, `ma_tuong_quan`, `xay_ra_luc`, `gui_luc`, `so_lan_thu`, `thu_lai_luc` |
| `su_kien_da_xu_ly` | `ma_su_kien`, `xu_ly_luc` |

### csdl_dat_ve

| Bảng | Tên cột tiếng Việt (theo thứ tự trong SQL) |
|---|---|
| `don_dat_ve` | `ma`, `ma_nguoi_dung`, `ma_suat_chieu`, `trang_thai`, `kenh`, `tong_tien`, `tao_luc`, `het_han_luc`, `phien_ban`, `ma_don_goc`, `ma_thanh_toan` |
| `yeu_cau_doi_ve` | `ma`, `ma_don_cu`, `ma_don_moi`, `chenh_lech`, `phi_doi`, `trang_thai`, `noi_dung`, `tao_luc` |
| `chi_tiet_dat_ve` | `ma`, `ma_don_dat_ve`, `ma_ghe`, `ky_hieu`, `gia_da_chot` |
| `giu_ghe_hieu_luc` | `ma_suat_chieu`, `ma_ghe`, `ma_don_dat_ve`, `trang_thai`, `het_han_luc` |
| `chinh_sach_hoan_ve` | `ma`, `so_gio_hoan_toan_bo`, `so_gio_hoan_mot_phan`, `phan_tram_hoan_mot_phan`, `phi_doi_ve` |
| `yeu_cau_hoan_ve` | `ma`, `ma_don_dat_ve`, `so_tien`, `trang_thai`, `tao_luc` |
| `khoa_chong_lap` | `ma_nguoi_dung`, `thao_tac`, `ma_khoa`, `ma_bam_yeu_cau`, `ma_ket_qua`, `tao_luc` |
| `su_kien_cho_gui` | `ma_su_kien`, `ma_doi_tuong`, `loai_su_kien`, `phien_ban`, `noi_dung`, `ma_tuong_quan`, `xay_ra_luc`, `gui_luc`, `so_lan_thu`, `thu_lai_luc` |
| `su_kien_da_xu_ly` | `ma_su_kien`, `xu_ly_luc` |

### csdl_thanh_toan

| Bảng | Tên cột tiếng Việt (theo thứ tự trong SQL) |
|---|---|
| `thanh_toan` | `ma`, `ma_don_dat_ve`, `ma_nguoi_dung`, `phuong_thuc`, `so_tien`, `trang_thai`, `ma_giao_dich_nha_cung_cap`, `khoa_chong_xu_ly_lap`, `tao_luc`, `hoan_tat_luc`, `het_han_luc` |
| `hoan_tien` | `ma`, `ma_thanh_toan`, `ma_don_dat_ve`, `so_tien`, `trang_thai`, `tao_luc`, `hoan_tat_luc` |
| `giao_dich_doi_ve` | `ma`, `ma_thanh_toan_cu`, `ma_thanh_toan_moi`, `ma_don_moi`, `chenh_lech`, `phi_doi`, `trang_thai` |
| `hoa_don` | `ma`, `ma_don_dat_ve`, `ma_thanh_toan`, `tong_tien`, `phat_hanh_luc` |
| `phan_hoi_thanh_toan` | `nha_cung_cap`, `ma_phan_hoi`, `ma_thanh_toan`, `nhan_luc` |
| `su_kien_cho_gui` | `ma_su_kien`, `ma_doi_tuong`, `loai_su_kien`, `phien_ban`, `noi_dung`, `ma_tuong_quan`, `xay_ra_luc`, `gui_luc`, `so_lan_thu`, `thu_lai_luc` |
| `su_kien_da_xu_ly` | `ma_su_kien`, `xu_ly_luc` |

### csdl_ve

| Bảng | Tên cột tiếng Việt (theo thứ tự trong SQL) |
|---|---|
| `ve` | `ma`, `ma_don_dat_ve`, `ma_chi_tiet_dat_ve`, `ma_suat_chieu`, `ma_rap`, `ma_ghe`, `ky_hieu_ghe`, `ma_chu_ve`, `bat_dau_luc`, `ket_thuc_luc`, `chu_ky_qr`, `trang_thai`, `phat_hanh_luc`, `soat_ve_luc`, `ten_phim`, `ten_rap`, `ten_phong`, `ma_yeu_cau_hoan_ve`, `ma_yeu_cau_doi_ve` |
| `nhat_ky_soat_ve` | `ma_ve`, `ma_nhan_vien`, `soat_ve_luc` |
| `su_kien_cho_gui` | `ma_su_kien`, `ma_doi_tuong`, `loai_su_kien`, `phien_ban`, `noi_dung`, `ma_tuong_quan`, `xay_ra_luc`, `gui_luc`, `so_lan_thu`, `thu_lai_luc` |
| `su_kien_da_xu_ly` | `ma_su_kien`, `xu_ly_luc` |

### csdl_thong_bao

| Bảng | Tên cột tiếng Việt (theo thứ tự trong SQL) |
|---|---|
| `cong_viec_thong_bao` | `ma`, `ma_su_kien`, `ma_don_dat_ve`, `nguoi_nhan`, `mau_thong_bao`, `noi_dung`, `trang_thai`, `tao_luc`, `gui_thanh_cong_luc`, `so_lan_thu`, `thu_lai_luc` |
| `su_kien_cho_gui` | `ma_su_kien`, `ma_doi_tuong`, `loai_su_kien`, `phien_ban`, `noi_dung`, `ma_tuong_quan`, `xay_ra_luc`, `gui_luc`, `so_lan_thu`, `thu_lai_luc` |
| `su_kien_da_xu_ly` | `ma_su_kien`, `xu_ly_luc` |

### csdl_bao_cao

| Bảng | Tên cột tiếng Việt (theo thứ tự trong SQL) |
|---|---|
| `doanh_thu_phim_theo_ngay` | `ma_phim`, `ngay`, `ten_phim`, `doanh_thu_gop`, `tien_da_hoan`, `so_ve_da_ban`, `dieu_chinh_doi_ve` |
| `thong_ke_suat_chieu` | `ma_suat_chieu`, `ma_phim`, `bat_dau_luc`, `doanh_thu_gop`, `tien_da_hoan`, `so_ve_da_ban`, `tong_so_ghe`, `dieu_chinh_doi_ve` |
| `du_lieu_don_bao_cao` | `ma_don_dat_ve`, `ma_suat_chieu`, `ma_phim`, `ten_phim`, `bat_dau_luc`, `tong_tien`, `so_ve`, `tong_so_ghe` |
| `but_toan_doanh_thu` | `ma_su_kien`, `khoa_nghiep_vu`, `ma_don_dat_ve`, `ma_suat_chieu`, `ma_phim`, `ten_phim`, `xay_ra_luc`, `ngay`, `bat_dau_luc`, `doanh_thu_gop`, `tien_da_hoan`, `dieu_chinh_doi_ve`, `so_ve_da_ban`, `tong_so_ghe` |
| `su_kien_cho_gui` | `ma_su_kien`, `ma_doi_tuong`, `loai_su_kien`, `phien_ban`, `noi_dung`, `ma_tuong_quan`, `xay_ra_luc`, `gui_luc`, `so_lan_thu`, `thu_lai_luc` |
| `su_kien_da_xu_ly` | `ma_su_kien`, `xu_ly_luc` |

## 3. Đối chiếu cột cũ/API

Các hợp đồng HTTP/JSON, JWT, Kafka và giao diện mẫu giữ nguyên mã kỹ thuật đã thống nhất, không phải tên bảng/cột SQL. Lớp DAL ánh xạ chúng vào cột tiếng Việt; không dùng tên JSON trực tiếp để sinh truy vấn. Ví dụ `movieId` ↔ `ma_phim`, `showtimeId` ↔ `ma_suat_chieu`, `reservationId` ↔ `ma_don_dat_ve`, `seatId` ↔ `ma_ghe`, `status` ↔ `trang_thai`. Khi viết API thật dùng đúng tên mới trong SQL. Các mã trạng thái như `HELD` (đang giữ), `CONFIRMED` (đã xác nhận), `SUCCESS` (thành công), `FAILED` (thất bại), `ADMIN` (quản trị viên) được giữ nguyên để nhất quán với API; giao diện hiển thị tiếng Việt.

| Cột cũ | Cột tiếng Việt |
|---|---|
| `id` | `ma` |
| `full_name` | `ho_ten` |
| `password_hash` | `mat_khau_bam` |
| `role` | `vai_tro` |
| `cinema_id` | `ma_rap` |
| `status` | `trang_thai` |
| `created_at` | `tao_luc` |
| `user_id` | `ma_nguoi_dung` |
| `token_hash` | `ma_bam_token` |
| `expires_at` | `het_han_luc` |
| `revoked_at` | `thu_hoi_luc` |
| `event_id` | `ma_su_kien` |
| `aggregate_id` | `ma_doi_tuong` |
| `event_type` | `loai_su_kien` |
| `version` | `phien_ban` |
| `payload` | `noi_dung` |
| `correlation_id` | `ma_tuong_quan` |
| `occurred_at` | `xay_ra_luc` |
| `published_at` | `gui_luc` |
| `attempts` | `so_lan_thu` |
| `next_attempt_at` | `thu_lai_luc` |
| `processed_at` | `xu_ly_luc` |
| `showtime_id` | `ma_suat_chieu` |
| `channel` | `kenh` |
| `total` | `tong_tien` |
| `exchanged_from_id` | `ma_don_goc` |
| `reservation_id` | `ma_don_dat_ve` |
| `seat_id` | `ma_ghe` |
| `label` | `ky_hieu` |
| `locked_price` | `gia_da_chot` |
| `full_hours` | `so_gio_hoan_toan_bo` |
| `partial_hours` | `so_gio_hoan_mot_phan` |
| `partial_percent` | `phan_tram_hoan_mot_phan` |
| `exchange_fee` | `phi_doi_ve` |
| `amount` | `so_tien` |
| `operation` | `thao_tac` |
| `key` | `ma_khoa` |
| `request_hash` | `ma_bam_yeu_cau` |
| `result_id` | `ma_ket_qua` |
| `name` | `ten` |
| `address` | `dia_chi` |
| `layout` | `so_do` |
| `template_id` | `ma_mau` |
| `format` | `dinh_dang` |
| `active` | `dang_hoat_dong` |
| `auditorium_id` | `ma_phong` |
| `row_number` | `so_hang` |
| `column_number` | `so_cot` |
| `seat_type` | `loai_ghe` |
| `couple_pair_id` | `ma_cap_ghe_doi` |
| `title` | `ten_phim` |
| `description` | `mo_ta` |
| `duration_minutes` | `thoi_luong_phut` |
| `rating` | `phan_loai_do_tuoi` |
| `release_date` | `ngay_cong_chieu` |
| `poster_url` | `duong_dan_poster` |
| `updated_at` | `cap_nhat_luc` |
| `movie_id` | `ma_phim` |
| `genre_id` | `ma_the_loai` |
| `recipient` | `nguoi_nhan` |
| `template` | `mau_thong_bao` |
| `sent_at` | `gui_thanh_cong_luc` |
| `method` | `phuong_thuc` |
| `provider_reference` | `ma_giao_dich_nha_cung_cap` |
| `idempotency_key` | `khoa_chong_xu_ly_lap` |
| `completed_at` | `hoan_tat_luc` |
| `payment_id` | `ma_thanh_toan` |
| `issued_at` | `phat_hanh_luc` |
| `provider` | `nha_cung_cap` |
| `callback_id` | `ma_phan_hoi` |
| `received_at` | `nhan_luc` |
| `day` | `ngay` |
| `movie_title` | `ten_phim` |
| `gross` | `doanh_thu_gop` |
| `refunded` | `tien_da_hoan` |
| `tickets_sold` | `so_ve_da_ban` |
| `starts_at` | `bat_dau_luc` |
| `seats_total` | `tong_so_ghe` |
| `ends_at` | `ket_thuc_luc` |
| `base_price` | `gia_co_ban` |
| `day_type` | `loai_ngay` |
| `time_from` | `tu_gio` |
| `time_to` | `den_gio` |
| `multiplier` | `he_so_gia` |
| `surcharge` | `phu_thu` |
| `priority` | `do_uu_tien` |
| `reservation_item_id` | `ma_chi_tiet_dat_ve` |
| `seat_label` | `ky_hieu_ghe` |
| `owner_id` | `ma_chu_ve` |
| `qr_signature` | `chu_ky_qr` |
| `checked_in_at` | `soat_ve_luc` |
| `ticket_id` | `ma_ve` |
| `staff_id` | `ma_nhan_vien` |

## 4. Chỉ mục, khóa và cấu hình

| Định danh cũ | Định danh tiếng Việt |
|---|---|
| `ix_outbox_pending` | `ix_su_kien_cho_gui` |
| `ux_one_online_hold` | `ux_mot_don_giu_truc_tuyen` |
| `ix_held_expiry` | `ix_giu_ghe_het_han` |
| `ux_payment_pending_success` | `ux_thanh_toan_cho_hoac_thanh_cong` |
| `ex_showtime_overlap` | `ex_suat_chieu_trung_gio` |

- Docker Compose, tập lệnh khởi tạo và hàm `ServiceNames.DatabaseName` thống nhất 9 tên cơ sở dữ liệu; tên dịch vụ/gateway vẫn giữ nguyên để tránh làm hỏng định tuyến.
- Tệp SQL tương thích với khởi tạo mới. **Không tự động đổi tên, xóa hoặc ghi đè cơ sở dữ liệu đang sử dụng.** Nếu đã chạy PostgreSQL với bộ tên cũ, sao lưu và lập kế hoạch migration bảo toàn dữ liệu trước khi chuyển cấu hình. Không chạy `docker compose down -v` để đổi tên.
- Các khóa ngoại vật lý chỉ trong cùng cơ sở dữ liệu; tham chiếu dịch vụ khác dùng mã nghiệp vụ.
