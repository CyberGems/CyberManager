# Changelog

All notable changes to CyberManager are documented here.

## [1.13.0] - 2026-12-20

### 🇺🇸 English

- Add Settings search with `Ctrl+F`: a pinned search row, a tokenized registry, a live result count, an empty state, layered Escape handling, and a short description for every settings section.
- Add a dedicated keyboard shortcuts sheet that lists every shortcut, together with the Keyboard Everywhere pilot for keyboard navigation.
- Add a compact zoom slider and replace the footer scale label with a magnifier, keeping the row text size adjustment readable in both modes.
- Give Compact and Full the same action bar order and colors, plus a titlebar widget toggle, so both modes behave alike.
- Add a Silver accent tint, replace the near-duplicate teal with a distinct coral, and refresh the app icon with a crisp taskbar outline.
- Make compact window dragging reliable, fit the compact header at minimum width, fix menu placement, and polish compact pills, the logo outline and the pin glyph.
- Give full-mode metric cards the button hover, make widget metrics subtly interactive and draggable, rename the pause control, and keep the widget border smooth at scaled DPI.
- Use the stop glyph for the context menu kill items, and dim service action confirmations with the modal backdrop.
- Keep restored search focus from reopening the search history.
- Fix scheduled task commands and quoting in the installer, and add an isolated installer startup integration test that prints its logs on failure.
- Document the standardized system requirements, remove an obsolete CyberTray vault claim from the README tables, and add the donation link to the release notes footer.

### 🇪🇸 Español

- Añade búsqueda en Configuración con `Ctrl+F`: fila de búsqueda fija, registro con tokenización, contador de resultados en vivo, estado vacío, Escape por capas y una descripción breve en cada sección de ajustes.
- Añade una hoja dedicada de atajos de teclado que los lista todos, junto con el piloto Keyboard Everywhere para navegar con el teclado.
- Añade un control de zoom compacto y sustituye la etiqueta de escala del pie por una lupa, manteniendo legible el ajuste del tamaño de texto de las filas en ambos modos.
- Da a Compacto y Completo el mismo orden y colores en la barra de acciones, además del botón de widget en la barra de título, para que ambos modos se comporten igual.
- Añade el acento Plata, sustituye el verde azulado casi duplicado por un coral distinto y renueva el icono de la app con un contorno nítido en la barra de tareas.
- Hace fiable el arrastre de la ventana compacta, ajusta la cabecera compacta al ancho mínimo, corrige la posición de los menús y pule las píldoras, el contorno del logo y el glifo de fijar.
- Da a las tarjetas de métricas en modo completo el hover de botón, hace sutilmente interactivas y arrastrables las métricas del widget, renombra el control de pausa y mantiene suave el borde del widget con DPI escalado.
- Usa el glifo de detener en los elementos de finalizar del menú contextual y atenúa las confirmaciones de servicios con el fondo modal.
- Evita que el foco restaurado en la búsqueda vuelva a abrir el historial.
- Corrige los comandos y comillas de las tareas programadas en el instalador y añade una prueba de arranque aislada del instalador que imprime sus registros al fallar.
- Documenta los requisitos de sistema estandarizados, retira una afirmación obsoleta sobre CyberTray en las tablas del README y añade el enlace de donaciones al pie de las notas de versión.

## [1.12.0] - 2026-12-15

### 🇺🇸 English

- Add a Windows Services tab with search, state and type filters, row details, and links to the hosting process. Start, stop and restart require confirmation, offer a single elevation prompt when Windows denies permission, and never treat pending or failed states as success.
- Sample services every two seconds only while the tab is visible, cache configuration and descriptions for one minute, and update only changed cells so the table keeps its rows. Service control actions already accepted by Windows continue when the tab is hidden.
- Show GPU models and dedicated VRAM from cached DXGI identities in a summary that samples only while its view is visible, and keep optional GPU columns in saved preferences.
- Add saved Startup filters, accessible switches in Compact mode, missing-target markers with reversible removal, and copy-path or native file actions. Resolve unquoted executable paths and keep terminated processes hidden until Windows removes them.
- Refresh XAML text bindings and code-behind labels when the interface language changes at runtime, with the new keys present in all six shipped catalogs.
- Use opaque HWND composition by default for the main window in both modes, with Per-Monitor V2 DPI awareness and the layered path available through `CM_OPAQUE_MAIN_WINDOW=0`. Keep mode changes on the current monitor and restore titlebar maximize.
- Offer three widget layouts, keep the More button highlighted while its menu is open, fix popup hit testing, and track pin state independently in Compact and Full. Give the disk activity card the shared metrics menu and keep compact metric positions stable as values change.
- Place a shared hardware overview beside process filters, fill the heavy-process filter bars with the accent color, label the row-size slider, and drop hover scaling from the hardware summary.
- Dismiss search history on paste, query changes and outside input, fix its Compact focus crash, align onboarding with the About surface, and reveal the Windows 11 tray icon settings section.
- Keep submenus opaque in every theme, clip rounded popups correctly, and let update notices stay interactive above About.
- Reactivate confirmations per action from Settings, apply the selected accent tint in every theme preview, keep theme previews independent of the active palette, and neutralize tray exit text while tinting only its icon.
- Distinguish SYSTEM accounts with a neutral shield and account glyph, offer graceful exit instead of lifecycle actions for CyberManager itself, reduce process reorder notifications, and avoid layout work in hidden views.
- Remove the uninstall key left by 1.9.0, declare GPL-3.0-only in project metadata, and ship audited winget manifests with every release.

### 🇪🇸 Español

- Añade una pestaña Servicios de Windows con búsqueda, filtros de estado y tipo, detalles por fila y vínculos con el proceso anfitrión. Iniciar, detener y reiniciar requiere confirmación, ofrece un único aviso de elevación si Windows deniega el permiso y nunca muestra estados pendientes o fallidos como correctos.
- Muestrea los servicios cada dos segundos solo mientras la pestaña está visible, guarda en caché la configuración y las descripciones durante un minuto y actualiza solo las celdas cambiadas para conservar las filas. Las acciones ya aceptadas por Windows continúan al ocultar la pestaña.
- Muestra modelos GPU y VRAM dedicada a partir de identidades DXGI en caché en un resumen que solo muestrea mientras su vista está visible, y conserva las columnas GPU opcionales en las preferencias guardadas.
- Añade filtros de Inicio recordados, interruptores accesibles en Compacto, marcadores de destino ausente con eliminación reversible y acciones de copiar ruta o abrir el archivo. Resuelve rutas sin comillas y mantiene ocultos los procesos finalizados hasta que Windows los elimina.
- Actualiza los enlaces de texto XAML y las etiquetas del código al cambiar el idioma en tiempo de ejecución, con las claves nuevas presentes en los seis catálogos publicados.
- Usa composición HWND opaca por defecto en la ventana principal en ambos modos, con reconocimiento DPI Per-Monitor V2 y la ruta por capas disponible mediante `CM_OPAQUE_MAIN_WINDOW=0`. Conserva el monitor actual al cambiar de modo y restaura la maximización desde la barra de título.
- Ofrece tres diseños de widget, mantiene resaltado el botón More con su menú abierto, corrige la detección de clics del popup y sigue el estado de fijación por separado en Compacto y Completo. Da a la tarjeta de actividad de disco el menú compartido de métricas y estabiliza las posiciones de las métricas compactas.
- Coloca una vista compartida de hardware junto a los filtros de procesos, rellena con el color de acento las barras del filtro de procesos pesados, etiqueta el control del tamaño de fila y retira la escala al pasar el ratón del resumen de hardware.
- Cierra el historial de búsqueda al pegar, cambiar la consulta o hacer clic fuera, corrige el fallo de foco en Compacto, alinea el onboarding con Acerca de y revela la sección de iconos de bandeja de Windows 11.
- Mantiene los submenús opacos en todos los temas, recorta correctamente los popups redondeados y deja los avisos de actualización interactivos por encima de Acerca de.
- Reactiva confirmaciones por acción desde Configuración, aplica el tinte de acento elegido en todas las vistas previas de tema, mantiene esas vistas independientes del tema activo y neutraliza el texto de salida de la bandeja teñiendo solo su icono.
- Distingue las cuentas SYSTEM con un escudo neutro y un glifo de cuenta, ofrece una salida controlada en lugar de acciones de ciclo de vida para CyberManager, reduce los avisos de reordenación de procesos y evita trabajo de diseño en vistas ocultas.
- Elimina la clave de desinstalación que dejó 1.9.0, declara GPL-3.0-only en los metadatos del proyecto y publica manifiestos winget auditados con cada versión.

