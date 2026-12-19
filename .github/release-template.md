<p align="center">
  <img src="https://raw.githubusercontent.com/CyberGems/CyberManager/main/src/CyberManager.UI/Assets/CyberManager.png" width="120" alt="CyberManager">
</p>

## ⚡ CyberManager {{VERSION}}: Release Notes

### 🚀 What's new in this release

<!-- IMPORTANT FOR AGENTS & MAINTAINERS: Always rewrite this entire section and highlights with the ACTUAL release notes for this specific new version before tagging. NEVER leave or copy previous version notes! Use 25-45 words for the summary, lead with user-facing changes, and do not repeat the app name or version. Keep the Spanish mirror inside the details block in sync: translate the summary and rewrite the highlights. -->
<!-- COVERAGE: list every commit since the previous tag before drafting. Give every user-facing change at least one highlight and group related commits into one. Skip internal refactors, CI, tests and dependency bumps with no visible effect; keep small visible fixes such as copy, tooltips, shortcuts, themes, icons, spacing, stability and perceptible performance. Review the draft if 15+ user-facing commits produce fewer than 6 highlights, or 40+ total commits fewer than 8. Patch releases may have 1-3 highlights or a plain maintenance-only note. -->
<!-- changelog-summary:start -->
Adds a Windows Services tab with confirmed start, stop and restart, a GPU summary with dedicated VRAM, richer Startup filters and actions, opaque window composition with per-monitor DPI, three widget layouts, live language switching and steadier search, dialogs and captions.
<!-- changelog-summary:end -->

> **New to CyberManager?** A lightweight Windows task manager with instant search, process insight, and a focused compact mode.

---

### ✨ Key Features & Highlights

- ⚙️ **Windows Services**: list local user-mode services with search, state and type filters, details and links to the hosting process. Start, stop and restart require confirmation and request elevation only when Windows denies permission.
- 🔄 **Visible-only sampling**: services refresh every two seconds while the tab is open, cache configuration for one minute and update only changed cells. Accepted control actions continue when the tab is hidden.
- 🖥️ **GPU at a glance**: GPU models and dedicated VRAM come from cached DXGI identities, sampled only while the summary is visible, and optional GPU columns persist in settings.
- 🚀 **Startup, under control**: saved filters, accessible switches in Compact, missing-target markers with reversible removal, copy-path actions and native file tools. Unquoted paths resolve correctly.
- 🌍 **Language switches live**: XAML bindings and code-behind labels refresh in place when the interface language changes, with all new keys present in the six shipped catalogs.
- 🪟 **Opaque by default**: the main window uses opaque HWND composition in both modes with Per-Monitor V2 DPI awareness. The layered path stays available with `CM_OPAQUE_MAIN_WINDOW=0`, and mode changes keep the current monitor.
- 🧩 **Widgets with more room**: three layouts, reliable More menu hit testing and highlight, independent pin states, stable compact metrics, and disk activity beside CPU and RAM.
- 📊 **Performance view**: a shared hardware overview beside process filters, the disk card in the common metrics menu, accent-filled heavy-process bars, and a labeled row-size slider.
- 🧹 **Steadier surfaces**: search history closes on paste, query changes and outside input; onboarding matches About; submenus stay opaque; rounded popups clip correctly; and update notices remain interactive above About.
- ✨ **Details that matter**: per-action confirmation reactivation, accent tints in every theme preview, Windows 11 tray icon guidance, a neutral tray exit label, a distinct SYSTEM account glyph, graceful self-exit and cleanup of the stale 1.9.0 uninstall key.

<details>
<summary><b>🇪🇸 Ver notas de la versión en Español</b></summary>

### 🚀 Novedades de esta versión

Añade una pestaña Servicios con inicio, detención y reinicio confirmados, un resumen GPU con VRAM dedicada, filtros y acciones de Inicio más completos, composición opaca con DPI por monitor, tres diseños de widget, cambio de idioma en vivo y búsqueda, diálogos y textos más estables.

> **¿Nuevo en CyberManager?** Un administrador de tareas Windows ligero, con búsqueda instantánea, detalle de procesos y un modo compacto enfocado.

---

### ✨ Novedades destacadas

- ⚙️ **Servicios de Windows**: lista los servicios locales de modo usuario con búsqueda, filtros de estado y tipo, detalles y vínculos con el proceso anfitrión. Iniciar, detener y reiniciar requiere confirmación y solo pide elevación si Windows deniega el permiso.
- 🔄 **Muestreo solo al estar visible**: los servicios se actualizan cada dos segundos con la pestaña abierta, guardan la configuración en caché un minuto y cambian solo las celdas modificadas. Las acciones ya aceptadas continúan al ocultar la pestaña.
- 🖥️ **GPU de un vistazo**: los modelos y la VRAM dedicada llegan de identidades DXGI en caché y solo se muestrean con el resumen visible; las columnas GPU opcionales se conservan en los ajustes.
- 🚀 **Inicio bajo control**: filtros recordados, interruptores accesibles en Compacto, marcadores de destino ausente con eliminación reversible, copia de ruta y herramientas de archivo nativas. Las rutas sin comillas se resuelven correctamente.
- 🌍 **Idioma en vivo**: los enlaces XAML y las etiquetas del código se actualizan al cambiar el idioma de interfaz, con todas las claves nuevas en los seis catálogos publicados.
- 🪟 **Opaco por defecto**: la ventana principal usa composición HWND opaca en ambos modos con reconocimiento DPI Per-Monitor V2. La ruta por capas sigue disponible con `CM_OPAQUE_MAIN_WINDOW=0` y el cambio de modo conserva el monitor actual.
- 🧩 **Widgets con más sitio**: tres diseños, clics y resaltado fiables en el menú More, estados de fijación independientes, métricas compactas estables y actividad de disco junto a CPU y RAM.
- 📊 **Vista Rendimiento**: resumen de hardware compartido junto a los filtros de procesos, tarjeta de disco en el menú común de métricas, barras del filtro de procesos pesados con acento y control del tamaño de fila etiquetado.
- 🧹 **Superficies más firmes**: el historial de búsqueda se cierra al pegar, cambiar la consulta o hacer clic fuera; el onboarding coincide con Acerca de; los submenús siguen opacos; los popups redondeados recortan bien y los avisos de actualización siguen interactivos sobre Acerca de.
- ✨ **Detalles que importan**: reactivación de confirmaciones por acción, tintes de acento en todas las vistas previas, guía de iconos de bandeja de Windows 11, texto neutral de salida en la bandeja, glifo propio para cuentas SYSTEM, salida controlada de la app y limpieza de la clave de desinstalación que dejó 1.9.0.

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
