FROM node:22-alpine

WORKDIR /app
COPY package.json ./
COPY src ./src
COPY keys ./keys
COPY pricing.json releases.json ./

# Data and keys are expected as volumes; SQLite file defaults to /app/data
ENV HOST=0.0.0.0 PORT=8787 DB_PATH=/app/data/licenses.db \
    PRIVATE_KEY_PATH=/app/keys/license-private-key.pem \
    PUBLIC_KEY_PATH=/app/keys/license-public-key.pem

RUN mkdir -p /app/data && chown -R node:node /app
USER node

EXPOSE 8787
CMD ["node", "src/server.js"]