## [1.11.0] - 2026-12-11

### 🇺🇸 English

- Rebuild the Light theme on the suite's cyan-tinted light palette, with contrast-checked inks, a selection color distinct from hover, and deep-accent fills with white text for the selected tab pill and filled dialog primary buttons.
- Format numbers and dates with the selected interface language instead of the Windows regional culture.
- Open the search history panel when the search box receives focus, keep keyboard focus while typing, and close it on focus loss or mode switch; retire the history clock button.
- Show the full process path on hover anywhere over the Path cell, center the Status column content and header as one group, and widen Priority so "Above Normal" is never clipped.
- Add per-row icons, inline enable/disable switches with the existing confirmation flow, and a header search filter to Startup apps.
- Turn About into a compact modal dialog with refined dismissal, footer order and update feedback, and highlight a blocking dialog when its backdrop is clicked.
- Dim the owner window behind modal dialogs with a lightweight veil, sequenced so dialogs win the backdrop race.
- Label the disk LED as a DISK pill, draw scale ticks and the time window on the history graphs, and unify the Disk graph chrome.
- Warm the CPU and memory heatmaps through their own series colors, raise the column headers to 11.5px, and remove tooltips that only repeat visible text.
- Mirror the Full toolbar order in Compact mode, name every icon-only control for accessibility, and end tasks with a red X glyph.
- Strengthen the suite switch focus ring, share one ComboBox style app-wide, drop decorative hover scale motion (code animations now follow the system animation setting), and label the footer slider as the row text size.
- Show every release highlight in the update notice, and place the installer shortcut at the root of the Start Menu Programs folder.
- Enlarge the do-not-ask-again check in confirmation dialogs and reword it as "Do not ask again" in every language.
- Show process icons in the context menu header and Properties, and blur the metrics card menus with the suite acrylic.
- Refresh the bilingual README and website screenshots from the real build, full-bleed.

### 🇪🇸 Español

- Reconstruye el tema Claro sobre la paleta clara con tintes cian de la suite, con tintas de contraste verificado, un color de selección distinto del hover y rellenos de acento profundo con texto blanco para la pestaña seleccionada y los botones primarios de los diálogos.
- Formatea los números y las fechas con el idioma de interfaz seleccionado en lugar de la configuración regional de Windows.
- Abre el panel de historial de búsqueda al recibir el foco el campo de búsqueda, mantiene el foco del teclado al escribir y se cierra al perder el foco o cambiar de modo; retira el botón de reloj del historial.
- Muestra la ruta completa del proceso al pasar el ratón por cualquier parte de la celda de Ruta, centra el contenido y el encabezado de la columna Estado como un solo grupo y ensancha Prioridad para que «Above Normal» nunca se recorte.
- Añade iconos por fila, interruptores en línea de activación y desactivación con el flujo de confirmación existente y un filtro de búsqueda en el encabezado a las aplicaciones de inicio.
- Convierte Acerca de en un diálogo modal compacto con cierre, orden del pie y comentarios de actualización refinados, y resalta un diálogo bloqueante al hacer clic en su fondo.
- Atenúa la ventana propietaria tras los diálogos modales con un velo ligero, secuenciado para que los diálogos ganen la carrera del fondo.
- Etiqueta el LED de disco como pastilla DISCO, dibuja marcas de escala y la ventana de tiempo en las gráficas de historial y unifica el cromo de la gráfica de discos.
- Calienta los mapas de calor de CPU y memoria con sus propios colores de serie, sube el encabezado de las columnas a 11,5 px y retira los tooltips que solo repiten el texto visible.
- Espeja el orden de la barra Completa en el modo Compacto, nombra cada control de solo icono para accesibilidad y finaliza tareas con un glifo de X roja.
- Refuerza el anillo de foco del interruptor de la suite, comparte un único estilo de ComboBox en toda la app, retira el movimiento de escala decorativo al pasar el ratón (las animaciones de código siguen ahora el ajuste de animación del sistema) y etiqueta el control del pie como tamaño del texto de filas.
- Muestra cada novedad destacada de la versión en el aviso de actualización y sitúa el acceso directo del instalador en la raíz de la carpeta Programas del menú Inicio.
- Agranda el check de no volver a preguntar en los diálogos de confirmación y lo reformula como «No preguntar más» en todos los idiomas.
- Muestra los iconos del proceso en el encabezado del menú contextual y en Propiedades, y difumina los menús de las tarjetas de métricas con el acrílico de la suite.
- Renueva las capturas bilingües del README y del sitio web desde el build real, a marco completo.

## [1.10.0] - 2026-12-09

### 🇺🇸 English

