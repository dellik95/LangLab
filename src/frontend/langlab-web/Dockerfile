FROM node:26-alpine AS build
WORKDIR /app
COPY src/frontend/langlab-web/package*.json ./
RUN npm ci
COPY src/frontend/langlab-web/ ./
RUN npm run build

FROM nginx:1.27-alpine AS runtime
COPY src/frontend/langlab-web/nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist/langlab-web/browser /usr/share/nginx/html
EXPOSE 80
