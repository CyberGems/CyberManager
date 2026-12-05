# Pendientes

Problemas conocidos y mejoras acordadas que todavía no están implementados.

## Issues conocidos

Ninguno abierto en este momento.

## Mejoras pendientes

- **Pestaña Inicio, alcance restante:** las entradas de HKLM se habilitan y deshabilitan por usuario (escritura en `StartupApproved` de HKCU), igual que el Administrador de tareas. Eliminar una entrada del sistema para todos los usuarios, o borrar su clave `Run`, queda fuera de alcance a propósito.

- **Rendimiento de la ventana principal:** `AllowsTransparency="True"` en `MainWindow.xaml` obliga a componer toda la ventana por el camino de ventana por capas. Medido el 2026-12-05 con un banco WPF aparte, a 1100×700 y con la misma escena (34 filas desplazándose con refresco de valores y un gráfico de 120 puntos animado), tres repeticiones por caso: el primer pase en frío de alpha pierde ~15 fps (44,5 frente a 59,8), pero descartado el calentamiento ambos modos quedan en 59,4–59,8 fps y el p95 solo sube ~6 ms; el coste sigue en CPU (32,9 % frente a 21,5 %) y, sobre todo, maximizada (35,5 frente a 49,1 fps). Con el gráfico animado no hay diferencia medible (59,6–60,0 en ambos).

  Repetido dentro de la app el mismo día, con la lista real (125 procesos), ventana a 1100×700, build Release, detección pausada y paso fijo de 10 px por fotograma, midiendo fotogramas con `CompositionTarget.Rendering` y alternando dos corridas alpha y dos opacas: no se reproduce la ventaja de la ventana opaca. Al desplazarse, alpha queda en 36,9 fps de mediana (34,9–42,9) y la opaca en 25,2 (11,7–39,2); el gráfico animado, 48,1 (43,4–57,2) frente a 44,3 (43,0–45,5). Las corridas opacas sufrieron paradas de 650–800 ms (una dejó de entregar fotogramas durante 3 s) con la máquina cargada por otros procesos, así que la comparación solo alcanza a decir que alpha no es más lento; el trabajo de filas y el refresco de la app tapan cualquier diferencia de capa. La conclusión no cambia: a 1100×700 el coste de alpha se ve en CPU y en la ventana maximizada, no en esta escena; no migrar a `WindowChrome` todavía.

## Resuelto

- **Paleta duplicada:** `App.xaml` ya no declara ni un brush ni un color de la paleta. `ThemeManager` es la única fuente y `Apply()` siembra todos los recursos de la aplicación antes de que exista la primera ventana, incluidos los once brushes semánticos (`Success*`, `Warning*`, `Danger*`). Verificado el 2026-12-05 en la ventana real cambiando de tema en caliente: la píldora de estado resuelve `SuccessSoft`/`SuccessBorder`/`Success` (#1510B981/#3010B981/#10B981 en CyberManager y Gray, #15047555/#30047555/#047555 en Light), los gráficos conservan sus colores de serie (CPU #10B981 y RAM #24A6B5 en CyberManager; #10B981 y #00E5FF en Gray; #047555 y #0E7490 en Light) y las píldoras de aviso y peligro resuelven los brushes del tema. No había filas suspendidas ni terminadas para verlas en vivo, así que se comprobaron sus brushes resueltos, idénticos a los literales anteriores salvo el borde del chip terminado de la vista compacta (`#60EF4444` → `#50EF4444`, unificado con el resto).

- **Ventanas «siempre visible» que caen detrás:** `Services/TopmostGuard.cs` centraliza la vigilancia para el widget y la ventana principal. Sigue la propiedad `Topmost`, comprueba `WS_EX_TOPMOST` cada 10 s y solo reafirma la banda si se perdió, además de hacerlo al mostrarse y tras cambios de pantalla. Reportado para el widget el 2026-11-16, extendido a la ventana principal el mismo día; pendiente de validar en una sesión larga real.
- **Foco de teclado invisible:** anillo de foco compartido `SuiteFocusVisual` en las plantillas de botón y en las pestañas de navegación, que ahora son alcanzables con Tab.
- **Icono de pin de la vista compacta:** sustituido el emoji 📌 por un icono vectorial.
- **Menú contextual de campos de texto:** implementado y compartido (`TextFieldContextMenu`).
- **Pestaña Inicio, fase 2:** habilitar y deshabilitar con confirmación previa y copia del valor original en `%LOCALAPPDATA%\CyberManager\startup-approvals-backup.log`; si el respaldo falla, el cambio se aborta.
