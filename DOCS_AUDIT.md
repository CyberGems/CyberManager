# Auditoría de documentación de CyberManager

**Fecha:** 2026-12-06
**Commit auditado:** `44b05c0` (rama `main`, árbol limpio)
**Alcance:** `README.md`, `README.es.md`, `AGENTS.md`, `CHANGELOG.md`, `PENDIENTES.md`, `.github/release-template.md`, `PRIVACY.md` / `PRIVACY.es.md`, `AI-DISCLOSURE.md` / `AI-DISCLOSURE.es.md`, `CyberManager.iss`, manifiestos `winget-*.yaml`, workflows de `.github/workflows/`, `scripts/` y `docs/`.
**Naturaleza:** solo lectura. No se ha modificado código de la aplicación ni se han aplicado las correcciones propuestas.

**Estado (2026-12-06):** 23 de los 24 hallazgos quedaron aplicados o parcialmente aplicados en documentación, plantillas, manifiestos y guías locales. P-01 y P-16 se corrigieron en `AGENTS.md` tras autorización expresa de Carlos; como ese archivo es de control local protegido y está excluido de git, el cambio queda solo en local y no se versiona ni se pushea. P-15 queda para la próxima versión, porque abrir una sección `1.11.0` hoy sería inventar una release. El informe se conserva versionado con estas excepciones documentadas.

## Método y límites

Cada afirmación del README se contrastó con el código, los catálogos de idioma, el instalador y los workflows de CI. No se ejecutó la aplicación: la verificación es estática (lectura de fuentes, `grep`, `git ls-files`).

No se han abierto los enlaces externos (wiki de GitHub, `cybergems.org`, shields, VirusTotal): quedan como pendiente de verificación con red, indicado al final.

No existe `.env.example` ni ningún otro archivo de configuración de ejemplo en el repositorio; ver P-23.

## Resumen

| Prioridad | Nº |
|---|---|
| Alta | 6 |
| Media | 11 |
| Baja | 7 |
| **Total** | **24** |

---

## Prioridad alta

### P-01 · `AGENTS.md:27` afirma que la app solo tiene inglés y español

**Qué está mal:** la guía interna dice que la app «ships English and Spanish today and is queued for the [six-language] migration». La 1.10.0 ya publicó seis idiomas y los catálogos existen en `src/CyberManager.Common/I18n/Locales/` (`en.json`, `es.json`, `de.json`, `fr.json`, `it.json`, `pt-BR.json`). La misma frase contradice el README y el CHANGELOG, y hace que un agente nuevo planifique una migración ya hecha.

**Texto propuesto:**

> Status for every app in the suite, including which ones already ship six languages, is kept in `../SUITE-I18N.md`. Read it before planning a migration; do not restate the table here, because a second copy drifts.
>
> This app already ships the six suite languages: English, Spanish, German, French, Italian and Portuguese (Brazil). `src/CyberManager.Common/I18n/Languages.cs` is the only registry; each language has its own JSON catalog under `src/CyberManager.Common/I18n/Locales/`. Never add a string to only one catalog.

### P-02 · `.github/release-template.md:12-62` sigue conteniendo las notas de la 1.9.0

**Qué está mal:** la plantilla es el cuerpo literal del release. `release.yml` solo sustituye `{{VERSION}}` y los hashes, así que el próximo tag publicaría las notas de la 1.9.0 («Copy process information…», Ctrl+Shift+C, tarjetas de tema) en lugar de las de la versión que se publique. `AGENTS.md` (política de release, punto 7) prohíbe expresamente dejar o copiar las notas de la versión anterior, y el resumen de ejemplo pasa `validate-release-summary.mjs`, por lo que CI no lo detecta.

**Texto propuesto:** sustituir el resumen entre `<!-- changelog-summary:start -->` y `<!-- changelog-summary:end -->` y los bloques de highlights por los cambios reales de la versión que se va a publicar (hoy, los de la 1.10.0: seis idiomas, catálogos JSON, instalador en seis idiomas, guard de localización). Mantener el espejo español del bloque `<details>` sincronizado.

