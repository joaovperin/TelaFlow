(() => {
  const PIX_KEY = "81bed730-e279-4074-bcff-2162ac9391f9";

  // Ano atual no rodapé
  const yearEl = document.getElementById("current-year");
  if (yearEl) {
    yearEl.textContent = String(new Date().getFullYear());
  }

  // Botão "Copiar Pix" em 1 clique com fallback seguro
  const pixBtn = document.getElementById("copy-pix-btn");
  const pixBtnLabel = document.getElementById("copy-pix-label");
  const pixBox = document.getElementById("pix-box");
  let resetTimer = null;

  if (pixBtn && pixBtnLabel && pixBox) {
    pixBtn.addEventListener("click", async () => {
      pixBox.hidden = false;
      try {
        if (navigator.clipboard && navigator.clipboard.writeText) {
          await navigator.clipboard.writeText(PIX_KEY);
          pixBtn.classList.add("copied");
          pixBtnLabel.textContent = "Chave Pix copiada!";
          clearTimeout(resetTimer);
          resetTimer = setTimeout(() => {
            pixBtn.classList.remove("copied");
            pixBtnLabel.textContent = "Copiar Pix";
          }, 2600);
        }
      } catch {
        // Fallback: a chave já está visível e selecionável em #pix-box
      }
    });
  }

  // Lightbox simples para ampliar screenshots
  const lightbox = document.getElementById("lightbox");
  const lightboxImg = document.getElementById("lightbox-img");
  const lightboxCaption = document.getElementById("lightbox-caption");
  const lightboxClose = document.getElementById("lightbox-close");

  function closeLightbox() {
    if (!lightbox) return;
    lightbox.hidden = true;
    document.body.style.overflow = "";
  }

  document.querySelectorAll("[data-lightbox-src]").forEach((trigger) => {
    trigger.addEventListener("click", () => {
      if (!lightbox || !lightboxImg || !lightboxCaption) return;
      const img = trigger.querySelector("img");
      lightboxImg.src = img ? img.currentSrc || img.src : trigger.getAttribute("data-lightbox-src");
      lightboxImg.alt = trigger.getAttribute("data-lightbox-alt") || "";
      lightboxCaption.textContent = trigger.getAttribute("data-lightbox-caption") || "";
      lightbox.hidden = false;
      document.body.style.overflow = "hidden";
      if (lightboxClose) lightboxClose.focus();
    });
  });

  if (lightboxClose) {
    lightboxClose.addEventListener("click", closeLightbox);
  }
  if (lightbox) {
    lightbox.addEventListener("click", (event) => {
      if (event.target === lightbox) closeLightbox();
    });
  }
  document.addEventListener("keydown", (event) => {
    if (event.key === "Escape" && lightbox && !lightbox.hidden) {
      closeLightbox();
    }
  });

  // Atualiza rótulo da versão com a última release estável (falha silenciosa se offline/rate-limit)
  fetch("https://api.github.com/repos/joaovperin/TelaFlow/releases/latest", {
    headers: { Accept: "application/vnd.github+json" }
  })
    .then((res) => (res.ok ? res.json() : null))
    .then((data) => {
      if (!data || typeof data.tag_name !== "string" || !/^v\d+\.\d+\.\d+$/.test(data.tag_name)) {
        return;
      }
      document.querySelectorAll("[data-latest-version]").forEach((el) => {
        el.textContent = data.tag_name;
      });
    })
    .catch(() => {});
})();
