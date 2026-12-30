<p align="center">
  <img src="https://raw.githubusercontent.com/CyberGems/CyberManager/main/src/CyberManager.UI/Assets/CyberManager.png" width="120" alt="CyberManager">
</p>

## ⚡ CyberManager {{VERSION}}: Release Notes

### 🚀 What's new in this release

<!-- IMPORTANT FOR AGENTS & MAINTAINERS: Always rewrite this entire section and highlights with the ACTUAL release notes for this specific new version before tagging. NEVER leave or copy previous version notes! Use 25-45 words for the summary, lead with user-facing changes, and do not repeat the app name or version. Keep the Spanish mirror inside the details block in sync: translate the summary and rewrite the highlights. -->
<!-- COVERAGE: list every commit since the previous tag before drafting. Give every user-facing change at least one highlight and group related commits into one. Skip internal refactors, CI, tests and dependency bumps with no visible effect; keep small visible fixes such as copy, tooltips, shortcuts, themes, icons, spacing, stability and perceptible performance. Review the draft if 15+ user-facing commits produce fewer than 6 highlights, or 40+ total commits fewer than 8. Patch releases may have 1-3 highlights or a plain maintenance-only note. -->
<!-- LENGTH: GitHub cuts release bodies around 10,000 characters on the releases list page and can split a link or table there, so keep this rendered body under 9,700 characters. `node .github/scripts/validate-release-summary.mjs` enforces it. -->
<!-- changelog-summary:start -->
Adds searchable Settings, a dedicated keyboard shortcuts sheet, and a compact zoom slider with a magnifier footer label. Unifies the action bars across both modes, adds a Silver accent tint, refreshes the app icon, and fixes compact dragging, widget corners and menu placement.
<!-- changelog-summary:end -->

> **New to CyberManager?** A lightweight Windows task manager with instant search, process insight, and a focused compact mode.

---

### ✨ Key Features & Highlights

**New features**

- 🔍 **Settings search**: press `Ctrl+F` to filter every setting from a pinned search row, with a live result count, an empty state, layered Escape handling and a short description for each section.
- ⌨️ **Keyboard shortcuts sheet**: a dedicated window lists every shortcut, and the Keyboard Everywhere pilot extends keyboard navigation across the app.
- 🎛️ **Footer zoom control**: Compact mode gains a compact zoom slider and the footer scale label becomes a magnifier, keeping the row text size easy to read and adjust.

**Improvements**

- 🧰 **One action bar**: Compact and Full now share the same toolbar order and colors, plus a titlebar widget toggle.
- 🎨 **Theme and icon refresh**: a new app icon with a crisp taskbar outline, a Silver accent tint, and a distinct coral replacing the near-duplicate teal.
- 🪟 **Compact and widget polish**: reliable window dragging, a header that fits the minimum width, correct menu placement, cleaner pills, logo outline and pin glyph, and widget corners that stay smooth at scaled DPI.
- 🖱️ **More responsive surfaces**: full-mode metric cards get the button hover, widget metrics are subtly interactive and draggable, the pause control has clearer wording, and kill items use the stop glyph.

**Fixes**

- 🧹 **Steadier details**: restored search focus no longer reopens the history, and service confirmations sit behind the modal backdrop.

**Maintenance**

- ⚙️ **Installer and docs**: scheduled task commands and quoting are fixed, an isolated installer startup test prints its logs on failure, system requirements are documented, and the release notes footer links to donations.

<details>
<summary><b>🇪🇸 Ver notas de la versión en Español</b></summary>

### 🚀 Novedades de esta versión

Añade Configuración con búsqueda, una hoja dedicada de atajos de teclado y un control de zoom compacto con lupa en el pie. Unifica las barras de acción de ambos modos, añade el acento Plata, renueva el icono y corrige el arrastre compacto, las esquinas del widget y la posición de los menús.

> **¿Nuevo en CyberManager?** Un administrador de tareas Windows ligero, con búsqueda instantánea, detalle de procesos y un modo compacto enfocado.

---

### ✨ Novedades destacadas

**Funciones nuevas**

- 🔍 **Búsqueda en Configuración**: pulsa `Ctrl+F` para filtrar todos los ajustes desde una fila fija, con contador en vivo, estado vacío, Escape por capas y una descripción breve de cada sección.
- ⌨️ **Hoja de atajos de teclado**: una ventana dedicada lista todos los atajos, y el piloto Keyboard Everywhere amplía la navegación por teclado en toda la app.
- 🎛️ **Zoom en el pie**: el modo Compacto estrena un control de zoom compacto y la etiqueta de escala pasa a ser una lupa, manteniendo legible y fácil de ajustar el tamaño del texto de las filas.

**Mejoras**

