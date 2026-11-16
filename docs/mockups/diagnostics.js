"use strict";

// Study fixtures, not a second implementation of planner validation.
const issue = (severity, title, message, location, node, code, recovery, port = null) =>
  ({ severity, title, message, location, node, code, recovery, port });
const scenarios = {
  warnings: {
    title: "Optimal · 3 warnings", tone: "warning", usable: true,
    description: "Results are usable. Review supply assumptions and surplus.",
    issues: [
      issue("warning", "Input assumes unlimited supply", "Input has no supply connection. Assuming an unlimited supply.", "Smelter 02 / Iron ore input", "smelter", "planner.missing-supply", "Connect an ore supply to use an explicit limit.", "smelter-input"),
      issue("warning", "30 iron plates / min surplus", "Output exceeds connected demand.", "Smelter 02 / Iron plate output", "smelter", "planner.overflow", "Connect more demand or lower production. This result required surplus outlets.", "smelter-output"),
      issue("warning", "Supply is disconnected", "This supply is not connected to the production graph.", "Supply 01", "supply", "planner.disconnected-boundary", "Connect the supply or remove the unused boundary."),
    ],
  },
  invalid: {
    title: "Invalid plan", tone: "error", usable: false,
    description: "Calculation blocked. No current rates are available.",
    issues: [
      issue("error", "Recipe is unavailable", "The selected recipe cannot be resolved for this machine.", "Smelter 02 / Recipe", "smelter", "planner.invalid-recipe", "Choose a recipe supported by the current definitions."),
      issue("error", "Target is disconnected", "The requested output has no connection to production.", "Target 03 / Iron plate", "target", "planner.disconnected-boundary", "Connect the target to an iron plate output."),
    ],
  },
  validation: {
    title: "Invalid plan", tone: "error", usable: false,
    description: "Validation stopped the solve. Plan-level issues stay in the list.",
    issues: [
      issue("error", "Invalid calculation settings", "A calculation setting is outside its supported range.", "Plan / Calculation settings", null, "planner.invalid-settings", "Review numeric settings, mode and objective before calculating."),
      issue("error", "Duplicate element identity", "Two elements share an identity. References cannot be resolved safely.", "Plan / Element identities", null, "planner.invalid-identity", "Repair the imported plan's duplicate identities."),
      issue("error", "Invalid connection", "The connected ports do not reference compatible items.", "Smelter 02 / Input connection", "smelter", "planner.invalid-connection", "Reconnect ports that carry the same item.", "smelter-input"),
      issue("error", "Invalid boundary value", "The boundary has an invalid item reference or numeric value.", "Target 03 / Demand", "target", "planner.invalid-boundary", "Choose a valid item and enter a finite, non-negative demand."),
    ],
  },
  infeasible: {
    title: "No feasible solution", tone: "error", usable: false,
    description: "The current constraints cannot all be satisfied.",
    issues: [issue("error", "Supply cannot satisfy the target", "The solver found no feasible solution for the current constraints.", "Plan / Calculation", null, "FactoryGraph / Infeasible", "Review supply limits, fixed machine counts and target demand. No single node is blamed.")],
  },
  unbounded: {
    title: "Unbounded objective", tone: "error", usable: false,
    description: "The solver cannot produce a finite optimum.",
    issues: [issue("error", "Objective has no finite bound", "The objective can increase without a finite limit under the current constraints.", "Plan / Objective", null, "FactoryGraph / Unbounded", "Review the objective and add the required production or supply limits.")],
  },
  failed: {
    title: "Calculation failed", tone: "error", usable: false,
    description: "No current result. Previous machine counts are not presented as a new solution.",
    issues: [issue("error", "Calculation did not complete", "The calculation failed or the requested solver operation is unsupported.", "Plan / Calculation", null, "planner.calculation-failed / FactoryGraph solver failure", "Review the solver details before retrying. Preserve the editable plan.")],
  },
  limited: {
    title: "Feasible · 2 warnings", tone: "warning", usable: true,
    description: "A usable solution is available. Optimality is not confirmed.",
    issues: [
      issue("warning", "Solver limit reached", "The solver returned a feasible result before reaching its optimization goal.", "Plan / Calculation", null, "FactoryGraph / Limit reached", "Use this result or raise the solver limit and recalculate."),
      issue("warning", "Secondary optimization incomplete", "The primary result is usable; the secondary optimization did not complete.", "Plan / Calculation", null, "FactoryGraph / Secondary optimization", "Review the feasible result before spending more time optimizing."),
    ],
  },
  pending: {
    title: "Recalculating…", tone: "neutral", usable: true, stale: true,
    description: "Showing previous rates and previous problems. They may no longer apply.",
    issues: [issue("warning", "Previous result · unlimited supply", "Input has no supply connection. Assuming an unlimited supply.", "Smelter 02 / Previous calculation", "smelter", "planner.missing-supply", "Wait for recalculation before acting on this previous diagnostic.", "smelter-input")],
  },
  definition: {
    title: "Definitions need attention", tone: "error", usable: false,
    description: "Resolve missing definitions before calculating this plan.",
    issues: [issue("error", "Stone furnace definition missing", "The saved machine reference is absent from the active definitions.", "Smelter 02 / Machine", "smelter", "Definition resolution / not a solver diagnostic", "Restore the matching definitions or choose a replacement machine.")],
  },
  draft: { title: "Draft not applied", tone: "neutral", usable: true, description: "The plan still uses 4 machines. Correct the field to apply a new value.", issues: [] },
  clean: { title: "Optimal", tone: "success", usable: true, description: "All constraints satisfied. No calculation problems.", issues: [] },
};
const $ = (selector) => document.querySelector(selector);
const state = { scenario: "warnings", selected: 0, contextNode: null };
let contextOpener = null;
const escapeHtml = (value) => String(value).replace(/[&<>"']/g, (character) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[character]);
const current = () => scenarios[state.scenario];
const symbol = (severity) => `<svg class="diagnostic-icon" viewBox="0 0 20 20" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${severity === "error" ? '<circle cx="10" cy="10" r="7.5"/><path d="m7.5 7.5 5 5m0-5-5 5"/>' : '<path d="M10 2 19 18H1Z"/><path d="M10 7v5m0 3h.01"/>'}</svg>`;
const contextIndices = () => current().issues.flatMap((item, index) => item.node === state.contextNode && !item.port ? [index] : []);

function detailMarkup(item) {
  if (!item) return '<h3>No problem selected</h3><p>Select a problem to read its details.</p>';
  return `<h3 class="diagnostic-title ${item.severity}">${symbol(item.severity)}<span>${escapeHtml(item.title)}</span></h3>
    <div class="detail-status ${item.severity}">${item.severity === "error" ? "Error · blocks calculation" : "Warning · result usable"}${current().stale ? " · Previous result" : ""}</div>
    <p>${escapeHtml(item.message)}</p><p>${escapeHtml(item.recovery)}</p>
    <small>${escapeHtml(item.location)}</small>`;
}

function renderIssues() {
  const items = current().issues;
  document.querySelectorAll(".node-diagnosis").forEach((button) => {
    const nodeItems = items.filter((item) => item.node === button.dataset.node && !item.port);
    const severity = nodeItems.some((item) => item.severity === "error") ? "error" : "warning";
    const node = button.closest(".graph-node");
    node.classList.toggle("has-warning", nodeItems.length > 0 && severity === "warning");
    node.classList.toggle("has-error", nodeItems.length > 0 && severity === "error");
    button.hidden = nodeItems.length === 0;
    button.innerHTML = nodeItems.length ? symbol(severity) : "";
    const label = `${node.getAttribute("aria-label")}: ${current().stale ? "previous result, " : ""}${nodeItems.length} ${severity}${nodeItems.length === 1 ? "" : "s"}. Open details`;
    button.setAttribute("aria-label", label);
    button.title = label;
    button.setAttribute("aria-controls", "context-detail");
  });
  document.querySelectorAll(".port-tab").forEach((port) => {
    const portItems = items.filter((item) => item.port === port.dataset.port);
    if (portItems.length) {
      port.dataset.severity = portItems.some((item) => item.severity === "error") ? "error" : "warning";
      port.setAttribute("aria-label", `${port.querySelector(".port-name").textContent} ${port.classList.contains("input") ? "input" : "output"}: ${portItems.map((item) => `${item.severity}: ${item.title}`).join(". ")}. Hover the severity marker or focus this port for details`);
    } else {
      delete port.dataset.severity;
      port.setAttribute("aria-label", `${port.querySelector(".port-name").textContent} ${port.classList.contains("input") ? "input" : "output"}`);
      port.removeAttribute("aria-controls");
      port.removeAttribute("aria-expanded");
    }
  });
  const footerItems = items.filter((item) => !item.node);
  const errors = footerItems.filter((item) => item.severity === "error").length;
  const warnings = footerItems.length - errors;
  const label = "Plan-wide problems";
  $("#toggle-problems").innerHTML = footerItems.length ? `${errors ? `${symbol("error")} ${errors} error${errors === 1 ? "" : "s"}` : ""}${errors && warnings ? " · " : ""}${warnings ? `${symbol("warning")} ${warnings} warning${warnings === 1 ? "" : "s"}` : ""}${current().stale ? " · previous" : ""} · ${label}` : `${label} · 0`;
  $("#toggle-problems").disabled = footerItems.length === 0;
}

function render() {
  const scenario = current();
  $("#footer-result").textContent = `${scenario.title} · ${scenario.stale ? "Previous rates and problems" : scenario.usable ? "Rates available" : "No current rates"}`;
  $("#footer-result").title = scenario.description;
  $(".diagnostic-world").classList.toggle("no-result", !scenario.usable);
  $(".diagnostic-world").classList.toggle("is-stale", Boolean(scenario.stale));
  $("#supply-wire").style.display = ["warnings", "pending"].includes(state.scenario) ? "none" : "";
  $("#target-wire").style.display = state.scenario === "invalid" ? "none" : "";
  document.querySelectorAll(".ore-port").forEach((port) => port.classList.toggle("is-disconnected", ["warnings", "pending"].includes(state.scenario)));
  document.querySelectorAll(".plate-port").forEach((port) => port.classList.toggle("is-disconnected", state.scenario === "invalid"));
  $("#node-target .rate").textContent = state.scenario === "warnings" ? "90 / min" : "120 / min";
  $("#node-target .port-tab strong").textContent = state.scenario === "warnings" ? "90" : "120";
  $("#canvas-note").textContent = scenario.stale ? "Previous result. Rates and port diagnoses will update together." : !scenario.usable ? "Calculation blocked. Edit the plan; current calculated rates are hidden." : "Small amber markers indicate warnings. Product icons and item-colored sockets stay unchanged.";
  $("#toggle-problems").setAttribute("aria-expanded", "false");
  renderIssues();
}

function selectIssue(index, opener) {
  state.selected = index;
  renderIssues();
  openContext(opener);
}

function openContext(opener) {
  hidePortHover();
  const popover = $("#context-detail");
  const focusedStep = popover.contains(document.activeElement) ? document.activeElement.dataset.step : null;
  if (opener && opener.isConnected) contextOpener = opener;
  const indices = contextIndices();
  if (!indices.length) return;
  if (!indices.includes(state.selected)) state.selected = indices[0];
  const heading = state.contextNode ? $(`#node-${state.contextNode}`).getAttribute("aria-label") : "Plan-wide problems";
  const details = state.contextNode
    ? indices.map((index) => `<section class="node-problem">${detailMarkup(current().issues[index])}</section>`).join("")
    : detailMarkup(current().issues[state.selected]);
  const navigator = state.contextNode ? "" : `<div class="navigator"><button type="button" data-step="-1" ${indices.length < 2 ? "disabled" : ""}>Previous</button><span aria-live="polite">${indices.indexOf(state.selected) + 1} of ${indices.length}</span><button type="button" data-step="1" ${indices.length < 2 ? "disabled" : ""}>Next</button></div>`;
  popover.innerHTML = `<div class="popover-heading"><strong>${escapeHtml(heading)}</strong><button type="button" data-close aria-label="Close problem details"><svg class="diagnostic-icon" viewBox="0 0 20 20" fill="none" stroke="currentColor" stroke-width="1.5" aria-hidden="true"><path d="m5 5 10 10m0-10L5 15"/></svg></button></div><div class="popover-content">${details}</div>${navigator}`;
  popover.showPopover();
  positionContext();
  (focusedStep ? popover.querySelector(`[data-step="${focusedStep}"]`) : popover.querySelector("[data-close]")).focus({ preventScroll: true });
}

function positionContext() {
  const popover = $("#context-detail");
  if (!popover.matches(":popover-open")) return;
  const anchor = (contextOpener?.isConnected ? contextOpener : $("#toggle-problems")).getBoundingClientRect();
  let left = anchor.left;
  let top = anchor.bottom + 8;
  if (state.contextNode) {
    const body = $(`#node-${state.contextNode}`).getBoundingClientRect();
    const ports = [...document.querySelectorAll(`#node-${state.contextNode} .port-tab`)].map((port) => port.getBoundingClientRect());
    const node = { top: body.top, bottom: body.bottom, left: Math.min(body.left, ...ports.map((port) => port.left)), right: Math.max(body.right, ...ports.map((port) => port.right)) };
    if (node.right + 8 + popover.offsetWidth <= window.innerWidth - 12) {
      left = node.right + 8;
      top = node.top;
    } else if (node.left - 8 - popover.offsetWidth >= 12) {
      left = node.left - 8 - popover.offsetWidth;
      top = node.top;
    } else if (node.bottom + 8 + popover.offsetHeight <= window.innerHeight - 12) {
      top = node.bottom + 8;
    } else if (node.top - 8 - popover.offsetHeight >= 12) {
      top = node.top - 8 - popover.offsetHeight;
    }
  } else {
    top = anchor.top - popover.offsetHeight - 8;
  }
  popover.style.left = `${Math.max(12, Math.min(left, window.innerWidth - popover.offsetWidth - 12))}px`;
  popover.style.top = `${Math.max(12, Math.min(top, window.innerHeight - popover.offsetHeight - 12))}px`;
}

document.addEventListener("click", (event) => {
  const button = event.target.closest("button");
  if (!button) return;
  if (button.matches(".node-diagnosis")) {
    state.contextNode = button.dataset.node;
    selectIssue(contextIndices()[0], button);
  } else if (button.id === "toggle-problems") {
    state.contextNode = null; state.selected = contextIndices()[0]; openContext(button);
  } else if (button.hasAttribute("data-close")) $("#context-detail").hidePopover();
  else if (button.hasAttribute("data-step")) {
    const indices = contextIndices();
    state.selected = indices[(indices.indexOf(state.selected) + Number(button.dataset.step) + indices.length) % indices.length];
    openContext();
  } else if (button.id === "fit") $(".canvas-viewport").scrollTo({ left: 0, top: 0 });
});

$("#scenario").addEventListener("change", (event) => {
  hidePortHover();
  $("#context-detail").hidePopover();
  state.scenario = event.target.value; state.selected = 0;
  $("#machine-count").value = state.scenario === "draft" ? "four" : "4";
  $("#machine-count").setAttribute("aria-invalid", String(state.scenario === "draft"));
  $("#draft-error").hidden = state.scenario !== "draft";
  document.querySelectorAll(".graph-node").forEach((element) => element.classList.remove("is-selected"));
  render();
});
$("#machine-count").addEventListener("input", (event) => {
  const text = event.target.value.trim();
  const valid = text !== "" && Number.isFinite(Number(text)) && Number(text) >= 0;
  event.target.setAttribute("aria-invalid", String(!valid));
  $("#draft-error").hidden = valid;
  if (valid) {
    $("#canvas-note").textContent = `Draft ${text} accepted in this study. A live plan would recalculate.`;
    if (state.scenario === "draft") { state.scenario = "clean"; $("#scenario").value = "clean"; render(); }
  }
});
$("#context-detail").addEventListener("toggle", (event) => {
  document.querySelectorAll(".node-diagnosis, #toggle-problems").forEach((button) => {
    button.setAttribute("aria-expanded", String(event.newState === "open" && button === contextOpener));
  });
  if (event.newState === "closed" && contextOpener?.isConnected && !contextOpener.hidden && !contextOpener.disabled && (document.activeElement === document.body || $("#context-detail").contains(document.activeElement))) {
    contextOpener.focus({ preventScroll: true });
  }
});
window.addEventListener("resize", positionContext);
window.addEventListener("scroll", positionContext, true);
let hoverOpenTimer;
let hoveredMarker = null;
let pointerPressed = false;
document.addEventListener("pointerdown", () => { pointerPressed = true; hidePortHover(); }, true);
document.addEventListener("pointerup", () => { pointerPressed = false; }, true);
document.addEventListener("pointercancel", () => { pointerPressed = false; }, true);
function hidePortHover() {
  clearTimeout(hoverOpenTimer);
  hoveredMarker = null;
  $("#port-hover").hidden = true;
  document.querySelectorAll(".port-tab[aria-describedby]").forEach((port) => port.removeAttribute("aria-describedby"));
}
function showPortHover(port) {
  if (!port.dataset.severity || $("#context-detail").matches(":popover-open")) return;
  hidePortHover();
  hoveredMarker = port;
  const tooltip = $("#port-hover");
  tooltip.innerHTML = current().issues.filter((item) => item.port === port.dataset.port).map(detailMarkup).join("");
  tooltip.hidden = false;
  port.setAttribute("aria-describedby", "port-hover");
  const anchor = port.getBoundingClientRect();
  const availableHeight = Math.max(anchor.top - 20, window.innerHeight - anchor.bottom - 20);
  tooltip.style.maxHeight = `${Math.max(0, availableHeight)}px`;
  if (tooltip.scrollHeight > tooltip.clientHeight) { hidePortHover(); return; }
  tooltip.style.left = `${Math.max(12, Math.min(anchor.left, window.innerWidth - tooltip.offsetWidth - 12))}px`;
  tooltip.style.top = `${Math.max(12, anchor.bottom + 8 + tooltip.offsetHeight <= window.innerHeight - 12 ? anchor.bottom + 8 : anchor.top - tooltip.offsetHeight - 8)}px`;
}
document.querySelectorAll(".port-tab").forEach((port) => {
  const marker = document.createElement("span");
  marker.className = "port-marker";
  marker.setAttribute("aria-hidden", "true");
  port.append(marker);
  port.addEventListener("pointerdown", hidePortHover);
  port.addEventListener("focus", () => { if (!pointerPressed) showPortHover(port); });
  port.addEventListener("blur", hidePortHover);
  port.addEventListener("keydown", (event) => { if (["Enter", " "].includes(event.key)) hidePortHover(); });
});
document.addEventListener("pointermove", (event) => {
  if (event.buttons || pointerPressed) { hidePortHover(); return; }
  const canvas = $(".canvas-viewport").getBoundingClientRect();
  const insideCanvas = event.clientX >= canvas.left && event.clientX <= canvas.right && event.clientY >= canvas.top && event.clientY <= canvas.bottom;
  const port = insideCanvas ? [...document.querySelectorAll(".port-tab[data-severity]")].find((candidate) => {
    const bounds = candidate.querySelector(".port-marker").getBoundingClientRect();
    const centerX = bounds.left + bounds.width / 2;
    const centerY = bounds.top + bounds.height / 2;
    return Math.abs(event.clientX - centerX) <= 10 && Math.abs(event.clientY - centerY) <= 10;
  }) : null;
  if (port === hoveredMarker) return;
  hidePortHover();
  if (!port) return;
  hoveredMarker = port;
  hoverOpenTimer = setTimeout(() => {
    if (hoveredMarker === port && !pointerPressed) showPortHover(port);
  }, 450);
});
document.documentElement.addEventListener("pointerleave", hidePortHover);
document.addEventListener("keydown", (event) => { if (event.key === "Escape") hidePortHover(); });
window.addEventListener("resize", hidePortHover);
window.addEventListener("blur", () => { pointerPressed = false; hidePortHover(); });
window.addEventListener("scroll", (event) => { if (!$("#port-hover").contains(event.target)) hidePortHover(); }, true);
render();
