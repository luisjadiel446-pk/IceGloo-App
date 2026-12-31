#!/bin/sh
# Aplica las migraciones de icegGoo y las de aquí en una base vacía y comprueba los permisos.
# Uso: probar.sh <carpeta con el repositorio icegGoo 2.0.0>
set -e
WEB=$(cd "$1" && pwd); cd "$(dirname "$0")/.."
BASE="icegloo_prueba_$$"
createdb "$BASE"; trap 'dropdb --if-exists "$BASE"' EXIT
export PGDATABASE="$BASE" PGOPTIONS="--client-min-messages=warning"
psql -qX -v ON_ERROR_STOP=1 -f "$WEB/tests/db/supabase.sql"
psql -qX -v ON_ERROR_STOP=1 <<'SQL'
CREATE TABLE auth.sessions (id uuid, user_id uuid, created_at timestamptz, refreshed_at timestamp, user_agent text, not_after timestamptz);
ALTER TABLE storage.objects ADD COLUMN metadata jsonb;
CREATE FUNCTION auth.jwt() RETURNS jsonb LANGUAGE sql STABLE AS $$ SELECT jsonb_build_object('session_id', current_setting('request.sid', true)) $$;
SQL
for file in "$WEB"/supabase/migrations/*.sql migrations/*.sql; do
  psql -qX -v ON_ERROR_STOP=1 -1 -f "$file" || { echo "Falló $file"; exit 1; }
done
psql -qX -v ON_ERROR_STOP=1 -f pruebas/fase1.sql
echo "Base de datos: bien"