### P-03 · `winget-installer.yaml:4-5` declara una instalación por usuario que no existe

**Qué está mal:** el manifiesto dice `InstallerType: inno` y `Scope: user`, pero `CyberManager.iss` instala con `PrivilegesRequired=admin` en `DefaultDirName={autopf}\CyberManager` (Program Files, por máquina). Winget validará un ámbito que no coincide con el instalador real: la instalación pide elevación y el paquete queda registrado como si fuera por usuario, lo que rompe actualizaciones y desinstalaciones por ámbito.

**Texto propuesto:**

```yaml
InstallerType: inno
Scope: machine
ElevationRequirement: elevationRequired
```

### P-04 · `README.md:281` y `README.es.md:281`: `Ctrl+I` no abre Información del Sistema

**Qué está mal:** la tabla de atajos dice «Open System Information» / «Abrir Información del Sistema». El manejador (`src/CyberManager.UI/MainWindow.xaml.cs`, bloque `Ctrl+I`, hacia la línea 3861) ejecuta `NavigateToTab(MainTab.Performance)`, es decir, cambia a la pestaña Rendimiento. El diálogo `SystemInfoWindow` solo se abre desde la bandeja y desde las tarjetas de métricas. Además, así `Ctrl+I` duplica `Ctrl+2` y la documentación sugiere un diálogo que ya no aparece.

**Texto propuesto (EN):**

```text
| `Ctrl+I` | Open Performance | Application |
```

**Texto propuesto (ES):**

```text
| `Ctrl+I` | Abrir Rendimiento | Aplicación |
```

Si se prefiere conservar «Información del Sistema», hay que cambiar el manejador para abrir `SystemInfoWindow`; hoy no lo hace.

### P-05 · `README.md:266-292` y `README.es.md:262-289`: falta el atajo `Ctrl+5`

**Qué está mal:** `src/CyberManager.UI/Controls/KeyboardShortcuts.cs:9` define `Startup = "Ctrl+5"`, `MainWindow.xaml.cs` la maneja (`NavigateToTab(MainTab.Startup)`) y la barra de pestañas muestra el badge. Ninguna de las dos tablas de atajos la recoge, así que la pestaña Inicio aparece sin atajo documentado.

**Texto propuesto (EN), tras la fila de `Ctrl+4`:**

```text
| `Ctrl+5` | Open Startup | Application |
```

**Texto propuesto (ES):**

```text
| `Ctrl+5` | Abrir Inicio | Aplicación |
```

### P-06 · `README.md:105` y `README.es.md:105`: «bilingual EN/ES» quedó obsoleto

**Qué está mal:** la tabla «Why CyberManager?» dice «3 themes, bilingual EN/ES, always-on-top», mientras la línea 168 del mismo archivo anuncia seis idiomas y el código tiene seis catálogos. Un lector recibe dos respuestas distintas en la misma página.

**Texto propuesto (EN):**

```text
| Make it yours | 3 themes, six languages, always-on-top |
```

**Texto propuesto (ES):**

```text
| Hazlo tuyo | 3 temas, seis idiomas, siempre visible |
```

---

## Prioridad media

### P-07 · `README.md:245-256` y `README.es.md:242-253`: la sección de compilación no dice los requisitos ni los comandos de verificación

**Qué está mal:** «Building from Source» solo muestra `git clone`, `dotnet build` y `dotnet run`. No menciona que hace falta Windows 10/11 x64 y el SDK de .NET 10 (fijado en `global.json` a `10.0.100`), ni los comandos que CI ejecuta y que un colaborador necesita: tests (`dotnet test tests/CyberManager.Tests/CyberManager.Tests.csproj`), guard de localización (`scripts/check-i18n.ps1`) y smoke (`node scripts/smoke.mjs`, requiere Node 22). Tampoco advierte de que `dotnet build` en la raíz compila también el proyecto de tests.

