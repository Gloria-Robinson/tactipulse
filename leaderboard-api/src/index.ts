/**
 * TactiPulse shared leaderboard: Cloudflare Worker + D1.
 *
 *   GET    /health
 *   GET    /scores?limit=10&map=TOKYO   top runs, best first
 *   POST   /scores                      save one run, returns its rank
 *   DELETE /scores/:id                  remove an entry (Authorization: Bearer ADMIN_TOKEN)
 */
interface Env {
  DB: D1Database;
  ALLOWED_ORIGINS: string;
  ADMIN_TOKEN?: string;
}

interface Run {
  id: string;
  nickname: string;
  country: string;
  map: string;
  difficulty: string;
  score: number;
  cores: number;
  playedAt: number;
}

const MAX_BODY_BYTES = 2_000;
const MAX_LIMIT = 50;
const UPLOADS_PER_MINUTE = 30; // A whole booth shares one IP address, so this is generous.
const ARENAS = 3;

/** Highest believable score per difficulty. Keep in step with TactiPulseScoring.cs. */
const MAX_SCORE: Record<string, number> = { RECRUIT: 15_000, OPERATIVE: 20_000, ELITE: 30_000 };

const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/;

export default {
  async fetch(request: Request, env: Env): Promise<Response> {
    const cors = corsHeaders(request, env);
    if (request.method === "OPTIONS") return new Response(null, { status: 204, headers: cors });
    try {
      return await route(request, env, cors);
    } catch (error) {
      if (error instanceof BadRequest) return json({ error: error.message }, 400, cors);
      console.error(error);
      return json({ error: "Server error" }, 500, cors);
    }
  },

  async scheduled(_event: ScheduledController, env: Env): Promise<void> {
    await env.DB.prepare("DELETE FROM rate_limits WHERE minute < ?").bind(currentMinute() - 60).run();
  },
} satisfies ExportedHandler<Env>;

async function route(request: Request, env: Env, cors: HeadersInit): Promise<Response> {
  const url = new URL(request.url);
  const path = url.pathname.replace(/\/+$/, "") || "/";

  if (request.method === "GET" && (path === "/" || path === "/health")) return json({ ok: true }, 200, cors);
  if (request.method === "GET" && path === "/scores") return json(await topScores(url, env), 200, cors);
  if (request.method === "POST" && path === "/scores") return saveScore(request, env, cors);

  const remove = path.match(/^\/scores\/([^/]+)$/);
  if (request.method === "DELETE" && remove) return deleteScore(request, env, remove[1], cors);
  return json({ error: "Not found" }, 404, cors);
}

async function topScores(url: URL, env: Env) {
  const asked = Number.parseInt(url.searchParams.get("limit") ?? "10", 10);
  const limit = Math.min(MAX_LIMIT, Math.max(1, Number.isFinite(asked) ? asked : 10));
  const map = (url.searchParams.get("map") ?? "").trim().toUpperCase();
  const columns = "id, nickname, country, map, difficulty, score, cores, played_at AS playedAt";
  const order = "ORDER BY score DESC, cores DESC, played_at ASC LIMIT ?";
  const query = map
    ? env.DB.prepare(`SELECT ${columns} FROM scores WHERE map = ? ${order}`).bind(map, limit)
    : env.DB.prepare(`SELECT ${columns} FROM scores ${order}`).bind(limit);
  const { results } = await query.all<Run>();
  return { entries: results };
}

async function saveScore(request: Request, env: Env, cors: HeadersInit): Promise<Response> {
  if (!(await underRateLimit(request, env))) {
    return json({ error: "Too many uploads, try again in a minute" }, 429, { ...cors, "Retry-After": "60" });
  }
  const run = readRun(await readBody(request));
  const inserted = await env.DB.prepare(
    `INSERT INTO scores (id, nickname, country, map, difficulty, score, cores, played_at, created_at)
     VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?) ON CONFLICT (id) DO NOTHING`,
  )
    .bind(run.id, run.nickname, run.country, run.map, run.difficulty, run.score, run.cores, run.playedAt, Date.now())
    .run();

  const ahead = await env.DB.prepare(
    `SELECT COUNT(*) AS n FROM scores
     WHERE score > ?1 OR (score = ?1 AND cores > ?2) OR (score = ?1 AND cores = ?2 AND played_at < ?3)`,
  )
    .bind(run.score, run.cores, run.playedAt)
    .first<{ n: number }>();
  const created = inserted.meta.changes > 0;
  return json({ id: run.id, rank: (ahead?.n ?? 0) + 1, created }, created ? 201 : 200, cors);
}

