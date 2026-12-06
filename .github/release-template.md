<p align="center">
  <img src="https://raw.githubusercontent.com/CyberGems/CyberManager/main/src/CyberManager.UI/Assets/CyberManager.png" width="120" alt="CyberManager">
</p>

## ⚡ CyberManager {{VERSION}}: Release Notes

### 🚀 What's new in this release

<!-- IMPORTANT FOR AGENTS & MAINTAINERS: Always rewrite this entire section and highlights with the ACTUAL release notes for this specific new version before tagging. NEVER leave or copy previous version notes! Use 25-45 words for the summary, lead with user-facing changes, and do not repeat the app name or version. Keep the Spanish mirror inside the details block in sync: translate the summary and rewrite the highlights. -->
<!-- COVERAGE: list every commit since the previous tag before drafting. Give every user-facing change at least one highlight and group related commits into one. Skip internal refactors, CI, tests and dependency bumps with no visible effect; keep small visible fixes such as copy, tooltips, shortcuts, themes, icons, spacing, stability and perceptible performance. Review the draft if 15+ user-facing commits produce fewer than 6 highlights, or 40+ total commits fewer than 8. Patch releases may have 1-3 highlights or a plain maintenance-only note. -->
<!-- changelog-summary:start -->
Six interface languages now cover the whole app and installer, with one JSON catalog per language, live switching from Settings, and a guard that catches missing, empty or untranslated strings before a release ships.
<!-- changelog-summary:end -->

> **New to CyberManager?** A lightweight Windows task manager with instant search, process insight, and a focused compact mode.

---

### ✨ Key Features & Highlights

- **Six interface languages**: English, Spanish, German, French, Italian and Portuguese (Brazil), with one registry driving the Settings picker, onboarding cards, settings file and installer.
- **One JSON catalog per language**: Embedded resources use English as the reference and fallback, so a missing value can no longer ship as an empty label or in the wrong language.
- **Live language switching**: Every visible XAML string, including automation names and help text, comes from a catalog binding, so changing the language updates the window in place.
- **Existing profiles keep their language**: Settings store the language by code and still read the old numeric value.
- **Six-language installer**: The NSIS setup offers the same six languages with translated custom messages and keeps the selector visible on every run.
- **Localization guard**: `scripts/check-i18n.ps1` fails on key mismatches, empty values, placeholder drift, dead keys, hardcoded XAML text and installer gaps.

<details>
<summary><b>🇪🇸 Ver notas de la versión en Español</b></summary>

### 🚀 Novedades de esta versión

Seis idiomas de interfaz cubren ahora toda la app y el instalador, con un catálogo JSON por idioma, cambio en vivo desde Configuración y un guard que detecta claves ausentes, valores vacíos y textos sin traducir antes de publicar.

> **¿Nuevo en CyberManager?** Un administrador de tareas Windows ligero, con búsqueda instantánea, detalle de procesos y un modo compacto enfocado.

---

### ✨ Novedades destacadas

- **Seis idiomas de interfaz**: inglés, español, alemán, francés, italiano y portugués (Brasil), con un único registro que alimenta el selector de Configuración, las tarjetas del onboarding, el archivo de ajustes y el instalador.
- **Un catálogo JSON por idioma**: recursos incrustados con el inglés como referencia y respaldo, para que un valor ausente no pueda publicarse como etiqueta vacía ni en el idioma equivocado.
- **Cambio de idioma en vivo**: cada texto visible del XAML, incluidos los nombres de accesibilidad y la ayuda, sale de un binding del catálogo, así que cambiar de idioma actualiza la ventana al instante.
- **Los perfiles existentes conservan su idioma**: Configuración guarda el código y sigue leyendo el valor numérico anterior.
- **Instalador en seis idiomas**: el NSIS ofrece los mismos seis idiomas con mensajes traducidos y mantiene visible el selector en cada ejecución.
- **Guard de localización**: `scripts/check-i18n.ps1` falla ante claves descuadradas, valores vacíos, marcadores desplazados, claves muertas, texto literal en XAML y huecos del instalador.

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
