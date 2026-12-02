# Builds the page, then serves it with nginx, which also forwards /api to the API container.

FROM node:22-alpine AS build
WORKDIR /src
RUN corepack enable

# Install first, so the packages stay cached while only the source changes.
COPY package.json yarn.lock .yarnrc.yml ./
RUN yarn install --immutable

COPY . ./
RUN yarn build

FROM nginx:1.29-alpine
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /src/dist /usr/share/nginx/html
EXPOSE 80
