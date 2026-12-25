# Auditoría del centro de operaciones

Fecha: 2026-12-25. Rama base: `main`.

No existe un módulo literal llamado «centro de operaciones» en el código. Este
reporte audita lo que cumple ese papel: la ventana principal y sus pestañas
(Procesos, Rendimiento, Inicio, Servicios, Ajustes), el widget de métricas y
la bandeja del sistema.

Método: cuatro auditorías en paralelo (shell de la ventana principal,
pestañas, ruta de datos de procesos y calidad transversal de i18n, pruebas y
CI), seguidas de verificación manual de los hallazgos clave. Los hallazgos
marcados como confirmados se comprobaron leyendo el código citado. Los
sospechosos no se reprodujeron en vivo.

Alcance excluido: los problemas ya documentados en `PENDIENTES.md` (pin del
widget, modo opaco, alcance de Servicios e Inicio con HKLM).

## Confirmados

| Severidad | Issue | Evidencia |
|---|---|---|
| Alta | «Kill tree» sobre un grupo marca como terminados procesos hermanos que nunca se mataron. | `src/CyberManager.UI/MainWindow.ProcessCommands.cs:178-192` construye `pidsToKill` con todos los `Children` y llama una sola vez a `TryKillTree(rootPid)`. `src/CyberManager.Core/Engine/ProcessActions.cs:75-83` solo mata descendientes del root. `ApplyActionResults` (`MainWindow.ProcessCommands.cs:497-537`) marca todos los pids como terminados, así que los hermanos supervivientes desaparecen de la lista hasta que cambia su PID o hora de inicio. |
| Alta | El registrador de hotkeys en Ajustes pierde casi todos los atajos. | `src/CyberManager.UI/MainWindow.KeyboardShortcuts.cs:69-103`: `Window_PreviewKeyDown` (tunneling) consume `Ctrl+N`, `Alt+M`, `Ctrl+1…5`, `F5`, `F1`, entre otros, antes de que llegue a `HotkeyBox_PreviewKeyDown` en `Views/SettingsView.xaml.cs:388`. Solo `Ctrl+F/E` y `Ctrl+/` tienen guarda `IsCapturingHotkey`. |
| Media | El estado «Suspended» se pierde al siguiente refresco. | `src/CyberManager.Core/Engine/ProcessCollector.cs:164` siempre emite `Status = "Running"`. El UI solo cambia el estado en memoria (`MainWindow.ProcessCommands.cs:227,270`), así que el menú vuelve a ofrecer Suspender en vez de Reanudar y la fila deja de atenuarse. |
| Media | El modo compacto no oculta ni desactiva la pestaña Inicio. | `src/CyberManager.UI/MainWindow.xaml.cs:625-633` colapsa Procesos, Rendimiento, Servicios y Ajustes, pero no `StartupTabContent` (`MainWindow.xaml:1850`). Queda visible en el árbol y `PerformanceView` sigue activa; solo lo tapa `CompactViewHost` con `ZIndex 10`. |
| Media | Doble clic en la bandeja es un no-op neto. | `src/CyberManager.UI/Services/TrayIconService.cs:833-837`: `WM_LBUTTONUP` y `WM_LBUTTONDBLCLK` invocan ambos `_onToggleShow`. Windows envía `DBLCLK` en lugar del segundo `LBUTTONUP`, así que se alterna dos veces. |
| Media | Restablecer ajustes de fábrica no pide confirmación. | `src/CyberManager.UI/Views/SettingsView.xaml.cs:300-333`: `ResetBtn_Click` aplica valores por defecto, cambia el tema y llama a `SetAutoStart` ignorando su retorno, sin `ConfirmDialog`, a diferencia de las demás acciones destructivas. |
| Media | GPU: la lista de adaptadores se reconstruye en cada tick. | `src/CyberManager.UI/Views/GpuSummaryView.xaml.cs:22-28`: `RefreshLocalization()` reasigna `ItemsSource` sin detección de cambios y se llama desde `PerformanceView.xaml.cs:130-133` en el temporizador de métricas. Pérdida de scroll y hover, y churn de memoria. |
| Baja-media | Sin guarda de procesos protegidos en matar, suspender y cambiar prioridad. | Solo se protege el propio proceso (`ProcessCommandPolicy.cs:8-11`, `ProcessActions.cs:51…`). El PID 4, `csrss`, `lsass`, `smss`, `wininit` y `services` aparecen como filas normales. La clave `ProtectedSystemProcess` existe en los seis idiomas pero solo se usa como descripción. |
| Baja | Títulos de ventana sin localizar y fuera del guard de i18n. | `CloseWindowDialog.xaml:4` («Close window»), `OnboardingWindow.xaml:6` («Welcome to CyberManager») y `SystemInfoWindow.xaml:5` («CyberManager · System Information»). `scripts/check-i18n.ps1:594` no escanea `Title=`. Lo mismo ocurre con `Title="CPU/RAM/CPU %"` en `PerformanceView.xaml:167,186,267,318`, que nunca se re-localiza. |
| Baja | `TreatWarningsAsErrors` no está en `Directory.Build.props`. | Solo se pasa por línea de comandos en `release.yml:61,134`; `installer-check.yml`, `shots-dims.yml` y `tray-tooltip-check.yml` publican o compilan sin él. |
| Baja | `ShowToast` crea un `DispatcherTimer` por llamada sin guardar referencia. | `src/CyberManager.UI/Views/SettingsView.xaml.cs:347-375`. Saves rápidos apilan timers sobre el mismo `ToastText`. |

