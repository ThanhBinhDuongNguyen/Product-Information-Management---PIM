FROM node:24-bookworm-slim AS deps
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci

FROM node:24-bookworm-slim AS build
WORKDIR /app
ENV NEXT_TELEMETRY_DISABLED=1
ARG NEXT_PUBLIC_PIM_MODE=api
ARG PIM_BACKEND_URL=http://backend:8080
ARG NEXT_PUBLIC_PIM_LEGAL_ENTITY=DEMO-ENTITY
ARG NEXT_PUBLIC_PIM_SHOP=SHOP-DEMO
ENV NEXT_PUBLIC_PIM_MODE=$NEXT_PUBLIC_PIM_MODE PIM_BACKEND_URL=$PIM_BACKEND_URL
ENV NEXT_PUBLIC_PIM_LEGAL_ENTITY=$NEXT_PUBLIC_PIM_LEGAL_ENTITY NEXT_PUBLIC_PIM_SHOP=$NEXT_PUBLIC_PIM_SHOP
COPY --from=deps /app/node_modules ./node_modules
COPY . .
RUN npm run build

FROM node:24-bookworm-slim AS runtime
WORKDIR /app
ENV NODE_ENV=production NEXT_TELEMETRY_DISABLED=1 HOSTNAME=0.0.0.0 PORT=3000 NEXT_PUBLIC_PIM_MODE=api PIM_BACKEND_URL=http://backend:8080
COPY package.json package-lock.json ./
COPY --from=deps /app/node_modules ./node_modules
RUN npm prune --omit=dev
COPY --from=build /app/.next ./.next
COPY --from=build /app/public ./public
COPY --from=build /app/next.config.ts ./next.config.ts
USER node
EXPOSE 3000
CMD ["npm", "run", "start", "--", "--hostname", "0.0.0.0", "--port", "3000"]