**Texto propuesto:**

> Requirements: Windows 10/11 (x64) and the .NET 10 SDK, the version pinned in `global.json`. Node.js 22 is only needed for the smoke check.
>
> ```powershell
> git clone https://github.com/CyberGems/CyberManager.git
> cd CyberManager
> dotnet build
> dotnet run --project src/CyberManager.UI/CyberManager.UI.csproj
> ```
>
> Before sending a change:
>
> ```powershell
> dotnet test tests/CyberManager.Tests/CyberManager.Tests.csproj -c Release
> pwsh -NoProfile -File scripts/check-i18n.ps1
> node scripts/smoke.mjs
> ```

### P-08 · `README.md:194,198` y `README.es.md:194,198`: el nombre del instalador no es el que se publica

**Qué está mal:** los pasos de SmartScreen llaman al archivo `CyberManager-Setup.exe`. El asset real incluye la etiqueta: `release.yml` compila `CyberManager-Setup-{VERSION}.exe` con `VERSION` igual al tag (`CyberManager-Setup-v1.10.0.exe`), y el diálogo de SmartScreen muestra ese nombre completo. Además, `AGENTS.md` prohíbe fijar versiones en documentación de usuario, así que la corrección debe usar un marcador, no `v1.10.0`.

**Texto propuesto (EN):**

> 1. Run the `CyberManager-Setup-{version}.exe` installer. Windows may show the blue "Windows protected your PC" dialog.
> 2. Click the small **More info** link. The expanded dialog shows your installer: `CyberManager-Setup-{version}.exe`.

**Texto propuesto (ES):** la misma sustitución en los dos pasos, con el texto español existente.

### P-09 · `README.md:180` y `README.es.md:180`: la versión portable no se describe ni se enlaza bien

**Qué está mal:** el paso 2 enlaza «portable version» a `releases/latest`, igual que el paso 1, así que el lector no distingue qué descargar; y no se dice que el instalador pide permisos de administrador (`PrivilegesRequired=admin` en `CyberManager.iss`), algo que el usuario ve como UAC antes de llegar a la sección de SmartScreen. La plantilla de release comete el error contrario: describe el ZIP portable como «Extract and run with Administrator privileges», pero el ejecutable no declara `requestedExecutionLevel` ni `requireAdministrator` en ningún manifiesto, así que el portable arranca sin elevación (solo el ejecutable instalado hereda la capa `RUNASADMIN` que escribe el instalador). Las tres descripciones deben decir lo mismo.

**Texto propuesto (EN):**

> 2. Run the installer, or download `CyberManager-{version}-Portable-win-x64.zip` from the same release page and extract it. The installer asks for Administrator rights because it installs under Program Files and registers the sign-in task.

**Texto propuesto (ES):**

> 2. Ejecuta el instalador o descarga `CyberManager-{version}-Portable-win-x64.zip` desde esa misma página y extráelo. El instalador pide permisos de administrador porque instala en Archivos de programa y registra la tarea de inicio de sesión.

### P-10 · `README.md:170` y `README.es.md:170`: «Mica/Acrylic» no describe la ventana

**Qué está mal:** «Frameless Chrome: DWM rounded corners, Mica/Acrylic background effects» sugiere que la ventana principal usa Mica o Acrílico. En el código, el único uso de `DWMWA_SYSTEMBACKDROP_TYPE` y de la composición acrílica está en `Services/MenuGlassEffect.cs:11,104`, aplicado a menús contextuales y popups. No hay Mica en la ventana ni en el widget.

**Texto propuesto (EN):**

```text
- **Frameless Chrome**: DWM rounded corners and acrylic context menus and popups
```

**Texto propuesto (ES):**

```text
- **Chrome sin marco**: esquinas redondeadas de DWM y menús contextuales y popups acrílicos
```

