(() => {
  const initSlideDeck = (rootSelector, slideAttr, prevSel, nextSel, finishSel, counterSel) => {
    document.querySelectorAll(rootSelector).forEach((deck) => {
      const slides = Array.from(deck.querySelectorAll(`[${slideAttr}]`));
      if (slides.length === 0) return;

      const dots = Array.from(deck.querySelectorAll("[data-story-dot]"));
      const hudCounter = deck.querySelector(counterSel);
      let index = 0;

      const render = () => {
        slides.forEach((s, i) => {
          const active = i === index;
          s.classList.toggle("d-none", !active);
          if (active) {
            s.querySelectorAll(".kids-anim-pop, .kids-anim-slide-left, .kids-anim-slide-right").forEach((el) => {
              el.classList.remove("kids-anim-replay");
              void el.offsetWidth;
              el.classList.add("kids-anim-replay");
            });

            const prevBtn = s.querySelector(prevSel);
            const nextBtn = s.querySelector(nextSel);
            const finishEl = s.querySelector(finishSel);
            const atEnd = index === slides.length - 1;

            if (prevBtn) prevBtn.disabled = index === 0;
            if (nextBtn) nextBtn.classList.toggle("d-none", atEnd);
            if (finishEl) finishEl.classList.toggle("d-none", !atEnd);
          }
        });

        if (hudCounter) hudCounter.textContent = `${index + 1} / ${slides.length}`;

        dots.forEach((d, i) => {
          d.classList.toggle("is-active", i === index);
          d.classList.toggle("is-done", i < index);
        });
      };

      deck.addEventListener("click", (e) => {
        const target = e.target;
        if (!(target instanceof Element)) return;

        if (target.closest(prevSel)) {
          if (index > 0) {
            index--;
            render();
          }
          return;
        }

        if (target.closest(nextSel)) {
          if (index < slides.length - 1) {
            index++;
            render();
          }
          return;
        }

        const dot = target.closest("[data-story-dot]");
        if (dot) {
          const dotIdx = parseInt(dot.getAttribute("data-story-dot") || "0", 10);
          if (!Number.isNaN(dotIdx) && dotIdx >= 0 && dotIdx < slides.length) {
            index = dotIdx;
            render();
          }
        }
      });

      deck.addEventListener("keydown", (e) => {
        if (e.target && (e.target.tagName === "TEXTAREA" || e.target.tagName === "INPUT")) return;
        if (e.key === "ArrowRight") {
          if (index < slides.length - 1) {
            index++;
            render();
          }
        } else if (e.key === "ArrowLeft") {
          if (index > 0) {
            index--;
            render();
          }
        }
      });

      render();
    });
  };

  initSlideDeck("[data-story-deck]", "data-story-slide", "[data-story-prev]", "[data-story-next]", "[data-story-finish]", "[data-story-counter]");
  initSlideDeck("[data-scene-player]", "data-scene-beat", "[data-scene-prev]", "[data-scene-next]", "[data-scene-finish]", "[data-scene-counter]");

  // --- Manuscript Note Save ---
  document.querySelectorAll("[data-kids-note-form]").forEach((wrap) => {
    const form = wrap.querySelector("form");
    const input = wrap.querySelector("[data-kids-note-input]");
    const status = wrap.querySelector("[data-kids-note-status]");
    const url = wrap.getAttribute("data-note-url");
    if (!form || !input || !url) return;

    let timer = null;
    const submitNote = async () => {
      const token = form.querySelector('input[name="__RequestVerificationToken"]')?.value || "";
      if (status) status.textContent = "Saving...";
      try {
        const res = await fetch(url, {
          method: "POST",
          headers: {
            "Content-Type": "application/x-www-form-urlencoded",
            "X-Requested-With": "XMLHttpRequest"
          },
          body: new URLSearchParams({
            "__RequestVerificationToken": token,
            text: input.value
          })
        });
        if (res.ok && status) status.textContent = "Saved";
      } catch {
        if (status) status.textContent = "Click Save";
      }
    };

    input.addEventListener("input", () => {
      if (status) status.textContent = "Typing...";
      clearTimeout(timer);
      timer = setTimeout(submitNote, 600);
    });

    form.addEventListener("submit", (e) => {
      e.preventDefault();
      clearTimeout(timer);
      submitNote();
    });
  });

  // --- Pre-code Puzzle ---
  document.querySelectorAll("[data-puzzle-card]").forEach((card) => {
    const checkUrl = card.getAttribute("data-puzzle-check-url");
    const token = card.querySelector('input[name="__RequestVerificationToken"]')?.value || "";
    const isMulti = card.getAttribute("data-puzzle-multi") === "true";

    if (isMulti) {
      const total = parseInt(card.getAttribute("data-puzzle-total") || "0", 10);
      const progressEl = card.querySelector("[data-puzzle-progress]");
      const nextBtn = card.querySelector("[data-puzzle-next]");
      const solved = new Set();

      const updateMultiProgress = () => {
        if (progressEl) {
          progressEl.textContent = `${solved.size} of ${total} solved`;
        }
        if (nextBtn) {
          const allDone = total > 0 && solved.size === total;
          nextBtn.classList.toggle("kids-puzzle-next--locked", !allDone);
          nextBtn.setAttribute("aria-disabled", allDone ? "false" : "true");
          nextBtn.textContent = allDone ? "Cast the C++ spell →" : `Solve all ${total} questions first`;
        }
      };

      card.querySelectorAll("[data-puzzle-question]").forEach((qBlock) => {
        const qIndex = qBlock.getAttribute("data-puzzle-question") || "0";
        const feedback = qBlock.querySelector(`[data-puzzle-feedback="${qIndex}"]`);
        const options = qBlock.querySelectorAll("[data-puzzle-option]");

        options.forEach((btn) => {
          btn.addEventListener("click", async () => {
            const idx = btn.getAttribute("data-puzzle-option") || "0";
            options.forEach((b) => b.classList.remove("kids-puzzle-option--selected"));
            btn.classList.add("kids-puzzle-option--selected");

            try {
              const res = await fetch(checkUrl, {
                method: "POST",
                headers: {
                  "Content-Type": "application/x-www-form-urlencoded",
                  "X-Requested-With": "XMLHttpRequest"
                },
                body: new URLSearchParams({
                  "__RequestVerificationToken": token,
                  selectedIndex: idx,
                  questionIndex: qIndex
                })
              });
              if (!res.ok) return;
              const data = await res.json();
              if (feedback) {
                feedback.textContent = data.message;
                feedback.classList.remove("d-none", "kids-puzzle-feedback--ok", "kids-puzzle-feedback--hint");
                feedback.classList.add(data.passed ? "kids-puzzle-feedback--ok" : "kids-puzzle-feedback--hint");
              }
              if (data.passed) {
                solved.add(qIndex);
                qBlock.classList.add("kids-puzzle-question--solved");
              } else {
                solved.delete(qIndex);
                qBlock.classList.remove("kids-puzzle-question--solved");
              }
              updateMultiProgress();
            } catch {
              // Graceful fallback
            }
          });
        });
      });

      return;
    }

    const feedback = card.querySelector("[data-puzzle-feedback]");
    const options = card.querySelectorAll("[data-puzzle-option]");

    options.forEach((btn) => {
      btn.addEventListener("click", async () => {
        const idx = btn.getAttribute("data-puzzle-option") || "0";
        options.forEach((b) => b.classList.remove("kids-puzzle-option--selected"));
        btn.classList.add("kids-puzzle-option--selected");

        try {
          const res = await fetch(checkUrl, {
            method: "POST",
            headers: {
              "Content-Type": "application/x-www-form-urlencoded",
              "X-Requested-With": "XMLHttpRequest"
            },
            body: new URLSearchParams({
              "__RequestVerificationToken": token,
              selectedIndex: idx
            })
          });
          if (!res.ok) return;
          const data = await res.json();
          if (feedback) {
            feedback.textContent = data.message;
            feedback.classList.remove("d-none", "kids-puzzle-feedback--ok", "kids-puzzle-feedback--hint");
            feedback.classList.add(data.passed ? "kids-puzzle-feedback--ok" : "kids-puzzle-feedback--hint");
          }
        } catch {
          // Graceful fallback
        }
      });
    });
  });

  // --- Spell Blank Chips ---
  document.querySelectorAll("[data-spell-panel]").forEach((panel) => {
    const isMulti = panel.getAttribute("data-spell-multi") === "true";
    const gateTabletText = document.querySelector("[data-gate-tablet] .kids-gate-tablet__text");
    const gateTablet = document.querySelector("[data-gate-tablet]");

    const refreshDoorPreview = () => {
      if (!gateTabletText || !isMulti) return;
      const vals = Array.from(panel.querySelectorAll("[data-spell-slot-input]"))
        .map((inp) => inp.value.trim() || "___");
      if (vals.some((v) => v !== "___")) {
        gateTabletText.textContent = vals.join(" | ");
        gateTablet?.classList.remove("kids-gate-tablet--fail");
      }
    };

    if (isMulti) {
      panel.querySelectorAll("[data-spell-multi-choice]").forEach((chip) => {
        chip.addEventListener("click", () => {
          const slotIdx = chip.getAttribute("data-slot-index") || "0";
          const val = chip.getAttribute("data-spell-multi-choice") || "";
          const slotInput = panel.querySelector(`[data-spell-slot-input="${slotIdx}"]`);
          const slotPreview = panel.querySelector(`[data-spell-blank-slot="${slotIdx}"]`);
          const group = panel.querySelector(`[data-spell-slot-group="${slotIdx}"]`);

          if (slotInput) slotInput.value = val;
          if (slotPreview) slotPreview.textContent = val;

          group?.querySelectorAll("[data-spell-multi-choice]").forEach((c) => {
            const isMe = c === chip;
            c.classList.toggle("kids-choice-chip--active", isMe);
            c.setAttribute("aria-pressed", isMe ? "true" : "false");
          });

          refreshDoorPreview();
        });
      });
      return;
    }

    const input = panel.querySelector("[data-spell-input]");
    const blank = panel.querySelector("[data-spell-blank]");
    const chips = panel.querySelectorAll("[data-spell-choice]");

    chips.forEach((chip) => {
      chip.addEventListener("click", () => {
        const val = chip.getAttribute("data-spell-choice") || "";
        if (input) input.value = val;
        if (blank) blank.textContent = val;
        chips.forEach((c) => {
          const isMe = c === chip;
          c.classList.toggle("kids-choice-chip--active", isMe);
          c.setAttribute("aria-pressed", isMe ? "true" : "false");
        });
      });
    });
  });

  // --- Master's Riddle (no page refresh) ---
  document.querySelectorAll("[data-riddle-card]").forEach((card) => {
    const form = card.querySelector("[data-riddle-form]");
    const feedback = card.querySelector("[data-riddle-feedback]");
    const badge = card.querySelector("[data-riddle-badge]");
    const buttons = card.querySelectorAll("[data-riddle-option]");
    if (!form) return;

    const url = form.getAttribute("action");
    const token = form.querySelector('input[name="__RequestVerificationToken"]')?.value || "";

    buttons.forEach((btn) => {
      btn.addEventListener("click", async () => {
        const idx = btn.getAttribute("data-riddle-option") || "0";
        buttons.forEach((b) => b.classList.remove("kids-puzzle-option--selected", "kids-puzzle-option--wrong"));
        btn.classList.add("kids-puzzle-option--selected");

        try {
          const res = await fetch(url, {
            method: "POST",
            headers: {
              "Content-Type": "application/x-www-form-urlencoded",
              "X-Requested-With": "XMLHttpRequest"
            },
            body: new URLSearchParams({
              "__RequestVerificationToken": token,
              selectedIndex: idx
            })
          });
          if (!res.ok) return;
          const data = await res.json();

          if (feedback) {
            feedback.textContent = data.feedback;
            feedback.classList.remove("d-none", "kids-puzzle-feedback--ok", "kids-puzzle-feedback--hint");
            feedback.classList.add(data.correct ? "kids-puzzle-feedback--ok" : "kids-puzzle-feedback--hint");
          }

          if (data.correct) {
            buttons.forEach((b) => {
              const bIdx = parseInt(b.getAttribute("data-riddle-option") || "-1", 10);
              b.classList.remove("kids-puzzle-option--selected");
              if (bIdx === data.correctIndex) {
                b.classList.add("kids-puzzle-option--correct");
              }
            });
            if (badge) {
              badge.textContent = "3rd star earned · Review";
              badge.className = "kids-badge-done";
            }
          } else {
            btn.classList.remove("kids-puzzle-option--selected");
            btn.classList.add("kids-puzzle-option--wrong");
          }

          const starsRow = document.querySelector("[data-stars-row]");
          const starsSummary = document.querySelector("[data-stars-summary]");
          if (starsRow && typeof data.starsEarned === "number") {
            starsRow.setAttribute("aria-label", `${data.starsEarned} of 3 stars`);
            starsRow.querySelectorAll("[data-star-index]").forEach((svg) => {
              const sIdx = parseInt(svg.getAttribute("data-star-index") || "0", 10);
              const lit = sIdx <= data.starsEarned;
              svg.classList.toggle("kids-star-svg--lit", lit);
              svg.classList.toggle("kids-anim-star-pop", lit);
              svg.classList.toggle("kids-star-svg--dim", !lit);
            });
          }
          if (starsSummary && data.starsEarned === 3) {
            starsSummary.textContent = "All 3 stars collected!";
          }

          const navStars = document.querySelector(".cphub-navbar--kids .xp-chip");
          if (navStars && typeof data.totalStars === "number") {
            navStars.textContent = `${data.totalStars} stars`;
          }
        } catch {
          // Graceful fallback
        }
      });
    });
  });

  // --- World map auto-scroll to selected place ---
  document.querySelectorAll("[data-world-map]").forEach((scroller) => {
    const selected = scroller.querySelector("[data-selected-stop]");
    if (selected && typeof selected.scrollIntoView === "function") {
      selected.scrollIntoView({ block: "center", behavior: "smooth" });
    }
  });

  // --- Course Trial CodeBlanks & Radio helpers ---
  document.querySelectorAll("[data-trial-choice]").forEach((chip) => {
    chip.addEventListener("click", () => {
      const targetKey = chip.getAttribute("data-trial-target") || "";
      const val = chip.getAttribute("data-trial-choice") || "";
      const input = document.querySelector(`[data-trial-slot-input="${targetKey}"]`);
      const mark = document.querySelector(`[data-trial-blank-slot="${targetKey}"]`);
      const group = chip.closest(`[data-trial-slot="${targetKey}"]`);

      if (input) input.value = val;
      if (mark) mark.textContent = val;

      group?.querySelectorAll("[data-trial-choice]").forEach((c) => {
        const isMe = c === chip;
        c.classList.toggle("kids-choice-chip--active", isMe);
        c.setAttribute("aria-pressed", isMe ? "true" : "false");
      });
    });
  });

  document.querySelectorAll('.kids-trial-radio input[type="radio"]').forEach((radio) => {
    radio.addEventListener("change", () => {
      const name = radio.getAttribute("name");
      if (!name) return;
      document.querySelectorAll(`input[name="${CSS.escape(name)}"]`).forEach((peer) => {
        peer.closest(".kids-trial-radio")?.classList.toggle("kids-trial-radio--checked", peer.checked);
      });
    });
  });

  const activateConsoleTab = (shell, tabName) => {
    shell?.querySelectorAll("[data-console-tab]").forEach((t) =>
      t.classList.toggle("ide-console__tab--active", t.getAttribute("data-console-tab") === tabName)
    );
    shell?.querySelectorAll("[data-console-pane]").forEach((p) =>
      p.classList.toggle("d-none", p.getAttribute("data-console-pane") !== tabName)
    );
  };

  const renderVerdicts = (shell, data) => {
    const host = shell?.querySelector("[data-ide-verdicts]");
    if (!host) return;
    host.innerHTML = "";

    const tests = Array.isArray(data.tests) ? data.tests : [];
    if (tests.length === 0) {
      const msg = document.createElement("p");
      msg.className = "small text-muted mb-0";
      msg.textContent = data.usedLiveJudge
        ? "No test cases reported."
        : "Live Judge not connected yet — verified structurally offline. Real test verdicts appear here once Judge is plugged in.";
      host.appendChild(msg);
      return;
    }

    const cssByVerdict = {
      Accepted: "verdict-tag--accepted",
      WrongAnswer: "verdict-tag--wrong-answer",
      TimeLimit: "verdict-tag--time-limit",
      RuntimeError: "verdict-tag--runtime-error",
      CompilationError: "verdict-tag--compilation-error"
    };

    tests.forEach((t) => {
      const row = document.createElement("div");
      row.className = "verdict-row";

      const label = document.createElement("span");
      label.textContent = t.hidden ? `${t.name} (hidden)` : t.name;

      const tag = document.createElement("span");
      tag.className = `verdict-tag ${cssByVerdict[t.verdict] || "verdict-tag--pending"}`;
      tag.textContent = t.verdict === "WrongAnswer" ? "Wrong answer" : t.verdict;

      const ms = document.createElement("span");
      ms.className = "cphub-table__mono";
      ms.textContent = `${t.timeMs} ms`;

      row.append(label, tag, ms);
      host.appendChild(row);
    });
  };

  const wireIdeRun = (container, form, buildPayload) => {
    const runBtn = container.querySelector("[data-ide-run]");
    const shell = container.querySelector("[data-ide-shell]");
    const stdoutEl = container.querySelector("[data-ide-stdout]");
    const customInputEl = container.querySelector("[data-ide-custom-input]");
    const editorEl = container.querySelector("[data-ide-input]");
    const runUrl = runBtn?.getAttribute("data-run-url");

    if (!runBtn || !runUrl || !form || !editorEl) return;

    runBtn.addEventListener("click", async () => {
      const token = form.querySelector('input[name="__RequestVerificationToken"]')?.value || "";
      activateConsoleTab(shell, "output");
      if (stdoutEl) stdoutEl.textContent = "Running C++17...";

      try {
        const res = await fetch(runUrl, {
          method: "POST",
          headers: {
            "Content-Type": "application/x-www-form-urlencoded",
            "X-Requested-With": "XMLHttpRequest"
          },
          body: new URLSearchParams({
            "__RequestVerificationToken": token,
            sourceCode: editorEl.value,
            customInput: customInputEl ? customInputEl.value : "",
            ...buildPayload()
          })
        });
        if (!res.ok) return;
        const data = await res.json();
        if (stdoutEl) {
          stdoutEl.textContent = data.output ? `${data.output}\n\n${data.title}: ${data.body}` : (data.body || "Done.");
        }
        renderVerdicts(shell, data);
      } catch {
        if (stdoutEl) stdoutEl.textContent = "Could not run right now — please try again.";
      }
    });
  };

  // --- Course Trial Live C++ Practice IDE Run ---
  document.querySelectorAll("[data-trial-code-panel]").forEach((panel) => {
    const form = panel.closest("form");
    const variantId = panel.getAttribute("data-trial-variant-id") || "";
    const itemId = panel.getAttribute("data-trial-item-id") || "";
    wireIdeRun(panel, form, () => ({ variantId, itemId }));
  });

  // --- Training Hall Practice Workbench ---
  document.querySelectorAll("[data-training-card]").forEach((card) => {
    const form = card.querySelector("[data-training-form]");
    const resultEl = card.querySelector("[data-training-result]");
    const badgeEl = card.querySelector("[data-training-badge]");
    const slug = card.getAttribute("data-training-slug") || "";
    const url = card.getAttribute("data-training-url");
    const stdoutEl = card.querySelector("[data-ide-stdout]");
    const shell = card.querySelector("[data-ide-shell]");

    wireIdeRun(card, form, () => ({ slug }));

    if (!form || !url) return;

    form.addEventListener("submit", async (e) => {
      e.preventDefault();
      const token = form.querySelector('input[name="__RequestVerificationToken"]')?.value || "";
      const sourceCode = form.querySelector("[data-ide-input]")?.value || "";

      try {
        const res = await fetch(url, {
          method: "POST",
          headers: {
            "Content-Type": "application/x-www-form-urlencoded",
            "X-Requested-With": "XMLHttpRequest"
          },
          body: new URLSearchParams({
            "__RequestVerificationToken": token,
            slug,
            sourceCode
          })
        });
        if (!res.ok) return;
        const data = await res.json();

        if (stdoutEl && data.output) {
          stdoutEl.textContent = data.output;
        }
        renderVerdicts(shell, data);
        activateConsoleTab(shell, data.usedLiveJudge && Array.isArray(data.tests) && data.tests.length > 0 ? "verdicts" : "output");

        if (resultEl) {
          resultEl.classList.remove("d-none", "kids-result-card--ok", "kids-result-card--retry");
          resultEl.classList.add(data.passed ? "kids-result-card--ok" : "kids-result-card--retry");
          resultEl.innerHTML = "";
          const heading = document.createElement("div");
          heading.className = "fw-bold small mb-1";
          heading.textContent = data.title;
          const body = document.createElement("div");
          body.className = "small";
          body.textContent = data.body;
          resultEl.appendChild(heading);
          resultEl.appendChild(body);
        }

        if (data.passed && badgeEl) {
          badgeEl.textContent = "Hope light sent!";
          badgeEl.className = "kids-badge-done";
        }

        if (typeof data.hopeLight === "number") {
          const hopeBar = document.querySelector(".kids-hope-progress");
          const hopeVal = document.querySelector(".kids-hope-pill__val");
          if (hopeBar) hopeBar.value = data.hopeLight;
          if (hopeVal) hopeVal.textContent = `${data.hopeLight}%`;
        }
      } catch {
        // Ignore transient network errors
      }
    });
  });
})();