## Sospechosos o menores

Sin reproducir en vivo, por confirmar:

- `ProcessListViewModel.cs:460-471`: `IsHelperOf` compara directorios con
  `StartsWith` sin separador, así `C:\Apps\MyApp2` se considera hijo de
  `C:\Apps\MyApp`.
- Agrupación de procesos solo por nombre (`ProcessListViewModel.cs:105`): dos
  raíces independientes con el mismo binario se fusionan en un padre
  sintético.
- `ServicesView.xaml.cs:82-125`: si una muestra llega tras cambiar de
  pestaña, el retorno temprano deja `_loadFailed` sin limpiar.
- `PerformanceView` re-renderiza gráficos de sub-pestañas ocultas en cada
  tick, y `DiskPerformanceView` reconstruye el selector ante cambios de
  nombre de volumen.
- `App.OnExit` dereferencia `Settings` cuando una segunda instancia se
  autocierra antes de cargarlos (`App.xaml.cs:47-56`); `SingleInstance.Dispose()`
  nunca se llama; `Unregister` de hotkeys puede filtrar un registro nativo.
- `SetPriority` no tiene guarda de auto-proceso ni confirmación; `Ctrl+6` no
  existe para Servicios aunque `Ctrl+1…5` cubren el resto.
- El footer de Ajustes es un `Border` con `MouseLeftButtonUp`, sin foco de
  teclado (`SettingsView.xaml:740-795`).

## Revisado y correcto

- Muestreo solo mientras está visible en Servicios, Rendimiento, Discos y
  GPU, con desactivación al salir de la pestaña.
- Confirmaciones de Servicios e Inicio, con respaldo y abortar si la copia
  falla.
- Auto-protección de acciones sobre el propio proceso.
- Caché de iconos acotada (512 entradas, LRU, TTL) y reconciliación de filas
  con identidad mínima de movimientos.
- Matemáticas de CPU con guardas de primera muestra, delta negativo y reuso
  de PID.
- Estados vacío, carga y error en las cinco pestañas.
- Menús contextuales de campos de texto centralizados en
  `TextFieldContextMenu`.

## Propuestas

1. **Corrección de los seis confirmados de Procesos y shell** (kill-tree por
   hijo o marcar solo la raíz, guarda de protegidos, estado suspendido
   persistido, guarda global del registrador, doble clic de bandeja y
   compacto oculta Inicio). Es el lote de mayor impacto y se puede verificar
   con los tests existentes de `ProcessActions` y `ProcessListViewModel`.
2. **Corrección rápida de Ajustes e i18n** (confirmación en restablecer,
   `Title=` en el guard y en las tres ventanas, `TreatWarningsAsErrors` en
   `Directory.Build.props`, caché de `ItemsSource` en GPU). Bajo riesgo e
   independiente del punto anterior.