### P-11 · `README.md:166` y `README.es.md:165`: el tema claro no es «Royal Blue»

**Qué está mal:** se describe como «Light (Slate & Royal Blue)» / «Claro (Pizarra y Azul Real)». La paleta de `Services/ThemeManager.cs` (entrada `AppTheme.Light`, hacia la línea 39) usa `#0D6B7B` como acento, un verde azulado, no un azul real. El texto induce a esperar otro color.

**Texto propuesto (EN):**

```text
- **3 Themes**: CyberManager (Obsidian & Soft Cyan), Gray (Charcoal & Indigo), Light (Slate & Teal)
```

**Texto propuesto (ES):**

```text
- **3 temas**: CyberManager (Obsidiana y Cyan Neón), Gris (Carbón e Índigo), Claro (Pizarra y Verde azulado)
```

Si el nombre comercial del tema claro debe seguir siendo «Royal Blue», entonces el que hay que revisar es el acento de la paleta, no el README.

### P-12 · `README.md:168` y `README.es.md:168`: no se advierte de que cuatro traducciones no están revisadas

**Qué está mal:** `AGENTS.md:36` exige decir en el README que alemán, francés, italiano y portugués no tienen revisor nativo y su redacción es no verificada. El README enumera los seis idiomas sin esa salvedad; solo el CHANGELOG la menciona.

**Texto propuesto (EN), al final de la viñeta:**

> German, French, Italian and Portuguese (Brazil) have no native reviewer yet, so treat their wording as unverified.

**Texto propuesto (ES):**

> El alemán, el francés, el italiano y el portugués (Brasil) todavía no tienen revisor nativo, así que considera su redacción sin verificar.

### P-13 · `README.md` (Key Features) y `README.es.md`: faltan funciones visibles ya publicadas

**Qué está mal:** la lista de funciones no menciona varias prestaciones que el usuario ve y que el CHANGELOG sí recoge: columna Estado, columna opcional Nombre de usuario, filtros por categoría, onboarding de primer arranque y el aviso del pin de la bandeja. Un lector del README no descubre que existen.

**Texto propuesto:** añadir a «Process Management»:

> - **Status Column**: Live lifecycle state (Running, Exiting, Exited), with a fading highlight when a process ends
> - **User Name Column** (optional): The account running each process, included in search and filtering
> - **Category Filters**: All, Apps, Background and Windows services, as chips in Full mode and a dropdown in Compact mode

y a «Desktop Integration»:

> - **First-Run Onboarding**: Language, theme and window behavior in one pass, replayable from Settings
> - **Tray Pin Tip**: Explains the pin the first time the window goes to the notification area

Equivalentes en español en el mismo commit.

### P-14 · `CHANGELOG.md:32` y `:42`: se anuncia un atajo `Ctrl+Shift+U` que no existe

**Qué está mal:** la entrada 1.9.0 afirma que el menú More recuperó «the missing Ctrl+Shift+U and F1 gestures». `KeyboardShortcuts.cs` no define `Ctrl+Shift+U`, ningún manejador de `MainWindow` lo trata y los catálogos de idioma no contienen esa cadena. Solo aparece en el CHANGELOG y en la plantilla de release (P-02). Es una promesa de release sin implementación.

**Texto propuesto (EN):** `- Show the keyboard shortcut of every action that has one: the process context menu lists Supr, Shift+Supr, Ctrl+R, Ctrl+C and Ctrl+Shift+C inline, the More menu adds the missing F1 gesture, and the group-by-application toggle gets a Ctrl+G badge.`

**Texto propuesto (ES):** la misma corrección sobre la entrada española, manteniendo el resto de la frase.

Si el gesto debía existir, la corrección es implementarlo; el CHANGELOG no debe conservar la afirmación mientras no haya manejador.

### P-15 · `CHANGELOG.md:5`: los cambios posteriores a la 1.10.0 no están registrados