- Ship six interface languages: English, Spanish, German, French, Italian and Portuguese (Brazil). The language list lives in one registry that drives the Settings picker, the onboarding cards, the settings file and the installer.
- Replace the two-column string table with one embedded JSON catalog per language, with English as the reference and the fallback, so a missing value can no longer ship as an empty label or in the wrong language.
- Move every visible XAML string to a catalog binding, including automation names and help text, so changing the language updates the window in place without a restart.
- Store the language by code in settings and keep reading the old numeric value, so an existing profile keeps the language it had.
- Translate the German, French, Italian and Portuguese catalogs. They have no native reviewer on record yet, so treat their wording as unverified.
- Ship the same six languages in the installer, each with its own custom messages, and keep the language selector visible on every run.
- Add a localization guard (`scripts/check-i18n.ps1`) that fails on key mismatches, empty values, placeholder drift, duplicate or dead keys, hardcoded XAML text and installer gaps, and replace the text-equality tests with parity and placeholder tests.
- Turn About into a main window tab instead of a dialog, reachable from the branding, the More menu, the tray and F1. Settings moves to a gear button beside the More menu.
- Unify update notices on one persistent surface: a fixed icon button in the title bar whose tooltip names the new version, the same notice in the tray, and manual checks that report the real result, with a CyberWall-style up-to-date status in About. The automatic-notice preference is honored.
- Add a GitHub star action to About and the Help menu.
- Add a first-run onboarding wizard and an animated guide for pinning the widget to the tray.
- Give the floating widget a More menu and a compact layout that replaces the sparklines with one usage ring per metric.
- Remember the widget layout per display and toggle it on double click. Screens of the same size share one layout, and view changes fade instead of jumping.
- Show the same widget switch in the CPU and RAM card menus and as an inline tray entry that keeps the menu open when toggled.
- Move the widget shortcut to Alt+Shift+F1, migrated once for existing profiles and leaving customized combinations untouched.
- Keep the pinned widget above a persistent topmost window and reassert the topmost band on show, unlock and display changes.
- Collect startup apps on a background thread with coalesced reloads and localized loading and failure states, so the tab opens without blocking.
- Paint the Light theme in cyan, ship accent tints, and take dialog icons, the close-option card, disk LEDs, graph chrome, status colors, row highlights and the danger button from theme brushes, so the light face stops painting dark-theme inks.
- Raise the CPU and RAM series ink to readable levels and fix the accent row's stuck focus ring.
- Move copy process information to Ctrl+I and retire Ctrl+Shift+C, because a local action must not adopt a two-modifier chord. The old Ctrl+I Performance gesture is dropped since Ctrl+2 already opens it.
- Maximize only with Win+Up and restore with Win+Down, with matching title-bar hints and the Windows gesture glyphs. Alt+F4 always closes the app.
- Quarantine unreadable settings profiles instead of failing at startup, serialize concurrent saves through one gate, migrate the legacy profile on first load and complete the factory reset.
- Bound the synchronous collector wait with a timeout and cancellation, and read window titles through SendMessageTimeout so a hung foreign app cannot stall process enumeration.
- Guard the process action handlers against cancellation and disposal while the window is closing.
- Ignore infrastructure windows when resolving process titles.
- Show the tray widget entry as an inline toggle, keep the menu open when toggling it, standardize the tooltip on the suite format and style the pin checkbox with the suite template.
- Show only the app icon in the compact title bar, restore the hover on the branding, remove the taskbar placeholder boxes and brighten the checkbox label on hover.
- Localize the System Information subtitle, engine failures, the priority column and the init error.
- Publish SHA256SUMS.txt with every release, ship the winget manifests under GPL-3.0-only, and gate a release whose tag disagrees with the version in Directory.Build.props.
- Document AI use, the per-app privacy policy, how to contribute translations and the donation options, now including Dogecoin, and refresh the bilingual screenshots.

### 🇪🇸 Español

- Incluye seis idiomas de interfaz: inglés, español, alemán, francés, italiano y portugués (Brasil). La lista de idiomas vive en un único registro del que derivan el selector de Configuración, las tarjetas del onboarding, el archivo de ajustes y el instalador.
- Sustituye la tabla de cadenas de dos columnas por un catálogo JSON incrustado por idioma, con el inglés como referencia y respaldo, para que un valor ausente no pueda publicarse como etiqueta vacía ni en el idioma equivocado.
- Lleva cada texto visible del XAML a un binding del catálogo, incluidos los nombres de accesibilidad y el texto de ayuda, de modo que cambiar de idioma actualice la ventana en el sitio sin reiniciar.
- Guarda el idioma por código en los ajustes y sigue leyendo el valor numérico anterior, para que un perfil existente conserve el idioma que tenía.
- Traduce los catálogos de alemán, francés, italiano y portugués. Todavía no tienen revisor nativo, así que su redacción queda sin verificar.
- Incluye los mismos seis idiomas en el instalador, cada uno con sus mensajes propios, y mantiene visible el selector de idioma en cada ejecución.
- Añade un guard de localización (`scripts/check-i18n.ps1`) que falla ante claves descuadradas, valores vacíos, marcadores desplazados, claves duplicadas o muertas, texto literal en XAML y huecos del instalador, y sustituye los tests de igualdad de texto por tests de paridad y de marcadores.
- Convierte Acerca de en una pestaña de la ventana principal en lugar de un diálogo, accesible desde la marca, el menú More, la bandeja y F1. Configuración pasa a un botón de engranaje junto a More.
- Unifica los avisos de actualización en una sola superficie persistente: un botón de icono fijo en la barra de título cuyo tooltip nombra la versión nueva, el mismo aviso en la bandeja y comprobaciones manuales que informan el resultado real, con el estado "al día" al estilo CyberWall en Acerca de. La preferencia de avisos automáticos se respeta.
- Añade una acción para dar una estrella en GitHub desde Acerca de y el menú de ayuda.
- Añade un asistente de bienvenida en el primer arranque y una guía animada para fijar el widget en la bandeja.
- El widget flotante estrena menú More y un modo compacto que cambia los sparklines por un anillo de uso por métrica.
- Recuerda la disposición del widget por pantalla y la alterna con doble clic. Las pantallas del mismo tamaño comparten disposición y los cambios de vista se atenúan en vez de saltar.
- Muestra el mismo interruptor del widget en los menús de las tarjetas de CPU y RAM y como entrada en línea en la bandeja, que no se cierra al alternarlo.
- Mueve el atajo del widget a Alt+Shift+F1, con migración única para los perfiles existentes y sin tocar las combinaciones personalizadas.
- Mantiene el widget fijado por encima de una ventana topmost persistente y reafirma la banda al mostrarse, desbloquearse o cambiar la pantalla.
- Recoge las aplicaciones de inicio en segundo plano, con recargas agrupadas y estados de carga y error localizados, para que la pestaña abra sin bloquear.
- Pinta el tema Claro en cian, añade tintes de acento y toma de los tokens del tema los iconos de diálogo, la tarjeta de opción de cierre, los LEDs de disco, el cromo de las gráficas, los colores de estado, el resaltado de fila y el botón de peligro, para que la cara clara deje de pintar tintas del tema oscuro.
- Sube la tinta de las series de CPU y RAM a niveles legibles y corrige el anillo de foco atascado de la fila de acento.
- Copiar la información del proceso pasa a Ctrl+I y se retira Ctrl+Shift+C, porque una acción local no debe adoptar una combinación de dos modificadores. El antiguo gesto Ctrl+I de Rendimiento desaparece porque Ctrl+2 ya lo abre.
- Maximiza solo con Win+Arriba y restaura con Win+Abajo, con las pistas correspondientes en la barra de título y los glifos de gesto de Windows. Alt+F4 siempre cierra la app.
- Pone en cuarentena los perfiles de ajustes ilegibles en lugar de fallar al arrancar, serializa los guardados concurrentes por una única puerta, migra el perfil heredado en la primera carga y completa el restablecimiento de fábrica.
- Acota la espera síncrona del colector con tiempo límite y cancelación, y lee los títulos de ventana con SendMessageTimeout para que una app ajena colgada no bloquee la enumeración.
- Protege los manejadores de acciones de proceso frente a cancelación y liberación mientras la ventana se cierra.
- Ignora las ventanas de infraestructura al resolver el título de un proceso.
- Muestra la entrada del widget en la bandeja como interruptor en línea, mantiene el menú abierto al alternarlo, estandariza el tooltip al formato de la suite y da al check de fijado la plantilla de la suite.
- Muestra solo el icono de la app en la barra compacta, recupera el hover de la marca, retira los recuadros de relleno de la barra de tareas y aclara la etiqueta del check al pasar el cursor.
- Localiza el subtítulo de Información del sistema, los fallos del motor, la columna de prioridad y el error de inicialización.
- Publica SHA256SUMS.txt con cada release, incluye los manifiestos de winget bajo GPL-3.0-only y bloquea un release cuya etiqueta no coincida con la versión de Directory.Build.props.
- Documenta el uso de IA, la política de privacidad por app, cómo contribuir traducciones y las opciones de donación, ahora con Dogecoin, y renueva las capturas bilingües.

