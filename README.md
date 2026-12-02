# 📚 Articles Repository

![C#](https://img.shields.io/badge/C%23-239120?style=for-the-badge&logo=csharp&logoColor=white)
![.NET](https://img.shields.io/badge/.NET_10-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-4169E1?style=for-the-badge&logo=postgresql&logoColor=white)
![Redis](https://img.shields.io/badge/Redis-DC382D?style=for-the-badge&logo=redis&logoColor=white)
![RabbitMQ](https://img.shields.io/badge/RabbitMQ-FF6600?style=for-the-badge&logo=rabbitmq&logoColor=white)
![AWS](https://img.shields.io/badge/AWS-232F3E?style=for-the-badge&logo=amazonwebservices&logoColor=white)
![Docker](https://img.shields.io/badge/Docker-2496ED?style=for-the-badge&logo=docker&logoColor=white)
![Kubernetes](https://img.shields.io/badge/Kubernetes-326CE5?style=for-the-badge&logo=kubernetes&logoColor=white)
![React](https://img.shields.io/badge/React-20232A?style=for-the-badge&logo=react&logoColor=61DAFB)

Um repositório de artigos científicos e TCCs. Você cadastra o trabalho (título, autores, resumo, palavras-chave, área e o PDF), e a aplicação cuida do resto: guarda o arquivo, registra cada ação num log e, em segundo plano, lê o PDF e traduz o resumo para inglês.

O projeto nasceu como trabalho da faculdade e teve duas fases:

- **Trabalho 1:** a aplicação distribuída na AWS (EC2, S3, RDS, ElastiCache, DynamoDB, SNS/SQS e, na parte 2, ALB + Auto Scaling).
- **Trabalho 2:** a mesma aplicação rodando em containers com Docker Compose, trocando os serviços gerenciados por equivalentes open source. De bônus, também sobe no Kubernetes.

O código é o mesmo nas duas fases. O que muda entre AWS e containers é só configuração.

![Lista de artigos](docs/evidencias/01-frontend-lista.png)

---

## Sumário

- [Como funciona](#como-funciona)
- [O que foi usado](#o-que-foi-usado)
- [Rodando com Docker (o jeito mais rápido)](#rodando-com-docker-o-jeito-mais-rápido)
- [Acessando cada serviço](#acessando-cada-serviço)
- [Rodando no Kubernetes (minikube)](#rodando-no-kubernetes-minikube)
- [Rodando na AWS (Trabalho 1)](#rodando-na-aws-trabalho-1)
- [Desenvolvimento local](#desenvolvimento-local)
- [Endpoints da API](#endpoints-da-api)
- [Evidências](#evidências)
- [Estrutura do projeto](#estrutura-do-projeto)
- [Quando algo dá errado](#quando-algo-dá-errado)

---

## Como funciona

Quando alguém cadastra um artigo, a API não fica esperando o PDF ser processado. Ela salva tudo, responde na hora e deixa o trabalho pesado para o Worker:

1. O PDF vai para o **storage** (S3 na AWS, MinIO no Docker).
2. Os dados do artigo vão para o **PostgreSQL** com status `pendente`.
3. A ação é registrada no **DynamoDB** (vale para criar, ler, editar e apagar).
4. O cache do **Redis** é invalidado para ninguém ver dado velho.
5. Um evento `article.created` é publicado na **fila** (SNS/SQS ou RabbitMQ).
6. O **Worker** pega o evento, baixa o PDF, extrai o texto e traduz o resumo. No fim, marca o artigo como `concluido`.

Se o Worker falhar três vezes na mesma mensagem, ela vai para uma **DLQ** (fila de mensagens mortas) em vez de ficar travando a fila.

Algumas regras que guiaram o projeto:

- Se o Redis cair, a aplicação continua funcionando, só que lendo direto do banco.
- Se o DynamoDB estiver fora, o CRUD continua. Só o log fica sem registro.
- O `/health` mostra o estado de cada dependência. É ele que o Load Balancer usa para decidir se a instância está viva.

### Na AWS (Trabalho 1)

```
Cliente ──► ALB ──► EC2 (ASG 1..3) ── API ─┬─► RDS (PostgreSQL)
                                            ├─► S3 (PDFs) ◄── URL pré-assinada (download)
                                            ├─► ElastiCache (Redis)
                                            ├─► DynamoDB (log das ações)
                                            └─► SNS ──► SQS ──► Worker ─┬─► S3 (baixa o PDF)
                                                          └─► DLQ       ├─► extrai texto + traduz
                                                                        └─► RDS (status)
```

### No Docker (Trabalho 2)

```
                ┌─────────────── rede frontend ───────────────┐
navegador ─:8080─► frontend (Nginx) ──── /api, /health ────► api
                └─────────────────────────────────────────────┘
                                                              │ rede backend
          ┌────────────────────┬───────────────┬──────────────┼──────────────────┐
          ▼                    ▼               ▼              ▼                  ▼
      postgres               redis           minio        rabbitmq           DynamoDB
     (artigos)              (cache)         (PDFs)     articles.events     (AWS, logs)
          ▲                                    ▲              │ article.*
          │                                    │              ▼
          └──────────────── worker ◄───────────┴──── articles.pdf-processing
                                                              │ falhou 3x
                                                              ▼
                                                 articles.pdf-processing.dlq
```

O frontend só enxerga a API. Bancos, fila e storage ficam isolados na rede `backend`.

Para mais detalhes, veja [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md) e [`docs/DECISOES-TECNICAS.md`](docs/DECISOES-TECNICAS.md).

---

## O que foi usado

**Backend:** .NET 10 (C#), ASP.NET Core Web API com Swagger, EF Core 10 + Npgsql, StackExchange.Redis, AWS SDK (S3, SNS, SQS, DynamoDB), RabbitMQ.Client, PdfPig para ler o PDF e um Worker Service (`BackgroundService`) como consumidor da fila.

**Frontend:** React 19 + TypeScript + Vite, servido por Nginx no container.

**Tradução do resumo:** OpenRouter (`deepseek/deepseek-v4.1-flash`) se houver `OPENROUTER_API_KEY`. Se não houver, usa DeepL com `DEEPL_API_KEY`. Sem nenhuma das duas, entra um tradutor de mentira que só adiciona `[EN]` na frente, o que basta para testar o fluxo.

**Equivalência entre os dois trabalhos:**

| Papel | AWS (Trabalho 1) | Docker (Trabalho 2) |
|---|---|---|
| Hospedar a aplicação | EC2 + ALB + Auto Scaling | containers `api`, `worker`, `frontend` |
| Banco relacional | RDS PostgreSQL | `postgres:16` |
| Arquivos PDF | S3 | MinIO (`pgsty/minio`¹) |
| Cache | ElastiCache (Redis) | `redis:7` |
| Mensageria | SNS + SQS + DLQ | `rabbitmq:4-management` + DLQ |
| Log das ações | DynamoDB | DynamoDB (continua na AWS) |

¹ A MinIO parou de publicar as imagens oficiais. O `pgsty/minio` é um fork da comunidade com o mesmo binário, e as versões estão fixadas no compose.

---

## Rodando com Docker (o jeito mais rápido)

Você só precisa de **Git** e **Docker** com Compose v2.

```bash
git clone https://github.com/MiguelFariasDev/articles-repository.git
cd articles-repository

cp .env.example .env
docker compose up -d --build
```

Pronto. Depois de um ou dois minutos, abra **http://localhost:8080**.

Para conferir se subiu tudo certo:

```bash
docker compose ps                  # tudo "healthy"; minio-init e dynamodb-init terminam com Exited (0)
docker compose logs -f api worker  # acompanhar os logs
```

### E o DynamoDB?

O DynamoDB continua na AWS, então ele precisa de credenciais. No Learner Lab, abra **AWS Details → AWS CLI** e copie os três valores para o `.env`:

```env
AWS_REGION=us-east-1
AWS_ACCESS_KEY_ID=...
AWS_SECRET_ACCESS_KEY=...
AWS_SESSION_TOKEN=...
```

Depois rode `docker compose up -d` de novo. O container `dynamodb-init` cria a tabela `articles-repository-logs` se ela ainda não existir.

> ⏱️ As credenciais do Learner Lab expiram junto com a sessão (umas 4 horas). Quando isso acontece, o `/health` passa a mostrar `dynamodb: Unhealthy`. É só colar as credenciais novas no `.env` e rodar `docker compose up -d`.

**Não tem conta AWS ou não quer depender dela?** Existe um override que sobe o DynamoDB Local:

```bash
docker compose -f docker-compose.yml -f docker-compose.dynamodb-local.yml up -d --build
```

### Testando o fluxo inteiro de uma vez

```bash
./scripts/docker-smoke-test.sh
```

O script cria um artigo com PDF, espera o Worker processar, baixa o PDF de volta e confere se é igual ao enviado. Também mostra as filas do RabbitMQ, prova que a segunda busca veio do cache e lista os logs no DynamoDB. No fim, apaga o artigo de teste.

### Comandos do dia a dia

```bash
docker compose up -d --build             # sobe (ou atualiza) tudo
docker compose build api                 # rebuilda só uma imagem (api, worker ou frontend)
docker compose up -d --build frontend    # rebuilda e reinicia só o frontend
docker compose logs -f worker            # logs de um serviço
docker compose restart api               # reinicia um serviço
docker compose down                      # para tudo e mantém os dados
docker compose down -v                   # para tudo e apaga os volumes (banco e PDFs zerados)
```

### Onde estão os Dockerfiles

| Imagem | Arquivo | Como é montada |
|---|---|---|
| API | [`src/ArticlesRepository.Api/Dockerfile`](src/ArticlesRepository.Api/Dockerfile) | multi-stage: SDK → `aspnet`, usuário não-root |
| Worker | [`src/ArticlesRepository.Worker/Dockerfile`](src/ArticlesRepository.Worker/Dockerfile) | multi-stage: SDK → `runtime`, usuário não-root |
| Frontend | [`frontend/Dockerfile`](frontend/Dockerfile) | multi-stage: Node faz o build, Nginx serve e repassa `/api` |

Postgres, Redis, RabbitMQ e MinIO usam imagens prontas, configuradas direto no [`docker-compose.yml`](docker-compose.yml). O build da API e do Worker parte da raiz do repositório, porque eles dependem dos projetos `Domain`, `Application` e `Infrastructure`.

---

## Acessando cada serviço

Com a stack do Docker no ar:

| Serviço | Endereço | Usuário / senha |
|---|---|---|
| Aplicação | http://localhost:8080 | — |
| Swagger da API | http://localhost:5000/swagger | — |
| Health check | http://localhost:5000/health | — |
| Console do MinIO | http://localhost:9001 | `minioadmin` / `minioadmin` |
| Painel do RabbitMQ | http://localhost:15672 | `articles` / `articles` |
| PostgreSQL | só na rede interna | `postgres` / `postgres` (banco `artigos`) |
| Redis | só na rede interna | sem senha |

Essas são as senhas padrão, usadas quando o `.env` não define outras. Para trocar, defina `POSTGRES_PASSWORD`, `RABBITMQ_PASSWORD`, `MINIO_ROOT_PASSWORD` e os usuários correspondentes no `.env`. Depois rode `docker compose down -v && docker compose up -d`, porque o Postgres e o MinIO só leem a senha na primeira inicialização.

**PostgreSQL:**

```bash
docker compose exec postgres psql -U postgres -d artigos
# dentro do psql:
#   SELECT titulo, area, status_processamento FROM articles;
```

**Redis:**

```bash
docker compose exec redis redis-cli
docker compose exec redis redis-cli --scan --pattern 'article*'   # chaves em cache
docker compose exec redis redis-cli MONITOR                       # ver o cache em tempo real
```

As chaves são `article:{id}` (duram 5 min) e `articles:list:...` (duram 60 s). Um bom teste para apresentação é deixar o `MONITOR` aberto, fazer a mesma busca duas vezes e ver o `SET` na primeira e o `GET` na segunda.

**DynamoDB:** não tem container, porque ele vive na AWS. Dá para olhar pelo console (**DynamoDB → Tabelas → `articles-repository-logs` → Explorar itens**, região us-east-1) ou pelo terminal, usando as credenciais do `.env`:

```bash
docker run --rm --env-file .env amazon/aws-cli:2.27.50 \
  dynamodb scan --table-name articles-repository-logs --max-items 10
```

---

## Rodando no Kubernetes (minikube)

Os manifests ficam em [`k8s/`](k8s/README.md). Eles têm um Deployment para cada serviço, Services `ClusterIP` para o que é interno e `NodePort` para o que precisa ser acessado de fora, um ConfigMap com a configuração e um Secret com senhas e credenciais.

```bash
minikube start --driver=docker --cpus=4 --memory=6g

cp k8s/secrets.env.example k8s/secrets.env   # preencha senhas e credenciais AWS
minikube ip                                  # ex.: 192.168.49.2
```

Coloque esse IP no `MINIO_PUBLIC_URL` do [`k8s/01-configmap.yaml`](k8s/01-configmap.yaml) (`http://<ip>:30900`). Sem isso, o link de download do PDF não funciona, porque a assinatura da URL inclui o host.

```bash
./k8s/deploy.sh
```

O script builda as imagens, carrega-as no minikube, cria o namespace `articles` e o Secret, aplica os manifests e espera tudo ficar pronto.

| Serviço | Endereço |
|---|---|
| Aplicação | `http://<ip-do-minikube>:30080` |
| Console do MinIO | `http://<ip-do-minikube>:30901` |
| Painel do RabbitMQ | `http://<ip-do-minikube>:31672` |

No Kubernetes, os usuários e senhas são os do `k8s/secrets.env`.

```bash
kubectl -n articles get pods
kubectl -n articles logs deploy/worker -f
kubectl delete namespace articles   # remove tudo
minikube stop                       # desliga o cluster
```

Se o IP do minikube não abrir no navegador, `minikube service frontend -n articles` cria um túnel.

---

## Rodando na AWS (Trabalho 1)

A infraestrutura é criada por scripts AWS CLI em [`infra/`](infra/README.md). Você roda na ordem, e eles podem ser executados de novo sem problema:

| Script | O que cria |
|---|---|
| `01` | bucket S3 |
| `02` | RDS PostgreSQL |
| `03` | ElastiCache Redis |
| `04` | tabela DynamoDB |
| `05` | tópico SNS, fila SQS e DLQ |
| `06` | IAM |
| `07` | EC2 (`REPO_URL=... ./07-create-ec2.sh`) |
| `08` | Application Load Balancer (health check em `/health`) |
| `09` | Auto Scaling Group: mín. 1, desejado 1, máx. 3; escala com CPU acima de 70% e reduz abaixo de 25% |
| `99` | apaga tudo |

Na EC2, as credenciais vêm da IAM role da instância, então nada sensível fica no código. A lista de recursos criados está em [`docs/AWS-RECURSOS.md`](docs/AWS-RECURSOS.md).

Para demonstrar o Auto Scaling, os scripts em [`scripts/demo/`](scripts/demo/) geram carga de CPU pelo endpoint `/api/articles/_load` e acompanham o ASG, os alarmes e o balanceador em tempo real.

---

## Desenvolvimento local

Para mexer no código com `dotnet run` e a AWS emulada pelo LocalStack, você vai precisar do .NET SDK 10, do Node.js 22+ e do Docker.

```bash
./scripts/run-local.sh
```

O script sobe Postgres, Redis e LocalStack, aplica a migration e inicia a API e o Worker. Os logs ficam em `.run/`.

- Swagger: http://localhost:5019/swagger
- Frontend: `cd frontend && npm install && npm run dev`, depois abra http://localhost:5173
- Se as portas 5432, 6379 ou 4566 estiverem ocupadas, ajuste `DB_PORT`, `REDIS_PORT` e `LOCALSTACK_PORT` no `.env`.

Outros comandos úteis:

```bash
dotnet build
dotnet ef migrations add <Nome> -p src/ArticlesRepository.Infrastructure -s src/ArticlesRepository.Api
dotnet ef database update      -p src/ArticlesRepository.Infrastructure -s src/ArticlesRepository.Api
```

---

## Endpoints da API

| Método | Rota | O que faz |
|---|---|---|
| GET | `/health` | Estado de cada dependência (usado pelo ALB) |
| GET | `/health/live` | Só diz se o processo está vivo (healthcheck do Docker/K8s) |
| GET | `/api/articles` | Lista com filtros `area`, `search`, `page`, `pageSize` (cacheada) |
| GET | `/api/articles/{id}` | Detalhe de um artigo (cacheado) |
| GET | `/api/articles/area/{area}` | Lista por área (cacheada) |
| GET | `/api/articles/search?q=` | Busca textual |
| GET | `/api/articles/{id}/download` | Devolve uma URL temporária (15 min) para baixar o PDF |
| POST | `/api/articles` | Cria o artigo (`multipart/form-data` com o `pdf`, até 10 MB) |
| PUT | `/api/articles/{id}` | Atualiza (multipart com PDF opcional, ou JSON só com os dados) |
| DELETE | `/api/articles/{id}` | Remove o artigo e o PDF |
| GET | `/api/articles/_load?iterations=` | Gasta CPU de propósito, para testar o Auto Scaling |

Áreas aceitas: Computação, Engenharia, Saúde, Humanas, Exatas e Outras.

Exemplo de cadastro pelo terminal:

```bash
curl -X POST http://localhost:5000/api/articles \
  -F "titulo=Meu TCC" -F "autores=Fulano de Tal" -F "resumo=Um resumo qualquer" \
  -F "palavrasChave=teste,docker" -F "area=Computação" \
  -F "pdf=@artigo.pdf;type=application/pdf"
```

> Ao filtrar por área com `curl`, codifique os acentos na URL: `?area=Computa%C3%A7%C3%A3o`.

---

## Evidências

Tudo o que está aqui veio de execuções reais. Os arquivos ficam em [`docs/evidencias/`](docs/evidencias/).

| Lista de artigos | Detalhe, já processado pelo Worker |
|---|---|
| ![Lista de artigos](docs/evidencias/01-frontend-lista.png) | ![Detalhe do artigo](docs/evidencias/02-frontend-detalhe.png) |

![Swagger da API](docs/evidencias/03-swagger.png)

**Docker Compose:** a saída completa do smoke test está em [`docker-compose-smoke-test.txt`](docs/evidencias/docker-compose-smoke-test.txt). Ela mostra os containers saudáveis, o upload e o download no MinIO, a mensagem passando pelo RabbitMQ, o Worker processando, o cache do Redis acertando e os logs no DynamoDB. Um trecho:

```
==> POST /api/articles (PDF → MinIO, evento → RabbitMQ)
status=pendente

==> Aguardando o Worker processar (consumo da fila)
status=concluido

==> GET /api/articles/.../download (URL pré-assinada do MinIO)
download OK: arquivo idêntico ao enviado
```

**Kubernetes:** a saída do `kubectl get deploy,pods,svc` com tudo rodando está em [`kubernetes.txt`](docs/evidencias/kubernetes.txt).

Os roteiros de apresentação ficam em [`docs/ROTEIRO-APRESENTACAO.txt`](docs/ROTEIRO-APRESENTACAO.txt) e [`docs/ROTEIRO-KUBERNETES.txt`](docs/ROTEIRO-KUBERNETES.txt). Para se localizar no código, use o [`docs/MAPA-DO-CODIGO.md`](docs/MAPA-DO-CODIGO.md).

---

## Estrutura do projeto

```
src/
  ArticlesRepository.Domain/          a entidade Article, sem dependência de nada
  ArticlesRepository.Application/     regras de negócio (ArticleService), DTOs e interfaces
  ArticlesRepository.Infrastructure/  EF Core, AWS, Redis, MinIO e RabbitMQ
  ArticlesRepository.Api/             controllers, health checks e Swagger
  ArticlesRepository.Worker/          consumidor da fila, leitura do PDF e tradução
frontend/                             SPA React + Dockerfile (Nginx)
infra/                                scripts AWS CLI do Trabalho 1
k8s/                                  manifests Kubernetes e deploy.sh
scripts/                              smoke test, ambiente local e demo do Auto Scaling
docs/                                 arquitetura, decisões técnicas e evidências

docker-compose.yml                    stack completa (Trabalho 2)
docker-compose.dynamodb-local.yml     override para usar o DynamoDB Local
docker-compose.localstack.yml         ambiente de desenvolvimento com LocalStack
```

A camada de domínio não conhece banco nem AWS. A infraestrutura implementa as interfaces da aplicação, e é isso que permite trocar S3 por MinIO ou SNS/SQS por RabbitMQ sem mexer na regra de negócio.

---

## Quando algo dá errado

**`/health` com `dynamodb: Unhealthy`.** Quase sempre são credenciais da AWS expiradas ou vazias. Atualize o `.env` e rode `docker compose up -d`.

**Porta ocupada.** Mude `FRONTEND_PORT`, `API_PORT`, `MINIO_API_PORT`, `MINIO_CONSOLE_PORT` ou `RABBITMQ_UI_PORT` no `.env`.

**O link de download do PDF não abre.** O `MINIO_PUBLIC_URL` precisa ser o endereço que o *navegador* usa para chegar ao MinIO: `http://localhost:9000` no Docker local, o IP público numa VM ou o IP do minikube no Kubernetes.

**O artigo fica em `pendente` para sempre.** Veja `docker compose logs worker`. Se a mensagem falhou três vezes, ela está na fila `articles.pdf-processing.dlq`, que aparece no painel do RabbitMQ.

**`minio-init` falha com erro de assinatura.** O MinIO subiu com uma senha diferente da que está configurada agora. Reinicie o MinIO e rode o init de novo, ou zere os volumes com `docker compose down -v`.

---

> 🔐 Nenhuma credencial vai para o Git. O `.env` e o `k8s/secrets.env` estão no `.gitignore`. Use o `.env.example` e o `k8s/secrets.env.example` como modelo.