**Qué está mal:** desde el tag de la 1.10.0 (2026-12-04) hay cambios visibles sin entrada en el CHANGELOG: la reafirmación del topmost al mostrarse, al desbloquear la sesión y al cambiar de pantalla (`c527b5c`, que afecta al pin del widget y de la ventana principal) y la fila DOGE de donaciones (`44b05c0`). La política del repositorio prohíbe una sección `[Unreleased]`, así que hoy no hay dónde leerlos.

**Texto propuesto:** al preparar la próxima versión, abrir `## [1.11.0] - YYYY-MM-DD` con, al menos:

> - Reassert the always-on-top band when the window is shown, the session is unlocked or the display layout changes, so the pin no longer goes stale in long sessions.
> - Add Dogecoin to the donation table.

Y su espejo en español. Si la reafirmación se considera parte de la 1.10.0, hay que decidir si se añade a esa sección ya publicada, lo que reescribe notas de un release existente.

### P-16 · `AGENTS.md:31,36`: los textos ya no viven en `Strings.cs`

**Qué está mal:** la guía dice dos veces que las traducciones viven en `src/CyberManager.Common/I18n/Strings.cs`. Desde la 1.10.0 `Strings.cs` es el cargador y el catálogo real son los JSON de `src/CyberManager.Common/I18n/Locales/`. Un agente que siga la guía añadirá cadenas en el archivo equivocado.

**Texto propuesto (sustituyendo ambas apariciones):**

> - Translations live in one JSON catalog per language under `src/CyberManager.Common/I18n/Locales/`; read them through `Strings.T()`, never inline in a component. `Strings.cs` only loads the catalogs and falls back to English.
> - German, French, Italian and Portuguese have no native reviewer on record. Treat their wording as unverified until a speaker revises it, and say so in the README rather than claiming they are reviewed.

### P-17 · `PRIVACY.md:8-18` y `PRIVACY.es.md:8-18`: falta la conexión que hace la acción «Star»

**Qué está mal:** la sección dice que esas son «all the connections CyberManager makes by itself» y solo lista `api.github.com/repos/.../releases/latest`. Sin embargo, al pulsar Star en Acerca de, en el menú More o en la bandeja, `Services/GitHubStarService.cs:60` ejecuta `gh api --hostname github.com --method PUT user/starred/CyberGems/CyberManager`, que actúa sobre GitHub con la sesión de `gh` del usuario; si falla, abre el repositorio en el navegador. Es una conexión disparada por la app, con credenciales del usuario, y no aparece en la tabla. Tampoco se nombra el host de descarga de actualizaciones (`github.com` / assets del release, `Services/UpdateService.cs:282`), que sí es una acción del usuario pero implica otra conexión.

**Texto propuesto:** añadir a la tabla, en inglés y español:

> | When you press Star in About, More or the tray menu | `github.com` through the GitHub CLI (`gh api --method PUT user/starred/...`) | Star the repository with your own GitHub session; if the CLI is missing or not signed in, the repository page opens in your browser | Do not press Star |
> | When you download an update from the in-app notice | `github.com` release assets | Download the new installer | Download it from the releases page yourself |

> | Cuando pulsas Star en Acerca de, More o el menú de la bandeja | `github.com` mediante la CLI de GitHub (`gh api --method PUT user/starred/...`) | Marcar el repositorio con tu propia sesión de GitHub; si la CLI no está o no tiene sesión, se abre la página del repositorio en el navegador | No pulses Star |
> | Cuando descargas una actualización desde el aviso de la app | Assets del release en `github.com` | Descargar el instalador nuevo | Descárgalo tú desde la página de releases |

---

## Prioridad baja

### P-18 · `README.es.md:34`: el índice sigue en inglés

**Qué está mal:** `## 📑 Table of Contents` en el README español. El resto de encabezados están traducidos y los anclajes internos ya apuntan a las secciones españolas.

