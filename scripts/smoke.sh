#!/usr/bin/env bash
# Smoke test do contrato HTTP — IDÊNTICO nos repos -java e -net.
# Uso: BASE_URL=http://localhost:8081 ./scripts/smoke.sh
set -euo pipefail
BASE_URL="${BASE_URL:-http://localhost:8080}"
API_KEY="${API_KEY:-lkd-demo-key}"
fail() { echo "❌ $1"; exit 1; }
ok()   { echo "✅ $1"; }

echo "Aguardando $BASE_URL/health ..."
for i in $(seq 1 60); do
  if curl -fsS "$BASE_URL/health" >/dev/null 2>&1; then break; fi
  sleep 2
  [ "$i" = 60 ] && fail "app não respondeu /health em 120s"
done
health=$(curl -fsS "$BASE_URL/health")
jq -e '.status == "UP" and (.stack | length > 0) and (.mapper | length > 0)' <<<"$health" >/dev/null || fail "/health sem stack ou mapper: $health"
ok "/health ($(jq -r '.stack + " / " + .mapper' <<<"$health"))"

hdr=$(mktemp); body=$(mktemp)
ct='Content-Type: application/json'

# --- Peça 1: mapeamento rico (showcase determinístico) -------------------------------
expected='{"id":"665f1c2e8a1b2c3d4e5f6a7b","title":"Teclado mecânico","sku":"KB-001","price":199.90,"availability":"LOW_STOCK","releaseDate":"2026-12-15","supplierName":"ACME Periféricos Ltda","supplierCountry":"BR","totalStock":7,"variants":[{"color":"preto","stock":5},{"color":"branco","stock":2}]}'
code=$(curl -s -o "$body" -D "$hdr" -w '%{http_code}' -H 'X-Correlation-Id: smoke-123' "$BASE_URL/api/mapping/showcase")
[ "$code" = 200 ] || fail "showcase devolveu $code"
grep -qi '^content-type: application/json' "$hdr" || fail "showcase sem Content-Type application/json"
grep -qi '^x-correlation-id: smoke-123' "$hdr" || fail "correlation id não voltou no header"
jq -e --argjson exp "$expected" '. == $exp' "$body" >/dev/null || fail "showcase diferente do contrato: $(cat "$body")"
grep -q '"title":"Teclado mecânico"' "$body" || fail "acentos escapados no showcase: $(cat "$body")"
grep -q '"price":199.90' "$body" || fail "escala do decimal perdida no showcase: $(cat "$body")"
grep -q 'internalCode\|colorName\|"name"' "$body" && fail "campo de origem vazou no showcase: $(cat "$body")"
ok "showcase igual ao contrato (renomear, achatar, enum, data, lista, calculado)"

# --- CRUD + API key + validação ------------------------------------------------------
payload='{"name":"Teclado","sku":"KB-001","price":199.90,"stock":10}'
code=$(curl -s -o "$body" -w '%{http_code}' -X POST -H "$ct" -d "$payload" "$BASE_URL/api/products")
[ "$code" = 401 ] || fail "POST sem api key devolveu $code (esperado 401)"
ok "POST sem api key -> 401"

code=$(curl -s -o "$body" -w '%{http_code}' -X POST -H "$ct" -H "X-Api-Key: $API_KEY" -d '{"name":"","sku":"","price":0,"stock":-1}' "$BASE_URL/api/products")
[ "$code" = 400 ] || fail "POST inválido devolveu $code (esperado 400)"
jq -e '.errors.name and .errors.price and .errors.stock' "$body" >/dev/null || fail "400 sem errors camelCase: $(cat "$body")"
ok "POST inválido -> 400 com errors"

code=$(curl -s -o "$body" -D "$hdr" -w '%{http_code}' -X POST -H "$ct" -H "X-Api-Key: $API_KEY" -d "$payload" "$BASE_URL/api/products")
[ "$code" = 201 ] || fail "POST válido devolveu $code: $(cat "$body")"
grep -qi '^location:' "$hdr" || fail "201 sem header Location"
id=$(jq -r .id "$body")
ok "POST -> 201 (id $id)"

code=$(curl -s -o "$body" -w '%{http_code}' "$BASE_URL/api/products/$id")
[ "$code" = 200 ] || fail "GET por id devolveu $code"
jq -e '.name == "Teclado" and .sku == "KB-001" and .stock == 10 and (.createdAt | endswith("Z"))' "$body" >/dev/null || fail "GET com formato inesperado: $(cat "$body")"
grep -q '"price":199.90' "$body" || fail "escala do decimal perdida (esperado 199.90): $(cat "$body")"
ok "GET por id -> 200 (price 199.90 com a escala preservada)"

