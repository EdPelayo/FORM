(function () {
  "use strict";

  const categories = window.FORM_CATALOGO.categorias;
  const families = window.FORM_CATALOGO.familias;
  const draw = window.FORM_DIBUJO;

  const byId = function (id) { return document.getElementById(id); };
  const form = byId("configuration-form");
  // namedItem, because form.elements.length is the number of fields.
  const field = function (name) { return form.elements.namedItem(name); };
  // One door at most: "left", "right" or "" while an edited object has both or none.
  const door = function () { return field("door").value; };
  const status = byId("status");
  const buttons = ["apply-button", "edit-object-button", "back-button"].map(byId);

  let category = "";
  let asTable = false;
  let family = null;
  let busy = false;
  let editing = false;
  let updateAvailable = false;
  let updatedType = null;

  // ---------- Catálogo ----------
  const sizeOf = function (item) { return item.longitud + " × " + item.altura + " mm"; };
  const inCategory = function (id) {
    const found = categories.find(function (c) { return c.id === id; });
    return families.filter(function (f) { return !id || (found.incluye || [id]).includes(f.categoria); });
  };

  function element(tag, className, text) {
    const node = document.createElement(tag);
    if (className) node.className = className;
    if (text !== undefined) node.textContent = text;
    return node;
  }

  function showCategories() {
    byId("categories").replaceChildren(...categories.map(function (c) {
      const button = element("button", c.sub ? "child" : "", c.nombre + " ");
      button.type = "button";
      button.append(element("small", "", "(" + inCategory(c.id).length + ")"));
      if (c.id === category) button.setAttribute("aria-current", "true");
      button.addEventListener("click", function () {
        category = c.id;
        byId("search").value = "";
        showCategories();
        showFamilies();
      });
      return button;
    }));
  }

  function card(item) {
    const node = element(item.disponible ? "button" : "div", "card");
    if (item.disponible) {
      node.type = "button";
      node.addEventListener("click", function () { openFamily(item); });
    }
    node.innerHTML = draw(item, item.longitud, item.altura, { izquierda: true });
    const text = element("div");
    text.append(element("b", "", item.nombre), element("span", "", sizeOf(item)),
      element("span", item.disponible ? "tag" : "tag soon", item.disponible ? "Disponible" : "Próximamente"));
    node.append(text);
    return node;
  }

  function table(items) {
    const node = element("table");
    const head = element("tr");
    ["Familia", "Medida", "Estado"].forEach(function (title) { head.append(element("th", "", title)); });
    node.append(head);
    items.forEach(function (item) {
      const row = element("tr");
      const name = element("td");
      if (item.disponible) {
        const button = element("button", "", item.nombre);
        button.type = "button";
        button.addEventListener("click", function () { openFamily(item); });
        name.append(button);
      } else {
        name.textContent = item.nombre;
      }
      row.append(name, element("td", "", sizeOf(item)),
        element("td", "", item.disponible ? "Disponible" : "Próximamente"));
      node.append(row);
    });
    const scroll = element("div", "scroll");
    scroll.append(node);
    return scroll;
  }

  function showFamilies() {
    const text = byId("search").value.trim().toLowerCase();
    const items = text
      ? families.filter(function (f) { return (f.nombre + " " + (f.archivo || "") + " " + sizeOf(f)).toLowerCase().includes(text); })
      : inCategory(category);
    const available = items.filter(function (f) { return f.disponible; }).length;
    byId("list-title").textContent = text ? "Resultados de «" + byId("search").value.trim() + "»"
      : categories.find(function (c) { return c.id === category; }).nombre;
    byId("list-count").textContent = items.length + (items.length === 1 ? " familia" : " familias") + " · " +
      available + (available === 1 ? " disponible" : " disponibles");
    let content;
    if (!items.length) content = element("p", "empty", "No hay familias que coincidan.");
    else if (asTable) content = table(items);
    else {
      content = element("div", "grid");
      content.append(...items.map(card));
    }
    byId("family-list").replaceChildren(content);
  }

  function setTable(value) {
    asTable = value;
    byId("view-cards").setAttribute("aria-pressed", String(!value));
    byId("view-table").setAttribute("aria-pressed", String(value));
    showFamilies();
  }

  // ---------- Configurador ----------
  function showView(configuring) {
    byId("catalog-view").hidden = configuring;
    byId("config-view").hidden = !configuring;
    window.scrollTo(0, 0);
    if (configuring) byId("family-name").focus({ preventScroll: true });
  }

  function setValues(height, length, width, doorLeft, doorRight) {
    field("height").value = height;
    field("length").value = length;
    field("width").value = width;
    form.querySelectorAll('[name="door"]').forEach(function (option) {
      option.checked = doorLeft !== doorRight && option.value === (doorLeft ? "left" : "right");
    });
    refresh();
  }

  // Must match BuildTypeName in FORMExternalEventHandler.cs.
  function typeName() {
    const mm = function (name) { return Math.round(Number(field(name).value) * 1e3) / 1e3; };
    return "COC_MuebleCocina-Puerta" + (door() === "left" ? "Izquierda" : "Derecha") + "_" +
      mm("width") + "x" + mm("length") + "x" + mm("height") + "mm";
  }

  function refresh() {
    form.querySelectorAll("[data-for]").forEach(function (slider) { slider.value = field(slider.dataset.for).value; });
    const length = Number(field("length").value), height = Number(field("height").value), width = Number(field("width").value);
    if (length > 0 && height > 0) {
      byId("figure").innerHTML = draw(family, length, height,
        { cotas: true, izquierda: door() === "left", derecha: door() === "right" });
    }
    byId("type-name").textContent = length > 0 && height > 0 && width > 0 && door() ? typeName() : "Completa los valores";
  }

  function showEditButtons(value) {
    byId("apply-button").textContent = value ? "Actualizar" : "Aplicar y colocar";
    byId("edit-object-button").hidden = value;
  }

  // Green box after an update; it goes back to the editing one when a value changes.
  function showUpdated() {
    setEditing(true, typeName());
    document.body.classList.remove("editing");
    byId("mode-note").replaceChildren(element("b", "", "Módulo actualizado"), "Tipo actual: " + typeName() + ".");
    updatedType = typeName();
  }

  function goHome() {
    category = "";
    byId("search").value = "";
    showCategories();
    setTable(false);
    setEditing(false);
    showView(false);
    if (!busy) status.textContent = "Elige una familia para configurarla.";
  }

  function setEditing(value, currentType) {
    updatedType = null;
    editing = value;
    document.body.classList.toggle("editing", value);
    showEditButtons(value);
    byId("type-label").textContent = value ? "Tipo al actualizar" : "Tipo";
    byId("mode-note").replaceChildren(
      element("b", "", value ? "Modificando un objeto" : "Módulo nuevo"),
      value ? "Solo cambiará el objeto seleccionado. Tipo actual: " + currentType + "."
        : "Si el tipo ya existe en el proyecto, se usa; si no, se crea.");
  }

  function openFamily(item) {
    if (busy) return;
    family = item;
    byId("family-name").textContent = item.nombre;
    byId("family-detail").textContent = categories.find(function (c) { return c.id === item.categoria; }).nombre + " · " + item.archivo;
    setEditing(false);
    setValues(item.altura, item.longitud, item.ancho, true, false);
    showView(true);
    status.textContent = "Ajusta los valores y pulsa Aplicar y colocar.";
    checkUpdate();
  }

  // ---------- Comunicación con Revit ----------
  const getHost = function () { return window.chrome && window.chrome.webview; };

  function setBusy(value) {
    busy = value;
    buttons.forEach(function (button) { button.disabled = value; });
    byId("update-family-button").disabled = value || !updateAvailable;
  }

  // update-state|available|version in the project|latest published version
  function showUpdateState(parts) {
    const button = byId("update-family-button");
    updateAvailable = parts[1] === "true";
    button.classList.toggle("available", updateAvailable);
    button.disabled = busy || !updateAvailable;
    button.title = updateAvailable
      ? "El proyecto tiene la versión " + parts[2] + ". Publicada: " + parts[3] + "."
      : "No hay ninguna versión nueva para este proyecto.";
  }

  // Runs in the background, so it does not block the panel.
  function checkUpdate() {
    if (getHost()) getHost().postMessage("check-update");
  }

  function finish(message) {
    status.textContent = message;
    if (/procesando|coloca la familia/i.test(message)) return;
    setBusy(false);
    if (editing && /^objeto actualizado/i.test(message)) showUpdated();
    showEditButtons(editing);  }

  // The panel works in millimetres; messages to and from Revit use metres.
  const toMeters = function (name) { return Math.round(Number(field(name).value) * 1e3) / 1e6; };
  const toMillimeters = function (value) { return Math.round(Number(value) * 1e4) / 10; };

  // edit|height|length|width|doorLeft|doorRight|type name
  function startEditing(parts) {
    setBusy(false);
    openFamily(families.find(function (f) { return f.disponible; }));
    setValues(toMillimeters(parts[1]), toMillimeters(parts[2]), toMillimeters(parts[3]), parts[4] === "true", parts[5] === "true");
    setEditing(true, parts[6]);
    status.textContent = door() ? "Cambia los valores y pulsa Actualizar." : "Este objeto no tiene una sola puerta. Elige izquierda o derecha y pulsa Actualizar.";
  }

  function send(message, progress) {
    if (busy) return;
    const host = getHost();
    if (!host) {
      status.textContent = "Abre el configurador dentro de FORM en Revit para usar esta función.";
      return;
    }
    setBusy(true);
    status.textContent = progress;
    host.postMessage(message);
  }

  form.addEventListener("submit", function (event) {
    event.preventDefault();
    send([
      editing ? "update-object" : "configure",
      toMeters("height"), toMeters("length"), toMeters("width"),
      door() === "left", door() === "right"
    ].join("|"), editing ? "Actualizando el objeto…" : "Enviando la configuración a Revit…");
  });

  form.addEventListener("input", function (event) {
    const target = event.target.dataset.for;
    if (target) field(target).value = event.target.value;
    if (updatedType) setEditing(true, updatedType);
    refresh();
  });

  byId("back-button").addEventListener("click", function () {
    setEditing(false);
    showView(false);
    status.textContent = "Elige una familia para configurarla.";
  });
  byId("edit-object-button").addEventListener("click", function () {
    send("edit-object", "Buscando el objeto seleccionado…");
    if (busy) showEditButtons(true);
  });
  byId("update-family-button").addEventListener("click", function () {
    send("update-family", "Actualizando la familia…");
  });
  byId("search").addEventListener("input", showFamilies);
  byId("view-cards").addEventListener("click", function () { setTable(false); });
  byId("view-table").addEventListener("click", function () { setTable(true); });

  showCategories();
  showFamilies();

  if (getHost()) {
    getHost().addEventListener("message", function (event) {
      const message = String(event.data || "Listo.");
      if (message.indexOf("edit|") === 0) startEditing(message.split("|"));
      else if (message === "home") goHome();
      else if (message.indexOf("update-state|") === 0) showUpdateState(message.split("|"));
      else finish(message);
    });
    getHost().postMessage("ready");
    checkUpdate();
  }
}());