## [1.9.0] - 2026-11-18

### 🇺🇸 English

- Copy process information everywhere: the properties window gains a copy button next to the path and a footer button with the full summary, the process context menu gains "Copy process information", and Ctrl+Shift+C (main window) or Ctrl+C (properties window) do the same. The copied summary leads with the friendly name.
- Show the keyboard shortcut of every action that has one: the process context menu lists Supr, Shift+Supr, Ctrl+R, Ctrl+C and Ctrl+Shift+C inline, the More menu adds the missing F1 gesture, and the group-by-application toggle gets a Ctrl+G badge.
- Unify every toggle switch on the suite pill style, with a check mark, a keyboard focus border and a disabled state.
- Redesign the theme picker as preview cards drawn from the theme palettes, with an accent glow on the selected card and an "applies instantly" note.
- Rename the Dark theme to Gray, with Spanish captions Gris and Claro in the picker.
- Give the More options menu the same acrylic surface as the process context menu.
- Make the footer copy button hover visible on the footer surface.

### 🇪🇸 Español

- Copia la información del proceso donde haga falta: la ventana de propiedades estrena un botón de copia junto a la ruta y otro en el pie con el resumen completo, el menú contextual añade "Copiar información del proceso", y Ctrl+Shift+C (ventana principal) o Ctrl+C (ventana de propiedades) hacen lo mismo. El resumen copiado abre con el nombre descriptivo.
- Muestra el atajo de teclado de cada acción que tiene uno: el menú contextual lista Supr, Shift+Supr, Ctrl+R, Ctrl+C y Ctrl+Shift+C en línea, el menú More añade el gesto F1 que faltaba y el toggle de agrupación muestra su badge Ctrl+G.
- Unifica todos los interruptores en el estilo pill de la suite, con marca de check, borde de foco de teclado y estado deshabilitado.
- Rediseña el selector de temas como tarjetas de previsualización dibujadas desde las paletas, con brillo de acento en la tarjeta seleccionada y una nota de aplicación al instante.
- Renombra el tema Dark a Gray, con las leyendas Gris y Claro en el selector en español.
- Da al menú More la misma superficie acrílica del menú contextual de procesos.
- Hace visible el hover del botón de copia del pie sobre la superficie del pie.

## [1.8.0] - 2026-11-16

### 🇺🇸 English

- Add a Startup tab that lists every startup entry from the registry and startup folders, highlights the selected row, and enables or disables entries with a confirmation step plus an automatic backup of the original value to a log file.
- Keep pinned widgets and the main window on top of other windows with a shared topmost guard that reasserts the flag when it gets lost.
- Add the suite-standard themed context menu to every text field, with undo, redo, clipboard actions, select all, and delete.
- Draw charts and theme cards from theme tokens, replace the pin emoji with a vector icon, and show a keyboard focus ring on buttons and navigation tabs.
- Make the notification-area menu near-opaque so it stays readable across apps and themes.
- Brand the installer wizard with the app artwork and show the app icon on the Windows uninstall entry.
- Wait for CyberManager to close before uninstalling.
- Ship winget manifests with every release and automate Windows Package Manager submissions.

### 🇪🇸 Español

- Añade una pestaña Inicio que lista todas las entradas de inicio del registro y de las carpetas de arranque, resalta la fila seleccionada y habilita o deshabilita entradas con un paso de confirmación y un respaldo automático del valor original en un archivo de registro.
- Mantén los widgets fijados y la ventana principal siempre visibles con una protección compartida que restablece la banda cuando otra ventana la roba.
- Añade el menú contextual temático estándar de la suite a todos los campos de texto, con deshacer, rehacer, acciones de portapapeles, seleccionar todo y eliminar.
- Dibuja gráficas y tarjetas de tema con tokens del tema, sustituye el emoji de pin por un icono vectorial y muestra un anillo de foco de teclado en botones y pestañas de navegación.
- Hace el menú del área de notificación casi opaco para que se lea bien sobre cualquier app y tema.
- Viste el asistente del instalador con la imagen de la app y muestra su icono en la entrada de desinstalación de Windows.
- Espera a que CyberManager se cierre antes de desinstalar.
- Publica manifiestos winget con cada release y automatiza los envíos al Windows Package Manager.

## [1.7.0] - 2026-10-16

### 🇺🇸 English

- A dedicated Status column displays live process lifecycle state ("Running", "Exiting", "Exited"), paired with a soft animated crimson fade highlight when a process terminates.
- Newly spawned processes appear with a soft animated emerald fade highlight across both Full and Compact views.
- An optional User Name column displays the user account running each process via secure token inspection, supported by user-based search and filtering.
- Category chips in Full mode and a dropdown filter in Compact mode allow filtering processes by All, Apps, Background, and Windows services.
- The modernized process row context menu features native Windows Acrylic blur, refined translucency, centered hairline separators, and a high-contrast target header card with a PID pill badge.
- Primary actions ("End Task" and "End Process Tree") are positioned directly under the mouse cursor for instant access, while Process Properties is neatly placed at the bottom.
- Process tree grouping now properly groups helper processes and WebView2 runtimes under the parent application even when child workers have slightly earlier start timestamps.
- The category filter button remains highlighted while its dropdown is open and toggles closed cleanly on a second click.

### 🇪🇸 Español

