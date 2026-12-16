// Runs against a local copy of the API: `npm run dev` in one terminal, `npm test` in another.
// The local ADMIN_TOKEN comes from .dev.vars (see README).
import test from "node:test";
import assert from "node:assert/strict";
import { randomUUID } from "node:crypto";

const BASE = process.env.API_URL ?? "http://127.0.0.1:8787";
const ADMIN = process.env.ADMIN_TOKEN ?? "local-test-token";
const MAP = `TEST ${Math.floor(Math.random() * 1e9)}`; // Keeps each test run separate.

const run = (extra = {}) => ({
  id: randomUUID(), nickname: "Gloria", country: "TZ", map: MAP,
  difficulty: "OPERATIVE", score: 5000, cores: 3, playedAt: Date.now() - 1000, ...extra,
});
const post = (body, headers = {}) => fetch(`${BASE}/scores`, {
  method: "POST", headers: { "Content-Type": "application/json", ...headers },
  body: typeof body === "string" ? body : JSON.stringify(body),
});
const board = async (query = "") => (await (await fetch(`${BASE}/scores?map=${encodeURIComponent(MAP)}${query}`)).json()).entries;

test("health check answers", async () => {
  assert.deepEqual(await (await fetch(`${BASE}/health`)).json(), { ok: true });
});

test("saves a run and returns it in upper case", async () => {
  const response = await post(run());
  assert.equal(response.status, 201);
  assert.ok((await response.json()).rank >= 1);
  assert.equal((await board())[0].nickname, "GLORIA");
});

test("the same run sent twice is stored once", async () => {
  const same = run({ nickname: "TWICE", score: 4000 });
  assert.equal((await post(same)).status, 201);
  const again = await post(same);
  assert.equal(again.status, 200);
  assert.equal((await again.json()).created, false);
  assert.equal((await board()).filter((entry) => entry.nickname === "TWICE").length, 1);
});

test("orders by score, then cores, then who played first", async () => {
  const now = Date.now();
  await post(run({ nickname: "LATE", score: 9000, cores: 3, playedAt: now - 10 }));
  await post(run({ nickname: "EARLY", score: 9000, cores: 3, playedAt: now - 5000 }));
  await post(run({ nickname: "FEWER", score: 9000, cores: 2, playedAt: now - 9000 }));
  assert.deepEqual((await board("&limit=3")).map((entry) => entry.nickname), ["EARLY", "LATE", "FEWER"]);
});

test("refuses bad data", async () => {
  const bad = [
    { id: "123" }, { nickname: "" }, { nickname: "<>" }, { nickname: "WAYTOOLONGNAME" }, { country: "TZA" },
    { difficulty: "GOD" }, { difficulty: "constructor" }, { score: -1 }, { score: 20001 }, { score: 1.5 }, { score: "5000" },
    { cores: 4 }, { playedAt: 0 }, { map: "<script>" },
  ];
  for (const change of bad) assert.equal((await post(run(change))).status, 400, JSON.stringify(change));
  assert.equal((await post("not json")).status, 400);
  assert.equal((await post("[]")).status, 400);
});

test("SQL in a nickname stays harmless text", async () => {
  await post(run({ nickname: "X'); DROP--", score: 10 }));
  assert.ok((await board()).length > 0);
});

test("only the game's own website gets browser access", async () => {
  const origin = async (value) =>
    (await fetch(`${BASE}/scores`, { headers: { Origin: value } })).headers.get("access-control-allow-origin");
  assert.equal(await origin("https://gloria-robinson.github.io"), "https://gloria-robinson.github.io");
  assert.equal(await origin("https://example.com"), null);
  const preflight = await fetch(`${BASE}/scores`, { method: "OPTIONS", headers: { Origin: "https://gloria-robinson.github.io" } });
  assert.equal(preflight.status, 204);
});

test("deleting needs the admin token", async () => {
  const target = run({ nickname: "REMOVE", score: 1 });
  await post(target);
  const remove = (token) => fetch(`${BASE}/scores/${target.id}`, { method: "DELETE", headers: { Authorization: `Bearer ${token}` } });
  assert.equal((await remove("wrong")).status, 401);
  assert.equal((await remove(ADMIN)).status, 200);
  assert.ok(!(await board("&limit=50")).some((entry) => entry.nickname === "REMOVE"));
});

test("too many uploads in a minute are slowed down", async () => {
  const statuses = [];
  for (let i = 0; i < 70; i++) statuses.push((await post("{}")).status);
  assert.ok(statuses.includes(429));
});