- 🧰 **Una sola barra de acciones**: Compacto y Completo comparten ahora el mismo orden y colores en la barra, además del botón de widget en la barra de título.
- 🎨 **Tema e icono renovados**: nuevo icono de la app con contorno nítido en la barra de tareas, acento Plata y un coral distinto en lugar del verde azulado casi duplicado.
- 🪟 **Pulido de Compacto y widget**: arrastre fiable de la ventana, cabecera que encaja en el ancho mínimo, menús bien colocados, píldoras, contorno del logo y glifo de fijar más limpios, y esquinas del widget suaves con DPI escalado.
- 🖱️ **Superficies más reactivas**: las tarjetas de métricas del modo completo reciben el hover de botón, las métricas del widget son sutilmente interactivas y arrastrables, el control de pausa usa un texto más claro y los elementos de finalizar muestran el glifo de detener.

**Correcciones**

- 🧹 **Detalles más firmes**: el foco restaurado en la búsqueda ya no reabre el historial y las confirmaciones de servicios quedan tras el fondo modal.

**Mantenimiento**

- ⚙️ **Instalador y documentación**: se corrigen los comandos y comillas de las tareas programadas, una prueba de arranque aislada del instalador imprime sus registros al fallar, se documentan los requisitos de sistema y el pie de las notas incluye el enlace de donaciones.

### ℹ️ Antes de instalar

- **Windows:** esta versión aún no está firmada digitalmente. SmartScreen puede avisar antes de ejecutarla: **Más información › Ejecutar de todas formas**. Cuando Smart App Control está activado, Windows rechaza programas sin firmar; consulta la [política de firma de código](https://github.com/CyberGems/.github/blob/main/CODE_SIGNING.md). Verifica la descarga con los checksums SHA256 que aparecen más abajo.

</details>

---

### ℹ️ Before you install

- **Windows:** this release is not code-signed yet. SmartScreen may ask before it runs: **More info › Run anyway**. Where Smart App Control is on, Windows refuses unsigned programs; see the [code signing policy](https://github.com/CyberGems/.github/blob/main/CODE_SIGNING.md). Verify the download with the SHA256 checksums below.

---

### 📦 Downloads & Packages

> ⬇️ **Direct download:** click a file name to download it now. Same files as in **Assets** at the bottom of this page.

| File | Description | Platform |
| :--- | :--- | :--- |
| **[`CyberManager-Setup-{{VERSION}}.exe`](https://github.com/CyberGems/CyberManager/releases/download/{{VERSION}}/CyberManager-Setup-{{VERSION}}.exe)** | 🚀 **Recommended Installer** (Inno Setup with Start Menu, Desktop & Auto-Startup options) | Windows 10 / 11 (x64) |
| **[`CyberManager-{{VERSION}}-Portable-win-x64.zip`](https://github.com/CyberGems/CyberManager/releases/download/{{VERSION}}/CyberManager-{{VERSION}}-Portable-win-x64.zip)** | 💼 **Portable Archive** (Extract and run; no elevation needed) | Windows 10 / 11 (x64) |

---

### 🔐 VirusTotal and SHA256

> 🇺🇸 🛡️ The report opens on VirusTotal and does not download anything. Sometimes one or two antivirus providers flag a safe file while the rest clear it; that is usually a false alarm. Our software is threat-free and the [source code is public](https://github.com/CyberGems/CyberManager), so anyone can check it. Compare the SHA-256 below with your download and use only the links on this page.
> 🇪🇸 🛡️ El informe se abre en VirusTotal y no descarga nada. A veces uno o dos proveedores de antivirus marcan un archivo seguro como amenaza, mientras los demás lo dan por limpio; suele ser una falsa alarma. Nuestro software está libre de amenazas y el [código es público](https://github.com/CyberGems/CyberManager), cualquiera puede comprobarlo. Compara el SHA-256 de abajo con tu descarga y usa solo los enlaces de esta página.

**Installer**: [View VirusTotal report](https://www.virustotal.com/gui/file/{{INSTALLER_HASH}})

```text
{{INSTALLER_HASH}}
```

**Portable**: [View VirusTotal report](https://www.virustotal.com/gui/file/{{PORTABLE_HASH}})

```text
{{PORTABLE_HASH}}
```

The checksums are also available as a downloadable [SHA256SUMS.txt](https://github.com/CyberGems/CyberManager/releases/download/{{VERSION}}/SHA256SUMS.txt).

---

📜 **Full changelog:** browse every version in [CHANGELOG.md](https://github.com/CyberGems/CyberManager/blob/main/CHANGELOG.md).

*Crafted with precision by [CyberGems](https://cybergems.org) · 🇺🇸 Support the project: [Donate](https://cybergems.org/donate) · 🇪🇸 Apoya el proyecto: [Donar](https://cybergems.org/donate)*
