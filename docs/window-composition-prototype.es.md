# Composición de ventana y DPI

[English](window-composition-prototype.md)

La ventana principal usa composición HWND opaca por defecto. Conserva el contenido, los recursos del tema, la barra de título propia y `WindowChrome`. CyberManager sigue apareciendo en su propia lista de procesos. El manifiesto del ejecutable activa la conciencia DPI Per-Monitor V2 para la aplicación.

## Activación

El modo opaco predeterminado no necesita un interruptor. Desde la raíz del repositorio en PowerShell:

```powershell
dotnet run --project src/CyberManager.UI/CyberManager.UI.csproj
```

Para comparar o diagnosticar un problema, cierra la instancia en ejecución e inicia la composición anterior por capas con el valor exacto `0`:

```powershell
$env:CM_OPAQUE_MAIN_WINDOW = '0'
dotnet run --project src/CyberManager.UI/CyberManager.UI.csproj
```

Elimina la variable y reinicia para restaurar el modo predeterminado; `1` también selecciona la composición opaca. La variable no es una preferencia guardada y no permite cambiar la composición con la ventana abierta. Los modos completo y compacto usan el HWND principal. Los diálogos, menús y el widget independiente conservan su composición.

## Diferencias visuales

- El contenido, los temas, tintes de acento, escala de filas y barra de título propia conservan su diseño.
- Windows 10 mantiene la región de ventana redondeada. Sus dimensiones físicas y radio se actualizan al cambiar el DPI.
- Windows 11 usa la preferencia de esquinas del sistema, sin una región manual que bloquee el redondeado nativo. El suavizado de esquinas y la sombra exterior pueden diferir de Windows 10; DWM puede suprimir el redondeado por sus propias reglas, por ejemplo en sesiones remotas o virtuales.
- WPF vuelve a dibujar textos y controles con el DPI de cada monitor en lugar de depender del reescalado de una imagen con el DPI del sistema. Si la ventana supera el área útil de destino, se ajusta para quedar dentro.
- El desenfoque de About y las transparencias internas siguen disponibles. La composición HWND opaca no elimina los efectos de opacidad dentro del contenido WPF ni cambia la composición de los popups.

## Medición

Usa el mismo ejecutable Release para ambos casos. Compila una vez y abre una sola instancia cada vez, con la variable en `0` o `1`. No compares Debug con Release ni dejes abierta la instalada junto al prototipo.

1. Mantén idénticos el perfil habitual, intervalo de refresco, filtros, columnas visibles, estado del widget, tema, monitor, DPI y dimensiones de ventana.
2. Espera al menos 50 segundos para llenar el historial de 60 muestras con el intervalo predeterminado de 800 ms. Mantén activa la vista de procesos y la detección en marcha.
3. Activa la ventana, desconecta los inspectores y mide sin compilaciones, pruebas, capturas ni UI Automation simultáneas.
4. Ejecuta el comando siguiente desde otra sesión de PowerShell. Usa una etiqueta nueva en cada corrida y sustituye `{pid}` por el PID de la app principal.
5. Repite en orden A/B/B/A y después compara maximizada si ese uso resulta relevante. Trata el desplazamiento y el resumen de rendimiento como escenarios separados.

```powershell
./scripts/measure-window-composition.ps1 -TargetPid {pid} -Label layered-normal-a1 -Seconds 30
```

El script lee el tiempo de CPU del proceso y la memoria residente y privada cada segundo. La CPU se normaliza entre los procesadores lógicos. También registra la CPU del sistema, dimensiones nativas del área cliente, DPI y el indicador real `WS_EX_LAYERED`. Marca la muestra como no comparable si cambian el primer plano, la minimización o la geometría durante la medición.

Los resultados quedan en el directorio ignorado `tests/CyberManager.Tests/TestResults/window-composition/`. Compara la geometría y el indicador de composición entre corridas, además de los promedios. Mantener el primer plano y la geometría no elimina las variaciones de carga de fondo; informa con claridad cuando el resultado no sea concluyente. No publiques diagnósticos crudos del equipo sin permiso del mantenedor.

## Revisión de compatibilidad

Revisa tanto la región de Windows 10 como la ruta DWM nativa de Windows 11, incluidos redimensionado, maximizar/restaurar, cambios de DPI 125 %/150 % y propiedad de los modales. Las pruebas automatizadas de HWND cubren ambas composiciones y los tres temas; un servidor de CI no sustituye la revisión de esquinas y sombras nativas en un escritorio Windows 11. La alternativa de diagnóstico no necesita textos nuevos en los seis idiomas de la interfaz.

Referencias: [guía de esquinas nativas de Microsoft](https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/ui/apply-rounded-corners), [DPI por monitor](https://learn.microsoft.com/en-us/windows/win32/hidpi/high-dpi-desktop-application-development-on-windows).
