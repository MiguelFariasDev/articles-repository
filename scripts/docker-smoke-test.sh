#!/bin/bash
# Testa a stack do docker-compose.yml de ponta a ponta (via Nginx do frontend):
#   containers → /health → cria artigo com PDF (MinIO + RabbitMQ) → Worker processa →
#   download pela URL pré-assinada do MinIO → filas do RabbitMQ → logs no DynamoDB → remove o artigo.
#
# Uso: ./scripts/docker-smoke-test.sh            (stack já no ar: docker compose up -d --build)
#      COMPOSE_FILES="-f docker-compose.yml -f docker-compose.dynamodb-local.yml" ./scripts/docker-smoke-test.sh
set -euo pipefail
cd "$(dirname "$0")/.."

if [ -f .env ]; then set -a; . ./.env; set +a; fi
BASE="http://localhost:${FRONTEND_PORT:-8080}"
RABBIT="http://localhost:${RABBITMQ_UI_PORT:-15672}"
RABBIT_AUTH="${RABBITMQ_USER:-articles}:${RABBITMQ_PASSWORD:-articles}"
COMPOSE="docker compose ${COMPOSE_FILES:-}"
TMP=$(mktemp -d)
trap 'rm -rf "$TMP"' EXIT

step() { printf '\n==> %s\n' "$*"; }
json() { python3 -c "import sys,json; d=json.load(sys.stdin); print($1)"; }

step "Containers"
$COMPOSE ps -a --format 'table {{.Service}}\t{{.Image}}\t{{.Status}}'

step "GET /health"
curl -fsS "$BASE/health" | json "'\n'.join(f'{k:10} {v[\"status\"]}' for k,v in d['entries'].items()) + '\ngeral      ' + d['status']" || true

step "Gerando PDF de teste"
python3 - "$TMP/artigo.pdf" <<'EOF'
import sys
text = "Artigo de teste - Docker Compose com MinIO, RabbitMQ e PostgreSQL"
stream = f"BT /F1 14 Tf 50 750 Td ({text}) Tj ET".encode()
objs = [b"<</Type/Catalog/Pages 2 0 R>>", b"<</Type/Pages/Kids[3 0 R]/Count 1>>",
        b"<</Type/Page/Parent 2 0 R/MediaBox[0 0 612 792]/Resources<</Font<</F1 5 0 R>>>>/Contents 4 0 R>>",
        b"<</Length %d>>stream\n" % len(stream) + stream + b"\nendstream",
        b"<</Type/Font/Subtype/Type1/BaseFont/Helvetica>>"]
out, offsets = bytearray(b"%PDF-1.4\n"), []
for i, obj in enumerate(objs, 1):
    offsets.append(len(out))
    out += b"%d 0 obj\n" % i + obj + b"\nendobj\n"
xref = len(out)
out += b"xref\n0 %d\n0000000000 65535 f \n" % (len(objs) + 1)
for offset in offsets:
    out += b"%010d 00000 n \n" % offset
out += b"trailer<</Size %d/Root 1 0 R>>\nstartxref\n%d\n%%%%EOF\n" % (len(objs) + 1, xref)
open(sys.argv[1], "wb").write(out)
EOF
ls -l "$TMP/artigo.pdf" | awk '{print $5 " bytes"}'

step "POST /api/articles (PDF → MinIO, evento → RabbitMQ)"
CREATED=$(curl -fsS -X POST "$BASE/api/articles" \
  -F "titulo=Teste Docker Compose" -F "autores=Equipe" \
  -F "resumo=Artigo criado pelo smoke test da stack Docker." \
  -F "palavrasChave=docker,minio,rabbitmq" -F "area=Computação" \
  -F "pdf=@$TMP/artigo.pdf;type=application/pdf")
ID=$(echo "$CREATED" | json "d['id']")
echo "$CREATED" | json "f\"id={d['id']}\nstatus={d['statusProcessamento']}\npdfS3Key={d['pdfS3Key']}\""

step "Aguardando o Worker processar (consumo da fila)"
STATUS=""
for _ in $(seq 1 30); do
  ARTICLE=$(curl -fsS "$BASE/api/articles/$ID")
  STATUS=$(echo "$ARTICLE" | json "d['statusProcessamento']")
  [ "$STATUS" = "concluido" ] || [ "$STATUS" = "erro" ] && break
  sleep 1
done
echo "$ARTICLE" | json "f\"status={d['statusProcessamento']}\nresumoTraduzido={d['resumoTraduzido']}\""

step "GET /api/articles/$ID/download (URL pré-assinada do MinIO)"
URL=$(curl -fsS "$BASE/api/articles/$ID/download" | json "d['url']")
echo "${URL%%\?*}?X-Amz-..."
curl -fsS -o "$TMP/baixado.pdf" "$URL"
cmp -s "$TMP/artigo.pdf" "$TMP/baixado.pdf" && echo "download OK: arquivo idêntico ao enviado"

step "Filas do RabbitMQ"
curl -fsS -u "$RABBIT_AUTH" "$RABBIT/api/queues" \
  | json "'\n'.join(f\"{q['name']:32} mensagens={q.get('messages', 0)} consumidores={q.get('consumers', 0)}\" for q in d)"

step "Worker (últimos eventos)"
$COMPOSE logs --no-log-prefix worker 2>/dev/null | grep -oE '"Message":"(Mensagem|Texto|Artigo)[^"]*"' | tail -3 || true

step "GET /api/articles?area=Computação (2ª chamada vem do cache Redis)"
curl -fsS "$BASE/api/articles?area=Computa%C3%A7%C3%A3o" >/dev/null
curl -fsS "$BASE/api/articles?area=Computa%C3%A7%C3%A3o" | json "f'{len(d)} artigo(s)'"
$COMPOSE logs --no-log-prefix api 2>/dev/null | grep -oE 'Cache HIT articles:list[^"]*' | tail -1 || true

step "DELETE /api/articles/$ID"
curl -fsS -o /dev/null -w 'HTTP %{http_code}\n' -X DELETE "$BASE/api/articles/$ID"

step "Logs CRUD do artigo no DynamoDB"
# Reaproveita o container dynamodb-init (aws-cli com as mesmas credenciais/endpoint da stack).
$COMPOSE run --rm --no-deps -T -e ARTICLE_ID="$ID" --entrypoint /bin/sh dynamodb-init -c '
  [ -z "$AWS_SESSION_TOKEN" ] && unset AWS_SESSION_TOKEN
  aws dynamodb scan --table-name "$DYNAMODB_TABLE" ${DYNAMODB_ENDPOINT:+--endpoint-url $DYNAMODB_ENDPOINT} \
    --filter-expression "ArticleId = :id" \
    --expression-attribute-values "{\":id\":{\"S\":\"$ARTICLE_ID\"}}" \
    --query "Items[].[Timestamp.S,Acao.S,UsuarioIp.S]" --output text | sort' 2>/dev/null \
  || echo "DynamoDB inacessível (confira AWS_* no .env)"

printf '\nSmoke test concluído.\n'
