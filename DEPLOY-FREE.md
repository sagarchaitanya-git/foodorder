# Free deployment: Cloudflare Pages + Render + Neon ($0/month)

## 1. Database — Neon (free Postgres)
1. Sign up at neon.tech (GitHub/Google login, no card).
2. Create project `foodorder`, copy the connection string. It looks like:
   `Host=ep-xxx.aws.neon.tech;Database=neondb;Username=...;Password=...;SSL Mode=Require`
   (Use the .NET/Npgsql format from Neon's connection dialog.)

## 2. API — Render (free web service)
1. Push this repo to GitHub first (Render deploys from GitHub).
2. render.com → New → Blueprint → select the repo. It reads `render.yaml`.
3. In the service Environment tab set:
   - `DATABASE_URL` = Neon connection string
   - `CORS_ORIGINS` = your Cloudflare Pages URL (step 3, come back and set it)
   - `Admin__Username`, `Admin__Password` (strong), `Admin__SigningKey` (long random)
4. Deploy. API URL will be like `https://foodorder-api.onrender.com`.
   Test: open `https://foodorder-api.onrender.com/api/menu` — JSON menu = success.
   Note: free service sleeps when idle; first request takes ~30-60s.

## 3. Frontend — Cloudflare Pages (free)
1. First edit one line in `src/Web/src/app/app.ts`: replace
   `https://foodorder-api.onrender.com/api` with your real Render URL. Commit/push.
2. dash.cloudflare.com → Workers & Pages → Create → Pages → Connect to Git → select repo.
3. Build settings:
   - Build command: `cd src/Web && npm install && npm run build`
   - Build output directory: `src/Web/dist/web/browser`
4. Deploy. Site URL like `https://foodorder.pages.dev`.
5. Go back to Render, set `CORS_ORIGINS=https://foodorder.pages.dev`, redeploy API.

## 4. Install on iPhone
Open the Pages URL in **Safari** → Share → **Add to Home Screen**. Done — full-screen app icon.
Android Chrome: menu → Install app.

## Limits of free tier
Render cold start after idle · Neon free storage cap · no custom domain unless you own one (Cloudflare can attach it free).
