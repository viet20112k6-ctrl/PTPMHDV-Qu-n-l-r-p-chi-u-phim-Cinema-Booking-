#!/bin/sh
set -eu
# Mỗi tiến trình dịch vụ có cơ sở dữ liệu riêng.
for db in csdl_xac_thuc csdl_phim csdl_rap csdl_suat_chieu csdl_dat_ve csdl_thanh_toan csdl_ve csdl_thong_bao csdl_bao_cao; do
  psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" -c "CREATE DATABASE $db"
  psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$db" -f "/schemas/${db}.sql"
done
