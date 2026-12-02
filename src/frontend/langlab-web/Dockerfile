FROM node:26-alpine AS build
WORKDIR /app
COPY src/frontend/langlab-web/package*.json ./
RUN npm ci
COPY src/frontend/langlab-web/ ./
RUN npm run build

FROM nginx:1.27-alpine AS runtime
ENV API_UPSTREAM_URL=http://localhost:8080
ENV NGINX_ENVSUBST_FILTER=API_UPSTREAM_URL
COPY src/frontend/langlab-web/nginx.conf.template /etc/nginx/templates/default.conf.template
COPY --from=build /app/dist/langlab-web/browser /usr/share/nginx/html
EXPOSE 80
