FROM node:24-alpine AS build
WORKDIR /app

COPY StockFlow.Web/package.json StockFlow.Web/package-lock.json ./
RUN npm ci

COPY StockFlow.Web/ ./
RUN npm run build

FROM nginx:stable-alpine
COPY --from=build /app/dist/ /usr/share/nginx/html/
COPY StockFlow.Web/nginx.conf /etc/nginx/conf.d/default.conf
