# Build do React com Vite e Nginx servindo os arquivos.
# O Nginx também repassa /api e /health para a API, assim não precisa de CORS.
#   docker build -t articles-repository-frontend ./frontend

# build
FROM node:22-alpine AS build
WORKDIR /app

COPY package.json package-lock.json ./
RUN npm ci

COPY . .
# vazio = mesma origem, o Nginx faz o proxy
ARG VITE_API_URL=""
ENV VITE_API_URL=$VITE_API_URL \
    VITE_USE_MOCK=false
RUN npm run build

# runtime
FROM nginx:1.27-alpine AS runtime

# O entrypoint do Nginx substitui o ${API_UPSTREAM} do template
COPY nginx/default.conf.template /etc/nginx/templates/default.conf.template
COPY --from=build /app/dist /usr/share/nginx/html

ENV API_UPSTREAM=http://api:8080
EXPOSE 80

HEALTHCHECK --interval=10s --timeout=3s --retries=5 \
    CMD wget -q -O /dev/null http://127.0.0.1/ || exit 1
