# TactiPulse leaderboard API

A small shared leaderboard for the game: one Cloudflare Worker and one D1 (SQLite) database, both on Cloudflare's free plan. The game still keeps its own local leaderboard, so a booth works without internet.

## Put it online (about 5 minutes)

You need a free [Cloudflare account](https://dash.cloudflare.com/sign-up) and Node.js 22.19 or newer. From this folder:

```bash
npm install
npx wrangler login                  # opens the browser, sign in and allow
npx wrangler d1 create tactipulse   # prints a database_id
```

Paste that `database_id` into `wrangler.jsonc`, then:

```bash
npm run db:migrate                  # creates the tables
npm run deploy                      # prints your API address, ending in .workers.dev
npx wrangler secret put ADMIN_TOKEN # choose a long password, used only to delete entries
```

Open `<your address>/health`. It should show `{"ok":true}`.

If the game moves to another website, add that address to `ALLOWED_ORIGINS` in `wrangler.jsonc` and deploy again.

## Endpoints

| Request | What it does |
| --- | --- |
| `GET /scores?limit=10` | Top runs. Add `&map=HANGAR 9` for one map. |
| `POST /scores` | Saves a run and returns its rank |
| `DELETE /scores/:id` | Removes an entry. Needs `Authorization: Bearer <ADMIN_TOKEN>` |

```json
{
  "id": "0b8f0a52-6f0e-4d0e-9d53-0d8d5f1f7a11",
  "nickname": "GLORIA",
  "country": "TZ",
  "map": "STONE TOWN",
  "difficulty": "OPERATIVE",
  "score": 5120,
  "cores": 3,
  "playedAt": 1797433200000
}
```

Sending the same `id` twice stores it once, so the game can safely retry after losing its connection.

## Test it on your computer

```bash
echo 'ADMIN_TOKEN=local-test-token' > .dev.vars
npm run dev        # first terminal
npm test           # second terminal
```

## Good to know

- Scores come from the player's browser, so a determined person could send a fake one. The API blocks impossible scores and floods, and you can delete entries, but it is not cheat-proof.
- Nicknames are public. No email, IP address or other personal data is stored.
- `MAX_SCORE` in `src/index.ts` must stay in step with `TactiPulseScoring.cs`.