code=$(curl -s -o "$body" -w '%{http_code}' "$BASE_URL/api/products/000000000000000000000000")
[ "$code" = 404 ] || fail "GET inexistente devolveu $code"
jq -e '.status == 404 and (.correlationId | length > 0)' "$body" >/dev/null || fail "404 não é ProblemDetails: $(cat "$body")"
ok "GET inexistente -> 404"

# --- Peça 2: shapes (ConversionService x registry à mão) ------------------------------
code=$(curl -s -o "$body" -w '%{http_code}' "$BASE_URL/api/products/$id?shape=detail")
[ "$code" = 200 ] || fail "shape=detail devolveu $code"
jq -e 'keys == ["createdAt","id","name","price","sku","stock"]' "$body" >/dev/null || fail "shape=detail inesperado: $(cat "$body")"
ok "shape=detail -> produto completo"

code=$(curl -s -o "$body" -w '%{http_code}' "$BASE_URL/api/products/$id?shape=card")
[ "$code" = 200 ] || fail "shape=card devolveu $code"
jq -e --arg id "$id" '. == {"id":$id,"title":"Teclado","price":199.90}' "$body" >/dev/null || fail "shape=card inesperado: $(cat "$body")"
grep -q '"price":199.90' "$body" || fail "shape=card perdeu a escala: $(cat "$body")"
ok "shape=card -> $(jq -c . "$body")"

code=$(curl -s -o "$body" -w '%{http_code}' "$BASE_URL/api/products/$id?shape=label")
[ "$code" = 200 ] || fail "shape=label devolveu $code"
jq -e '. == {"sku":"KB-001","text":"KB-001 | Teclado | 199.90"}' "$body" >/dev/null || fail "shape=label inesperado: $(cat "$body")"
ok "shape=label -> $(jq -c . "$body")"

code=$(curl -s -o "$body" -w '%{http_code}' "$BASE_URL/api/products/$id?shape=xml")
[ "$code" = 400 ] || fail "shape desconhecido devolveu $code (esperado 400)"
jq -e '.title == "Unknown shape" and .allowed == ["card","detail","label"] and (.correlationId | length > 0)' "$body" >/dev/null || fail "400 de shape inesperado: $(cat "$body")"
ok "shape desconhecido -> 400 com a lista de shapes"

code=$(curl -s -o "$body" -w '%{http_code}' "$BASE_URL/api/products/000000000000000000000000?shape=card")
[ "$code" = 404 ] || fail "shape=card de produto inexistente devolveu $code"
ok "shape=card inexistente -> 404"

# --- Peça 3: projeção no banco --------------------------------------------------------
code=$(curl -s -o "$body" -w '%{http_code}' "$BASE_URL/api/products/cards?limit=1000")
[ "$code" = 200 ] || fail "cards devolveu $code"
jq -e --arg id "$id" '[.[] | select(.id == $id and .title == "Teclado")] | length == 1' "$body" >/dev/null || fail "cards sem o produto criado: $(cat "$body")"
jq -e 'all(.[]; keys == ["id","price","title"])' "$body" >/dev/null || fail "cards com campos fora do DTO: $(cat "$body")"
code=$(curl -s -o "$body" -w '%{http_code}' "$BASE_URL/api/products/cards?limit=1")
[ "$code" = 200 ] || fail "cards?limit=1 devolveu $code"
jq -e 'length == 1' "$body" >/dev/null || fail "cards ignorou o limit: $(cat "$body")"
ok "cards -> só id, title, price; limit respeitado"

# --- Peça 4: PATCH (atualização parcial que ignora null) -------------------------------
patch() { curl -s -o "$body" -w '%{http_code}' -X PATCH -H "$ct" "$@"; }
code=$(patch -d '{"price":149.90}' "$BASE_URL/api/products/$id")
[ "$code" = 401 ] || fail "PATCH sem api key devolveu $code (esperado 401)"
ok "PATCH sem api key -> 401"

code=$(patch -H "X-Api-Key: $API_KEY" -d '{"price":149.90}' "$BASE_URL/api/products/$id")
[ "$code" = 200 ] || fail "PATCH de price devolveu $code: $(cat "$body")"
jq -e --arg id "$id" '.id == $id and .name == "Teclado" and .sku == "KB-001" and .stock == 10' "$body" >/dev/null || fail "PATCH mexeu no que não veio: $(cat "$body")"
grep -q '"price":149.90' "$body" || fail "PATCH não aplicou o price 149.90: $(cat "$body")"
ok "PATCH {price} -> só o price mudou"

