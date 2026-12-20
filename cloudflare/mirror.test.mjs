import test from "node:test";
import assert from "node:assert/strict";
import worker, { manifest, sync } from "./mirror.mjs";

const name = "ParaDesk-Setup.exe";
const asset = { name, state: "uploaded", size: 3,
  digest: "sha256:ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad" };
const release = { tag_name: "v2.0.0", draft: false, prerelease: false, assets: [asset] };

function storage() {
  const values = new Map();
  return {
    get(key, type) {
      const value = values.get(key);
      if (!value) return null;
      return type === "json" ? JSON.parse(value) : new Response(value).body;
    },
    put(key, value) { values.set(key, value); }
  };
}

const upstream = (info, body) => async url => typeof url === "string"
  ? Response.json(info) : new Response(body);
const get = (store, path, method = "GET") =>
  worker.fetch(new Request("https://example.com/" + path, { method }), { RELEASES: store });

test("only a single validated installer on a stable release is eligible", () => {
  for (const changes of [{draft:true}, {prerelease:true}, {tag_name:"v2.0.1-rc"},
    {assets:[asset,asset]}, {assets:[{...asset, size:26*1024*1024}]},
    {assets:[{...asset, digest:null}]}, {assets:[{...asset, name:"test.zip"}]}])
    assert.throws(() => manifest({...release,...changes}));
});

test("serve the last good copy without GitHub, reject a corrupt or older replacement", async () => {
  const store = storage();
  assert.equal((await get(store, name)).status, 503);
  await sync(store, upstream(release, "abc"));
  await sync(store, upstream(release, "unchanged, no download needed"));
  await assert.rejects(sync(store, upstream({...release, tag_name:"v2.0.1"}, "bad")));
  await assert.rejects(sync(store, upstream({...release, tag_name:"v1.9.0"}, "abc")));
  await assert.rejects(sync(store, async () => new Response(null, {status:403})));
  assert.equal((await (await get(store, "latest.json")).json()).tag_name, "v2.0.0");
  assert.equal(await (await get(store, name)).text(), "abc");
  assert.equal((await get(store, name, "POST")).status, 405);
  assert.equal((await get(store, "other.exe")).status, 404);
});

test("reject redirects outside the release hosts", async () => {
  await assert.rejects(sync(storage(), async url => typeof url === "string"
    ? Response.json(release) : Response.redirect("https://example.org/test.exe")), /Unexpected asset host/);
});
