(() => {
  // --- C++17 Syntax Highlighter (shared by CodePanel & live IDE) ---
  const escapeHtml = (s) =>
    s.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;");

  const highlightCpp = (source) => {
    const lines = source.replace(/\r\n/g, "\n").split("\n");
    return lines
      .map((line) => {
        const trimmed = line.trimStart();
        if (trimmed.startsWith("#")) {
          return `<span class="code-tok--pre">${escapeHtml(line)}</span>`;
        }

        const commentIdx = line.indexOf("//");
        const codePart = commentIdx >= 0 ? line.slice(0, commentIdx) : line;
        const commentPart = commentIdx >= 0 ? line.slice(commentIdx) : "";

        // Tokenize strings separately so keywords inside strings aren't touched
        const parts = codePart.split(/("(?:[^"\\]|\\.)*")/g);
        const highlightedCode = parts
          .map((part, idx) => {
            if (idx % 2 === 1) {
              return `<span class="code-tok--str">${escapeHtml(part)}</span>`;
            }
            return escapeHtml(part)
              .replace(
                /\b(int|long|double|float|char|bool|void|auto|const|struct|class|vector|string|pair|map|set|unordered_map)\b/g,
                '<span class="code-tok--type">$1</span>'
              )
              .replace(
                /\b(for|while|if|else|switch|case|break|continue|return|using|namespace|std|true|false|nullptr|cin|cout|endl|max|min|sort|lower_bound)\b/g,
                '<span class="code-tok--kw">$1</span>'
              )
              .replace(/\b(\d+(?:\.\d+)?)\b/g, '<span class="code-tok--num">$1</span>');
          })
          .join("");

        const highlightedComment = commentPart
          ? `<span class="code-tok--comment">${escapeHtml(commentPart)}</span>`
          : "";

        return highlightedCode + highlightedComment;
      })
      .join("\n");
  };

  // Static CodePanels
  document.querySelectorAll("[data-code-highlight]").forEach((el) => {
    el.innerHTML = highlightCpp(el.textContent || "");
  });

  // --- Modern Split IDE (Live Syntax Overlay, Gutter, Tab/Shift+Tab, Auto-indent, Zen, Console Tabs) ---
  document.querySelectorAll("[data-ide-shell]").forEach((shell) => {
    const editor = shell.querySelector("[data-ide-input]");
    const overlay = shell.querySelector("[data-ide-highlight]");
    const gutter = shell.querySelector("[data-ide-gutter]");
    const cursorEl = shell.querySelector("[data-ide-cursor]");
    const zenBtn = shell.querySelector("[data-ide-zen]");
    const runBtn = shell.querySelector("[data-ide-run]");
    const stdoutEl = shell.querySelector("[data-ide-stdout]");
    const customInputEl = shell.querySelector("[data-ide-custom-input]");
    const isDemo = shell.getAttribute("data-ide-demo") === "true";

    const consoleTabs = shell.querySelectorAll("[data-console-tab]");
    const consolePanes = shell.querySelectorAll("[data-console-pane]");

    const activateConsoleTab = (tabName) => {
      consoleTabs.forEach((t) =>
        t.classList.toggle("ide-console__tab--active", t.getAttribute("data-console-tab") === tabName)
      );
      consolePanes.forEach((p) =>
        p.classList.toggle("d-none", p.getAttribute("data-console-pane") !== tabName)
      );
    };

    consoleTabs.forEach((tab) => {
      tab.addEventListener("click", () => activateConsoleTab(tab.getAttribute("data-console-tab")));
    });

    if (zenBtn) {
      zenBtn.addEventListener("click", () => {
        const active = shell.classList.toggle("ide-shell--zen");
        zenBtn.setAttribute("aria-pressed", active ? "true" : "false");
        zenBtn.textContent = active ? "Exit Zen" : "Zen";
      });
    }

    if (editor && overlay && gutter) {
      const INDENT = "    ";

      const syncAll = () => {
        const val = editor.value;
        overlay.innerHTML = highlightCpp(val) + "\n";

        const lineCount = Math.max(1, val.split("\n").length);
        if (gutter.childElementCount !== lineCount) {
          const frag = document.createDocumentFragment();
          for (let i = 1; i <= lineCount; i++) {
            const sp = document.createElement("span");
            sp.textContent = String(i);
            frag.appendChild(sp);
          }
          gutter.replaceChildren(frag);
        }

        overlay.scrollTop = editor.scrollTop;
        overlay.scrollLeft = editor.scrollLeft;
        gutter.scrollTop = editor.scrollTop;
      };

      const syncCursor = () => {
        if (!cursorEl) return;
        const before = editor.value.slice(0, editor.selectionStart);
        const lines = before.split("\n");
        cursorEl.textContent = `Ln ${lines.length}, Col ${lines[lines.length - 1].length + 1}`;
      };

      const replaceRange = (start, end, text, newSelStart, newSelEnd) => {
        editor.value = editor.value.slice(0, start) + text + editor.value.slice(end);
        editor.selectionStart = newSelStart;
        editor.selectionEnd = newSelEnd;
        syncAll();
        syncCursor();
      };

      editor.addEventListener("input", () => {
        syncAll();
        syncCursor();
      });

      editor.addEventListener("scroll", () => {
        overlay.scrollTop = editor.scrollTop;
        overlay.scrollLeft = editor.scrollLeft;
        gutter.scrollTop = editor.scrollTop;
      });

      editor.addEventListener("click", syncCursor);
      editor.addEventListener("keyup", syncCursor);

      editor.addEventListener("keydown", (e) => {
        if ((e.ctrlKey || e.metaKey) && e.key === "Enter") {
          e.preventDefault();
          if (runBtn) runBtn.click();
          return;
        }

        if (e.key === "Escape" && shell.classList.contains("ide-shell--zen")) {
          shell.classList.remove("ide-shell--zen");
          if (zenBtn) zenBtn.textContent = "Zen";
          return;
        }

        if (e.key === "Tab") {
          e.preventDefault();
          const start = editor.selectionStart;
          const end = editor.selectionEnd;
          const val = editor.value;

          if (start === end && !e.shiftKey) {
            replaceRange(start, end, INDENT, start + INDENT.length, start + INDENT.length);
            return;
          }

          const lineStart = val.lastIndexOf("\n", start - 1) + 1;
          let lineEnd = val.indexOf("\n", end);
          if (lineEnd === -1) lineEnd = val.length;

          const lines = val.slice(lineStart, lineEnd).split("\n");
          if (e.shiftKey) {
            let removedTotal = 0;
            let removedFirst = 0;
            const updated = lines.map((line, idx) => {
              let remove = 0;
              if (line.startsWith("\t")) remove = 1;
              else {
                while (remove < INDENT.length && line[remove] === " ") remove++;
              }
              if (idx === 0) removedFirst = remove;
              removedTotal += remove;
              return line.slice(remove);
            });
            const newStart = Math.max(lineStart, start - removedFirst);
            const newEnd = Math.max(newStart, end - removedTotal);
            replaceRange(lineStart, lineEnd, updated.join("\n"), newStart, newEnd);
          } else {
            const updated = lines.map((line) => INDENT + line);
            replaceRange(
              lineStart,
              lineEnd,
              updated.join("\n"),
              start + INDENT.length,
              end + lines.length * INDENT.length
            );
          }
          return;
        }

        if (e.key === "Enter") {
          e.preventDefault();
          const start = editor.selectionStart;
          const end = editor.selectionEnd;
          const val = editor.value;
          const lineStart = val.lastIndexOf("\n", start - 1) + 1;
          const leading = val.slice(lineStart, start).match(/^[ \t]*/)?.[0] || "";
          const before = start > 0 ? val[start - 1] : "";
          const after = end < val.length ? val[end] : "";

          if (before === "{" && after === "}") {
            const inserted = "\n" + leading + INDENT + "\n" + leading;
            const caret = start + 1 + leading.length + INDENT.length;
            replaceRange(start, end, inserted, caret, caret);
          } else {
            const extra = before === "{" ? INDENT : "";
            const inserted = "\n" + leading + extra;
            const caret = start + inserted.length;
            replaceRange(start, end, inserted, caret, caret);
          }
        }
      });

      syncAll();
      syncCursor();
    }

    if (runBtn && isDemo) {
      runBtn.addEventListener("click", () => {
        activateConsoleTab("output");
        if (stdoutEl) {
          const inp = customInputEl ? customInputEl.value.trim() : "";
          stdoutEl.textContent = inp
            ? `[StyleGuide Demo] Ran with stdin (${inp.length} chars) -> Output preview ready.`
            : "[StyleGuide Demo] Ran C++17 code cleanly (12 ms).";
        }
      });
    }
  });

  // --- Toast Helper ---
  const showToast = (title, message) => {
    const host = document.querySelector("[data-toast-host]");
    if (!host) return;
    const toast = document.createElement("div");
    toast.className = "cphub-toast";
    toast.innerHTML = `<div class="cphub-toast__title">${escapeHtml(title)}</div><div class="cphub-toast__msg">${escapeHtml(message)}</div>`;
    host.appendChild(toast);
    setTimeout(() => toast.classList.add("cphub-toast--leaving"), 2600);
    setTimeout(() => toast.remove(), 3000);
  };

  // --- Slide-Over File Opener Drawer ---
  const drawer = document.querySelector("[data-file-drawer]");
  if (drawer) {
    const backdrop = drawer.querySelector("[data-file-close]");
    const closeBtns = drawer.querySelectorAll("[data-file-close]");
    const titleEl = drawer.querySelector("[data-drawer-title]");
    const metaEl = drawer.querySelector("[data-drawer-meta]");
    const kindEl = drawer.querySelector("[data-drawer-kind]");
    const imgWrap = drawer.querySelector("[data-drawer-img-wrap]");
    const imgEl = drawer.querySelector("[data-drawer-img]");
    const pdfWrap = drawer.querySelector("[data-drawer-pdf-wrap]");
    const pdfEl = drawer.querySelector("[data-drawer-pdf]");
    const linkWrap = drawer.querySelector("[data-drawer-link-wrap]");
    const linkUrlEl = drawer.querySelector("[data-drawer-link-url]");
    const extBtn = drawer.querySelector("[data-drawer-external]");
    const saveBtn = drawer.querySelector("[data-drawer-save]");
    const zoomBtns = drawer.querySelectorAll("[data-drawer-zoom]");

    let zoomLevel = 0;

    const closeDrawer = () => {
      drawer.classList.remove("file-drawer--open");
      drawer.setAttribute("aria-hidden", "true");
    };

    const setZoom = (lvl) => {
      zoomLevel = Math.max(0, Math.min(2, lvl));
      if (!imgEl) return;
      imgEl.classList.remove("file-drawer__img--zoom-1", "file-drawer__img--zoom-2");
      if (zoomLevel === 1) imgEl.classList.add("file-drawer__img--zoom-1");
      if (zoomLevel === 2) imgEl.classList.add("file-drawer__img--zoom-2");
    };

    zoomBtns.forEach((b) => {
      b.addEventListener("click", () => {
        const mode = b.getAttribute("data-drawer-zoom");
        if (mode === "in") setZoom(zoomLevel + 1);
        else if (mode === "out") setZoom(zoomLevel - 1);
        else setZoom(0);
      });
    });

    closeBtns.forEach((b) => b.addEventListener("click", closeDrawer));
    if (backdrop) backdrop.addEventListener("click", closeDrawer);
    document.addEventListener("keydown", (e) => {
      if (e.key === "Escape" && drawer.classList.contains("file-drawer--open")) closeDrawer();
    });

    if (saveBtn) {
      saveBtn.addEventListener("click", () => {
        showToast("Saved to Notebook", `"${titleEl?.textContent || "Resource"}" added to your saved items.`);
      });
    }

    document.querySelectorAll("[data-file-open]").forEach((trigger) => {
      trigger.addEventListener("click", (e) => {
        e.preventDefault();
        const title = trigger.getAttribute("data-file-title") || "Resource";
        const kind = (trigger.getAttribute("data-file-kind") || "link").toLowerCase();
        const url = trigger.getAttribute("data-file-url") || "#";
        const author = trigger.getAttribute("data-file-author") || "";
        const topic = trigger.getAttribute("data-file-topic") || "";

        if (titleEl) titleEl.textContent = title;
        if (metaEl) metaEl.textContent = [topic, author].filter(Boolean).join(" · ");
        if (kindEl) kindEl.textContent = kind.toUpperCase();
        if (extBtn) extBtn.setAttribute("href", url);

        imgWrap?.classList.add("d-none");
        pdfWrap?.classList.add("d-none");
        linkWrap?.classList.add("d-none");
        setZoom(0);

        if (kind === "image" && imgEl && imgWrap) {
          imgEl.src = url;
          imgEl.alt = title;
          imgWrap.classList.remove("d-none");
        } else if (kind === "pdf" && pdfEl && pdfWrap) {
          pdfEl.setAttribute("src", url);
          pdfWrap.classList.remove("d-none");
        } else if (linkWrap) {
          if (linkUrlEl) linkUrlEl.textContent = url;
          linkWrap.classList.remove("d-none");
        }

        drawer.classList.add("file-drawer--open");
        drawer.setAttribute("aria-hidden", "false");
      });
    });
  }

  // --- Sticky Note Pad (autosave feedback) ---
  document.querySelectorAll("[data-sticky-note]").forEach((pad) => {
    const textarea = pad.querySelector("[data-sticky-input]");
    const status = pad.querySelector("[data-sticky-status]");
    if (!textarea || !status) return;
    let timer;
    textarea.addEventListener("input", () => {
      status.textContent = "Saving...";
      clearTimeout(timer);
      timer = setTimeout(() => {
        status.textContent = "Saved";
      }, 450);
    });
  });

  // --- Split Calendar Workbench (day selection & mode tabs) ---
  document.querySelectorAll("[data-calendar-wb]").forEach((cal) => {
    const days = cal.querySelectorAll("[data-cal-day]");
    const events = cal.querySelectorAll("[data-cal-event]");
    const tabs = cal.querySelectorAll("[data-cal-tab]");
    const heading = cal.querySelector("[data-cal-day-label]");
    const emptyMsg = cal.querySelector("[data-cal-empty]");

    let selectedDate = cal.getAttribute("data-cal-selected") || "";
    let activeMode = "all";

    const applyFilter = () => {
      let visibleCount = 0;
      events.forEach((ev) => {
        const d = ev.getAttribute("data-cal-event-date");
        const m = (ev.getAttribute("data-cal-event-mode") || "").toLowerCase();
        const g = ev.getAttribute("data-cal-event-going") === "true";

        const dateOk = !selectedDate || d === selectedDate;
        const modeOk =
          activeMode === "all" ||
          (activeMode === "online" && m === "online") ||
          (activeMode === "onsite" && m === "onsite") ||
          (activeMode === "mine" && g);

        const show = dateOk && modeOk;
        ev.classList.toggle("d-none", !show);
        if (show) visibleCount++;
      });
      if (emptyMsg) emptyMsg.classList.toggle("d-none", visibleCount > 0);
    };

    days.forEach((dayBtn) => {
      dayBtn.addEventListener("click", () => {
        days.forEach((d) => d.classList.remove("calendar-day--selected"));
        dayBtn.classList.add("calendar-day--selected");
        selectedDate = dayBtn.getAttribute("data-cal-day") || "";
        if (heading) heading.textContent = dayBtn.getAttribute("data-cal-label") || selectedDate;
        applyFilter();
      });
    });

    tabs.forEach((tab) => {
      tab.addEventListener("click", () => {
        tabs.forEach((t) => t.classList.remove("segmented-tab--active"));
        tab.classList.add("segmented-tab--active");
        activeMode = tab.getAttribute("data-cal-tab") || "all";
        applyFilter();
      });
    });

    applyFilter();
  });

  // --- Interactive CheckQuestion ---
  document.querySelectorAll("[data-check-question]").forEach((box) => {
    const options = box.querySelectorAll("[data-check-option]");
    options.forEach((btn) => {
      btn.addEventListener("click", () => {
        options.forEach((o) => o.classList.remove("check-question__option--selected"));
        btn.classList.add("check-question__option--selected");
      });
    });
  });

  // --- Interactive Transparent Mascots (eye tracking + click cheer + switcher) ---
  const mascotEls = document.querySelectorAll("[data-mascot-interactive]");
  if (mascotEls.length > 0) {
    window.addEventListener("mousemove", (e) => {
      mascotEls.forEach((el) => {
        const pupil = el.querySelector("[data-mascot-pupil]");
        if (!pupil) return;
        const rect = el.getBoundingClientRect();
        const cx = rect.left + rect.width / 2;
        const cy = rect.top + rect.height / 2;
        const dx = Math.max(-1, Math.min(1, (e.clientX - cx) / 180));
        const dy = Math.max(-1, Math.min(1, (e.clientY - cy) / 180));
        pupil.setAttribute("transform", `translate(${(dx * 2.3).toFixed(2)}, ${(dy * 2.0).toFixed(2)})`);
      });
    });

    mascotEls.forEach((el) => {
      const cheer = () => {
        el.classList.remove("is-cheering");
        void el.offsetWidth;
        el.classList.add("is-cheering");
        setTimeout(() => el.classList.remove("is-cheering"), 950);
      };
      el.addEventListener("click", cheer);
      el.addEventListener("keydown", (e) => {
        if (e.key === "Enter" || e.key === " ") {
          e.preventDefault();
          cheer();
        }
      });
    });
  }

  document.querySelectorAll("[data-mascot-switcher]").forEach((sw) => {
    const buttons = sw.querySelectorAll("[data-mascot-pick]");
    const panels = sw.querySelectorAll("[data-mascot-slot]");
    const nameEl = sw.querySelector("[data-mascot-name]");
    const lineEl = sw.querySelector("[data-mascot-line]");
    buttons.forEach((btn) => {
      btn.addEventListener("click", () => {
        const target = btn.getAttribute("data-mascot-pick");
        buttons.forEach((b) => b.classList.remove("mascot-pick--active"));
        btn.classList.add("mascot-pick--active");
        panels.forEach((p) => p.classList.toggle("d-none", p.getAttribute("data-mascot-slot") !== target));
        if (nameEl) nameEl.textContent = btn.getAttribute("data-mascot-title") || "";
        if (lineEl) lineEl.textContent = btn.getAttribute("data-mascot-caption") || "";
      });
    });
  });

  // --- Community Composer, Helpful Vote, Comments Toggle & Toast Triggers ---
  document.querySelectorAll("[data-community-composer]").forEach((comp) => {
    const input = comp.querySelector("[data-composer-input]");
    const kinds = comp.querySelectorAll("[data-composer-kind]");
    kinds.forEach((btn) => {
      btn.addEventListener("click", () => {
        kinds.forEach((b) => b.classList.remove("composer__kind--active"));
        btn.classList.add("composer__kind--active");
        if (input) input.setAttribute("placeholder", btn.getAttribute("data-composer-placeholder") || "");
      });
    });
  });

  document.querySelectorAll("[data-post-card]").forEach((card) => {
    const helpBtn = card.querySelector("[data-helpful-btn]");
    const helpNum = card.querySelector("[data-helpful-num]");
    if (helpBtn && helpNum) {
      const base = parseInt(helpBtn.getAttribute("data-helpful-count") || "0", 10);
      helpBtn.addEventListener("click", () => {
        const voted = helpBtn.classList.toggle("post-action--active");
        helpBtn.setAttribute("aria-pressed", voted ? "true" : "false");
        helpNum.textContent = String(voted ? base + 1 : base);
      });
    }

    const toggleBtn = card.querySelector("[data-comments-toggle]");
    const panel = card.querySelector("[data-comments-panel]");
    if (toggleBtn && panel) {
      toggleBtn.addEventListener("click", () => {
        const hidden = panel.classList.toggle("d-none");
        toggleBtn.setAttribute("aria-expanded", hidden ? "false" : "true");
      });
    }
  });

  document.querySelectorAll("[data-toast-trigger]").forEach((btn) => {
    btn.addEventListener("click", () => {
      showToast(
        btn.getAttribute("data-toast-title") || "Updated",
        btn.getAttribute("data-toast-msg") || ""
      );
    });
  });

  // --- Navbar Expandable Search & Global '/' shortcut ---
  const searchCollapse = document.querySelector("[data-navbar-search-collapse]");
  const searchToggle = document.querySelector("[data-navbar-search-toggle]");
  const searchInput = document.querySelector("[data-navbar-search]");

  const focusSearchInput = () => {
    if (!searchInput) return;
    requestAnimationFrame(() => searchInput.focus());
  };

  if (searchCollapse && searchInput) {
    searchCollapse.addEventListener("shown.bs.collapse", focusSearchInput);

    document.addEventListener("keydown", (e) => {
      if (e.key === "Escape" && searchCollapse.classList.contains("show")) {
        window.bootstrap?.Collapse?.getOrCreateInstance(searchCollapse).hide();
        searchToggle?.focus();
      }
    });
  }

  if (searchInput) {
    window.addEventListener(
      "keydown",
      (e) => {
        if (e.key !== "/" || e.ctrlKey || e.metaKey || e.altKey || e.isComposing) return;
        const active = document.activeElement;
        const tag = active?.tagName;
        if (tag === "INPUT" || tag === "TEXTAREA" || tag === "SELECT" || active?.isContentEditable) return;
        e.preventDefault();

        const toggleVisible = searchToggle && getComputedStyle(searchToggle).display !== "none";
        if (toggleVisible && searchCollapse && !searchCollapse.classList.contains("show")) {
          window.bootstrap?.Collapse?.getOrCreateInstance(searchCollapse).show();
          return;
        }
        focusSearchInput();
      },
      { capture: true }
    );
  }
})();
