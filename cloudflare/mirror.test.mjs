import test from "node:test";
import assert from "node:assert/strict";
import worker from "./mirror.mjs";

const name = "ParaDesk-Setup.exe";
const digest = "sha256:ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";
const endpoint = "https://example.com/";
function environment() {
  const values = new Map();
  return { SYNC_TOKEN: "local-test", RELEASES: {
    get(key, type) {
      const value = values.get(key);
      if (!value) return null;
      return type === "json" ? JSON.parse(value) : new Response(value).body;
    },
    put(key, value) { values.set(key, value); }
  }};
}
const upload = (env, tag = "v2.0.0", body = "abc", token = "local-test") =>
  worker.fetch(new Request(endpoint + "sync", {method:"PUT", body, headers:{
    "Content-Length": String(body.length), "Authorization": "Bearer " + token,
    "X-Release-Tag": tag, "X-Release-Digest": digest
  }}), env);
const read = (env, path) => worker.fetch(new Request(endpoint + path), env);

test("deny untrusted writes, prereleases and incorrect file hashes", async () => {
  const env = environment();
  assert.equal((await upload(env, "v2.0.0", "abc", "wrong")).status, 403);
  assert.equal((await upload(env, "v2.0.1-rc")).status, 400);
  assert.equal((await upload(env, "v2.0.0", "bad")).status, 422);
  assert.equal((await read(env, "latest.json")).status, 503);
});

test("serve the last verified package independently of GitHub", async () => {
  const env = environment();
  assert.equal((await upload(env, "v2.0.10")).status, 200);
  assert.equal((await upload(env, "v2.0.9")).status, 409);
  assert.equal((await upload(env, "v2.1.0", "bad")).status, 422);
  const info = await (await read(env, "latest.json")).json();
  assert.equal(info.tag_name, "v2.0.10");
  assert.deepEqual(info.assets, [{ name, state: "uploaded", size: 3, digest }]);
  assert.equal(await (await read(env, name)).text(), "abc");
  assert.equal((await read(env, "other.exe")).status, 404);
});

test("a storage failure cannot replace the published pointer", async () => {
  const env = environment();
  await upload(env);
  env.RELEASES.put = () => { throw new Error("storage error"); };
  await assert.rejects(upload(env,"v2.0.1"), /storage error/);
  assert.equal((await (await read(env, "latest.json")).json()).tag_name, "v2.0.0");
});
