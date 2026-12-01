# Imagem do frontend: build do SPA (Vite) e Nginx servindo os estáticos.
# O Nginx também faz proxy de /api e /health para o backend, então o navegador
# fala com uma única origem (sem CORS).
#   docker build -t articles-repository-frontend ./frontend

# ---------- build ----------
FROM node:22-alpine AS build
WORKDIR /app

COPY package.json package-lock.json ./
RUN npm ci

COPY . .
# URL da API vazia = mesma origem (o Nginx encaminha /api para o backend).
ARG VITE_API_URL=""
ENV VITE_API_URL=$VITE_API_URL \
    VITE_USE_MOCK=false
RUN npm run build

# ---------- runtime ----------
FROM nginx:1.27-alpine AS runtime

# O entrypoint do Nginx aplica envsubst nos templates (ex.: ${API_UPSTREAM}).
COPY nginx/default.conf.template /etc/nginx/templates/default.conf.template
COPY --from=build /app/dist /usr/share/nginx/html

ENV API_UPSTREAM=http://api:8080
EXPOSE 80

HEALTHCHECK --interval=10s --timeout=3s --retries=5 \
    CMD wget -q -O /dev/null http://127.0.0.1/ || exit 1
