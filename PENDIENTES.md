# Pendientes

Problemas conocidos y mejoras acordadas que todavía no están implementados.

## Issues conocidos

Ninguno abierto en este momento.

## Mejoras pendientes

- **Pestaña Inicio, alcance restante:** las entradas de HKLM se habilitan y deshabilitan por usuario (escritura en `StartupApproved` de HKCU), igual que el Administrador de tareas. Eliminar una entrada del sistema para todos los usuarios, o borrar su clave `Run`, queda fuera de alcance a propósito.

- **Rendimiento de la ventana principal:** `AllowsTransparency="True"` en `MainWindow.xaml` obliga a componer toda la ventana por el camino de ventana por capas. Medido el 2026-12-05 con un banco WPF aparte, a 1100×700 y con la misma escena (34 filas desplazándose con refresco de valores y un gráfico de 120 puntos animado), tres repeticiones por caso y un pase de calentamiento descartado: al desplazarse, alpha consume 35,0 % de núcleo frente a 21,4 % de una ventana opaca (+64 %), pierde 4,5 fps y empeora el p95 en 9 ms; con el gráfico animado no hay diferencia medible (9,4 % frente a 10,3 % de núcleo, ambos a 60 fps). Maximizada la brecha crece a 40,9 frente a 46,7 fps, pero ahí el banco ya está por debajo de 60 fps en los dos casos. Decisión: no migrar a `WindowChrome` todavía, la ganancia visible no paga rehacer la barra de título en los tres temas. Si aparece tirón con la ventana maximizada, repetir la medición dentro de la app antes de reconsiderarlo.

## Resuelto

- **Paleta duplicada:** `App.xaml` ya no declara ni un brush ni un color de la paleta. `ThemeManager` es la única fuente y `Apply()` siembra todos los recursos de la aplicación antes de que exista la primera ventana, incluidos los once brushes semánticos (`Success*`, `Warning*`, `Danger*`).

- **Ventanas «siempre visible» que caen detrás:** `Services/TopmostGuard.cs` centraliza la vigilancia para el widget y la ventana principal. Sigue la propiedad `Topmost`, comprueba `WS_EX_TOPMOST` cada 10 s y solo reafirma la banda si se perdió, además de hacerlo al mostrarse y tras cambios de pantalla. Reportado para el widget el 2026-11-16, extendido a la ventana principal el mismo día; pendiente de validar en una sesión larga real.
- **Foco de teclado invisible:** anillo de foco compartido `SuiteFocusVisual` en las plantillas de botón y en las pestañas de navegación, que ahora son alcanzables con Tab.
- **Icono de pin de la vista compacta:** sustituido el emoji 📌 por un icono vectorial.
- **Menú contextual de campos de texto:** implementado y compartido (`TextFieldContextMenu`).
- **Pestaña Inicio, fase 2:** habilitar y deshabilitar con confirmación previa y copia del valor original en `%LOCALAPPDATA%\CyberManager\startup-approvals-backup.log`; si el respaldo falla, el cambio se aborta.