**Texto propuesto:** `## 📑 Índice`

### P-19 · `README.es.md:51`: el desplegable de enlaces externos no está traducido

**Qué está mal:** `<summary><strong>🔗 Related links (outside this README)</strong></summary>` en el archivo español, mientras el contenido interior sí está traducido.

**Texto propuesto:** `<summary><strong>🔗 Enlaces relacionados (fuera de este README)</strong></summary>`

### P-20 · `README.es.md:278`: `Alt+F4` describe un comportamiento distinto del real

**Qué está mal:** la fila española dice «Cerrar según el comportamiento de bandeja/salida configurado», pero `MainWindow.xaml.cs:3797-3803` marca la salida como explícita y cierra sin preguntar, incluso con «minimizar a la bandeja al cerrar» activo. La versión inglesa lo describe bien; la española no.

**Texto propuesto:**

```text
| `Alt+F4` | Cerrar la app, incluso cuando la X está configurada para minimizar a la bandeja | Aplicación |
```

### P-21 · `README.md:231-234` y `README.es.md:231-234`: el árbol de arquitectura omite el proyecto de tests y las vistas actuales

**Qué está mal:** el bloque solo lista `src/CyberManager.Common`, `src/CyberManager.Core` y `src/CyberManager.UI`, pero `CyberManager.slnx` incluye además `tests/CyberManager.Tests`. En la descripción de UI se cita `Sparkline` y `SystemInfoWindow`, mientras las vistas reales son `PerformanceView`, `SettingsView`, `StartupView` y `AboutView` (más `Dialogs/SystemInfoWindow`).

**Texto propuesto:**

```text
CyberManager.slnx
├── src/CyberManager.Common/   Models, I18n catalogs, Settings
├── src/CyberManager.Core/     ProcessCollector, SystemMetricsCollector (NT API)
├── src/CyberManager.UI/       Frameless WPF, PerformanceView, SettingsView, Sparkline
└── tests/CyberManager.Tests/  Common and Core unit tests
```

### P-22 · `CyberManager.iss:2`: el comentario de cabecera describe un producto anterior

**Qué está mal:** la cabecera dice «Ultra-Lightweight Virtualized Task Manager», mientras la descripción visible del instalador (`AppDescription`, línea 8) y los manifiestos winget ya usan el posicionamiento actual («See what is slowing your PC down…», «Fast process manager and system monitor for Windows»). Es un comentario, pero es el texto que se lee al abrir el `.iss`.

**Texto propuesto:** `; Fast process manager and system monitor for Windows`

### P-23 · Sin `.env.example`, y dos modificadores sin documentar

**Qué está mal:** el repositorio no tiene `.env.example` ni lee variables de entorno para configurarse, lo cual es correcto y conviene dejarlo dicho para que nadie lo busque. Lo que sí existe y no está documentado en ningún README es:

- `--minimized` (`MainWindow.xaml.cs`, comprobación de argumentos al cargar; lo usa la tarea programada que crea `CyberManager.iss` en `[Run]`).
- `CM_TOPMOST_TRACE=1` (`Services/TopmostTrace.cs`, activa la traza temporal del guard topmost). Solo aparece en `PENDIENTES.md`, que es un archivo interno de trabajo, no documentación de usuario.

**Texto propuesto:** añadir a la sección de desarrolladores del README:

> `--minimized` starts CyberManager hidden in the notification area; the installer uses it for the sign-in task. `CM_TOPMOST_TRACE=1` writes a temporary topmost diagnostic trace to `%TEMP%\CyberManager\topmost-trace.log`; it is a support switch, not a user setting.

Y una línea al inicio de la sección de compilación: «CyberManager needs no environment file or external service to build or run.»

### P-24 · Instalador antiguo sin seguimiento en la raíz del repositorio

