#!/bin/bash
# Implanta a aplicação em um cluster Kubernetes local (minikube, kind, k3s ou Docker Desktop).
# Pré-requisitos: kubectl apontando para o cluster e k8s/secrets.env preenchido.
set -euo pipefail
cd "$(dirname "$0")/.."

IMAGES=(articles-repository-api:latest articles-repository-worker:latest articles-repository-frontend:latest)

if [ ! -f k8s/secrets.env ]; then
  echo "Crie k8s/secrets.env a partir de k8s/secrets.env.example antes do deploy." >&2
  exit 1
fi

echo "==> build das imagens (mesmos Dockerfiles do docker compose)"
docker compose build api worker frontend

echo "==> disponibilizando as imagens no cluster"
if command -v minikube >/dev/null 2>&1 && minikube status >/dev/null 2>&1; then
  for image in "${IMAGES[@]}"; do minikube image load "$image"; done
elif command -v kind >/dev/null 2>&1 && [ -n "$(kind get clusters 2>/dev/null)" ]; then
  for image in "${IMAGES[@]}"; do kind load docker-image "$image"; done
else
  echo "    (minikube/kind não encontrados: assumindo que o cluster enxerga as imagens do Docker local)"
fi

echo "==> namespace, Secret e manifests"
kubectl apply -f k8s/00-namespace.yaml
# O Secret é gerado do arquivo local (fora do Git); apply permite rodar o deploy de novo.
kubectl -n articles create secret generic articles-secrets \
  --from-env-file=k8s/secrets.env --dry-run=client -o yaml | kubectl apply -f -
kubectl apply -f k8s/

echo "==> aguardando os Deployments"
for deployment in postgres redis rabbitmq minio api worker frontend; do
  kubectl -n articles rollout status "deployment/$deployment" --timeout=300s
done

kubectl -n articles get pods,svc
echo
echo "Frontend : http://<ip-do-no>:30080   (minikube: http://\$(minikube ip):30080)"
echo "MinIO    : http://<ip-do-no>:30901   RabbitMQ: http://<ip-do-no>:31672"
echo "Ajuste MINIO_PUBLIC_URL no k8s/01-configmap.yaml para http://<ip-do-no>:30900 (download do PDF)."
