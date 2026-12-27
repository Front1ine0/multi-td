// Surum bilgisi ve yama notlarini GitHub Releases'ten ceker.
(function () {
  const REPO = "Front1ine0/multi-td";
  const list = document.getElementById("releases");
  const meta = document.getElementById("download-meta");

  const fmtDate = (iso) =>
    new Date(iso).toLocaleDateString("tr-TR", { day: "numeric", month: "long", year: "numeric" });

  const fmtSize = (b) => (b >= 1 << 30 ? (b / (1 << 30)).toFixed(2) + " GB" : (b / (1 << 20)).toFixed(0) + " MB");

  const esc = (s) => s.replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));

  // Yama notu bicimi (launcher'daki NoteFormatter ile ayni kurallar):
  //   "- metin"                         -> madde
  //   "(metin)" (tamami parantez icinde)  -> kucuk aciklama
  //   altinda bos satir olan satir      -> bolum basligi (buyuk, turuncu)
  //   diger "-" ile baslamayan satirlar -> alt baslik (kalin)
  //   bos satir                         -> bosluk
  const renderNotes = (text) => {
    const lines = text.replace(/\r\n/g, "\n").trim().split("\n");
    return lines
      .map((raw, i) => {
        const line = raw.trim();
        if (!line) return '<div class="n-gap"></div>';
        const bullet = line.match(/^[-*•]\s*(.*)$/);
        if (bullet) return `<div class="n-li">${esc(bullet[1])}</div>`;
        if (/^\([^()]*\)$/.test(line)) return `<div class="n-note">${esc(line)}</div>`;
        if (lines.length === 1) return `<div class="n-p">${esc(line)}</div>`;
        const next = i + 1 < lines.length ? lines[i + 1].trim() : null;
        return next === "" ? `<div class="n-h1">${esc(line)}</div>` : `<div class="n-h2">${esc(line)}</div>`;
      })
      .join("");
  };

  // Her yama notu kapali baslar; sagdaki buton acip kapatir
  list.addEventListener("click", (e) => {
    const btn = e.target.closest(".toggle");
    if (!btn) return;
    const open = btn.getAttribute("aria-expanded") !== "true";
    btn.setAttribute("aria-expanded", open);
    btn.querySelector(".toggle-text").textContent = open ? "Küçült" : "Büyüt";
    document.getElementById(btn.getAttribute("aria-controls")).hidden = !open;
  });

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
              <button type="button" class="toggle" aria-expanded="false" aria-controls="notes-${i}">
                <span class="toggle-text">Büyüt</span><span class="toggle-icon" aria-hidden="true"></span>
              </button>
            </header>
            <div class="body" id="notes-${i}" hidden>${renderNotes(r.body || "Bu sürüm için not yazılmamış.")}</div>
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
