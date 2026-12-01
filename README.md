# 📚 Articles Repository

![C#](https://img.shields.io/badge/C%23-239120?style=for-the-badge&logo=csharp&logoColor=white)
![.NET](https://img.shields.io/badge/.NET_10-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-4169E1?style=for-the-badge&logo=postgresql&logoColor=white)
![Redis](https://img.shields.io/badge/Redis-DC382D?style=for-the-badge&logo=redis&logoColor=white)
![AWS](https://img.shields.io/badge/AWS-232F3E?style=for-the-badge&logo=amazonwebservices&logoColor=white)
![DynamoDB](https://img.shields.io/badge/DynamoDB-4053D6?style=for-the-badge&logo=amazondynamodb&logoColor=white)
![Docker](https://img.shields.io/badge/Docker-2496ED?style=for-the-badge&logo=docker&logoColor=white)
![TypeScript](https://img.shields.io/badge/TypeScript-3178C6?style=for-the-badge&logo=typescript&logoColor=white)
![React](https://img.shields.io/badge/React-20232A?style=for-the-badge&logo=react&logoColor=61DAFB)
![Vite](https://img.shields.io/badge/Vite-646CFF?style=for-the-badge&logo=vite&logoColor=white)

Repositório de Artigos Científicos e TCCs, uma aplicação distribuída na AWS desenvolvida como trabalho acadêmico.

## 📖 Sobre

Cada artigo cadastrado tem título, autores, resumo, palavras-chave, área e um **PDF obrigatório**. A aplicação permite cadastrar, consultar, buscar por área, atualizar e remover artigos.

- Buscas por área são **cacheadas** no Redis (ElastiCache).
- Toda ação CRUD é registrada em um **log no DynamoDB**.
- O upload do PDF publica um evento no **SNS**; um **Worker** consome a fila **SQS**, extrai o texto do PDF e traduz o resumo para inglês, sem bloquear a resposta HTTP.

> ✅ **Status:** Trabalho 1 (AWS: EC2, S3, RDS, ElastiCache, DynamoDB, SNS/SQS, ALB + Auto Scaling) e Trabalho 2 (Docker e Docker Compose com PostgreSQL, MinIO, RabbitMQ e DynamoDB, + Kubernetes).

- [🐳 Trabalho 2 — Docker e Docker Compose](#-trabalho-2--docker-e-docker-compose)
- [☸️ Kubernetes](k8s/README.md)
- [☁️ Trabalho 1 — AWS](#-arquitetura)

## 🐳 Trabalho 2 — Docker e Docker Compose

A mesma aplicação, agora implantada com **Docker** e **Docker Compose**. Os serviços gerenciados da AWS foram substituídos por containers, exceto o banco NoSQL, que continua no **DynamoDB**:

| Trabalho 1 (AWS) | Trabalho 2 (container) | Imagem | Uso na aplicação |
|---|---|---|---|
| RDS (PostgreSQL) | `postgres` | `postgres:16` | Dados dos artigos (EF Core + migrations no boot da API) |
| S3 | `minio` | `pgsty/minio` ¹ | Upload/download dos PDFs (API S3, URL pré-assinada) |
| SNS + SQS (+ DLQ) | `rabbitmq` | `rabbitmq:4-management` | Evento `article.created/updated` → Worker (DLQ após 3 falhas) |
| ElastiCache | `redis` | `redis:7` | Cache das listagens e do detalhe |
| DynamoDB | **DynamoDB (AWS)** | — | Log de toda ação CRUD |
| EC2 (API + Worker) | `api`, `worker` | Dockerfiles próprios | Backend e consumidor da fila |
| — | `frontend` | Dockerfile próprio (Nginx) | SPA React + proxy `/api` para a API |

¹ As imagens oficiais `minio/minio` deixaram de ser publicadas; `pgsty/minio` é o fork comunitário com o mesmo binário e a mesma API S3. Versões fixadas no `docker-compose.yml`.

### Arquitetura

```
                ┌─────────────── rede frontend ───────────────┐
navegador ─:8080─► frontend (Nginx) ──── /api, /health ────► api
                └─────────────────────────────────────────────┘
                                                              │ rede backend
          ┌────────────────────┬───────────────┬──────────────┼──────────────────┐
          ▼                    ▼               ▼              ▼                  ▼
      postgres               redis           minio      rabbitmq            DynamoDB
   (artigos, EF Core)       (cache)      (PDFs, S3 API)  exchange articles.events  (AWS, logs CRUD)
          ▲                                    ▲              │ article.*
          │                                    │              ▼
          └──────────────── worker ◄───────────┴──── fila articles.pdf-processing
                 (extrai texto do PDF, traduz o resumo)       │ falhou 3x
                                                              ▼
                                                 articles.pdf-processing.dlq

navegador ─:9000─► minio   (download do PDF por URL pré-assinada)
```

- **Dockerfiles** multi-stage: [`src/ArticlesRepository.Api/Dockerfile`](src/ArticlesRepository.Api/Dockerfile) (SDK → `aspnet`), [`src/ArticlesRepository.Worker/Dockerfile`](src/ArticlesRepository.Worker/Dockerfile) (SDK → `runtime`) e [`frontend/Dockerfile`](frontend/Dockerfile) (Node → Nginx). Imagens .NET rodam com usuário não-root.
- **Redes**: `backend` (bancos, fila, storage, API, Worker) e `frontend` (Nginx e API). O Nginx não enxerga os bancos.
- **Dependências** (`depends_on` + `healthcheck`): a API só sobe com Postgres, Redis e RabbitMQ saudáveis e o bucket criado (`minio-init`); o Worker espera a API ficar saudável (migrations aplicadas); o frontend espera a API.
- **Init containers**: `minio-init` cria o bucket; `dynamodb-init` cria a tabela de logs no DynamoDB se ela não existir.
- A escolha entre AWS e containers é só configuração (`Messaging__Provider=RabbitMq`, `Minio__Endpoint`); o código do Trabalho 1 (SNS/SQS/S3) continua funcionando.

### Como executar

Pré-requisitos: **Git** e **Docker** com Compose v2 (Docker Desktop ou Docker Engine 24+).

```bash
# 1. Baixar o código
git clone https://github.com/MiguelFariasDev/articles-repository.git
cd articles-repository

# 2. Configurar variáveis (senhas e credenciais da AWS para o DynamoDB)
cp .env.example .env
#    edite o .env: AWS_ACCESS_KEY_ID, AWS_SECRET_ACCESS_KEY e AWS_SESSION_TOKEN
#    (AWS Academy/Learner Lab: "AWS Details" > "AWS CLI")

# 3. Gerar as imagens e iniciar todos os serviços com um único comando
docker compose up -d --build

# 4. Acompanhar
docker compose ps          # todos "healthy"; minio-init e dynamodb-init "Exited (0)"
docker compose logs -f api worker
```

| Serviço | URL |
|---|---|
| Aplicação (frontend) | http://localhost:8080 |
| API — Swagger | http://localhost:5000/swagger |
| API — health check | http://localhost:8080/health |
| Console do MinIO | http://localhost:9001 (usuário/senha `MINIO_ROOT_*` do `.env`) |
| RabbitMQ management | http://localhost:15672 (usuário/senha `RABBITMQ_*` do `.env`) |

Testar o fluxo completo (cria artigo com PDF, espera o Worker, baixa o PDF do MinIO, lista as filas e os logs do DynamoDB e remove o artigo):

```bash
./scripts/docker-smoke-test.sh
```

Parar: `docker compose down` (mantém os dados) ou `docker compose down -v` (apaga os volumes).

**Observações**

- As imagens também podem ser geradas separadamente: `docker compose build`, ou `docker build -f src/ArticlesRepository.Api/Dockerfile -t articles-repository-api .`, idem para o Worker e `docker build -t articles-repository-frontend ./frontend`.
- Portas ocupadas? Ajuste `FRONTEND_PORT`, `API_PORT`, `MINIO_API_PORT`, `MINIO_CONSOLE_PORT` e `RABBITMQ_UI_PORT` no `.env`.
- Sem credenciais AWS a aplicação funciona normalmente, mas os logs CRUD não são gravados (o `/health` mostra `dynamodb: Unhealthy`). Para testar sem conta AWS existe um override com o DynamoDB Local: `docker compose -f docker-compose.yml -f docker-compose.dynamodb-local.yml up -d --build`.
- O download do PDF usa uma URL pré-assinada do MinIO assinada com `MINIO_PUBLIC_URL` (padrão `http://localhost:9000`). Em uma VM, use `http://<ip-publico>:9000`.

**Em uma VM da AWS (opcional, para correção online):** EC2 Amazon Linux/Ubuntu com Docker instalado, Security Group liberando 8080 e 9000 (e 9001/15672/5000 se quiser os painéis). Clone o repositório, crie o `.env` com `MINIO_PUBLIC_URL=http://<ip-publico>:9000` e execute `docker compose up -d --build`. Na EC2 com IAM role (ex.: `LabInstanceProfile`) as credenciais AWS podem ficar vazias: o SDK usa a role da instância (se a instância exigir IMDSv2 com *hop limit* 1, aumente para 2 para os containers alcançarem o metadata: `aws ec2 modify-instance-metadata-options --instance-id <id> --http-put-response-hop-limit 2`).

### Evidências

Execuções reais registradas em [`docs/evidencias/`](docs/evidencias/):

- [`docker-compose-smoke-test.txt`](docs/evidencias/docker-compose-smoke-test.txt) — containers saudáveis, upload/download no MinIO, produção/consumo no RabbitMQ, persistência no Postgres, cache no Redis e logs no DynamoDB.
- [`kubernetes.txt`](docs/evidencias/kubernetes.txt) — implantação no Kubernetes (pontuação extra).

| Lista de artigos | Detalhe (processado pelo Worker) |
|---|---|
| ![Lista de artigos](docs/evidencias/01-frontend-lista.png) | ![Detalhe do artigo](docs/evidencias/02-frontend-detalhe.png) |

![Swagger](docs/evidencias/03-swagger.png)

### ☸️ Kubernetes (pontuação extra)

Manifests em [`k8s/`](k8s/README.md): Deployments de todos os serviços, Services `ClusterIP` (postgres, redis, rabbitmq, minio, api) e `NodePort` (frontend :30080, download do MinIO :30900, painéis), ConfigMap para a configuração e Secret (gerado de um arquivo fora do Git) para senhas e credenciais AWS.

```bash
cp k8s/secrets.env.example k8s/secrets.env   # preencha
./k8s/deploy.sh                              # build + load das imagens + kubectl apply
```

## 🏗️ Arquitetura

```
Cliente ──► ALB ──► EC2 (ASG 1..3) ── API ─┬─► RDS (PostgreSQL)
                                            ├─► S3 (PDFs)  ◄── URL pré-assinada (download)
                                            ├─► ElastiCache (Redis) ◄─ cache de leituras
                                            ├─► DynamoDB (log de ações CRUD)
                                            └─► SNS ──► SQS ──► Worker ─┬─► S3 (baixa PDF)
                                                          └─► DLQ       ├─► PdfPig + tradução do resumo
                                                                        └─► RDS (status) + invalida cache
```

Detalhes, decisões e fluxos em [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md).

## 🔌 Endpoints

| Método | Rota | Descrição |
|---|---|---|
| GET | `/health` | Health checks (RDS, Redis, S3, DynamoDB) — usado pelo ALB |
| GET | `/api/articles` | Lista (`area`, `search`, `page`, `pageSize`) — cacheada |
| GET | `/api/articles/{id}` | Detalhe — cacheado |
| GET | `/api/articles/area/{area}` | Lista por área — cacheada |
| GET | `/api/articles/search?q=` | Busca textual |
| GET | `/api/articles/{id}/download` | `{ "url": "..." }` pré-assinada (15 min) |
| POST | `/api/articles` | Cria (`multipart/form-data`: campos + `pdf` ≤ 10MB) → 201 |
| PUT | `/api/articles/{id}` | Atualiza (multipart com `pdf` opcional, ou JSON só de metadados) → 204 |
| DELETE | `/api/articles/{id}` | Remove artigo e PDF → 204 |
| GET | `/api/articles/_load?iterations=` | CPU-intensivo (demo do Auto Scaling) |

Áreas permitidas: Computação, Engenharia, Saúde, Humanas, Exatas, Outras.

## ☁️ Serviços AWS

| Serviço | Uso |
|---|---|
| EC2 | Hospedagem da aplicação |
| S3 | Armazenamento dos PDFs |
| RDS (PostgreSQL) | Dados dos artigos |
| ElastiCache (Redis) | Cache das buscas por área |
| DynamoDB | Log de ações CRUD |
| SNS + SQS (+ DLQ) | Processamento assíncrono do PDF |
| ALB + Auto Scaling | Balanceamento e escala (min 1, desired 1, max 3; CPU 70% / 25%) |

## 🧰 Stack

.NET 10, ASP.NET Core Web API, EF Core + Npgsql, StackExchange.Redis, AWSSDK, RabbitMQ.Client, PdfPig, Worker Service, Swagger, React + TypeScript + Vite, Nginx, Docker + Docker Compose, MinIO, RabbitMQ, LocalStack, Kubernetes.

## 🗂️ Estrutura

```
src/
  ArticlesRepository.Domain/          # entidade
  ArticlesRepository.Application/     # DTOs, interfaces, ArticleService
  ArticlesRepository.Infrastructure/  # EF Core, Aws/, Cache/, Repositories/
  ArticlesRepository.Api/             # controllers, health checks
  ArticlesRepository.Worker/          # consumidor SQS + PdfProcessor
frontend/    # SPA + Dockerfile (Nginx)
infra/       # scripts AWS CLI (Trabalho 1) + user-data da EC2
k8s/         # manifests Kubernetes (Trabalho 2, extra)
scripts/     # localstack-init.sh, run-local.sh, docker-smoke-test.sh
docs/        # ARCHITECTURE.md, evidencias/
docker-compose.yml                  # Trabalho 2: stack completa em containers
docker-compose.dynamodb-local.yml   # override opcional: DynamoDB Local (sem AWS)
docker-compose.localstack.yml       # dev do Trabalho 1 (LocalStack), usado pelo run-local.sh
```

## ▶️ Como rodar localmente (desenvolvimento, AWS emulada)

Para rodar tudo em containers veja o [Trabalho 2](#-trabalho-2--docker-e-docker-compose). Para desenvolver com `dotnet run` e a AWS emulada pelo LocalStack:

Pré-requisitos: .NET SDK 10, Node.js 22+, Docker.

```bash
./scripts/run-local.sh   # docker-compose.localstack.yml (Postgres, Redis, LocalStack) + migration + API + Worker
```

- Swagger: http://localhost:5019/swagger · Health: http://localhost:5019/health
- Portas ocupadas (5432, 6379, 4566)? Crie um `.env` com `DB_PORT`, `REDIS_PORT`, `LOCALSTACK_PORT` (ver `.env.example`); o script já usa esses valores.
- Sem `DEEPL_API_KEY` o Worker usa um tradutor mock (`[EN] ...`).
- Frontend: `cd frontend && npm install && npm run dev` (http://localhost:5173).

Exemplo de upload:

```bash
curl -X POST http://localhost:5019/api/articles \
  -F "titulo=Teste" -F "autores=Autor" -F "resumo=Meu resumo" \
  -F "palavrasChave=teste,aws" -F "area=Computação" -F "pdf=@artigo.pdf;type=application/pdf"
```

## ☁️ Infra na AWS

Scripts idempotentes em [`infra/`](infra/README.md): `01` S3 → `02` RDS → `03` ElastiCache → `04` DynamoDB → `05` SNS/SQS → `06` IAM → `07` EC2 (`REPO_URL=... ./07-create-ec2.sh`) e `99-cleanup.sh`.

## 🔐 Configuração

Nunca versione credenciais: use o `.env` (Docker Compose) e o `k8s/secrets.env` (Kubernetes), ambos ignorados pelo Git. Localmente o SDK aponta para o LocalStack (`AWS:ServiceUrl`); na EC2 as credenciais vêm da IAM role.
