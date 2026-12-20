const repository = "sinpoce/ParaDesk";
const installer = "ParaDesk-Setup.exe";
const api = "https://api.github.com/repos/" + repository + "/releases/latest";
const releases = "https://github.com/" + repository + "/releases";
const headers = { "User-Agent": "ParaDesk-Update-Mirror" };
const maxSize = 25 * 1024 * 1024;

export function manifest(release) {
  const tag = release.tag_name;
  if (release.draft !== false || release.prerelease !== false || !/^v(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$/.test(tag))
    throw new Error("Not a stable release");
  const matches = release.assets.filter(a => a.name === installer);
  const asset = matches[0];
  if (matches.length !== 1 || asset.state !== "uploaded" || !Number.isSafeInteger(asset.size) ||
      asset.size <= 0 || asset.size > maxSize || !/^sha256:[a-f0-9]{64}$/.test(asset.digest))
    throw new Error("No verified installer in release");
  return {
    tag_name: tag, draft: false, prerelease: false, html_url: releases + "/tag/" + tag,
    assets: [{ name: installer, state: "uploaded", size: asset.size, digest: asset.digest }]
  };
}

async function getInstaller(tag, request) {
  let url = new URL(releases + "/download/" + tag + "/" + installer);
  for (let i = 0; i < 5; i++) {
    if (!["https://github.com", "https://release-assets.githubusercontent.com",
          "https://objects.githubusercontent.com"].includes(url.origin) || url.username || url.password)
      throw new Error("Unexpected asset host");
    const res = await request(url, { headers, redirect: "manual" });
    if (res.status === 200) return res;
    await res.body?.cancel();
    if (![301, 302, 303, 307, 308].includes(res.status) || !res.headers.has("Location"))
      throw new Error("Asset request failed: " + res.status);
    url = new URL(res.headers.get("Location"), url);
  }
  throw new Error("Too many asset redirects");
}

// The timer and the first request use the same fixed upstream. No public uploads or URL input.
export async function sync(store, request = fetch) {
  const response = await request(api, { headers, redirect: "manual" });
  if (response.status !== 200) throw new Error("Release request failed: " + response.status);
  const next = manifest(await response.json());
  const previous = await store.get("latest", "json");
  const asset = next.assets[0];
  if (next.tag_name === previous?.tag_name && asset.digest === previous.assets[0].digest) return previous;
  if (previous && next.tag_name.localeCompare(previous.tag_name, "en", { numeric: true }) < 0)
    throw new Error("Refusing a version rollback");
  const download = await getInstaller(next.tag_name, request);
  const length = download.headers.get("Content-Length");
  if (length !== null && Number(length) !== asset.size) throw new Error("Unexpected file length");
  const data = await download.arrayBuffer();
  if (data.byteLength !== asset.size) throw new Error("Incomplete file");
  const bytes = new Uint8Array(await crypto.subtle.digest("SHA-256", data));
  const hash = Array.from(bytes, x => x.toString(16).padStart(2, "0")).join("");
  if ("sha256:" + hash !== asset.digest) throw new Error("Installer hash mismatch");
  // Leave the last working version untouched if download or verification fails.
  await store.put(asset.digest, data);
  await store.put("latest", JSON.stringify(next));
  return next;
}

export default {
  async scheduled(event, env) {
    await sync(env.RELEASES);
  },
  async fetch(request, env) {
    if (!["GET", "HEAD"].includes(request.method)) return new Response(null, { status: 405 });
    const path = new URL(request.url).pathname;
    if (path !== "/latest.json" && path !== "/" + installer) return new Response(null, { status: 404 });
    let latest = await env.RELEASES.get("latest", "json");
    if (!latest && path === "/latest.json" && !isBootstrapping) {
      isBootstrapping = true;
      try { latest = await sync(env.RELEASES); }
      catch (error) { console.error("Mirror bootstrap failed", error.message); }
      finally { isBootstrapping = false; }
    }
    if (!latest) return new Response(null, { status: 503 });
    const isHead = request.method === "HEAD";
    if (path === "/latest.json") {
      return new Response(isHead ? null : JSON.stringify(latest), {
        headers: { "Content-Type": "application/json", "Cache-Control": "no-store" }
      });
    }
    const asset = latest.assets[0];
    const body = isHead ? null : await env.RELEASES.get(asset.digest, "stream");
    if (!isHead && !body) return new Response(null, { status: 503 });
    return new Response(body, { headers: {
      "Content-Type": "application/octet-stream", "X-Content-Type-Options": "nosniff",
      "Content-Disposition": 'attachment; filename="' + installer + '"',
      "Cache-Control": "no-store", "ETag": '"' + asset.digest + '"'
    }});
  }
};

let isBootstrapping = false;
