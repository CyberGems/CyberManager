<p align="center">
  <img src="https://raw.githubusercontent.com/CyberGems/CyberManager/main/src/CyberManager.UI/Assets/CyberManager.png" width="120" alt="CyberManager">
</p>

## ⚡ CyberManager {{VERSION}}: Release Notes

### 🚀 What's new in this release

<!-- IMPORTANT FOR AGENTS & MAINTAINERS: Always rewrite this entire section and highlights with the ACTUAL release notes for this specific new version before tagging. NEVER leave or copy previous version notes! Use 25-45 words for the summary, lead with user-facing changes, and do not repeat the app name or version. Keep the Spanish mirror inside the details block in sync: translate the summary and rewrite the highlights. -->
<!-- COVERAGE: list every commit since the previous tag before drafting. Give every user-facing change at least one highlight and group related commits into one. Skip internal refactors, CI, tests and dependency bumps with no visible effect; keep small visible fixes such as copy, tooltips, shortcuts, themes, icons, spacing, stability and perceptible performance. Review the draft if 15+ user-facing commits produce fewer than 6 highlights, or 40+ total commits fewer than 8. Patch releases may have 1-3 highlights or a plain maintenance-only note. -->
<!-- changelog-summary:start -->
About becomes a main window tab, the floating widget gains a compact layout, and six interface languages cover the app and installer. Settings survive unreadable profiles, a hung app can no longer stall the process list, and copy process info moves to Ctrl+I.
<!-- changelog-summary:end -->

> **New to CyberManager?** A lightweight Windows task manager with instant search, process insight, and a focused compact mode.

---

### ✨ Key Features & Highlights

- **About as a tab**: About opens as a main window tab from the branding, the More menu, the tray and F1, and Settings moves to a gear button beside More.
- **Six languages, one registry**: English, Spanish, German, French, Italian and Portuguese (Brazil), each with its own JSON catalog, live switching, a six-language installer and a guard that catches missing or untranslated strings.
- **Floating widget upgrades**: a More menu, a compact layout with one usage ring per metric, per-display layout memory, double-click switching and the new Alt+Shift+F1 shortcut.
- **Settings that survive**: unreadable profiles are quarantined instead of breaking startup, concurrent saves are serialized, the legacy profile migrates on first load and the factory reset completes.
- **A process list that cannot be stalled**: the collector wait is bounded with a timeout and cancellation, window titles are read with SendMessageTimeout, and closing the window no longer races the action handlers.
- **Light theme from real tokens**: dialog icons, the close-option card, disk LEDs, graph chrome, status colors and the danger button no longer paint dark-theme inks.
- **Shortcuts that follow the suite rules**: Ctrl+I copies process information, Win+Up maximizes, Win+Down restores and Alt+F4 always closes.
- **Help on first run**: an onboarding wizard and an animated guide for pinning the widget to the tray.
- **Verifiable downloads**: SHA256SUMS.txt ships with every release, and the winget manifests carry the GPL-3.0-only license.

<details>
<summary><b>🇪🇸 Ver notas de la versión en Español</b></summary>

### 🚀 Novedades de esta versión

Acerca de pasa a ser una pestaña de la ventana principal, el widget flotante estrena modo compacto y memoria de disposición por pantalla, y seis idiomas cubren la app y el instalador. Los ajustes sobreviven a perfiles ilegibles, una app colgada ya no puede bloquear la lista de procesos y copiar la información del proceso pasa a Ctrl+I.

> **¿Nuevo en CyberManager?** Un administrador de tareas Windows ligero, con búsqueda instantánea, detalle de procesos y un modo compacto enfocado.

---

### ✨ Novedades destacadas

- **Acerca de como pestaña**: Acerca de abre como pestaña de la ventana principal desde la marca, el menú More, la bandeja y F1, y Configuración pasa a un botón de engranaje junto a More.
- **Seis idiomas, un registro**: inglés, español, alemán, francés, italiano y portugués (Brasil), cada uno con su catálogo JSON, cambio en vivo, instalador en seis idiomas y un guard que detecta claves ausentes o sin traducir.
- **Mejoras del widget flotante**: menú More, modo compacto con un anillo de uso por métrica, memoria de disposición por pantalla, alternancia con doble clic y el nuevo atajo Alt+Shift+F1.
- **Ajustes que sobreviven**: los perfiles ilegibles se ponen en cuarentena en vez de romper el arranque, los guardados concurrentes se serializan, el perfil heredado se migra en la primera carga y el restablecimiento de fábrica se completa.
- **Una lista de procesos que no se bloquea**: la espera del colector tiene tiempo límite y cancelación, los títulos de ventana se leen con SendMessageTimeout y cerrar la ventana ya no compite con los manejadores de acciones.
- **Tema Claro con tokens reales**: los iconos de diálogo, la tarjeta de opción de cierre, los LEDs de disco, el cromo de las gráficas, los colores de estado y el botón de peligro dejan de pintar tintas del tema oscuro.
- **Atajos según las reglas de la suite**: Ctrl+I copia la información del proceso, Win+Arriba maximiza, Win+Abajo restaura y Alt+F4 siempre cierra.
- **Ayuda en el primer arranque**: un asistente de bienvenida y una guía animada para fijar el widget en la bandeja.
- **Descargas verificables**: SHA256SUMS.txt acompaña a cada release y los manifiestos de winget llevan la licencia GPL-3.0-only.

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

*Crafted with precision by [CyberGems](https://cybergems.org)*
