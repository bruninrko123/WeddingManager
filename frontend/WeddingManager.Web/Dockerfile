FROM node:22-alpine AS build
WORKDIR /app

COPY package.json package-lock.json ./
RUN npm ci

COPY . .
RUN npm run build

FROM nginx:alpine AS runtime
ENV PORT=80 \
    API_URL=http://api:8080 \
    FRONTEND_URL=http://localhost:8080 \
    NGINX_ENVSUBST_FILTER="^(PORT|API_URL|FRONTEND_URL)$"
COPY nginx.conf /etc/nginx/templates/default.conf.template
COPY --from=build /app/dist/WeddingManager.Web/browser /usr/share/nginx/html

EXPOSE 80
CMD ["nginx", "-g", "daemon off;"]
