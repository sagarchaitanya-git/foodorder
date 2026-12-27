# FoodOrder — Restaurant + Catering (open source)

Free, self-hosted food ordering for a restaurant **and** catering business in one app. MIT licence.

**Stack (latest, economical):** .NET 10 LTS Web API + Angular 22 PWA + SQLite locally / PostgreSQL in production + SignalR live orders. No app-store fees — customers install the PWA from the browser.

## Features
- Restaurant: menu, cart, pickup/delivery checkout, order tracking, live admin board
- Catering: event date/time, guest count, per-person packages, minimum guests, 24h lead time, quote flow, 25% deposit calculation, catering calendar
- Admin: login-protected order board, status updates, menu/package management
- PWA: installable on Android/iOS home screen, offline app shell, cached menu

## Run locally
```bash
# Terminal 1 — API (Swagger at http://localhost:5000)
cd src/Api && dotnet run
# Terminal 2 — Web (http://localhost:4200)
cd src/Web && npm install && npm start
```
Admin dev login: `admin` / `admin123` — **change before deploying** via environment variables `Admin__Username`, `Admin__Password`, `Admin__SigningKey`.

## Production (cheapest)
One small VPS: Docker Compose runs the API; serve the Angular build (`npm run build`) behind Caddy/Nginx with free Let's Encrypt HTTPS. Swap SQLite for PostgreSQL via EF Core provider + connection string.

## Roadmap
Stripe payments/deposits · email/SMS notifications · delivery zones · multi-restaurant · AI menu assistant

## Licence
MIT — see LICENSE.
