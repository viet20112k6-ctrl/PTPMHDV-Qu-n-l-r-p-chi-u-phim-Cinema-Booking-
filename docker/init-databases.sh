#!/bin/sh
set -eu
for service in auth movie cinema showtime booking payment ticket notification report; do
  db="${service}_db"
  psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" -c "CREATE DATABASE $db"
  psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$db" -f "/schemas/${db}.sql"
done
