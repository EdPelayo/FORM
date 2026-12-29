(function () {
  "use strict";

  const form = document.getElementById("configuration-form");
  const applyButton = document.getElementById("apply-button");
  const modifyButton = document.getElementById("modify-family-button");
  const status = document.getElementById("status");
  let busy = false;

  function setStatus(message) {
    status.textContent = message;
  }

  function getHost() {
    return window.chrome && window.chrome.webview;
  }

  function finish(message) {
    setStatus(message);
    if (!/procesando|coloca la familia/i.test(message)) {
      busy = false;
      applyButton.disabled = false;
      modifyButton.disabled = false;
    }
  }

  form.addEventListener("submit", function (event) {
    event.preventDefault();
    if (busy) return;

    const host = getHost();
    if (!host) {
      setStatus("Abre el configurador dentro de FORM en Revit para aplicar estos valores.");
      return;
    }

    if (!form.reportValidity()) return;
    const data = new FormData(form);
    const height = Number(data.get("height"));
    const length = Number(data.get("length"));
    const width = Number(data.get("width"));
    const doorLeft = form.elements.doorLeft.checked;
    const doorRight = form.elements.doorRight.checked;

    busy = true;
    applyButton.disabled = true;
    modifyButton.disabled = true;
    setStatus("Enviando la configuración a Revit…");
    host.postMessage(["configure", height, length, width, doorLeft, doorRight].join("|"));
  });

  modifyButton.addEventListener("click", function () {
    if (busy) return;
    const host = getHost();
    if (!host) {
      setStatus("Abre el configurador dentro de FORM en Revit para modificar la familia.");
      return;
    }
    busy = true;
    applyButton.disabled = true;
    modifyButton.disabled = true;
    setStatus("Abriendo la copia de trabajo en el editor de familias…");
    host.postMessage("modify-family");
  });

  if (getHost()) {
    getHost().addEventListener("message", function (event) {
      finish(String(event.data || "Listo."));
    });
  }
}());