**Qué está mal:** la raíz contiene `CyberManager-Setup-v1.7.0.exe`, un artefacto de una versión muy anterior que `git ls-files` no incluye (no está versionado). Junto a un `README.md` que enlaza siempre a `releases/latest`, invita a ejecutar el binario equivocado y confunde cualquier revisión del árbol.

**Texto propuesto:** borrar el archivo de la copia local y, si vuelve a generarse ahí, añadir `CyberManager-Setup-*.exe` y `CyberManager-*-Portable-win-x64.zip` a `.gitignore` (hoy solo se ignoran `publish-win64/` y `release_notes.md`).

---

## Comprobado y correcto

Para que la lista anterior se lea en contexto, esto se verificó y no necesita cambios:

- **Capturas:** las cuatro imágenes locales citadas por ambos README existen (`docs/screenshots/main-en.png`, `main-es.png`, `compact-en.png`, `compact-es.png`); las otras cuatro del directorio (`performance-*`, `startup-*`) no se referencian y no hay enlaces internos rotos.
- **Assets de donación:** las diez rutas de `assets/donate/` citadas (BTC, ETH, USDT ERC20/TRC20, LTC, DOGE y sus QR) existen.
- **Enlaces relativos:** los únicos enlaces a archivos del repo (`LICENSE`, `PRIVACY*.md`, `AI-DISCLOSURE*.md`) resuelven.
- **Badge de versión:** lee `Version` de `Directory.Build.props` (hoy `1.10.0`), que coincide con la última sección del CHANGELOG.
- **Atajos por defecto:** `Alt+Shift+M` y `Alt+Shift+F1` coinciden con `AppSettings.cs:74-75`; `Ctrl+1`, `Ctrl+2`, `Ctrl+3`, `Ctrl+4`, `Alt+C`, `Alt+M`, `Alt+U`, `Alt+P`, `Ctrl+N`, `Ctrl+G`, `Ctrl+P`, `Ctrl+R`, `Ctrl+Shift+C`, `F5`, `Shift+Delete`, `Apps`/`Shift+F10` están implementados.
- **Debounce de búsqueda:** el README dice 150 ms y `MainWindow` configura `TimeSpan.FromMilliseconds(150)`.
- **Tamaño de fuente de fila:** el README dice 11-17 px y el `Slider` usa `Minimum="11" Maximum="17"`.
- **Temas:** los tres (`CyberManager`, `Gray`, `Light`) existen con esos identificadores.
- **Rutas de datos de privacidad:** `%LOCALAPPDATA%\CyberManager\settings.json`, la ruta heredada `%ProgramData%\CyberManager\settings.json` y `startup-approvals-backup.log` coinciden con `AppSettings.cs` y `StartupAppsController.cs`; el desinstalador borra la tarea programada (`[UninstallRun]`).
- **Instalador en seis idiomas:** `[Languages]` y `[CustomMessages]` cubren inglés, español, alemán, francés, italiano y portugués (Brasil), como dice el CHANGELOG 1.10.0.
- **Dependencias de acciones:** los workflows citados existen (`release.yml`, `smoke.yml`, `installer-check.yml`, `shortcut-check.yml`, `readme-sync.yml`, `ai-signature-check.yml`, `submit-winget.yml`, `translation-pr.yml`, `tray-tooltip-check.yml`, `verify-suite-icons.yml`) y `scripts/check-i18n.ps1` se ejecuta en `installer-check.yml`.
- **AI-DISCLOSURE:** describe con exactitud que no hay firmas de IA en los commits (lo verifica `ai-signature-check.yml`) y que la app no hace llamadas a modelos.

## Recuento por categoría