code=$(patch -H "X-Api-Key: $API_KEY" -d '{"name":"   ","stock":-1}' "$BASE_URL/api/products/$id")
[ "$code" = 400 ] || fail "PATCH inválido devolveu $code (esperado 400)"
jq -e '.errors.name and .errors.stock and (.errors.price | not)' "$body" >/dev/null || fail "400 do PATCH inesperado: $(cat "$body")"
ok "PATCH inválido -> 400 só com os campos enviados"

code=$(patch -H "X-Api-Key: $API_KEY" -d '{"name":null,"stock":3}' "$BASE_URL/api/products/$id")
[ "$code" = 200 ] || fail "PATCH com null devolveu $code: $(cat "$body")"
jq -e '.name == "Teclado" and .stock == 3' "$body" >/dev/null || fail "PATCH não ignorou o null: $(cat "$body")"
ok "PATCH {name:null, stock} -> null ignorado"

code=$(curl -s -o "$body" -w '%{http_code}' "$BASE_URL/api/products/$id")
jq -e '.name == "Teclado" and .stock == 3' "$body" >/dev/null || fail "PATCH não foi persistido: $(cat "$body")"
grep -q '"price":149.90' "$body" || fail "PATCH não persistiu o price: $(cat "$body")"
ok "PATCH persistido"

code=$(patch -H "X-Api-Key: $API_KEY" -d '{"stock":1}' "$BASE_URL/api/products/000000000000000000000000")
[ "$code" = 404 ] || fail "PATCH inexistente devolveu $code"
ok "PATCH inexistente -> 404"

code=$(curl -s -o /dev/null -w '%{http_code}' -X DELETE -H "X-Api-Key: $API_KEY" "$BASE_URL/api/products/$id")
[ "$code" = 204 ] || fail "DELETE devolveu $code"
ok "DELETE -> 204"

# Deixa um produto gravado para o CI mostrar o documento real no Mongo
code=$(curl -s -o "$body" -w '%{http_code}' -X POST -H "$ct" -H "X-Api-Key: $API_KEY" -d '{"name":"Teclado mecânico","sku":"KB-KEEP","price":199.90,"stock":10}' "$BASE_URL/api/products")
[ "$code" = 201 ] || fail "POST do produto mantido devolveu $code: $(cat "$body")"
ok "produto KB-KEEP mantido para inspeção"

# --- Peça 6: memória ------------------------------------------------------------------
code=$(curl -s -o "$body" -w '%{http_code}' "$BASE_URL/api/diagnostics/memory")
[ "$code" = 200 ] || fail "diagnostics/memory devolveu $code"
jq -e '(.mapper | length > 0) and ([.rssBytes, .peakRssBytes, .heapUsedBytes, .heapCommittedBytes, .totalAllocatedBytes, .gcCount, .uptimeMs] | all(type == "number" and . >= 0)) and .heapUsedBytes > 0 and .totalAllocatedBytes > 0 and .peakRssBytes >= .rssBytes' "$body" >/dev/null || fail "diagnostics/memory inesperado: $(cat "$body")"
ok "memória -> $(jq -c '{mapper, rssMiB: (.rssBytes / 1048576 | floor), heapMiB: (.heapUsedBytes / 1048576 | floor)}' "$body")"

code=$(curl -s -o "$body" -w '%{http_code}' "$BASE_URL/api/diagnostics/mapping-cost?iterations=1000")
[ "$code" = 200 ] || fail "diagnostics/mapping-cost devolveu $code"
jq -e '.iterations == 1000 and .checksum == 7000 and .bytesPerOp > 0 and .nsPerOp > 0 and (.mapper | length > 0)' "$body" >/dev/null || fail "diagnostics/mapping-cost inesperado: $(cat "$body")"
ok "custo do mapeamento -> $(jq -c . "$body")"

# --- Swagger ----------------------------------------------------------------------------
code=$(curl -s -o "$body" -w '%{http_code}' "$BASE_URL/openapi/v1.json")
[ "$code" = 200 ] || fail "openapi devolveu $code"
jq -e '.paths["/api/products"] and .paths["/api/products/cards"] and .paths["/api/products/{id}"].patch and .paths["/api/mapping/showcase"] and .paths["/api/diagnostics/memory"] and .components.securitySchemes.ApiKey' "$body" >/dev/null || fail "openapi sem as rotas ou sem esquema ApiKey"
ok "openapi"

code=$(curl -s -L -o /dev/null -w '%{http_code}' "$BASE_URL/swagger")
[ "$code" = 200 ] || fail "swagger ui devolveu $code"
ok "swagger ui"

echo "🎉 smoke test OK em $BASE_URL"
