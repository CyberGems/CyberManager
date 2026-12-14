# Prototipo de composición de ventana

[English](window-composition-prototype.md)

La ventana principal dispone de un experimento opcional con HWND opaco. Conserva el contenido, los recursos del tema, la barra de título propia y `WindowChrome`. El inicio habitual no cambia. CyberManager sigue apareciendo en su propia lista de procesos.

## Activación

Cierra primero la instancia de CyberManager. Desde la raíz del repositorio en PowerShell:

```powershell
$env:CM_OPAQUE_MAIN_WINDOW = '1'
dotnet run --project src/CyberManager.UI/CyberManager.UI.csproj
```

Solo el valor exacto `1` activa el experimento, antes de crear el identificador de ventana nativo. La variable no es una preferencia guardada y no permite cambiar la composición con la ventana abierta. Para volver a la composición actual, cierra la app y vuelve a iniciarla sin la variable:

```powershell
Remove-Item Env:CM_OPAQUE_MAIN_WINDOW -ErrorAction SilentlyContinue
dotnet run --project src/CyberManager.UI/CyberManager.UI.csproj
```

El experimento afecta a la ventana principal tanto en modo completo como compacto. Los diálogos, menús y el widget independiente mantienen su composición. El redondeado nativo sigue a cargo del servicio compartido `WindowChrome`; el resultado en otra versión de Windows necesita su propia revisión visual.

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

## Decisión de integración

Es un prototipo de diagnóstico, no una migración del modo predeterminado. Adoptarlo requiere una mejora repetible y revisión visual y de interacción en las versiones de Windows compatibles, incluidos redimensionado, maximizar/restaurar, cambios de DPI y propiedad de los modales. Este interruptor interno no necesita textos nuevos en los seis idiomas de la interfaz.