| Categoría | Nº | IDs |
|---|---|---|
| README (EN y ES, contenido compartido) | 11 | P-04, P-05, P-06, P-07, P-08, P-09, P-10, P-11, P-12, P-13, P-21 |
| README.es.md (solo español) | 3 | P-18, P-19, P-20 |
| Guías internas (`AGENTS.md`) | 2 | P-01, P-16 |
| CHANGELOG | 2 | P-14, P-15 |
| Notas de release (`.github/release-template.md`) | 1 | P-02 |
| Build, release y empaquetado (winget, `.iss`, artefacto de la raíz) | 3 | P-03, P-22, P-24 |
| Privacidad (`PRIVACY.md` / `PRIVACY.es.md`) | 1 | P-17 |
| Configuración, variables de entorno y flags | 1 | P-23 |
| Enlaces y rutas internas | 0 | ninguno roto |
| **Total** | **24** | |

Por prioridad: 6 altas, 11 medias, 7 bajas.

## Cierre (2026-12-06)

Carlos aprobó aplicar lo que siga vigente. Se corrigió documentación, plantillas y manifiestos, sin tocar código de la aplicación.

| Puntos | Resultado |
|---|---|
| P-02, P-14 | `.github/release-template.md` describe ahora la 1.10.0 en inglés y español; el resumen pasa el validador con 34 palabras. El CHANGELOG corrige la promesa inexistente de `Ctrl+Shift+U` en la entrada 1.9.0. |
| P-03 | `winget-installer.yaml` declara `Scope: machine` y `ElevationRequirement: elevationRequired`, coherente con `PrivilegesRequired=admin` y `DefaultDirName={autopf}` del instalador. Pasan las 23 pruebas de `submit-winget.checks.mjs`. |
| P-04, P-05, P-06, P-07, P-08, P-09, P-10, P-11, P-12, P-13, P-18, P-19, P-20, P-21, P-23 | Ambos README: `Ctrl+I` abre Rendimiento, `Ctrl+5` queda documentado, «bilingual EN/ES» pasa a «six languages», se añaden requisitos y comandos de verificación, el instalador usa `CyberManager-Setup-{version}.exe`, se describe el ZIP portable sin elevación, el acrílico queda limitado a menús y popups, el tema claro se llama teal, se advierte de las cuatro traducciones sin revisor, se enumeran las funciones visibles que faltaban, el índice y los enlaces externos están en español, `Alt+F4` se describe bien y el árbol incluye el proyecto de tests. También se documentan `--minimized` y `CM_TOPMOST_TRACE=1`, y se dice explícitamente que no hay archivo de entorno. |
| P-17 | `PRIVACY.md` y `PRIVACY.es.md` añaden la conexión de Star mediante `gh` y la descarga de actualizaciones desde assets de GitHub. Se corrigen además dos concordancias («tus aprobaciones») en el texto español. |
| P-01, P-16 | Tras autorización expresa, `AGENTS.md` dice que la app ya publica seis idiomas, que `src/CyberManager.Common/I18n/Languages.cs` es el único registro y que los catálogos son JSON en `src/CyberManager.Common/I18n/Locales/`; `Strings.cs` solo carga los catálogos y aplica fallback a inglés. También se ajustó una frase de la misma sección que seguía en futuro. Como es un archivo protegido y excluido de git, el cambio es local y no entra en este commit. |
| P-22 | El comentario de cabecera de `CyberManager.iss` usa el posicionamiento actual. |
| P-24 | Se añadieron `CyberManager-Setup-*.exe` y `CyberManager-*-Portable-win-x64.zip` a `.gitignore`. El binario antiguo `CyberManager-Setup-v1.7.0.exe` **no se ha borrado**: borrar archivos locales no era necesario para corregir la documentación y no se ha autorizado expresamente. |

**Pendientes documentados, no omitidos:**

- P-15: los cambios posteriores a la 1.10.0 (reafirmación del topmost y Dogecoin) seguirán sin entrada en el CHANGELOG hasta que se decida la próxima versión. No se ha abierto una sección `1.11.0` inventada.

La verificación de enlaces externos que proponía el informe no se ha repetido en esta pasada; las comprobaciones locales y los validadores de release y winget sí pasaron.
