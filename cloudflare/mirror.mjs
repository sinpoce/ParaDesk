import { timingSafeEqual } from "node:crypto";

const installer = "ParaDesk-Setup.exe";
const maxSize = 25 * 1024 * 1024;
const tagPattern = /^v(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$/;

function authorized(request, secret) {
  if (!secret) return false;
  const encoder = new TextEncoder();
  const supplied = encoder.encode(request.headers.get("Authorization") || "");
  const expected = encoder.encode("Bearer " + secret);
  return supplied.length === expected.length && timingSafeEqual(supplied, expected);
}

function older(tag, previous) {
  const next = tag.slice(1).split(".").map(Number);
  const last = previous.slice(1).split(".").map(Number);
  for (let i = 0; i < next.length; ++i) {
    if (next[i] !== last[i]) return next[i] < last[i];
  }
  return false;
}

// Only the release job holds the upload credential. No Cloudflare account token is needed in GitHub.
async function publish(request, env) {
  if (!authorized(request, env.SYNC_TOKEN)) return new Response(null, {status: 403});
  const tag = request.headers.get("X-Release-Tag");
  const digest = request.headers.get("X-Release-Digest");
  const size = Number(request.headers.get("Content-Length"));
  if (!tagPattern.test(tag) || !/^sha256:[a-f0-9]{64}$/.test(digest) ||
      !Number.isSafeInteger(size) || size <= 0 || size > maxSize)
    return new Response(null, {status: 400});
  const previous = await env.RELEASES.get("latest", "json");
  if (previous && older(tag, previous.tag_name)) return new Response(null, {status: 409});
  const data = await request.arrayBuffer();
  if (data.byteLength !== size) return new Response(null, {status: 400});
  const bytes = new Uint8Array(await crypto.subtle.digest("SHA-256", data));
  const hash = Array.from(bytes, x => x.toString(16).padStart(2, "0")).join("");
  if ("sha256:" + hash !== digest) return new Response(null, {status: 422});

  const next = {
    tag_name: tag, draft: false, prerelease: false,
    html_url: "https://github.com/sinpoce/ParaDesk/releases/tag/" + tag,
    assets: [{ name: installer, state: "uploaded", size, digest }]
  };
  // Publish the pointer only after a verified installer is stored.
  await env.RELEASES.put(digest, data);
  await env.RELEASES.put("latest", JSON.stringify(next));
  return Response.json(next);
}

export default {
  async fetch(request, env) {
    const path = new URL(request.url).pathname;
    if (path === "/sync" && request.method === "PUT") return publish(request, env);
    if (!["GET", "HEAD"].includes(request.method)) return new Response(null, {status: 405});
    if (path !== "/latest.json" && path !== "/" + installer) return new Response(null, {status: 404});
    const latest = await env.RELEASES.get("latest", "json");
    if (!latest) return new Response(null, {status: 503});
    const isHead = request.method === "HEAD";
    if (path === "/latest.json") {
      return new Response(isHead ? null : JSON.stringify(latest), {
        headers: { "Content-Type": "application/json", "Cache-Control": "no-store" }
      });
    }
    const asset = latest.assets[0];
    const body = isHead ? null : await env.RELEASES.get(asset.digest, "stream");
    if (!isHead && !body) return new Response(null, {status: 503});
    return new Response(body, { headers: {
      "Content-Type": "application/octet-stream", "X-Content-Type-Options": "nosniff",
      "Content-Disposition": 'attachment; filename="' + installer + '"',
      "Cache-Control": "no-store", "ETag": '"' + asset.digest + '"'
    }});
  }
};