- Una columna Estado dedicada muestra el estado del ciclo de vida de los procesos en vivo ("En ejecución", "Saliendo", "Finalizado"), junto a una suave animación de desvanecimiento carmesí cuando un proceso termina.
- Los procesos recién creados aparecen con un suave resaltado animado en esmeralda en las vistas Completa y Compacta.
- Una columna opcional de Nombre de usuario muestra la cuenta que ejecuta cada proceso mediante inspección segura de tokens, compatible con búsqueda y filtrado por usuario.
- Chips de categorías en modo Completo y un filtro desplegable en modo Compacto permiten filtrar procesos por Todos, Aplicaciones, Segundo plano y servicios de Windows.
- El menú contextual de las filas de proceso se moderniza con desenfoque Acrylic nativo de Windows, mayor translucidez, separadores ultrafinos centrados y una tarjeta de encabezado de alto contraste con pastilla badge para el PID.
- Las acciones principales ("Finalizar tarea" y "Finalizar árbol de procesos") se sitúan justo bajo el cursor para un acceso inmediato, con Propiedades del proceso colocada ordenadamente al final.
- La agrupación en árbol de procesos ahora agrupa correctamente los procesos auxiliares y los runtimes de WebView2 bajo la aplicación principal, incluso cuando los procesos hijos tienen marcas de tiempo de inicio ligeramente anteriores.
- El botón del filtro de categorías permanece resaltado mientras su menú desplegable está abierto y se cierra limpiamente al pulsarlo de nuevo.

## [1.6.0] - 2026-10-16

### 🇺🇸 English

- Run New Task: a plus button on the Full and Compact process toolbars, or Ctrl+N, opens an integrated launch dialog for programs, arguments, folders, documents, and URLs, with a file picker, optional administrator privileges, and a persistent 20-command history with individual removal and clear-history actions; failed or cancelled requests are not saved.
- Disk Monitoring: Performance gains a Disks tab with combined and per-physical-disk activity, read/write histories, transfer rates, latency, queue length, and session byte totals from native Windows performance counters, and a live activity LED in the Full/Compact layouts and the floating widget opens this view, also available through Ctrl+4.
- Title-Bar Shortcuts: branding, navigation, More, update, pin, and window controls have keyboard shortcuts in both layouts, and Alt+M opens More with the first item focused for arrow-key navigation.
- Update Prompts: a download icon, separate installed/available version cards, and a clearer layout replace the generic warning-style update modal in all update entry points.
- Dialog Keyboard Hints: confirmation, process properties, and close-window dialogs share centered vector Enter badges with consistent shortcut chips across themes, and tooltips use the suite's badge presentation instead of plain text.
- Settings Layout: wider content and larger text make better use of the default window size.
- About Window: a compact, integrated layout fits the default main window, with updates, app recommendations, and footer links preserved.
- New Task Dialog fixes: Browse starts in Program Files, shortcuts retain their target arguments, and the Esc badge is centered.
- Disk Navigation: opening disk performance from the floating widget also restores a minimized main window.

### 🇪🇸 Español

- Ejecutar nueva tarea: un botón de suma en las barras de Procesos de los modos Completo y Compacto, o Ctrl+N, abre un diálogo integrado para lanzar programas, argumentos, carpetas, documentos y URL, con selector de archivos, privilegios de administrador opcionales y un historial persistente de 20 comandos con borrado individual y vaciado total; las solicitudes fallidas o canceladas no se guardan.
- Monitorización de discos: Rendimiento estrena la pestaña Discos con actividad combinada y por disco físico, historiales de lectura/escritura, velocidades de transferencia, latencia, longitud de cola y totales de bytes de la sesión a partir de contadores de rendimiento nativos de Windows, y un LED de actividad en los modos Completo/Compacto y en el widget flotante abre esta vista, también disponible con Ctrl+4.
- Atajos de la barra de título: branding, navegación, More, actualización, fijado y controles de ventana tienen atajos de teclado en ambos modos, y Alt+M abre More con el primer elemento enfocado para navegar con las flechas.
- Avisos de actualización: un icono de descarga, tarjetas separadas para la versión instalada y la disponible, y una distribución más clara sustituyen al antiguo modal de estilo advertencia en todos los puntos de actualización.
- Hints de teclado en diálogos: los diálogos de confirmación, propiedades de proceso y cierre comparten badges Enter vectoriales centrados con chips de atajos consistentes entre temas, y los tooltips muestran los atajos dentro de badges en lugar de texto plano.
- Distribución de Configuración: contenido más ancho y texto más grande aprovechan mejor el tamaño predeterminado de la ventana.
- Ventana Acerca de: un diseño compacto e integrado encaja en la ventana principal, conservando las acciones de actualización, las recomendaciones de apps y los enlaces del pie.
- Correcciones del diálogo de nueva tarea: Examinar abre en Archivos de programa, los accesos directos conservan sus argumentos y el badge Esc queda centrado.
- Navegación de discos: abrir el rendimiento de discos desde el widget flotante también restaura la ventana principal minimizada.

## [1.5.2] - 2026-10-15

### 🇺🇸 English

- Animated Metric Histories: CPU, memory, and system activity graphs now move smoothly between real samples in the main window, Performance views, the system information window, and the floating widget; the sampling frequency remains unchanged, and the animation pauses when the graph is hidden, its host window is minimized, or Windows animations are disabled.
- Process List Scrolling: process icons load through a bounded background cache and update their own image bindings instead of refreshing the entire list, reducing first-scroll stalls in Full and Compact modes.
- Scrollbar Arrows: smooth pixel scrolling reduces row flicker when using the navigation arrows, while wheel, keyboard, and scrollbar-thumb input remain responsive.
- Single Instance: launching CyberManager again restores the existing window within the same session instead of opening a second copy.
- Title Bar: removed a stray separator beside the close button.

### 🇪🇸 Español

- Historiales de métricas animados: los gráficos de CPU, memoria y actividad del sistema avanzan suavemente entre muestras reales en la ventana principal, las vistas de Rendimiento, la información del sistema y el widget flotante; el intervalo de muestreo no cambia y la animación se pausa cuando el gráfico está oculto, su ventana minimizada o las animaciones de Windows están desactivadas.
- Desplazamiento de la lista de procesos: los iconos se cargan mediante una caché limitada en segundo plano y actualizan su propia imagen en lugar de refrescar toda la lista, reduciendo las pausas al hacer scroll por primera vez en los modos Completo y Compacto.
- Flechas de la barra de desplazamiento: el desplazamiento suave por píxeles reduce el parpadeo de las filas al usar las flechas de navegación, mientras la rueda, el teclado y el arrastre del cabezal siguen respondiendo con normalidad.
- Instancia única: abrir CyberManager de nuevo restaura la ventana existente en la misma sesión en lugar de abrir una segunda copia.
- Barra de título: eliminado un separador sobrante junto al botón de cierre.

## [1.5.0] - 2026-10-15

### 🇺🇸 English

- Floating Metrics Widget: keep live CPU and RAM readings and history visible in a separate, draggable window that can stay on top, remembers its position, and remains within the active monitor work area.
- Persistent Update Notices: see available updates from the title bar in either layout or the notification-area menu, with the notice kept visible until acted on.
- Detailed Metric Tooltips: inspect CPU model, user/kernel time, RAM in use/available/total, and the number of displayed history samples from the metric readings.
- Usage-Aware Metric Colors: CPU and RAM readings respond to system load while retaining the active theme palette.
- Full and Compact Layouts: refined title-bar controls, metric presentation, navigation icons, and layout spacing for consistent behavior across both views.
- Donation Assets: moved QR images from docs/donate to assets/donate and removed the obsolete docs folder because the local wiki has its own repository.
- Restart Shortcut: Ctrl+R now restarts the selected process; it was previously swallowed by the refresh handler at the window level, so the shortcut never fired, and refresh remains on F5.
- Startup Loader and Empty State: the loader remains visible in both layouts until the first collection finishes, and empty results now distinguish search, filters, and refresh errors.
- Window Placement: windows saved on a disconnected monitor are clamped to an available work area, including the floating metrics widget.
- Bilingual Labels: added English and Spanish labels for the new telemetry details and maintained localized release highlights.

