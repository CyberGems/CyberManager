# Pendientes

Problemas conocidos y mejoras acordadas que todavía no están implementados.

## Issues conocidos

- **El widget pierde el top-most con el pin activado:** el pin queda encendido, pero el widget sigue cayendo detrás de otras ventanas en sesiones largas. Reportado el 2026-12-05. `Services/TopmostGuard.cs` reafirma al mostrarse, al desbloquear la sesión y al cambiar de pantalla, con watchdog de 2 s.

  El 2026-12-05 se descartó que las coberturas transitorias sean el fallo. La traza registró cinco episodios de Sleekshot (0.9.1, WinUI 3, Microsoft Store): es la app de captura que atenúa la pantalla al pulsar `PrtSc` y anota sobre la selección, así que su superposición a pantalla completa cubriendo el widget es esperada. Los cinco quedaron como `behind-topmost` con `reasserted=false` y volvieron a `top` al cerrarse la captura, siempre seguidos de un PNG abierto en CyberViewer. Cubrir el widget durante una captura, una notificación o un popup de otra app de la suite es esperado.

  El 2026-12-07 se reprodujo el fallo real con una ventana topmost ajena creada después del widget: queda encima, el widget conserva `WS_EX_TOPMOST` (`state=behind-topmost`, `reasserted=false`) y solo recupera la cabeza de la banda al ocultarlo y mostrarlo. Ese es el caso que se lee como "perdió el top-most horas después". La traza de 155 eventos no registró ni un `behind-normal`: nunca se perdió el estilo.

  Política actual: el guard reafirma la cabeza de la banda en dos casos, (1) falta `WS_EX_TOPMOST`, y (2) una topmost **de otro proceso** lleva más de 10 s cubriendo al widget (`ForeignCoverPolicy`, con ventana de gracia para no reaccionar a overlays transitorios, que se van antes). Las ventanas propias (diálogos, aviso de bandeja, ventana principal) se excluyen y nunca se escalan. Un cover que persiste no provoca un `SetWindowPos` en cada tick: tras reafirmar, el contador se reinicia.

  Queda pendiente validarlo en una sesión larga real con `CM_TOPMOST_TRACE=1`; el caso que aún no se ha reproducido es `behind-normal` (pérdida real de `WS_EX_TOPMOST` más allá del watchdog de 2 s).


## Mejoras pendientes

- **Servicios, alcance posterior:** evaluar cambios del tipo de inicio, equipos remotos y acciones masivas por separado. La primera versión cubre consulta, vínculos con procesos e iniciar/detener/reiniciar con confirmación; no detiene dependencias automáticamente.

- **Pestaña Inicio, alcance restante:** las entradas de HKLM se habilitan y deshabilitan por usuario (escritura en `StartupApproved` de HKCU), igual que el Administrador de tareas. Eliminar una entrada del sistema para todos los usuarios, o borrar su clave `Run`, queda fuera de alcance a propósito.

- **Rendimiento de la ventana principal:** `AllowsTransparency="True"` en `MainWindow.xaml` obliga a componer toda la ventana por el camino de ventana por capas. Medido el 2026-12-05 con un banco WPF aparte, a 1100×700 y con la misma escena (34 filas desplazándose con refresco de valores y un gráfico de 120 puntos animado), tres repeticiones por caso: el primer pase en frío de alpha pierde ~15 fps (44,5 frente a 59,8), pero descartado el calentamiento ambos modos quedan en 59,4–59,8 fps y el p95 solo sube ~6 ms; el coste sigue en CPU (32,9 % frente a 21,5 %) y, sobre todo, maximizada (35,5 frente a 49,1 fps). Con el gráfico animado no hay diferencia medible (59,6–60,0 en ambos).

  La repetición dentro de la app a 1100×700 (125 procesos, build Release, detección pausada, paso fijo de 10 px por fotograma, dos corridas por modo) **salió ruidosa y no es concluyente**: alpha 36,9 fps de mediana frente a 25,2 de la opaca, con paradas de 650–800 ms en corridas opacas y carga de fondo variable. Solo permite decir que alpha no fue más lento; el trabajo de filas y el refresco de la app tapan cualquier diferencia de capa.

  Repetida maximizada el mismo día, en el área de trabajo del monitor principal (1536×834), con la lista real (123 procesos), una corrida por modo, cuatro repeticiones de desplazamiento y tres de gráfico, y ~12 % de CPU total de fondo (≈1 núcleo de 8), la brecha sí es estable y consistente: al desplazarse, alpha 33,3 fps de mediana (30,4–36,3, p95 50 ms) frente a 44,7 de la opaca (43,1–47,4, p95 33 ms); con el gráfico animado, 26,8 fps (26,6–27,2, p95 66,7 ms) frente a 47,4 (44,7–47,6, p95 33,4 ms). Ahí el coste de la capa aparece y coincide con el banco (35,5 frente a 49,1 fps). Decisión: no migrar todavía, pero si el uso maximizado es habitual, la migración a `WindowChrome` ya tiene una ganancia medida que justifica planear la barra de título en los tres temas.

  El 2026-12-14 se midió el modo opaco y se preparó como predeterminado en el HWND principal, tanto en modo completo como compacto. Reutiliza el contenido, los temas y `WindowChrome`, sin cambiar la composición de diálogos, menús o widget. `CM_OPAQUE_MAIN_WINDOW=0` conserva la ruta anterior por capas para diagnóstico. Instrucciones y método de comparación en [el documento de composición y DPI](docs/window-composition-prototype.es.md).

  Las muestras válidas de la comparación muestran una mejora de CPU en tamaño normal, con una reducción pequeña de memoria residente. El caso maximizado no permite afirmar una mejora clara. Se corrigió el manifiesto efectivo PerMonitorV2 y se verificaron transiciones reales entre 125 % y 150 %, recorte, ajuste al área útil y los tres temas en Windows 10.

  Carlos verificó el modo opaco en Windows 11. El marco extra y las esquinas del onboarding se corrigieron usando una sola superficie como About. También se añadió navegación por accesibilidad a la sección de iconos de bandeja de Windows 11, sin modificar los interruptores; si la versión de Configuración no expone controles compatibles, queda abierta la página general. La segunda revisión de ambas correcciones pasó en Windows 11. Los datos crudos permanecen en local.

