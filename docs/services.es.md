# Servicios de Windows

## Alcance

Servicios muestra los servicios locales de Windows en modo usuario consultables por la cuenta actual, con su nombre visible, nombre interno, estado, PID y tipo de inicio. Al seleccionar una fila se consultan el ejecutable, la cuenta y las dependencias. Windows proporciona los nombres y las descripciones de los servicios en el idioma instalado.

- Busca nombres visibles, nombres internos y descripciones, o introduce un PID exacto. Ctrl+F o Ctrl+E enfoca la búsqueda; F5 consulta inmediatamente los estados actuales.
- Filtra los servicios en ejecución, detenidos, pausados o en transición.
- Usa **Ir al proceso** para localizar el proceso anfitrión. El menú contextual de un solo proceso abre Servicios filtrado por ese PID; **Mostrar todos** elimina ese filtro.
- **Más opciones** contiene **Ir al proceso**, **Abrir Servicios de Windows** y **Buscar en línea**. Abrir Servicios inicia la consola local de Windows; buscar envía los nombres interno y visible del servicio seleccionado a Google en tu navegador predeterminado. La búsqueda sigue disponible para servicios detenidos.
- Haz clic derecho en un servicio para acceder a esos comandos y a **Iniciar**, **Detener** y **Reiniciar**. El menú actúa sobre la fila pulsada y habilita las acciones según su estado actual; al abrirlo con el teclado usa el servicio seleccionado. Las acciones de control mantienen las mismas confirmaciones que la barra superior.
- Los controladores, equipos remotos, cambios del tipo de inicio y acciones masivas quedan fuera de esta primera versión.

Un proceso puede alojar varios servicios. CyberManager enlaza con ese proceso en lugar de atribuir todo su consumo de CPU o memoria a cada servicio.

## Acciones de control

Iniciar, detener y reiniciar siempre requieren confirmación y muestran Cancelar. Windows confirma la finalización; los estados pendientes y los errores no se presentan como éxito.

Si Windows deniega el permiso, CyberManager ofrece solicitar permiso de administrador para esa acción mediante un único aviso UAC. La aplicación principal conserva su nivel de privilegios.

- Cada acción solo se habilita en los estados correspondientes. Aquí no se pueden iniciar servicios deshabilitados ni detener o reiniciar servicios que no acepten la detención.
- Los servicios dependientes activos bloquean detener y reiniciar. Se muestran sus nombres; CyberManager no los detiene automáticamente. Windows vuelve a exigir esta condición al aceptar la solicitud.
- La espera de estado dura hasta 30 segundos. Si se agota, la solicitud podría seguir en curso; revisa el estado real antes de reintentar.
- Las solicitudes ya aceptadas por Windows pueden continuar después de ocultar la pestaña. Ocultarla suspende el seguimiento periódico, no una operación ya enviada a Windows.

## Actualización y coste

La pestaña enumera los estados en segundo plano cada dos segundos mientras está visible. Cambiar de pestaña, entrar en modo compacto, minimizar, ocultar o cerrar la ventana detiene el muestreo periódico. Se conservan las filas existentes y los valores sin cambios; la vista predeterminada no se reconstruye solo porque cambió un estado.

La configuración y las descripciones se conservan en caché hasta un minuto. Los servicios nuevos se consultan inmediatamente, los eliminados salen de la caché y seleccionar una fila vuelve a consultar su ejecutable, cuenta y dependencias actuales.

## Mediciones

El 2026-12-15, la comparación controlada en Release sobre Windows 10 utilizó 311 servicios, ocho procesadores lógicos, el tema Claro y una ventana de 1084 × 700 DIP con escala del 150 %. Ambas ejecuciones nuevas abrieron directamente Servicios con el perfil habitual.

Tras 30 segundos de estabilización, los contadores nativos registraron CPU y memoria durante 30 segundos. El inspector de interfaz estuvo desconectado en ambos casos.

| Misma tabla de servicios | CPU del equipo completo | Memoria residente | Memoria privada comprometida |
|---|---:|---:|---:|
| Congelada tras la lectura inicial | 0,48 % | 198,63 MiB | 142,11 MiB |
| Muestreo cada dos segundos | 0,63 % | 200,44 MiB | 144,37 MiB |
| Diferencia observada | +0,15 puntos porcentuales | +1,80 MiB | +2,26 MiB |

Estas mediciones de la vista en reposo respaldan activar el seguimiento solo mientras está visible. Describen el incremento del muestreo sobre una tabla ya cargada; otras vistas visitadas pueden conservar sus propios datos e iconos. No incluyen operaciones de control ni el helper temporal de elevación.

Un banco aislado hizo 300 lecturas con caché: 1,51 ms de tiempo medio, 0,99 ms de CPU del proceso y unos 108 KiB de asignaciones administradas por lectura.

Una lectura cada dos segundos en ocho procesadores lógicos equivale a aproximadamente el 0,006 % de CPU del equipo. La primera lectura sin caché tardó 308 ms en ese banco, incluida la preparación inicial; en la aplicación se ejecuta fuera del hilo de interfaz.

Las primeras pruebas con navegación e inspección tuvieron picos transitorios de CPU. Sus promedios no aislaban el incremento del muestreo y se conservan localmente como diagnóstico, sin usarlos para la decisión anterior. La primera pareja de arranque directo con inspección previa promedió 4,18 % congelada y 4,26 % activa; una muestra activa posterior bajó al 0,63 %.

Para reproducir la comparación de la misma tabla, compila Release y abre una sola instancia con `CYBERMANAGER_SERVICES_MEASURE=frozen` o `CYBERMANAGER_SERVICES_MEASURE=active`.

Esta opción explícita de diagnóstico requiere completar la bienvenida y usar el modo completo. Omite la vista inicial de procesos y la preferencia de inicio minimizado durante esa ejecución. Elimina después la variable; no crea una opción guardada.

Los contadores originales, el banco aislado y los detalles específicos del equipo permanecen en las carpetas locales de resultados de pruebas. La interfaz habitual siempre muestrea cada dos segundos mientras está visible.