async function deleteScore(request: Request, env: Env, id: string, cors: HeadersInit): Promise<Response> {
  const token = request.headers.get("Authorization")?.replace(/^Bearer /, "") ?? "";
  if (!env.ADMIN_TOKEN || !(await sameText(token, env.ADMIN_TOKEN))) return json({ error: "Not allowed" }, 401, cors);
  const result = await env.DB.prepare("DELETE FROM scores WHERE id = ?").bind(id).run();
  return result.meta.changes > 0 ? json({ deleted: id }, 200, cors) : json({ error: "Not found" }, 404, cors);
}

// ----- Validation -----

class BadRequest extends Error {}

async function readBody(request: Request): Promise<Record<string, unknown>> {
  const text = await request.text();
  if (text.length > MAX_BODY_BYTES) throw new BadRequest("Body is too large");
  let body: unknown;
  try {
    body = JSON.parse(text);
  } catch {
    throw new BadRequest("Body must be JSON");
  }
  if (typeof body !== "object" || body === null || Array.isArray(body)) throw new BadRequest("Body must be a JSON object");
  return body as Record<string, unknown>;
}

function readRun(body: Record<string, unknown>): Run {
  const id = text(body.id).toLowerCase();
  if (!UUID.test(id)) throw new BadRequest("id must be a UUID");

  // Letters from any language, digits, spaces and a few marks; nothing that could be markup.
  const nickname = text(body.nickname).toUpperCase().replace(/[^\p{L}\p{M}\p{N} ._-]/gu, "").replace(/\s+/g, " ").trim();
  if (!nickname || [...nickname].length > 12) throw new BadRequest("nickname must be 1 to 12 letters or digits");

  const country = text(body.country).toUpperCase();
  if (country && !/^[A-Z]{2}$/.test(country)) throw new BadRequest("country must be a 2-letter code or empty");

  const map = text(body.map).toUpperCase();
  if (!/^[A-Z0-9 ]{1,24}$/.test(map)) throw new BadRequest("map is not valid");

  const difficulty = text(body.difficulty).toUpperCase();
  if (!Object.hasOwn(MAX_SCORE, difficulty)) throw new BadRequest("difficulty is not valid");

  const cores = integer(body.cores, "cores", 0, ARENAS);
  const score = integer(body.score, "score", 0, MAX_SCORE[difficulty]);

  // An offline booth can upload late, but not from the future.
  const now = Date.now();
  const playedAt = Math.min(now, integer(body.playedAt, "playedAt", Date.UTC(2026, 0, 1), now + 86_400_000));
  return { id, nickname, country, map, difficulty, score, cores, playedAt };
}

function text(value: unknown): string {
  return typeof value === "string" ? value.trim() : "";
}

function integer(value: unknown, name: string, min: number, max: number): number {
  if (typeof value !== "number" || !Number.isInteger(value) || value < min || value > max) {
    throw new BadRequest(`${name} must be a whole number from ${min} to ${max}`);
  }
  return value;
}

// ----- Helpers -----

const currentMinute = () => Math.floor(Date.now() / 60_000);

async function underRateLimit(request: Request, env: Env): Promise<boolean> {
  const minute = currentMinute();
  const bucket = await sha256(`${request.headers.get("CF-Connecting-IP") ?? "local"}|${minute}`);
  const row = await env.DB.prepare(
    `INSERT INTO rate_limits (bucket, minute, hits) VALUES (?, ?, 1)
     ON CONFLICT (bucket) DO UPDATE SET hits = hits + 1 RETURNING hits`,
  )
    .bind(bucket, minute)
    .first<{ hits: number }>();
  return (row?.hits ?? 1) <= UPLOADS_PER_MINUTE;
}

async function sha256(value: string): Promise<string> {
  const digest = await crypto.subtle.digest("SHA-256", new TextEncoder().encode(value));
  return [...new Uint8Array(digest)].map((byte) => byte.toString(16).padStart(2, "0")).join("");
}

/** Compare hashes so the time taken says nothing about the real token. */
async function sameText(a: string, b: string): Promise<boolean> {
  const [left, right] = await Promise.all([sha256(a), sha256(b)]);
  let difference = 0;
  for (let i = 0; i < left.length; i++) difference |= left.charCodeAt(i) ^ right.charCodeAt(i);
  return difference === 0;
}

function corsHeaders(request: Request, env: Env): Record<string, string> {
  const origin = request.headers.get("Origin") ?? "";
  const allowed = env.ALLOWED_ORIGINS.split(",").map((item) => item.trim());
  const headers: Record<string, string> = { Vary: "Origin" };
  if (!allowed.includes(origin)) return headers;
  return {
    ...headers,
    "Access-Control-Allow-Origin": origin,
    "Access-Control-Allow-Methods": "GET, POST, OPTIONS",
    "Access-Control-Allow-Headers": "Content-Type",
    "Access-Control-Max-Age": "86400",
  };
}

function json(body: unknown, status: number, headers: HeadersInit): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { ...headers, "Content-Type": "application/json; charset=utf-8", "Cache-Control": "no-store" },
  });
}