## Resuelto

- **Icono de la cuenta SYSTEM:** escudo con una silueta de cuenta en su interior y el color neutro del tema, distinto del escudo simple de Ruta. Reconoce el nombre localizado de la cuenta de Windows; una cuenta normal de dominio llamada SYSTEM conserva el icono de usuario.

- **Pestaña Servicios:** primera versión con búsqueda, filtros, detalles y acciones confirmadas. Muestrea cada dos segundos solo mientras está visible; conserva las filas y actualiza únicamente las celdas cambiadas. La medición controlada de la tabla congelada frente a activa dio +0,15 puntos de CPU y +1,80 MiB residentes. Método y límites en [la documentación](docs/services.es.md).

- **Estado del pin:** el pin del widget pinta placa `AccentGlow` y cabeza rellena cuando está activo (antes solo cambiaba el color del trazo); el de la vista compacta usa la placa `Active` del estilo compartido. El tooltip del widget añade el estado (`WidgetPinned`/`WidgetUnpinned`).

- **Paleta duplicada:** `App.xaml` ya no declara ni un brush ni un color de la paleta. `ThemeManager` es la única fuente y `Apply()` siembra todos los recursos de la aplicación antes de que exista la primera ventana, incluidos los once brushes semánticos (`Success*`, `Warning*`, `Danger*`). Verificado el 2026-12-05 en la ventana real cambiando de tema en caliente: la píldora de estado resuelve `SuccessSoft`/`SuccessBorder`/`Success` (#1510B981/#3010B981/#10B981 en CyberManager y Gray, #15047555/#30047555/#047555 en Light), los gráficos conservan sus colores de serie (CPU #10B981 y RAM #24A6B5 en CyberManager; #10B981 y #00E5FF en Gray; #047555 y #0E7490 en Light) y las píldoras de aviso y peligro resuelven los brushes del tema. No había filas suspendidas ni terminadas para verlas en vivo, así que se comprobaron sus brushes resueltos, idénticos a los literales anteriores salvo el borde del chip terminado de la vista compacta (`#60EF4444` → `#50EF4444`, unificado con el resto).

- **Ventanas «siempre visible» que caen detrás:** `Services/TopmostGuard.cs` centraliza la vigilancia para el widget y la ventana principal. Sigue la propiedad `Topmost`, comprueba `WS_EX_TOPMOST` cada 2 s y solo reafirma la banda si se perdió, además de hacerlo al mostrarse, al desbloquear la sesión y tras cambios de pantalla. Reportado para el widget el 2026-11-16, extendido a la ventana principal el mismo día; pendiente de validar en una sesión larga real.
- **Foco de teclado invisible:** anillo de foco compartido `SuiteFocusVisual` en las plantillas de botón y en las pestañas de navegación, que ahora son alcanzables con Tab.
- **Icono de pin de la vista compacta:** sustituido el emoji 📌 por un icono vectorial.
- **Menú contextual de campos de texto:** implementado y compartido (`TextFieldContextMenu`).
- **Pestaña Inicio, fase 2:** habilitar y deshabilitar con confirmación previa y copia del valor original en `%LOCALAPPDATA%\CyberManager\startup-approvals-backup.log`; si el respaldo falla, el cambio se aborta.
