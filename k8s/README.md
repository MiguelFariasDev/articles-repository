# ☸️ Kubernetes

Os mesmos serviços do `docker-compose.yml` rodando em um cluster Kubernetes (minikube, kind, k3s ou Docker Desktop), com **Deployments** e **Services** `ClusterIP` e `NodePort`.

## Recursos

| Arquivo | Recursos | Service |
|---|---|---|
| `00-namespace.yaml` | Namespace `articles` | — |
| `01-configmap.yaml` | ConfigMap `articles-config` (configuração não sensível) | — |
| `10-postgres.yaml` | PVC + Deployment `postgres` | `postgres` **ClusterIP** :5432 |
| `11-redis.yaml` | Deployment `redis` | `redis` **ClusterIP** :6379 |
| `12-rabbitmq.yaml` | Deployment `rabbitmq` | `rabbitmq` **ClusterIP** :5672 · `rabbitmq-management` **NodePort** :31672 |
| `13-minio.yaml` | PVC + Deployment `minio` + Job `minio-init` (cria o bucket) | `minio` **ClusterIP** :9000 · `minio-public` **NodePort** :30900 (API) / :30901 (console) |
| `14-dynamodb-init.yaml` | Job que cria a tabela de logs no DynamoDB (AWS) | — |
| `20-api.yaml` | Deployment `api` (2 réplicas) | `api` **ClusterIP** :8080 |
| `21-worker.yaml` | Deployment `worker` | — (só consome a fila) |
| `22-frontend.yaml` | Deployment `frontend` (Nginx) | `frontend` **NodePort** :30080 |

```
navegador ──► NodePort 30080 ──► frontend (Nginx) ──/api──► ClusterIP api ──┬─► ClusterIP postgres
          └─► NodePort 30900 (download do PDF, URL pré-assinada)            ├─► ClusterIP redis
                                                                             ├─► ClusterIP minio
                                         worker ◄── ClusterIP rabbitmq ◄────┘   (+ DynamoDB na AWS)
```

Só o frontend, o download do MinIO e os painéis de administração ficam expostos (`NodePort`); bancos, fila e API ficam acessíveis apenas dentro do cluster (`ClusterIP`).

## Variáveis de ambiente e segredos

- **ConfigMap** `articles-config`: nome do banco, bucket, região, tabela, provedor de mensageria e o endereço público do MinIO.
- **Secret** `articles-secrets`: senhas do Postgres/RabbitMQ/MinIO, credenciais AWS e chave do DeepL.
  - O Secret **não é versionado**: é gerado a partir de `k8s/secrets.env` (ignorado pelo Git) com `kubectl create secret generic --from-env-file`.
  - Os pods recebem cada valor por `secretKeyRef` (só as chaves que o container usa); a connection string é montada com `$(POSTGRES_PASSWORD)`, sem a senha aparecer em nenhum manifesto.
  - Endurecimento: `automountServiceAccountToken: false` em todos os pods; API e Worker rodam como usuário não-root, sem escalonamento de privilégio e sem capabilities.
  - As credenciais AWS são `optional`: sem elas a aplicação sobe, só não grava os logs no DynamoDB.

## Como implantar

Pré-requisitos: Docker, `kubectl` e um cluster local (ex.: `minikube start`).

```bash
cp k8s/secrets.env.example k8s/secrets.env   # preencha senhas e credenciais AWS
# Ajuste MINIO_PUBLIC_URL em k8s/01-configmap.yaml para http://<ip-do-no>:30900 (ex.: $(minikube ip))
./k8s/deploy.sh
```

O `deploy.sh` constrói as imagens com os mesmos Dockerfiles do Compose, carrega-as no minikube/kind, cria o namespace e o Secret e aplica os manifests. Manualmente:

```bash
docker compose build api worker frontend
minikube image load articles-repository-api:latest      # idem worker e frontend
kubectl apply -f k8s/00-namespace.yaml
kubectl -n articles create secret generic articles-secrets --from-env-file=k8s/secrets.env
kubectl apply -f k8s/
kubectl -n articles get pods,svc
```

Acesso (troque `<ip-do-no>` por `minikube ip`, ou `localhost` no Docker Desktop):

- Aplicação: `http://<ip-do-no>:30080`
- Console do MinIO: `http://<ip-do-no>:30901`
- RabbitMQ: `http://<ip-do-no>:31672`

Remover tudo: `kubectl delete namespace articles`.

Evidência de execução: [`docs/evidencias/kubernetes.txt`](../docs/evidencias/kubernetes.txt).
