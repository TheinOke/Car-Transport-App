(() => {
    const list = document.getElementById("reservation-list");
    const addButton = document.getElementById("add-car");
    const template = document.getElementById("reservation-template");

    function updateRows() {
        const rows = list.querySelectorAll("[data-reservation]");
        rows.forEach((row, index) => {
            row.querySelector("[data-reservation-title]").textContent = "Car " + (index + 1);
            row.querySelector("[data-remove-car]").hidden = rows.length === 1;
            for (const field of row.querySelectorAll("[name], [id], [for], [data-valmsg-for]")) {
                for (const attribute of ["name", "id", "for", "data-valmsg-for"]) {
                    const value = field.getAttribute(attribute);
                    if (value === null) {
                        continue;
                    }
                    field.setAttribute(attribute, value
                        .replace(/^(ReservationTemplate\.|Reservations\[[0-9]+\]\.)/, "Reservations[" + index + "].")
                        .replace(/^(ReservationTemplate_|Reservations_[0-9]+__)/, "Reservations_" + index + "__"));
                }
            }
        });
    }

    addButton.hidden = false;
    addButton.addEventListener("click", () => {
        const row = template.content.firstElementChild.cloneNode(true);
        list.append(row);
        updateRows();
        row.querySelector("select").focus();
    });

    list.addEventListener("click", event => {
        const removeButton = event.target.closest("[data-remove-car]");
        if (removeButton && list.querySelectorAll("[data-reservation]").length > 1) {
            removeButton.closest("[data-reservation]").remove();
            updateRows();
            addButton.focus();
        }
    });

    updateRows();
})();