### 🇪🇸 Español

- Widget flotante de métricas: mantén visibles las lecturas y el historial en vivo de CPU y RAM en una ventana independiente que se puede arrastrar, fijar sobre otras ventanas, recuerda su posición y permanece dentro del área de trabajo del monitor activo.
- Avisos de actualización persistentes: consulta las actualizaciones disponibles desde la barra de título en ambos modos o desde el menú del área de notificación, con el aviso visible hasta que lo atiendas.
- Tooltips detallados de métricas: consulta el modelo de CPU, el tiempo de usuario/kernel, la RAM en uso, disponible y total, y el número de muestras del historial mostradas desde las lecturas de métricas.
- Colores de métricas según el uso: las lecturas de CPU y RAM responden a la carga del sistema manteniendo la paleta del tema activo.
- Modos Completo y Compacto: controles de la barra de título, presentación de métricas, iconos de navegación y espaciado refinados para un comportamiento consistente en ambas vistas.
- Assets de donación: las imágenes QR se movieron de docs/donate a assets/donate y se eliminó la carpeta docs obsoleta porque la wiki local tiene su propio repositorio.
- Atajo de reinicio: Ctrl+R ahora reinicia el proceso seleccionado; antes lo absorbía el manejador de refresco a nivel de ventana y el atajo nunca se ejecutaba, y el refresco sigue en F5.
- Cargador de inicio y estado vacío: el cargador permanece visible en ambos modos hasta que termina la primera recogida, y los resultados vacíos distinguen búsqueda, filtros y errores de actualización.
- Ubicación de ventanas: las ventanas guardadas en un monitor desconectado se ajustan a un área de trabajo disponible, incluido el widget flotante de métricas.
- Etiquetas bilingües: nuevas etiquetas en inglés y español para los detalles de telemetría y notas de la versión localizadas.

## [1.4.0] - 2026-10-12

### 🇺🇸 English

- Multi-Select and Batch End: select several processes with Ctrl+click, Shift+click, or a rubber-band drag, see the live selection count (also exposed to accessibility tools), and end the whole batch from a single confirmation.
- Restart Process: relaunch a process from its executable path, starting the replacement before terminating the original so a failed relaunch never leaves you without the app; packaged (UWP / Microsoft Store) apps are refused with a clear message. Available from the context menu and the toolbars.
- Pause Process Detection: freeze the process list snapshot while system gauges, totals, and sparklines keep updating, available from both toolbars and Ctrl+P.
- Hide System Processes: a toggle that filters out Windows system processes (kernel tasks, driver images, and anything running from the Windows directory) while keeping the desktop shell visible.
- Column Visibility Menu: right-click any column header to show or hide columns, with the layout remembered across restarts and the last visible column unable to be hidden.
- Remembered Sorting: the sorted column and direction persist between sessions, and PID moved to the fourth column position.
- Close Confirmation Dialog: closing the window (X button, Alt+F4, or the compact close button) now asks whether to minimize to the notification area or exit, with an option to remember the choice.
- More Menu in Compact Mode: the title-bar More menu is now available in compact mode as well as full mode, where click handling and window dragging were also fixed, the toolbar and column headers aligned, and the pause control added.
- Keyboard Navigation: arrow keys now move the actual selection instead of only the focus rectangle, Shift+arrow extends the range, and process rows are focusable so navigation works from the grid.
- Branding and Header Interaction: the title-bar logo works as a drag handle in both modes (About opens only on a click without movement), and right-clicking the empty strip after the last header opens the column menu.
- Fixes: alphabetical order now follows the displayed friendly name with a case-insensitive comparison for a real A-Z / Z-A order, the vertical scrollbar thumb no longer draws a hover frame, windows saved off-screen are recentered, right-clicking a row in a multi-selection keeps the batch, and single-process actions are disabled while a batch is selected.
- Bilingual: updated English and Spanish labels, tooltips, and dialogs.

### 🇪🇸 Español

- Multi-selección y finalización por lotes: selecciona varios procesos con Ctrl+clic, Shift+clic o un lazo de arrastre, consulta el contador en vivo (también expuesto a herramientas de accesibilidad) y finaliza todo el lote con una única confirmación.
- Reiniciar proceso: relanza un proceso desde la ruta de su ejecutable, iniciando el reemplazo antes de terminar el original para que un reinicio fallido nunca te deje sin la app; las apps empaquetadas (UWP / Microsoft Store) se rechazan con un mensaje claro. Disponible en el menú contextual y en las barras de herramientas.
- Pausar detección de procesos: congela la instantánea de la lista de procesos mientras los indicadores del sistema, totales y gráficas siguen actualizándose, disponible en ambas barras y con Ctrl+P.
- Ocultar procesos del sistema: un interruptor que filtra los procesos del sistema de Windows (tareas del kernel, imágenes de controladores y todo lo que se ejecute desde el directorio de Windows) manteniendo visible el shell de escritorio.
- Menú de visibilidad de columnas: clic derecho en cualquier encabezado de columna para mostrar u ocultar columnas, con el diseño recordado entre sesiones y la última columna visible sin poder ocultarse.
- Orden recordado: la columna y la dirección de orden se conservan entre sesiones, y PID pasa a la cuarta posición.
- Confirmación al cerrar: al cerrar la ventana (botón X, Alt+F4 o el botón de cierre compacto) se pregunta si minimizar al área de notificación o salir, con opción de recordar la decisión.
- Menú More en modo Compacto: el menú More de la barra de título ya está disponible en modo Compacto además del Completo, donde además se corrigieron los clics y el arrastre de la ventana, se alinearon la barra y los encabezados de columna y se añadió el control de pausa.
- Navegación con teclado: las flechas mueven ahora la selección real en lugar de solo el rectángulo de foco, Shift+flecha amplía el rango y las filas de procesos son enfocables para navegar desde la cuadrícula.
- Marca e interacción del encabezado: el logo de la barra de título funciona como asa de arrastre en ambos modos (Acerca de se abre solo con un clic sin movimiento) y el clic derecho en la zona vacía tras el último encabezado abre el menú de columnas.
- Correcciones: el orden alfabético sigue el nombre reconocible mostrado con una comparación sin distinguir mayúsculas para un orden real A-Z / Z-A, el pulgar de la barra de desplazamiento vertical ya no dibuja un marco al pasar el ratón, las ventanas guardadas fuera de pantalla se recentran, el clic derecho sobre una fila de una multi-selección conserva el lote y las acciones de proceso único se desactivan mientras hay un lote seleccionado.
- Bilingüe: etiquetas, tooltips y diálogos actualizados en inglés y español.

## [1.3.0] - 2026-09-18

### 🇺🇸 English

