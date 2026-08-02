(() => {
  const themeToggle = document.getElementById("themeToggle");
  const applyTheme = theme => {
    document.documentElement.dataset.theme = theme;
    if (!themeToggle) return;
    const isDark = theme === "dark";
    themeToggle.setAttribute("aria-pressed", String(isDark));
    themeToggle.setAttribute("aria-label", isDark ? "Activar modo claro" : "Activar modo oscuro");
    themeToggle.querySelector(".theme-toggle__icon").textContent = isDark ? "☀" : "☾";
    themeToggle.querySelector(".theme-toggle__text").textContent = isDark ? "Claro" : "Oscuro";
  };
  applyTheme(document.documentElement.dataset.theme || "light");
  themeToggle?.addEventListener("click", () => {
    const nextTheme = document.documentElement.dataset.theme === "dark" ? "light" : "dark";
    localStorage.setItem("artspot-theme", nextTheme);
    applyTheme(nextTheme);
  });

  const appShell = document.querySelector(".app-shell");
  if (appShell) {
    let pinchGesture = null;
    let pinchResetTimer = null;
    const touchDistance = touches => Math.hypot(
      touches[0].clientX - touches[1].clientX,
      touches[0].clientY - touches[1].clientY);
    const resetPinchZoom = () => {
      if (!pinchGesture) return;
      pinchGesture = null;
      appShell.classList.remove("pinch-zooming");
      appShell.classList.add("pinch-returning");
      appShell.style.setProperty("--pinch-scale", "1");
      clearTimeout(pinchResetTimer);
      pinchResetTimer = setTimeout(() => {
        appShell.classList.remove("pinch-returning");
        appShell.style.removeProperty("--pinch-scale");
        appShell.style.removeProperty("--pinch-origin-x");
        appShell.style.removeProperty("--pinch-origin-y");
      }, 220);
    };
    appShell.addEventListener("touchstart", event => {
      if (!matchMedia("(max-width: 700px)").matches || event.touches.length !== 2) return;
      clearTimeout(pinchResetTimer);
      const rect = appShell.getBoundingClientRect();
      const centerX = (event.touches[0].clientX + event.touches[1].clientX) / 2;
      const centerY = (event.touches[0].clientY + event.touches[1].clientY) / 2;
      pinchGesture = { distance: touchDistance(event.touches) };
      appShell.style.setProperty("--pinch-origin-x", `${Math.max(0, Math.min(100, (centerX - rect.left) / rect.width * 100))}%`);
      appShell.style.setProperty("--pinch-origin-y", `${Math.max(0, Math.min(100, (centerY - rect.top) / rect.height * 100))}%`);
      appShell.classList.remove("pinch-returning");
      appShell.classList.add("pinch-zooming");
    }, { passive: true });
    appShell.addEventListener("touchmove", event => {
      if (!pinchGesture || event.touches.length !== 2) return;
      event.preventDefault();
      const scale = Math.max(1, Math.min(1.85, touchDistance(event.touches) / pinchGesture.distance));
      appShell.style.setProperty("--pinch-scale", scale.toFixed(3));
    }, { passive: false });
    appShell.addEventListener("touchend", event => {
      if (pinchGesture && event.touches.length < 2) resetPinchZoom();
    }, { passive: true });
    appShell.addEventListener("touchcancel", resetPinchZoom, { passive: true });
    document.addEventListener("gesturestart", event => {
      if (matchMedia("(max-width: 700px)").matches) event.preventDefault();
    }, { passive: false });
  }

  const mobileNavigation = document.querySelector(".bottom-nav");
  if (mobileNavigation) {
    let swipeStart = null;
    const interactiveSelector = "input, textarea, select, button, a, dialog, [data-no-swipe]";
    document.addEventListener("touchstart", event => {
      if (!matchMedia("(max-width: 700px)").matches) return;
      if (event.touches.length !== 1) {
        swipeStart = null;
        return;
      }
      if (event.target instanceof Element && event.target.closest(interactiveSelector)) return;
      const touch = event.touches[0];
      swipeStart = { x: touch.clientX, y: touch.clientY, at: Date.now() };
    }, { passive: true });
    document.addEventListener("touchend", event => {
      if (!swipeStart || event.changedTouches.length !== 1) {
        swipeStart = null;
        return;
      }
      const touch = event.changedTouches[0];
      const deltaX = touch.clientX - swipeStart.x;
      const deltaY = touch.clientY - swipeStart.y;
      const elapsed = Date.now() - swipeStart.at;
      swipeStart = null;
      if (elapsed > 800 || Math.abs(deltaX) < 70 || Math.abs(deltaX) < Math.abs(deltaY) * 1.35) return;
      const links = [...mobileNavigation.querySelectorAll(".bottom-nav__item")];
      const currentIndex = links.findIndex(link => link.classList.contains("is-active"));
      if (currentIndex < 0) return;
      const nextIndex = deltaX < 0 ? currentIndex + 1 : currentIndex - 1;
      if (nextIndex < 0 || nextIndex >= links.length) return;
      window.location.assign(links[nextIndex].href);
    }, { passive: true });
    document.addEventListener("touchcancel", () => { swipeStart = null; }, { passive: true });
  }

  const money = value => new Intl.NumberFormat("es-AR", { style: "currency", currency: "ARS", maximumFractionDigits: 0 }).format(value);
  const escapeHtml = value => String(value ?? "").replace(/[&<>"']/g, character => ({
    "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#039;"
  })[character]);
  const toast = message => {
    const node = document.getElementById("toast");
    if (!node) return;
    node.textContent = message;
    node.classList.add("show");
    setTimeout(() => node.classList.remove("show"), 2200);
  };

  const form = document.getElementById("schoolForm");
  if (form) {
    const dateInput = document.getElementById("selectedDate");
    const loadedDate = dateInput.value;
    dateInput.addEventListener("change", () => {
      if (dateInput.min && dateInput.value < dateInput.min) {
        dateInput.value = loadedDate;
        toast("No se pueden gestionar fechas anteriores a hoy");
        return;
      }
      if (dateInput.value) dateInput.form.requestSubmit();
    });
    const fallbackFunctions = {
      1: {
        ticket: 8500,
        label: "1.ª función · 11:00",
        time: "11:00",
        room: "Sala Principal",
        variablePrices: false,
        schools: [
          { id: "belgrano", name: "Colegio Manuel Belgrano", estimated: 42, cash: true, transfer: false, ticketOfficeNotes: "Abona en efectivo al llegar.", specialInstructions: "Al finalizar, los actores realizarán una breve entrevista para este colegio.", theaterInformation: "El ingreso del contingente se realiza por la puerta lateral." },
          { id: "san-jose", name: "Instituto San José", estimated: 36, cash: false, transfer: true, ticketOfficeNotes: "Transferencia informada por administración." },
          { id: "sarmiento", name: "Escuela Domingo F. Sarmiento", estimated: 51, cash: true, transfer: true, ticketOfficeNotes: "Una parte en efectivo y el saldo por transferencia." }
        ]
      },
      2: {
        ticket: 9000,
        label: "2.ª función · 14:30",
        time: "14:30",
        room: "Sala Principal",
        variablePrices: false,
        schools: [
          { id: "modelo", name: "Colegio Modelo", estimated: 48, cash: true, transfer: true, ticketOfficeNotes: "Consultar en boletería al llegar." },
          { id: "del-sol", name: "Instituto del Sol", estimated: 31, cash: true, transfer: false, ticketOfficeNotes: "" }
        ]
      }
    };
    const hasExternalFunctionList = Array.isArray(window.artSpotPageData?.functions);
    const functions = hasExternalFunctionList
      ? Object.fromEntries(window.artSpotPageData.functions.map(item => [item.id, item]))
      : fallbackFunctions;
    let records = [];
    let editingId = null;
    let pendingItem = null;
    const antiforgeryToken = form.querySelector('input[name="__RequestVerificationToken"]').value;
    const fnSelect = document.getElementById("functionSelect");
    const schoolSelect = document.getElementById("schoolSelect");
    const actual = document.getElementById("actualStudents");
    const expected = document.getElementById("expectedStudents");
    const custom = document.getElementById("customSchool");
    const customTicket = document.getElementById("customTicket");
    const customTicketField = document.getElementById("customTicketField");
    const info = document.getElementById("schoolInfo");
    const unexpected = document.getElementById("unexpectedField");
    const submitSchoolButton = form.querySelector("button[type=submit]");
    const confirmedWarning = document.getElementById("alreadyConfirmedWarning");
    const editTicketButton = document.getElementById("editTicketValue");
    const manualTicketNote = document.getElementById("manualTicketNote");
    let manualTicket = null;

    if (Object.keys(functions).length === 0) {
      document.getElementById("functionSelectorField")?.classList.add("is-hidden");
      document.getElementById("noFunctionsMessage")?.classList.remove("is-hidden");
      document.querySelector(".content-grid")?.classList.add("is-hidden");
      document.querySelectorAll(".totals-section").forEach(section => section.classList.add("is-hidden"));
      return;
    }

    const currentFunction = () => functions[fnSelect.value];
    const functionStorageKey = () =>
      `${window.artSpotPageData?.date || document.getElementById("selectedDate").value}|${fnSelect.value}`;
    const selectedDate = () =>
      window.artSpotPageData?.date || document.getElementById("selectedDate").value;
    const postJson = async (handler, body) => {
      const response = await fetch(`/?handler=${handler}`, {
        method: "POST",
        headers: { "Content-Type": "application/json", "RequestVerificationToken": antiforgeryToken },
        body: JSON.stringify(body)
      });
      if (!response.ok) {
        const error = await response.json().catch(() => ({}));
        throw new Error(error.message || "No se pudo guardar el cambio");
      }
      return response.json();
    };
    const loadRecords = async () => {
      try {
        const response = await fetch(`/?handler=Registros&funcionId=${encodeURIComponent(functionStorageKey())}`);
        if (!response.ok) throw new Error();
        records = await response.json();
      } catch {
        records = [];
        toast("No se pudieron cargar los registros guardados");
      }
      render();
    };
    const loadDailyCash = async () => {
      try {
        const response = await fetch(`/?handler=EfectivoDia&fecha=${encodeURIComponent(selectedDate())}`);
        if (!response.ok) throw new Error();
        const result = await response.json();
        document.getElementById("dailyCashTotal").textContent = money(result.total);
        document.getElementById("dailySeatsTotal").textContent = result.seats;
      } catch {
        document.getElementById("dailyCashTotal").textContent = "No disponible";
        document.getElementById("dailySeatsTotal").textContent = "No disponible";
      }
    };
    const currentSchool = () => currentFunction().schools.find(s => s.id === schoolSelect.value);
    const currentTicket = () => {
      if (manualTicket !== null) return manualTicket;
      const school = currentSchool();
      if (school?.ticket != null) return Number(school.ticket);
      if (schoolSelect.value === "unexpected" && currentFunction().variablePrices) return Number(customTicket.value) || 0;
      return Number(currentFunction().ticket) || 0;
    };
    const applyFunctionMetadata = () => {
      const selected = currentFunction();
      document.getElementById("functionSummaryName").textContent = selected.label || selected.time;
      document.getElementById("showTitle").textContent = "Vikings";
      if (window.artSpotPageData?.date) {
        document.getElementById("functionDate").textContent = new Intl.DateTimeFormat("es-AR", { dateStyle: "full", timeZone: "UTC" }).format(new Date(`${window.artSpotPageData.date}T12:00:00Z`));
      }
    };
    const populateSchools = () => {
      schoolSelect.innerHTML = '<option value="">Seleccionar colegio…</option>' +
        currentFunction().schools.map(s => `<option value="${escapeHtml(s.id)}">${escapeHtml(s.name)}</option>`).join("") +
        '<option value="unexpected">＋ Colegio inesperado</option>';
      resetForm();
    };
    const resetForm = () => {
      schoolSelect.value = "";
      custom.value = "";
      customTicket.value = "";
      manualTicket = null;
      actual.value = "";
      expected.value = "0";
      document.getElementById("paysCash").checked = false;
      document.getElementById("paysTransfer").checked = false;
      document.getElementById("ticketOfficeNotes").value = "";
      document.getElementById("specialInstructionsText").value = "";
      document.getElementById("specialInstructionsField").classList.add("is-hidden");
      document.getElementById("theaterInformationText").value = "";
      document.getElementById("theaterInformationField").classList.add("is-hidden");
      editingId = null;
      info.classList.add("is-hidden");
      unexpected.classList.add("is-hidden");
      customTicketField.classList.add("is-hidden");
      document.getElementById("chargePreview").textContent = money(0);
      confirmedWarning.classList.add("is-hidden");
      confirmedWarning.textContent = "";
      editTicketButton.classList.add("is-hidden");
      manualTicketNote.classList.add("is-hidden");
      submitSchoolButton.disabled = false;
      submitSchoolButton.innerHTML = "<span>＋</span> Guardar colegio";
    };
    const updatePreview = () => {
      document.getElementById("chargePreview").textContent = money((Number(actual.value) || 0) * currentTicket());
    };
    const updateTicketDisplay = () => {
      document.getElementById("ticketValue").textContent = currentTicket() > 0 ? money(currentTicket()) : "Ingresar valor";
      manualTicketNote.classList.toggle("is-hidden", manualTicket === null);
    };
    const render = () => {
      const list = document.getElementById("recordsList");
      document.getElementById("emptyState").classList.toggle("is-hidden", records.length > 0);
      list.innerHTML = records.map(r => `<article class="record">
        <div><h3>${escapeHtml(r.name)}</h3><div class="record-data"><span><strong>${r.students}</strong> presentes</span><span><strong>${r.expected}</strong> esperados</span><span>${r.cash && r.transfer ? "Efectivo + transferencia" : r.cash ? "Efectivo" : "Transferencia"}</span></div></div>
        <div class="record-amount"><strong>${money(r.students * r.ticket)}</strong><small>Caja: ${money(r.cashAmount)} · Transferencia: ${money(r.students * r.ticket - r.cashAmount)}</small><div class="record-actions"><button class="add" data-add="${r.id}">＋ Sumar</button><button data-edit="${r.id}">Editar</button><button class="delete" data-delete="${r.id}">Eliminar</button></div></div>
      </article>`).join("");
      document.getElementById("recordCount").textContent = `${records.length} ${records.length === 1 ? "registrado" : "registrados"}`;
      const students = records.reduce((a, r) => a + r.students, 0);
      const expectedTotal = records.reduce((a, r) => a + r.expected, 0);
      const amount = records.reduce((a, r) => a + r.cashAmount, 0);
      document.getElementById("totalStudents").textContent = students;
      document.getElementById("totalExpected").textContent = expectedTotal;
      document.getElementById("totalPeople").textContent = students;
      document.getElementById("totalAmount").textContent = money(amount);
      document.getElementById("sendToArtSpot").disabled = records.length === 0;
    };

    fnSelect.addEventListener("change", async () => {
      fnSelect.dataset.previous = fnSelect.value;
      applyFunctionMetadata();
      populateSchools();
      await loadRecords();
      await loadDailyCash();
    });
    schoolSelect.addEventListener("change", () => {
      manualTicket = null;
      const school = currentSchool();
      const isUnexpected = schoolSelect.value === "unexpected";
      const isAlreadyConfirmed = Boolean(school?.confirmed);
      editTicketButton.classList.toggle("is-hidden", !school);
      manualTicketNote.classList.add("is-hidden");
      submitSchoolButton.disabled = isAlreadyConfirmed;
      confirmedWarning.classList.toggle("is-hidden", !isAlreadyConfirmed);
      confirmedWarning.textContent = isAlreadyConfirmed
        ? `${school.name} ya fue cargado con anterioridad en ArtSpot. Los datos existentes no serán modificados.`
        : "";
      if (isAlreadyConfirmed) toast(`${school.name} ya fue cargado anteriormente`);
      unexpected.classList.toggle("is-hidden", !isUnexpected);
      customTicketField.classList.toggle("is-hidden", !isUnexpected || !currentFunction().variablePrices);
      info.classList.toggle("is-hidden", !school && !isUnexpected);
      if (school) {
        expected.value = school.estimated;
        document.getElementById("paysCash").checked = school.cash;
        document.getElementById("paysTransfer").checked = school.transfer;
        document.getElementById("ticketOfficeNotes").value = school.ticketOfficeNotes || "";
        const instructions = school.specialInstructions?.trim() || "";
        document.getElementById("specialInstructionsText").value = instructions;
        document.getElementById("specialInstructionsField").classList.toggle("is-hidden", !instructions);
        const theaterInformation = school.theaterInformation?.trim() || "";
        document.getElementById("theaterInformationText").value = theaterInformation;
        document.getElementById("theaterInformationField").classList.toggle("is-hidden", !theaterInformation);
      } else if (isUnexpected) {
        expected.value = "0";
        document.getElementById("paysCash").checked = true;
        document.getElementById("paysTransfer").checked = false;
        document.getElementById("ticketOfficeNotes").value = "Colegio inesperado: sin observaciones en ArtSpot.";
        document.getElementById("specialInstructionsText").value = "";
        document.getElementById("specialInstructionsField").classList.add("is-hidden");
        document.getElementById("theaterInformationText").value = "";
        document.getElementById("theaterInformationField").classList.add("is-hidden");
      }
      updateTicketDisplay();
      updatePreview();
    });
    editTicketButton.addEventListener("click", () => {
      const school = currentSchool();
      if (!school) return;
      const entered = prompt(`Ingresá el valor correcto del ticket para ${school.name}:`, String(currentTicket() || ""));
      if (entered === null) return;
      const normalized = entered.includes(",")
        ? entered.replace(/\./g, "").replace(",", ".")
        : entered;
      const correctedValue = Number(normalized);
      if (!Number.isFinite(correctedValue) || correctedValue <= 0) {
        return toast("Ingresá un valor de ticket válido");
      }
      manualTicket = correctedValue;
      updateTicketDisplay();
      updatePreview();
      toast("Valor del ticket corregido");
    });
    actual.addEventListener("input", updatePreview);
    customTicket.addEventListener("input", () => {
      updateTicketDisplay();
      updatePreview();
    });
    form.addEventListener("submit", event => {
      event.preventDefault();
      const school = currentSchool();
      if (school?.confirmed) {
        return toast(`${school.name} ya fue cargado con anterioridad en ArtSpot`);
      }
      const name = schoolSelect.value === "unexpected" ? custom.value.trim() : school?.name;
      if (!name) return toast("Seleccioná o ingresá un colegio");
      const duplicate = records.find(record =>
        record.id !== editingId &&
        ((schoolSelect.value !== "unexpected" && record.schoolId === schoolSelect.value) ||
         record.name.trim().toLocaleLowerCase("es-AR") === name.trim().toLocaleLowerCase("es-AR")));
      if (duplicate) return toast("Este colegio ya fue cargado. Usá Editar o + Sumar.");
      const cash = document.getElementById("paysCash").checked;
      const transfer = document.getElementById("paysTransfer").checked;
      if (!cash && !transfer) return toast("Seleccioná al menos una forma de pago");
      const ticket = currentTicket();
      if (ticket <= 0) return toast("Ingresá un valor de ticket válido");
      const total = Number(actual.value) * ticket;
      const previous = records.find(r => r.id === editingId);
      const item = { id: editingId || null, schoolId: schoolSelect.value, name, students: Number(actual.value), expected: Number(expected.value), ticket, cash, transfer, cashAmount: cash && !transfer ? total : 0 };
      continueSavingItem(item, previous);
    });
    document.getElementById("recordsList").addEventListener("click", event => {
      const add = event.target.dataset.add;
      const edit = event.target.dataset.edit;
      const remove = event.target.dataset.delete;
      if (add) {
        const r = records.find(item => item.id === Number(add));
        const dialog = document.getElementById("addStudentsDialog");
        dialog.dataset.recordId = r.id;
        document.getElementById("addSchoolName").textContent = r.name;
        document.getElementById("studentsToAdd").value = "";
        dialog.showModal();
        setTimeout(() => document.getElementById("studentsToAdd").focus(), 50);
      }
      if (remove) {
        if (!confirm("¿Eliminar este colegio cargado?")) return;
        postJson("EliminarRegistro", { id: Number(remove) })
          .then(() => {
            records = records.filter(r => r.id !== Number(remove));
            render();
            loadDailyCash();
            toast("Colegio eliminado");
          })
          .catch(error => toast(error.message));
      }
      if (edit) {
        const r = records.find(item => item.id === Number(edit));
        editingId = r.id; schoolSelect.value = r.schoolId;
        schoolSelect.dispatchEvent(new Event("change"));
        if (r.schoolId === "unexpected") {
          custom.value = r.name;
          customTicket.value = r.ticket;
        } else {
          manualTicket = Number(r.ticket);
          updateTicketDisplay();
        }
        actual.value = r.students; expected.value = r.expected; updatePreview();
        document.getElementById("paysCash").checked = r.cash;
        document.getElementById("paysTransfer").checked = r.transfer;
        form.querySelector("button[type=submit]").textContent = "Guardar cambios";
        form.scrollIntoView({ behavior: "smooth", block: "start" });
      }
    });
    const saveItem = async item => {
      const wasEditing = Boolean(editingId);
      const selected = currentFunction();
      const payload = {
        id: item.id,
        functionId: functionStorageKey(),
        date: window.artSpotPageData?.date || document.getElementById("selectedDate").value,
        time: `${selected.time}:00`,
        room: selected.room || "Sala sin identificar",
        roomId: selected.roomId || "",
        schoolId: item.schoolId,
        name: item.name,
        isUnexpected: item.schoolId === "unexpected",
        students: item.students,
        expected: item.expected,
        ticket: item.ticket,
        cash: item.cash,
        transfer: item.transfer,
        cashAmount: item.cashAmount,
        sourceConfirmed: Boolean(currentSchool()?.confirmed)
      };
      try {
        const saved = await postJson("GuardarRegistro", payload);
        if (editingId) records = records.map(r => r.id === editingId ? saved : r);
        else records.push(saved);
        render();
        resetForm();
        loadDailyCash();
        toast(wasEditing ? "Cambios guardados" : "Colegio agregado");
      } catch (error) {
        toast(error.message);
      }
    };
    const continueSavingItem = (item, previous) => {
      const total = item.students * item.ticket;
      if (item.cash && item.transfer) {
        pendingItem = item;
        document.getElementById("cashDialogTotal").textContent = `Total a cobrar: ${money(total)}. La transferencia no se sumará a caja.`;
        document.getElementById("cashAmount").value = previous?.cashAmount ?? "";
        document.getElementById("cashAmount").max = total;
        document.getElementById("cashAmountDialog").showModal();
        return;
      }
      saveItem(item);
    };
    const cashDialog = document.getElementById("cashAmountDialog");
    const closeCashDialog = () => { cashDialog.close(); pendingItem = null; };
    document.getElementById("closeCashDialog").addEventListener("click", closeCashDialog);
    document.getElementById("cancelCashDialog").addEventListener("click", closeCashDialog);
    cashDialog.addEventListener("click", event => {
      if (event.target === cashDialog) closeCashDialog();
    });
    document.getElementById("cashAmountForm").addEventListener("submit", event => {
      event.preventDefault();
      const amount = Number(document.getElementById("cashAmount").value);
      const total = pendingItem.students * pendingItem.ticket;
      if (!Number.isFinite(amount) || amount < 0 || amount > total) return toast("El efectivo no puede superar el total");
      pendingItem.cashAmount = amount;
      cashDialog.close();
      saveItem(pendingItem);
      pendingItem = null;
    });
    const addDialog = document.getElementById("addStudentsDialog");
    const closeAddDialog = () => addDialog.close();
    document.getElementById("closeAddDialog").addEventListener("click", closeAddDialog);
    document.getElementById("cancelAddDialog").addEventListener("click", closeAddDialog);
    addDialog.addEventListener("click", event => {
      if (event.target === addDialog) closeAddDialog();
    });
    document.getElementById("addStudentsForm").addEventListener("submit", async event => {
      event.preventDefault();
      const amount = Number(document.getElementById("studentsToAdd").value);
      if (!Number.isInteger(amount) || amount < 1) return toast("Ingresá una cantidad válida");
      const record = records.find(item => item.id === Number(addDialog.dataset.recordId));
      if (!record) return closeAddDialog();
      try {
        const saved = await postJson("SumarAlumnos", { id: record.id, amount });
        record.students = saved.students;
        record.cashAmount = saved.cashAmount;
        render();
        closeAddDialog();
        loadDailyCash();
        toast(`Se sumaron ${amount} ${amount === 1 ? "alumno" : "alumnos"}`);
      } catch (error) {
        toast(error.message);
      }
    });
    fnSelect.innerHTML = Object.entries(functions)
      .map(([id, item]) => `<option value="${escapeHtml(id)}">${escapeHtml(item.label || item.time)}</option>`)
      .join("");
    document.getElementById("sendToArtSpot").addEventListener("click", async event => {
      if (!records.length) return;
      if (!confirm("¿Enviar Tickets Real y confirmar en ArtSpot todos los colegios cargados de esta función?")) return;
      const button = event.currentTarget;
      button.disabled = true;
      const originalText = button.textContent;
      button.textContent = "Enviando…";
      try {
        const result = await postJson("EnviarArtSpot", { functionId: functionStorageKey() });
        toast(result.message);
      } catch (error) {
        toast(error.message);
      } finally {
        button.textContent = originalText;
        button.disabled = records.length === 0;
      }
    });
    applyFunctionMetadata();
    fnSelect.dataset.previous = fnSelect.value; populateSchools(); loadRecords(); loadDailyCash();
  }

  const timeSelect = document.getElementById("timeFunctionSelect");
  if (timeSelect) {
    const timingProfiles = {
      theater: { sound: 45, doors: 30 },
      school: { sound: 30, doors: 15 }
    };
    const timeZones = {
      argentina: { label: "Argentina", iana: "America/Argentina/Buenos_Aires" },
      chile: { label: "Chile", iana: "America/Santiago" },
      "costa-rica": { label: "Costa Rica", iana: "America/Costa_Rica" },
      uruguay: { label: "Uruguay", iana: "America/Montevideo" },
      taiwan: { label: "Taiwán", iana: "Asia/Taipei" },
      turquia: { label: "Turquía", iana: "Europe/Istanbul" }
    };
    const timeZoneSelect = document.getElementById("timeZoneSelect");
    let selectedTimeZoneKey = localStorage.getItem("artspot-time-zone") || "argentina";
    if (!timeZones[selectedTimeZoneKey]) selectedTimeZoneKey = "argentina";
    timeZoneSelect.value = selectedTimeZoneKey;
    const selectedTimeZone = () => timeZones[selectedTimeZoneKey];
    const timeZoneOffsetLabel = (instant, iana) => {
      const part = new Intl.DateTimeFormat("en", { timeZone: iana, timeZoneName: "longOffset" })
        .formatToParts(instant).find(item => item.type === "timeZoneName")?.value || "GMT";
      if (part === "GMT") return "UTC±00:00";
      const match = part.match(/GMT([+-])(\d{1,2}):?(\d{2})?/);
      if (!match) return part.replace("GMT", "UTC");
      const sign = match[1] === "+" ? "+" : "−";
      return `UTC${sign}${String(match[2]).padStart(2, "0")}:${match[3] || "00"}`;
    };
    const zonedLocalToDate = (date, time, iana) => {
      const [year, month, day] = date.split("-").map(Number);
      const [hour, minute] = time.split(":").map(Number);
      const desiredAsUtc = Date.UTC(year, month - 1, day, hour, minute, 0);
      let guess = desiredAsUtc;
      const formatter = new Intl.DateTimeFormat("en-CA", {
        timeZone: iana, year: "numeric", month: "2-digit", day: "2-digit",
        hour: "2-digit", minute: "2-digit", second: "2-digit", hourCycle: "h23"
      });
      for (let attempt = 0; attempt < 3; attempt++) {
        const parts = Object.fromEntries(formatter.formatToParts(new Date(guess)).map(item => [item.type, item.value]));
        const representedAsUtc = Date.UTC(Number(parts.year), Number(parts.month) - 1,
          Number(parts.day), Number(parts.hour), Number(parts.minute), Number(parts.second));
        const correction = desiredAsUtc - representedAsUtc;
        guess += correction;
        if (correction === 0) break;
      }
      return new Date(guess);
    };
    let timingMode = localStorage.getItem("artspot-timing-mode") || "theater";
    if (!timingProfiles[timingMode]) timingMode = "theater";
    const timingModeButtons = document.querySelectorAll("[data-timing-mode]");
    const applyTimingMode = mode => {
      timingMode = mode;
      localStorage.setItem("artspot-timing-mode", mode);
      const profile = timingProfiles[mode];
      document.getElementById("soundCountdown").dataset.offset = profile.sound;
      document.getElementById("doorsCountdown").dataset.offset = profile.doors;
      timingModeButtons.forEach(button => {
        const active = button.dataset.timingMode === mode;
        button.classList.toggle("is-active", active);
        button.setAttribute("aria-pressed", String(active));
      });
    };
    const timesDateInput = document.getElementById("timesSelectedDate");
    const loadedTimesDate = timesDateInput.value;
    timesDateInput.addEventListener("change", () => {
      if (timesDateInput.min && timesDateInput.value < timesDateInput.min) {
        timesDateInput.value = loadedTimesDate;
        toast("No se pueden gestionar fechas anteriores a hoy");
        return;
      }
      if (timesDateInput.value) timesDateInput.form.requestSubmit();
    });
    const timesData = window.artSpotTimesData || {
      date: new Date().toISOString().slice(0, 10),
      functions: [
        { id: "1", label: "1.ª función · 11:00", time: "11:00", room: "Sala Principal" },
        { id: "2", label: "2.ª función · 14:30", time: "14:30", room: "Sala Principal" }
      ]
    };
    timeSelect.innerHTML = timesData.functions
      .map(item => `<option value="${escapeHtml(item.id)}">${escapeHtml(item.label)}</option>`)
      .join("");
    if (timesData.functions.length === 0) {
      document.getElementById("timeFunctionSelector")?.classList.add("is-hidden");
      document.getElementById("timesNoFunctionsMessage")?.classList.remove("is-hidden");
      document.querySelector(".times-page")?.classList.add("is-hidden");
      return;
    }
    const selectedTimeFunction = () => timesData.functions.find(item => item.id === timeSelect.value);
    const addMinutes = (time, delta) => {
      const [h, m] = time.split(":").map(Number);
      const total = ((h * 60 + m + delta) % 1440 + 1440) % 1440;
      return `${String(Math.floor(total / 60)).padStart(2, "0")}:${String(total % 60).padStart(2, "0")}`;
    };
    const update = () => {
      const now = new Date();
      const zone = selectedTimeZone();
      const parts = new Intl.DateTimeFormat("en-GB", { timeZone: zone.iana, hour: "2-digit", minute: "2-digit", second: "2-digit", hourCycle: "h23" }).formatToParts(now);
      const values = Object.fromEntries(parts.map(p => [p.type, p.value]));
      document.getElementById("currentClock").textContent = `${values.hour}:${values.minute}:${values.second}`;
      const offsetLabel = timeZoneOffsetLabel(now, zone.iana);
      document.getElementById("currentZoneLabel").textContent = `Hora actual en ${zone.label}`;
      document.getElementById("timesRoom").textContent = `${zone.label} · ${offsetLabel}`;
      document.getElementById("timezoneNote").textContent = `Los tiempos se calculan automáticamente con la hora de ${zone.label} (${offsetLabel}).`;
      const selected = selectedTimeFunction();
      if (!selected) {
        document.querySelectorAll(".countdown-value strong").forEach(value => value.textContent = "SIN FUNCIÓN");
        return;
      }
      const show = selected.time;
      document.getElementById("timesDate").textContent = new Intl.DateTimeFormat("es-AR", { dateStyle: "full", timeZone: "UTC" }).format(new Date(`${timesData.date}T12:00:00Z`));
      const profile = timingProfiles[timingMode];
      document.getElementById("soundTime").textContent = addMinutes(show, -profile.sound);
      document.getElementById("doorsTime").textContent = addMinutes(show, -profile.doors);
      document.getElementById("showTime").textContent = show;
      const showTarget = zonedLocalToDate(timesData.date, show, zone.iana);
      document.querySelectorAll(".countdown-card").forEach(card => {
        const target = new Date(showTarget.getTime() - Number(card.dataset.offset) * 60000);
        const diff = Math.floor((target.getTime() - now.getTime()) / 1000);
        const value = card.querySelector(".countdown-value strong");
        card.classList.toggle("done", diff <= 0);
        value.textContent = diff <= 0 ? "CUMPLIDO" : `${String(Math.floor(diff / 3600)).padStart(2, "0")}:${String(Math.floor((diff % 3600) / 60)).padStart(2, "0")}:${String(diff % 60).padStart(2, "0")}`;
      });
    };
    timingModeButtons.forEach(button => button.addEventListener("click", () => {
      applyTimingMode(button.dataset.timingMode);
      update();
    }));
    applyTimingMode(timingMode);
    timeZoneSelect.addEventListener("change", () => {
      selectedTimeZoneKey = timeZoneSelect.value;
      localStorage.setItem("artspot-time-zone", selectedTimeZoneKey);
      update();
    });
    timeSelect.addEventListener("change", update); update(); setInterval(update, 1000);
  }
})();
