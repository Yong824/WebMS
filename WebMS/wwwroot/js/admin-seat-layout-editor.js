(function () {
    'use strict';

    // ─── Read config from the bridge script ───
    const config = window.SeatLayoutEditor;
    if (!config) {
        console.error('SeatLayoutEditor config not found. Check the bridge script in the view.');
        return;
    }

    const initialState = config.initialState;

    // sl = seat layout
    let sl = {
        id: initialState.id,
        name: initialState.name,
        rows: initialState.totalRow,
        cols: initialState.totalColumn,
        isTemplate: initialState.isTemplate,
        isOngoing: initialState.isOngoing,
        returnUrl: initialState.returnUrl,
        hallId: initialState.hallId || null,
        cells: [],
        rowSections: [],
        sections: (initialState.sections).sort((a, b) => a.displayOrder - b.displayOrder),
        currentTool: initialState.isOngoing ? "Broken" : "Seat",
        currentCategory: "Standard"
    };

    // Convert server cells to 2D grid
    const cellMap = {};
    (initialState.cells || []).forEach(c => { cellMap[`${c.row}-${c.col}`] = c; });

    for (let r = 0; r < sl.rows; r++) {
        sl.cells[r] = [];
        let foundSection = null;

        for (let c = 0; c < sl.cols; c++) {
            const cell = cellMap[`${r}-${c}`];
            if (cell) {
                sl.cells[r][c] = {
                    id: cell.id ?? null,
                    type: cell.type,
                    category: cell.category,
                    section: cell.sectionLevel,
                    label: cell.label,
                    isBroken: cell.isBroken
                };

                if (cell.sectionLevel && !foundSection)
                    foundSection = cell.sectionLevel;

            } else {
                sl.cells[r][c] = { type: "Empty", label: "Empty", isBroken: false }; //default to empty
            }
        }
        // Default row section to Orchestra if any seat has a section, otherwise default to Orchestra
        sl.rowSections[r] = foundSection || null;
    }

    // ─── RENDER GRID ───
    function renderGrid() {
        const grid = document.getElementById('seatGrid');
        // Add an extra 40px column for the Row Headers
        grid.style.gridTemplateColumns = `40px repeat(${sl.cols}, 32px)`;   // 10 cols = 40px 32px 32px ... 32px
        grid.innerHTML = '';

        for (let r = 0; r < sl.rows; r++) {
            // 1. Render Row Header (Section Indicator)
            const sec = sl.rowSections[r];
            // const secObj = sl.sections.find(s => s.levelName === sec);   // TODO: To be remove, unused line
            const secClass = sec ? `section-${sec.toLowerCase()}` : 'section-none';
            const secChar = sec === "Orchestra" ? "O" : sec === "Mezzanine" ? "M" : sec === "Balcony" ? "B" : "-";

            const header = document.createElement('div');
            header.className = `row-header ${secClass}`;
            header.innerHTML = secChar;
            header.title = `Row ${r + 1}: ${sec || 'No Section'}`;
            if (!sl.isOngoing) {
                header.addEventListener('mousedown', (e) => {
                    e.preventDefault();
                    sectionPainting = true;
                    cycleRowSection(r);
                });
                header.addEventListener('mouseenter', () => {
                    if (sectionPainting)
                        setRowSection(r, activeSectionBrush);
                });
            }
            grid.appendChild(header);

            // 2. Render Seats
            for (let c = 0; c < sl.cols; c++) {
                const cell = sl.cells[r][c];
                const div = document.createElement('div');
                div.id = `cell-${r}-${c}`;
                div.className = getCellClass(cell);
                div.title = cell.label || `${r},${c}`;

                div.addEventListener('mousedown', (e) => {
                    e.preventDefault();
                    painting = true;
                    paint(r, c);
                });
                div.addEventListener('mouseenter', () => {
                    if (painting)
                        paint(r, c);
                });

                grid.appendChild(div);
            }
        }
    }

    function getCellClass(cell) {
        let cls = `cell type-${cell.type.toLowerCase()}`;
        if (cell.type === "Seat" && cell.category && cell.category !== "Standard") {
            cls += ` ${cell.category.toLowerCase()}`;
        }
        if (cell.isBroken) cls += " broken";
        return cls;
    }

    // ─── PAINT LOGIC ───
    let painting = false;
    let sectionPainting = false;
    let activeSectionBrush = "Orchestra"; // Default section for dragging

    document.addEventListener('mouseup', () => {
        painting = false;
        sectionPainting = false;
    });

    function paint(r, c) {
        if (sl.currentTool === "Seat") {
            sl.cells[r][c] = {
                ...sl.cells[r][c],
                type: sl.currentTool,
                category: sl.currentCategory,
                section: sl.rowSections[r],
                label: `${toRowLabel(r)}${c + 1}`,
                isBroken: false
            };
        }
        else if (sl.currentTool === "Broken") {
            if (sl.cells[r][c]?.type === "Seat") {
                sl.cells[r][c] = {
                    ...sl.cells[r][c],
                    isBroken: !sl.cells[r][c].isBroken
                };
            }
        }
        else {
            sl.cells[r][c] = {
                ...sl.cells[r][c],
                type: sl.currentTool,
                category: null,
                section: null,
                label: sl.currentTool,
                isBroken: false
            };
        }

        const div = document.getElementById(`cell-${r}-${c}`);
        if (div) {
            div.className = getCellClass(sl.cells[r][c]);
            div.title = sl.cells[r][c].label
        }
    }

    // ─── ROW SECTION LOGIC ───
    function cycleRowSection(r) {
        const secs = ["Orchestra", "Mezzanine", "Balcony", null];
        let current = sl.rowSections[r];
        let nextIdx = (secs.indexOf(current) + 1) % secs.length;
        activeSectionBrush = secs[nextIdx]; // Set brush for dragging
        setRowSection(r, activeSectionBrush);
    }

    function setRowSection(r, sectionName) {
        sl.rowSections[r] = sectionName;

        // Update all seats in this row to match the new section
        for (let c = 0; c < sl.cols; c++) {
            if (sl.cells[r][c].type === "Seat") {
                sl.cells[r][c].section = sectionName;
            }
        }
        renderGrid(); // Re-render to update colors
    }

    // ─── PALETTE ───
    document.querySelectorAll('.palette-btn').forEach(btn => {
        btn.addEventListener('click', () => {
            document.querySelectorAll('.palette-btn').forEach(b => b.classList.remove('active'));
            btn.classList.add('active');
            sl.currentTool = btn.dataset.tool;
            sl.currentCategory = btn.dataset.cat || null;
        });
    });

    function renderSections() {
        const list = document.getElementById('sectionList');
        list.innerHTML = '';
        sl.sections.forEach((s, i) => {
            const div = document.createElement('div');
            div.className = 'mb-1 p-2 border rounded';
            div.style.background = (s.color || "#000") + '22';
            div.innerHTML = `
                            <div><strong>${s.levelName}</strong></div>
                            <input type="number" step="0.01" value="${s.priceModifier}" class="form-control form-control-sm mt-1">
                        `;

            const input = div.querySelector('input');

            input.addEventListener('change', () => {
                sl.sections[i].priceModifier = parseFloat(input.value) || 0;
            });

            list.appendChild(div);
        });
    }

    // ─── ADD/REMOVE ROWS & COLUMNS ───
    function addRow() {
        sl.rows++;
        sl.cells.push(new Array(sl.cols).fill(null).map(() => ({ type: "Empty", label: "Empty", isBroken: false })));
        sl.rowSections.push(null); // Default new row to Orchestra
        renderGrid();
    }
    function addCol() {
        sl.cols++;
        sl.cells.forEach(row => row.push({ type: "Empty", label: "Empty", isBroken: false }));
        renderGrid();
    }
    function removeRow() {
        if (sl.rows <= 1) return;
        sl.rows--;
        sl.cells.pop();
        sl.rowSections.pop();
        renderGrid();
    }
    function removeCol() {
        if (sl.cols <= 1) return;
        sl.cols--;
        sl.cells.forEach(row => row.pop());
        renderGrid();
    }

    document.getElementById('btnAddRow')?.addEventListener('click', addRow);
    document.getElementById('btnAddCol')?.addEventListener('click', addCol);
    document.getElementById('btnRemoveRow')?.addEventListener('click', removeRow);
    document.getElementById('btnRemoveCol')?.addEventListener('click', removeCol);

    // ─── SAVE ───
    document.getElementById('btnSave').addEventListener('click', async () => {
        sl.name = document.getElementById('layoutName').value;

        const cells = [];
        for (let r = 0; r < sl.rows; r++) {
            for (let c = 0; c < sl.cols; c++) {
                const cell = sl.cells[r][c];
                cells.push({
                    id: cell.id || null,
                    row: r, col: c,
                    type: cell.type,
                    category: cell.category || null,
                    sectionLevel: cell.section || null,
                    label: `${toRowLabel(r)}${c + 1}`,
                    isBroken: !!cell.isBroken
                });
            }
        }

        const dto = {
            id: sl.id,
            name: sl.name,
            totalRow: sl.rows,
            totalColumn: sl.cols,
            isTemplate: sl.isTemplate,   // ← read from state instead of hardcoded
            hallId: sl.hallId || null,       // TODO, allow admin to add layout to a hall
            sections: sl.sections.map((s, i) => ({ ...s, displayOrder: i + 1 })),
            cells: cells
        };

        const res = await fetch('/AdminSeatLayout/Save', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
                'RequestVerificationToken': document.querySelector('input[name="__RequestVerificationToken"]').value
            },
            body: JSON.stringify(dto)
        });

        if (res.ok) {
            alert("Template saved successfully!");
            window.location.href = sl.returnUrl ?? '/AdminSeatLayout';
        } else {
            const err = await res.json();
            alert("Save failed: " + (err.message || "Unknown error"));
        }
    });

    // ─── Helper ───
    function toRowLabel(number) {
        let label = "";

        while (number > 0) {
            number--;
            label = String.fromCharCode(65 + number % 26) + label;
            number = Math.floor(number / 26);
        }

        return label;
    }

    // ─── BOOT ───
    renderSections();
    renderGrid();
})();