- Editable Global Hotkey: live capture for modifier combinations, reset and clear actions, conflict handling, and the new default shortcut Alt+Shift+M.
- Factory Settings Reset: a complete reset action for preferences, window state, search history, confirmation choices, tray behavior, and hotkey configuration.
- Search History and Heavy Process Filter: persistent recent searches and a synchronized filter for the 10 heaviest processes in Full and Compact modes.
- Process Properties: a localized process properties dialog with friendly names, file metadata, runtime information, and graceful fallbacks.
- Reliable Windows Startup: hybrid Task Scheduler and registry startup registration with elevation only when required.
- Compact Mode: refined the title bar, metrics, search controls, column headers, process heatmaps, context actions, resizing, selection behavior, and taskbar/tray lifecycle.
- Settings Experience: split minimize and close tray behaviors, added a clickable About footer, refreshed the global hotkey controls, and added a refresh-rate icon.
- Process Identity: friendly process names are now shown in the main lists, with richer system-process metadata and consistent vector fallback icons.
- Theme and Branding: reduced the default alternating-row contrast, polished the default theme saturation, and added a branded animated startup loader.
- Application Navigation: About is accessible from the Full and Compact branding areas, and the Settings tab is renamed to Configuration.
- Fixes: fixed the missing global converter resource that caused a XAML parse crash when switching modes, and maximization now respects monitor work areas and taskbars.
- Search, grid, and tray polish: unified search styling, focus handling, clear controls, column alignment, header hover feedback, and unavailable context actions, plus standardized confirmation actions, keyboard affordances, suppressed confirmations, and separate tray behavior defaults.

### 🇪🇸 Español

- Atajo global editable: captura en vivo de combinaciones de modificadores, acciones de restablecer y borrar, gestión de conflictos y el nuevo atajo predeterminado Alt+Shift+M.
- Restablecimiento de fábrica: una acción completa que restablece preferencias, estado de ventanas, historial de búsqueda, decisiones de confirmación, comportamiento de la bandeja y configuración del atajo.
- Historial de búsqueda y filtro de procesos pesados: búsquedas recientes persistentes y un filtro sincronizado con los 10 procesos más pesados en los modos Completo y Compacto.
- Propiedades del proceso: diálogo de propiedades localizado con nombres reconocibles, metadatos del archivo, información de ejecución y alternativas seguras cuando faltan datos.
- Arranque fiable con Windows: registro de inicio híbrido con el Programador de tareas y el registro de Windows, solicitando elevación solo cuando hace falta.
- Modo Compacto: refinada la barra de título, las métricas, los controles de búsqueda, los encabezados de columna, los mapas de calor de procesos, las acciones contextuales, el redimensionado, la selección y el ciclo de vida en barra de tareas y bandeja.
- Experiencia de ajustes: comportamientos de bandeja separados para minimizar y cerrar, pie de Acerca de pulsable, controles del atajo global renovados y un icono de frecuencia de refresco.
- Identidad de procesos: los nombres reconocibles se muestran ahora en las listas principales, con metadatos más ricos de los procesos del sistema e iconos vectoriales de respaldo consistentes.
- Tema y marca: menor contraste de las filas alternas, saturación del tema predeterminado pulida y un cargador animado de inicio con la marca.
- Navegación de la app: Acerca de es accesible desde las zonas de marca de los modos Completo y Compacto, y la pestaña Ajustes se renombra a Configuración.
- Correcciones: corregido el recurso de convertidor global que faltaba y que causaba un fallo de análisis XAML al cambiar de modo, y la maximización respeta ahora las áreas de trabajo de los monitores y las barras de tareas.
- Búsqueda, cuadrícula y bandeja: estilo de búsqueda unificado con control de foco, botón de borrado, alineación de columnas, feedback al pasar por los encabezados y acciones contextuales indisponibles, además de acciones de confirmación, indicaciones de teclado, confirmaciones suprimidas y valores predeterminados de bandeja estandarizados.

## [1.2.0] - 2026-09-11

### 🇺🇸 English

- Unified Navigation Tab Bar: Processes, Performance, and Settings are integrated directly into the main window via a central header tab bar, removing multiple floating windows and delivering a unified workspace without layout flicker or process reload lag.
- Titlebar More Options (···) Dropdown: a CyberFeeds-standard quick access dropdown replaces the static About button, with one-click access to Donate, Refresh, System Telemetry, Compact Mode, Wiki, FAQ, Changelog, Website, and Check for Updates, with left-click and right-click toggle support and native backdrop styling.
- Enriched Telemetry and Status Tooltips: detailed bilingual tooltips on the footer refresh timestamp display application groups, active process counts, and filtered search counts, over a streamlined status line showing the exact update time.
- Compact Monitor Pinning: a pinned status visual cue and toggle keeps the compact view monitor floating above other applications.
- Streamlined Tray Menu: removed the redundant "Always on Top" and "Group by Application" options from the notification tray context menu.
- Typography and Scale: elevated SettingsView native scale typography and removed the redundant table font size slider.
- Theme and Contrast Alignment: polished light theme RAM contrast and aligned the About dialog layout, icons, and official wiki and donation URLs with the CyberSnap suite standards.
- Refined Branding Copy: updated tagline copy and expanded live CPU and RAM telemetry badges in the titlebar.

### 🇪🇸 Español

- Barra de pestañas de navegación unificada: Procesos, Rendimiento y Ajustes se integran directamente en la ventana principal mediante una barra de pestañas central, eliminando múltiples ventanas flotantes y logrando un espacio unificado sin parpadeos de diseño ni recargas de procesos.
- Menú desplegable More Options (···) en la barra de título: un menú de acceso rápido al estilo CyberFeeds sustituye al botón fijo de Acerca de, con acceso de un clic a Donar, Actualizar, Telemetría del sistema, Modo Compacto, Wiki, FAQ, Changelog, Sitio web y Buscar actualizaciones, activable con clic izquierdo y derecho y con fondo nativo.
- Tooltips de telemetría y estado enriquecidos: tooltips bilingües detallados en la marca de tiempo de refresco del pie muestran grupos de aplicaciones, procesos activos y coincidencias de la búsqueda filtrada, sobre una línea de estado simplificada con la hora exacta de actualización.
- Fijado del monitor compacto: indicador visual de fijado e interruptor para mantener el monitor compacto flotando sobre otras aplicaciones.
- Menú de bandeja simplificado: eliminadas las opciones redundantes "Always on Top" y "Group by Application" del menú contextual de la bandeja de notificaciones.
- Tipografía y escala: tipografía a escala nativa mejorada en la vista de Ajustes y eliminado el deslizador redundante del tamaño de fuente de la tabla.
- Tema y contraste: contraste de RAM del tema claro pulido y diálogo Acerca de alineado en diseño, iconos y enlaces oficiales de wiki y donación con el estándar de la suite CyberSnap.
- Marca refinada: lema actualizado y badges de telemetría de CPU y RAM ampliados en la barra de título.

## [1.1.0] - 2026-09-11

### 🇺🇸 English

