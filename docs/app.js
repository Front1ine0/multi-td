// Surum bilgisi ve yama notlarini GitHub Releases'ten ceker.
(function () {
  const REPO = "Front1ine0/multi-td";
  const list = document.getElementById("releases");
  const meta = document.getElementById("download-meta");

  const fmtDate = (iso) =>
    new Date(iso).toLocaleDateString("tr-TR", { day: "numeric", month: "long", year: "numeric" });

  const fmtSize = (b) => (b >= 1 << 30 ? (b / (1 << 30)).toFixed(2) + " GB" : (b / (1 << 20)).toFixed(0) + " MB");

  const esc = (s) => s.replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));

  fetch(`https://api.github.com/repos/${REPO}/releases?per_page=10`, { headers: { Accept: "application/vnd.github+json" } })
    .then((r) => (r.ok ? r.json() : Promise.reject(r.status)))
    .then((releases) => {
      releases = releases.filter((r) => !r.draft && !r.prerelease);
      if (!releases.length) {
        list.innerHTML = '<p class="muted">Henüz yayınlanmış bir sürüm yok.</p>';
        return;
      }

      const latest = releases[0];
      const zip = latest.assets.find((a) => a.name.toLowerCase().endsWith(".zip"));
      meta.textContent =
        `Son sürüm ${latest.tag_name} · ${fmtDate(latest.published_at)}` +
        (zip ? ` · Oyun boyutu ${fmtSize(zip.size)}` : "") +
        " · Windows 10 / 11";

      list.innerHTML = releases
        .map(
          (r, i) => `
          <article class="release">
            <header>
              <h3>${esc(r.name || r.tag_name)}</h3>
              ${i === 0 ? '<span class="tag">GÜNCEL</span>' : ""}
              <time datetime="${r.published_at}">${fmtDate(r.published_at)}</time>
            </header>
            <div class="body">${esc((r.body || "Bu sürüm için not yazılmamış.").trim())}</div>
          </article>`
        )
        .join("");
    })
    .catch(() => {
      list.innerHTML =
        '<p class="muted">Yama notları şu an yüklenemedi. <a href="https://github.com/' +
        REPO +
        '/releases">GitHub\'da görüntüle</a>.</p>';
    });
})();
