// Judge: makes the Run button of the shared IDE shell talk to /practice/{slug}/run.
// The editor itself (line numbers, Tab, Zen, tabs) is the theme's own code in theme.js.
(() => {
  if (window.__cphubPractice) return; // the page and a JudgePanel may both include this file
  window.__cphubPractice = true;

  const wire = () => {
    document.querySelectorAll('[data-ide-shell][data-ide-demo="false"]').forEach((shell) => {
      const runBtn = shell.querySelector("[data-ide-run]");
      const form = shell.closest("form");
      const out = shell.querySelector("[data-ide-stdout]");
      const outputTab = shell.querySelector('[data-console-tab="output"]');
      const url = runBtn && runBtn.getAttribute("data-run-url");
      if (!runBtn || !form || !out || !url) return;

      runBtn.addEventListener("click", async () => {
        runBtn.disabled = true;
        out.textContent = "Running...";
        if (outputTab) outputTab.click();

        try {
          const res = await fetch(url, {
            method: "POST",
            body: new FormData(form), // code, custom input and the anti-forgery token
            headers: { "X-Requested-With": "XMLHttpRequest" }
          });
          if (!res.ok) throw new Error("HTTP " + res.status);

          const r = await res.json();
          let text = `${r.verdict} \u00b7 ${r.timeMs} ms\n\n${r.output || ""}`;
          if (r.compileLog) text += `\n${r.compileLog}`;
          out.textContent = text;
        } catch (err) {
          out.textContent = "Could not run your code. Please try again.";
        } finally {
          runBtn.disabled = false;
        }
      });
    });
  };

  if (document.readyState === "loading") document.addEventListener("DOMContentLoaded", wire);
  else wire();
})();