- Compact Process Monitor: a dense, live process monitor with CPU, RAM, PID, pinning, and full context actions.
- Async process collection: ProcessCollector.CollectAsync() runs process enumeration on thread pool threads, preventing UI blocking with thousands of processes.
- Search debounce: a 200ms debounce timer on the search input reduces GC pressure and improves responsiveness during fast typing.
- Theme toggle: cycle through the CyberManager (neon cyan), Dark (indigo), and Light (royal blue) themes.
- Process priority change: a "Set Priority" submenu in the context menu with Normal, Above Normal, High, and Real Time options, including an elevation check.
- Suspend/Resume confirmation: confirmation dialogs for Suspend and Resume operations prevent accidental system instability.
- Suspended process indicator: processes with "Suspended" status appear with reduced opacity in the grid.
- Settings throttle: settings are saved with a 2-second throttle to prevent excessive disk writes.
- CPU% formula corrected: removed the erroneous ProcessorCount multiplication that inflated CPU usage values on multi-core systems; CPU% now correctly reflects actual usage (0-100%).
- Memory leak in icon generation: fixed the Icon.FromHandle handle leak by properly destroying the original handle after cloning.
- Double-click kills process: removed the dangerous double-click-to-kill behavior.

### 🇪🇸 Español

- Monitor de procesos compacto: un monitor denso y en vivo con CPU, RAM, PID, fijado y todas las acciones contextuales.
- Recogida asíncrona de procesos: ProcessCollector.CollectAsync() ejecuta la enumeración de procesos en hilos del pool, evitando bloqueos de la interfaz con miles de procesos.
- Antirrebote de búsqueda: un temporizador de 200 ms en el campo de búsqueda reduce la presión del recolector de basura y mejora la respuesta al teclear rápido.
- Cambio de tema: alterna entre los temas CyberManager (cian neón), Oscuro (índigo) y Claro (azul real).
- Cambio de prioridad de procesos: submenú "Establecer prioridad" en el menú contextual con las opciones Normal, Por encima de lo normal, Alta y Tiempo real, con comprobación de elevación.
- Confirmación de Suspender/Reanudar: diálogos de confirmación para las operaciones de Suspender y Reanudar evitan inestabilidad accidental del sistema.
- Indicador de procesos suspendidos: los procesos con estado "Suspended" aparecen con opacidad reducida en la cuadrícula.
- Guardado de ajustes con retardo: los ajustes se guardan con un retardo de 2 segundos para evitar escrituras excesivas en disco.
- Fórmula de CPU% corregida: eliminada la multiplicación errónea por ProcessorCount que inflaba el uso de CPU en sistemas multinúcleo; el CPU% refleja ahora el uso real (0-100%).
- Fuga de memoria al generar iconos: corregida la fuga de handles de Icon.FromHandle destruyendo correctamente el handle original tras clonarlo.
- Doble clic terminaba procesos: eliminado el peligroso comportamiento de terminar procesos con doble clic.

## [1.0.0] - 2026-08-29

### 🇺🇸 English

- First release of CyberManager: an ultra-lightweight, virtualized, zero-lag task manager for 3000+ processes powered by a native Windows NT kernel engine, with instant search and a focused compact mode.
- Native NT kernel engine and zero-lag virtualization: high-performance process scanning with sub-millisecond collection overhead, instant process termination with 0 ms visual pruning, and high-precision CPU delta calculations across all physical and logical cores.
- High-fidelity shell icons and binary path resolution: native icon extraction through the Win32 Shell API, with full paths and original icon previews for elevated apps (CyberWall, PowerToys, Taskmgr, VeraCrypt).
- Enriched virtual kernel process descriptions: explanatory subtitles in the Path column for internal NT kernel components (Memory Compression, Registry, System, Secure System, Idle) with dedicated system badges.
- Adaptive CPU and RAM resource heatmap: smart thermal tinting highlights heavy resource consumers like Windows Task Manager, while normal processes stay clean and active applications glow with graduated amber badges.
- Keyboard-first navigation and the global Ctrl+Alt+M hotkey: bring CyberManager to the front and focus the search bar from anywhere (including full-screen games), type-to-search, arrow-key group navigation with Space to toggle tree nodes, and quick actions (Delete ends the task, Shift+Delete the tree, Ctrl+C copies the executable path, AppsKey or Shift+F10 opens the context menu).
- Modern Obsidian confirmation dialogs with vector icons and application icon previews replace all legacy Windows message boxes, plus an animated pulse and spinner loader during initial engine initialization.
- System tray integration with minimize to tray and a quick-access context menu, optional Windows autostart with a silent background update check, and a built-in auto-update system with in-app GitHub release checks, background notifications, and an in-app downloader with a live progress bar.
- Fully bilingual interface with native English and Spanish support.

### 🇪🇸 Español

- Primera versión de CyberManager: un administrador de tareas ultra ligero, virtualizado y sin retardos para más de 3000 procesos, impulsado por el motor nativo del kernel NT de Windows, con búsqueda instantánea y un modo compacto enfocado.
- Motor nativo del kernel NT y virtualización sin retardos: escaneo de procesos de alto rendimiento con una sobrecarga de recogida inferior al milisegundo, finalización instantánea de procesos con poda visual de 0 ms y cálculos de delta de CPU de alta precisión en todos los núcleos físicos y lógicos.
- Iconos de shell de alta fidelidad y resolución de rutas binarias: extracción nativa de iconos mediante la API Shell de Win32, con rutas completas y vistas previas del icono original para apps elevadas (CyberWall, PowerToys, Taskmgr, VeraCrypt).
- Descripciones enriquecidas de procesos virtuales del kernel: subtítulos explicativos en la columna Ruta para componentes internos del kernel NT (Memory Compression, Registry, System, Secure System, Idle) con badges dedicados del sistema.
- Mapa de calor adaptativo de recursos de CPU y RAM: un tinte térmico inteligente resalta a los grandes consumidores de recursos al estilo del Administrador de tareas de Windows, los procesos normales permanecen limpios y las apps activas brillan con badges ámbar graduales.
- Navegación por teclado y atajo global Ctrl+Alt+M: trae CyberManager al frente y enfoca la barra de búsqueda desde cualquier lugar (incluidos juegos a pantalla completa), escribir para buscar, navegación de grupos con las flechas y Space para alternar los nodos del árbol, y acciones rápidas (Delete termina la tarea, Shift+Delete el árbol, Ctrl+C copia la ruta del ejecutable y AppsKey o Shift+F10 abre el menú contextual).
- Diálogos de confirmación modernos en estilo Obsidian con iconos vectoriales y vista previa del icono de la app que sustituyen a todos los cuadros de mensaje clásicos de Windows, además de un cargador animado de pulso y spinner durante el arranque inicial del motor.
- Integración en la bandeja del sistema con minimizado a la bandeja y menú contextual de acceso rápido, autoarranque opcional con Windows con comprobación silenciosa de actualizaciones en segundo plano, y un sistema de actualización integrado con consulta de GitHub Releases desde la app, notificaciones en segundo plano y descargador integrado con barra de progreso en vivo.
- Interfaz completamente bilingüe con soporte nativo de inglés y español.
