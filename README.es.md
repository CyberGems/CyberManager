<p align="center">
  <a href="./README.md">English</a> · Español
</p>

<p align="center">
  <a href="https://cybergems.org/es/apps/cybermanager/">
    <img src="https://cybergems.org/banners/es/cybermanager.png" alt="Cada proceso de Windows, bajo control" />
  </a>
</p>

<p align="center">
  <a href="https://github.com/CyberGems/CyberManager/releases/latest"><img src="https://img.shields.io/badge/dynamic/xml?url=https%3A%2F%2Fraw.githubusercontent.com%2FCyberGems%2FCyberManager%2Fmain%2FDirectory.Build.props&query=%2FProject%2FPropertyGroup%2FVersion&prefix=%20Descargar%20v&suffix=%20&style=for-the-badge&label=&labelColor=0891B2&color=0891B2" alt="Descargar la última versión" /><img src="https://img.shields.io/badge/Windows_10%2F11_(64--bit)-2563EB?style=for-the-badge" alt="Windows 10/11 (64 bits)" /></a>
  &nbsp;<a href="https://github.com/CyberGems/CyberManager/releases"><img src="https://img.shields.io/badge/Todas_las_versiones-30363D?style=for-the-badge&logo=github&logoColor=white" alt="Todas las versiones" /></a>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Licencia-GPL--3.0-1F2428.svg?style=flat-square&color=334155" alt="Licencia" />&nbsp;
  <img src="https://img.shields.io/badge/Plataforma-Windows_10%2F11-1F2428.svg?style=flat-square&color=334155" alt="Plataforma" />&nbsp;
  <img src="https://img.shields.io/badge/.NET-10.0-1F2428.svg?style=flat-square&logo=dotnet&logoColor=white&color=334155" alt=".NET" />&nbsp;
  <a href="https://github.com/CyberGems/CyberManager/wiki/Home-es"><img src="https://img.shields.io/badge/Wiki-Documentaci%C3%B3n-1F2428?style=flat-square&logo=gitbook&logoColor=white&color=334155" alt="Wiki" /></a>&nbsp;
  <a href="https://github.com/CyberGems/CyberManager/blob/main/CHANGELOG.md"><img src="https://img.shields.io/badge/Notas_de_la_versi%C3%B3n-475569?style=flat-square" alt="Notas de la versión" /></a>
</p>

---

<div align="center">

### Descubre qué ralentiza tu PC y actúa sin perder tu lugar.

</div>

<p align="center">
  <a href="https://cybergems.org/es/apps/cybermanager/">
    <img src="https://cybergems.org/featured/cybermanager-es.webp" alt="Vista destacada de CyberManager en escritorio" width="840" />
  </a>
</p>

---

## 📑 Índice

- [👋 Introducción](#-introducción)
- [🖼️ Capturas](#️-capturas)
- [🎯 ¿Por qué CyberManager?](#-por-qué-cybermanager)
- [✨ Funciones principales](#-funciones-principales)
- [⬇️ Instalación](#️-instalación)
- [🧭 Cómo usar la app](#-cómo-usar-la-app)
- [🛠️ Stack tecnológico y arquitectura](#️-stack-tecnológico-y-arquitectura)
- [⌨️ Atajos de teclado](#️-atajos-de-teclado)
- [⭐ Dale una estrella a CyberManager](#-dale-una-estrella-a-cybermanager)
- [❤️ Donar](#️-donar)
- [📄 Licencia](#-licencia)
- [❓ Preguntas frecuentes](#-preguntas-frecuentes)
- [🔗 Ver también](#-ver-también)

<details>
<summary><strong>🔗 Enlaces relacionados (fuera de este README)</strong></summary>

- 🌐 [CyberManager en la web](https://cybergems.org/es/apps/cybermanager/) — resumen, descarga y guía de SmartScreen
- 📚 [Documentación y FAQ — Wiki](https://github.com/CyberGems/CyberManager/wiki/Home-es) — solución de problemas y guías detalladas
- 💾 [Releases](https://github.com/CyberGems/CyberManager/releases) — instaladores, versiones portátiles y changelog
- 🟣 [Suite CyberGems](https://github.com/CyberGems) — todas las apps de código abierto

</details>

---

## 👋 Introducción

Cuando el PC va lento, el Administrador de tareas es lo primero que abres, y muchas veces lo primero que se congela, ordena con lentitud u oculta el proceso que buscabas. CyberManager lee la lista de procesos directamente de la API NT en lugar de WMI, con instantáneas diferenciales, una rejilla virtualizada y carga de iconos en segundo plano, así que la búsqueda, el orden y el desplazamiento siguen siendo instantáneos con miles de procesos. Termina un proceso o todo su árbol, reinicia, suspende, reanuda o cambia la prioridad de uno o de una selección múltiple; observa CPU, RAM y disco en historiales animados y una vista de Rendimiento; y mantén en pantalla un widget flotante de CPU/RAM con LED de actividad de disco mientras el resto de la app espera tras un atajo global. Construido con **.NET 10** y **WPF**.

*Gratuito y de código abierto (GPL-3.0-only): sin anuncios, sin rastreo, sin telemetría y sin SDK de analítica. Solo disfrútalo.*

- **Privacidad:** consulta [PRIVACY.es.md](PRIVACY.es.md). CyberManager no envía tus datos por su cuenta. Las únicas conexiones automáticas están listadas ahí y ninguna contiene datos personales.

> 🌐 La interfaz admite varios idiomas. Consulta [Idiomas y localización](https://github.com/CyberGems/CyberManager/wiki/Languages-and-Localization-es) para ver la lista actual y cómo cambiar de idioma.

---

## 🖼️ Capturas

<p align="center">
  <img src="./docs/screenshots/main-es.png" alt="Ventana principal de CyberManager con gráficos de CPU y RAM en tiempo real, tabla de procesos, filtros por categoría y tema oscuro" />
</p>
<p align="center"><em>Tabla de procesos con gráficos en vivo de CPU y RAM, filtros por categoría, inspección de prioridad y ruta, y barra de estado con tema adaptable.</em></p>

<p align="center">
  <img src="./docs/screenshots/compact-es.png" alt="Modo Compacto de CyberManager con los totales del sistema de CPU, RAM y disco en las cabeceras de columna, filas con mapa de calor, la columna Disco por proceso y el LED de actividad de disco junto al texto Disco" width="520" />
</p>
<p align="center"><em>Modo Compacto siempre visible: procesos, búsqueda, totales de CPU/RAM/disco del sistema en las cabeceras de columna, uso de disco por proceso y el LED de disco junto al texto Disco.</em></p>

<p align="center">
  <img src="./docs/screenshots/services-es.png" alt="Pestaña Servicios de CyberManager con servicios de Windows, filtros de estado y acciones confirmadas" />
</p>
<p align="center"><em>Pestaña Servicios con búsqueda, filtros de estado, vínculos a procesos y acciones confirmadas de iniciar, detener y reiniciar.</em></p>

<p align="center">
  <img src="./docs/screenshots/gpu-es.png" alt="Vista Rendimiento de CyberManager con modelos GPU, VRAM dedicada y barras de uso en Resumen" />
</p>
<p align="center"><em>Modelo GPU y VRAM dedicada en el Resumen de Rendimiento, muestreados solo mientras la vista está visible.</em></p>

<p align="center">
  <img src="./docs/screenshots/settings-es.png" alt="Vista de Configuración de CyberManager con idioma, tarjetas de tema, muestras de acento, el deslizador de Intensidad de acento y preferencias generales" />
</p>
<p align="center"><em>Configuración con el selector de idioma, las tres vistas previas de tema, diez muestras de acento con check centrado, el deslizador de Intensidad de acento, el pie de marca y la configuración rápida.</em></p>

<p align="center">
  <img src="./docs/screenshots/tray-es.png" alt="Menú del área de notificación de CyberManager con versión, acciones rápidas e interruptor del widget" />
</p>
<p align="center"><em>Menú del área de notificación con la versión instalada, acciones rápidas, el interruptor del widget y el submenú Ayuda.</em></p>

Consulta la galería completa de capturas en [cybergems.org](https://cybergems.org/es/apps/cybermanager#capturas).

---

## 🎯 ¿Por qué CyberManager?

Muchos gestores de tareas se congelan bajo carga intensiva o esconden funciones básicas detrás de interfaces complejas. CyberManager te ofrece **control instantáneo de procesos, telemetría en tiempo real y un análisis profundo del sistema**, todo en una interfaz sin marco y con estilo neón que se mantiene receptiva sin importar cuántos procesos ejecutes.

| Necesidad | Solución |
|---|---|
| Gestiona listas grandes de procesos | Filas virtualizadas, iconos en segundo plano y flechas de desplazamiento suaves |
| Refresco instantáneo de procesos | Motor nativo NT: llamadas directas a la API, cero sobrecarga de WMI |
| Identifica procesos consumidores | Mapa térmico adaptativo de CPU/RAM y filtro de los 10 procesos más pesados |
| Monitoriza la salud del sistema | Historiales animados, widget flotante de CPU/RAM con LED de discos y vista Rendimiento con 5 pestañas |
| Controla los procesos | Finalizar, finalizar árbol, reiniciar, suspender, reanudar, establecer prioridad |
| Consulta los servicios de Windows | [Búsqueda, detalles, vínculos a procesos y acciones de iniciar/detener/reiniciar con confirmación](docs/services.es.md) |
| Actúa sobre varios a la vez | Multi-selección con Ctrl/Shift+clic y "Finalizar selección" de un solo toque |
| Entiende los procesos | Nombres amigables, metadatos y un detallado diálogo de Propiedades |
| Lee la lista a tu manera | Menú de visibilidad de columnas, orden recordado, ocultar procesos del sistema |
| Mantente fuera del camino | Bandeja del sistema + atajo global (`Alt+Shift+M`) + inicio automático |
| Hazlo tuyo | 3 temas, 10 tintes de acento, seis idiomas, siempre visible |

---

## ✨ Funciones principales

### 🖥️ Gestión de procesos
- **Cuadrícula virtualizada**: renderiza las filas visibles y carga los iconos en segundo plano sin actualizar toda la lista
- **Desplazamiento suave**: el movimiento animado de las flechas de la barra reduce el parpadeo entre filas en los modos Completo y Compacto
- **Motor nativo NT**: llamadas directas a `NtQuerySystemInformation` + instantáneas diferenciales
- **CPU % en tiempo real**: cálculo por proceso basado en delta, preciso y ligero
- **Búsqueda y filtro instantáneos**: por nombre, PID o ruta sin bloqueos (debounce de 150 ms)
- **Historial de búsqueda**: consultas recientes persistentes disponibles en ambas barras de búsqueda
- **Agrupación de procesos**: agrupa por aplicación con jerarquía de árbol expandible
- **Mapa térmico de recursos**: tintado térmico adaptativo de CPU/RAM (verde → amarillo → rojo)
- **Uso de disco por proceso**: los modos Completo y Compacto muestran una columna Disco con el rendimiento combinado de lectura y escritura de cada proceso, leído de la misma instantánea NT de procesos sin consultas adicionales al sistema. Pasa el ratón sobre una tasa para ver su desglose de lectura y escritura, haz clic derecho en la cabecera Disco para ordenar por rendimiento combinado, de lectura o de escritura y consulta el modo activo en la etiqueta de la cabecera (Combinado, Lectura o Escritura) en ambos diseños
- **Filtro de procesos pesados**: muestra los 10 procesos con mayor uso combinado de CPU/RAM
- **Menú de visibilidad de columnas**: haz clic derecho en un encabezado para mostrar u ocultar columnas, o enfoca una cabecera y usa Izquierda/Derecha para moverte entre las visibles; abre Más → Columnas en cualquiera de los dos diseños como segunda entrada, oculta todas las columnas compactas y recupéralas desde Más → Columnas o la franja vacía de la cabecera cuando todas estén apagadas; los modos Completo y Compacto recuerdan sus propias columnas ocultas entre reinicios y el modo Completo protege la última columna visible
- **Orden recordado**: la columna y la dirección de orden, incluidos los modos de lectura y escritura de Disco, se conservan entre sesiones
- **Ocultar procesos del sistema**: filtra los procesos del sistema de Windows manteniendo visible el shell de escritorio
- **Pausar monitoreo**: pausa la instantánea de la lista de procesos mientras la CPU, la RAM y las gráficas siguen actualizándose
- **Columna Estado**: estado del ciclo de vida en vivo (En ejecución, Saliendo, Finalizado), con un resaltado que se desvanece cuando un proceso termina
- **Columna Usuario** (opcional): la cuenta que ejecuta cada proceso, incluida en la búsqueda y el filtrado
- **Filtros por categoría**: Todos, Apps, Segundo plano y Servicios de Windows, como chips en el modo Completo y un desplegable en el Compacto

### 🎛️ Control de procesos
- **Ejecutar nueva tarea**: abre programas (con argumentos), carpetas, documentos o URL desde la barra de Procesos o con `Ctrl+N`, con selector de archivos y opción de administrador. Recuerda las últimas 20 solicitudes de apertura correctas y permite eliminar entradas o vaciar el historial
- **Finalizar tarea**: termina el proceso seleccionado
- **Finalizar árbol**: termina el proceso y todos sus hijos
- **Multi-selección y finalización por lotes**: selecciona varios procesos con Ctrl+clic, Shift+clic o un lazo de arrastre y finalízalos juntos
- **Reiniciar proceso**: relanza un proceso desde su ejecutable; las apps empaquetadas (UWP/Store) se rechazan con un mensaje claro
- **Suspender / Reanudar**: pausa y reanuda la ejecución del proceso
- **Establecer prioridad**: Tiempo real, Alta, Superior normal, Normal, Inferior normal, Baja / Inactiva
- **Copiar ruta**: copia la ruta del ejecutable al portapapeles
- **Abrir carpeta**: abre la carpeta que lo contiene en el Explorador
- **Buscar en línea**: búsqueda en Google del nombre del proceso
- **Propiedades**: inspecciona el nombre amigable, los metadatos del archivo, el estado en tiempo de ejecución y el uso de recursos

### 🚦 Gestión de inicio
- **Pestaña Inicio**: revisa todas las entradas de inicio del registro y de las carpetas de arranque en un solo lugar, con la fila seleccionada resaltada
- **Búsqueda y filtros**: combina la búsqueda con entradas habilitadas, deshabilitadas o con archivo ausente confirmado. Los interruptores compactos a la izquierda muestran su estado en un tooltip.
- **Filtro recordado**: el filtro de Inicio se conserva al reiniciar. Haz clic derecho en una entrada para cambiar su estado, deshacer un cambio guardado, eliminar una entrada con archivo ausente, abrir su ubicación, buscar en línea, copiar su ruta o comando de inicio completo, o ver las propiedades de Windows. Abrir la ubicación o las propiedades requiere localizar un archivo existente.
- **Habilitar / Deshabilitar**: activa o desactiva entradas con un paso de confirmación y un respaldo automático del valor original en `%LOCALAPPDATA%\CyberManager\startup-approvals-backup.log`

### 🛠️ Gestión de servicios
- **Pestaña Servicios**: revisa los servicios locales de modo usuario con su nombre visible, nombre interno, estado, PID y tipo de inicio. Busca por nombre o descripción, filtra por estado y selecciona una fila para ver su ejecutable, cuenta y dependencias. Consulta la [guía de servicios](docs/services.es.md).
- **Vínculos con procesos**: abre el proceso anfitrión desde un servicio o abre Servicios filtrados por PID desde el menú contextual de un proceso. Un proceso puede alojar varios servicios sin atribuir a cada uno todo su CPU y memoria.
- **Control confirmado**: iniciar, detener y reiniciar requiere confirmación y muestra Cancelar. Si Windows deniega el permiso, CyberManager ofrece un único aviso de elevación para esa acción sin elevar la app principal. Los dependientes activos bloquean la detención y el reinicio y muestran sus nombres.
- **Muestreo solo al estar visible**: los estados se actualizan cada dos segundos con la pestaña abierta y solo cambian las celdas modificadas. La configuración y las descripciones se guardan en caché un minuto. Los detalles están en las [notas de medición](docs/services.es.md).

### 📊 Monitorización del sistema
- **Historiales de métricas animados**: los gráficos de CPU, RAM y actividad del sistema avanzan suavemente entre muestras reales en la ventana principal, Rendimiento y el widget flotante. Se conserva la frecuencia de muestreo; la animación se pausa cuando el gráfico está oculto o su ventana minimizada y respeta la configuración de animaciones de Windows. Los tooltips de los gráficos y las métricas aparecen tras una breve pausa y se cierran en cuanto el puntero sale de su elemento de activación, aunque caiga sobre el propio tooltip
- **Widget flotante de métricas**: elige gráficos grandes de CPU/RAM/disco, anillos medianos de uso con LED de disco o barras
  verticales pequeñas. Activa un medidor GPU opcional y muestra u oculta cada medidor desde el submenú **Medidores** mientras quede al menos uno visible. El tamaño se recuerda por pantalla; un doble clic en el fondo alterna los tamaños. Pulsa una métrica para abrir su
  sección de Rendimiento. Pulsa el branding para abrir Acerca de; arrastra el branding o cualquier métrica para mover. More abre y cierra su
  menú; `Alt+Shift+F1` muestra u oculta el widget
- **LED de actividad de discos**: distingue lectura (verde), escritura (rojo) o ambas (ámbar) junto al texto DISK de la tarjeta del modo Completo, de la cabecera de la columna Disco en modo Compacto y del gráfico expandido del widget, además del diseño compacto del widget. La cabecera compacta muestra los totales del sistema de CPU, RAM y disco un paso por encima del texto de las filas. Su propio sondeo a 100 ms mantiene visibles los destellos breves y el tooltip nombra el estado actual. Pulsa el LED de la tarjeta completa, del widget o de la cabecera compacta, o usa `Ctrl+4`, para abrir el rendimiento de discos
- **Avisos persistentes de actualización**: las nuevas versiones permanecen visibles desde ambas barras de título o el menú de la bandeja del sistema
- **Avisos de recursos**: los avisos opcionales de CPU o RAM altas sostenidas y poco espacio en disco se abren como tarjetas de notificación de CyberManager con el icono de la app, iconos de métrica y estilos del tema; pulsa una para abrir los procesos pesados o la ubicación de la unidad
- **Vista Rendimiento**: vista integrada con 5 pestañas:
  - **Resumen**: dobles sparklines, modelo GPU y VRAM dedicada, resumen de hardware compartido, totales del sistema y topología del hardware
  - **CPU**: gráfico de historial completo + nombre del modelo + recuentos de núcleos e hilos
  - **Memoria**: RAM física, carga de commited, pools del kernel (paginados y no paginados)
  - **Actividad del sistema**: recuentos de procesos, hilos y handles + estadísticas de pools del kernel
  - **Discos**: actividad combinada o por disco físico, historiales de lectura/escritura, velocidades, tiempo de respuesta, cola y totales de bytes de la sesión. Las muestras se recogen cada 500 ms, independientemente de la lista de procesos. El tiempo activo combinado es un promedio; las velocidades y los totales de bytes se suman

### 🖥️ Integración con escritorio
- **Instancia única**: al abrir de nuevo la aplicación se restaura la ventana existente en la misma sesión
- **Bandeja del sistema**: comportamiento separado de bandeja para minimizar y cerrar, acciones rápidas e información de versión
- **Confirmación al cerrar**: elige minimizar a la bandeja del sistema o salir al cerrar, con opción de recordar la decisión
- **Atajo global**: atajo de alternancia configurable (predeterminado: `Alt+Shift+M`)
- **Siempre visible**: fija la ventana sobre otras aplicaciones
- **Inicio automático**: inicio fiable al iniciar sesión en Windows mediante registro de tarea programada, con respaldo en el registro
- **Actualizaciones**: búsqueda opcional al iniciar y un aviso en la barra de título con novedades, descarga manual y una acción aparte para reiniciar
- **Navegación por teclado**: los controles de la barra de título y el branding muestran sus atajos en badges; `Alt+M` abre More con el primer elemento enfocado para navegar con las flechas; `Alt+H` abre el menú de la cabecera Disco, `Shift+F10` o la tecla `Menú` abre el menú de la cabecera enfocada con su primer elemento enfocado, e Izquierda/Derecha se mueven entre las cabeceras de columna visibles
- **Primer arranque guiado**: idioma, apariencia (tema y tinte de acento), frecuencia de actualización, comportamiento de la bandeja y agrupación en un solo paso, repetible desde Configuración
- **Consejo del pin en la bandeja**: explica el pin la primera vez que la ventana va al área de notificación

### 🎨 Personalización
- **3 temas**: **CyberManager** (Obsidiana y Cyan Neón), **Gris** (carbón neutro) y **Claro** (Pizarra y cian) en una tarjeta Apariencia, con vistas previas que siguen el tinte y la intensidad de acento seleccionados
- **10 tintes de acento**: Cian (predeterminado), Azul, Violeta, Fucsia, Rosa, Rojo, Coral, Ámbar, Verde y Plata recolorean resaltados, píldoras y controles en los tres temas, siguen la intensidad en vivo y muestran un check centrado en la muestra seleccionada. Plata ofrece un acento gris neutro; Rojo usa un relleno profundo con etiqueta blanca
- **Intensidad de acento**: deslizador del 0 al 100 % bajo la fila de tintes dentro de la misma tarjeta Apariencia; al hacer clic en la pista salta directamente a ese valor, las vistas previas y las muestras se actualizan en vivo y al soltar se guarda. El 100 % mantiene el tinte certificado y los valores menores atenúan su saturación en todos los temas
- **Tamaño de fuente de fila**: el deslizador con lupa de los pies de los modos Completo y Compacto ajusta el texto de las filas de 11 a 17 px con vista previa en vivo, y la elección se recuerda entre reinicios. Los totales de cabecera compactos escalan un paso por encima del texto de las filas y las cabeceras de columna usan una superficie más profunda en el tema CyberManager
- **Seis idiomas**: interfaz completa en inglés, español, alemán, francés, italiano y portugués (Brasil), cambiable al instante desde Configuración. El alemán, el francés, el italiano y el portugués todavía no tienen revisor nativo, así que considera su redacción sin verificar.
- **Diálogos integrados**: Configuración más amplia y legible, Acerca de en un diálogo modal compacto y avisos de actualización que distinguen las versiones instalada y disponible
- **Chrome sin marco**: esquinas redondeadas de DWM y menús contextuales y popups acrílicos
- **Composición de ventana**: ventana principal opaca en ambos modos con reconocimiento DPI Per-Monitor V2; al cambiar entre Completo y Compacto la ventana conserva su centro en lugar de desplazarse desde una esquina; `CM_OPAQUE_MAIN_WINDOW=0` recupera la ruta por capas para diagnóstico
- **Restablecer valores de fábrica**: restaura todas las preferencias de la aplicación a sus valores predeterminados

---

## ⬇️ Instalación

### Instalar

1. Descarga la [última versión](https://github.com/CyberGems/CyberManager/releases/latest)
2. Ejecuta el instalador o descarga `CyberManager-{version}-Portable-win-x64.zip` desde esa misma página y extráelo. El instalador pide permisos de administrador porque instala en Archivos de programa y registra la tarea de inicio de sesión
3. Pulsa `Alt+Shift+M` para mostrar u ocultar la ventana desde cualquier aplicación

### 🛡️ Windows SmartScreen

Windows puede mostrar un aviso de SmartScreen la primera vez que ejecutas el instalador de CyberManager: esta es una app de hobby sin firmar, así que Windows aún no ha construido reputación para el archivo. Esto es esperado; el código fuente es público para que puedas inspeccionar exactamente qué hace. Lo mismo puede ocurrir al lanzar la versión portable.

Para continuar:

<details>
<summary><strong>Cómo ejecutar el instalador (paso a paso)</strong></summary>

Windows muestra este aviso para cualquier instalador sin un certificado de firma de código de pago; no significa que el archivo sea inseguro. No hagas clic en "No ejecutar":

1. Ejecuta el instalador `CyberManager-Setup-{version}.exe`. Windows puede mostrar el diálogo azul "Windows protegió tu PC".

![Aviso de Windows SmartScreen](https://cybergems.org/branding/smartscreen-warning.svg)

2. Haz clic en el pequeño enlace **Más información**. El diálogo expandido muestra tu instalador: `CyberManager-Setup-{version}.exe`.

![Diálogo de SmartScreen tras Más información](https://cybergems.org/branding/smartscreen-runanyway.svg)

3. Haz clic en **Ejecutar de todos modos**. El instalador arranca con normalidad.

Puedes verificar el archivo de forma independiente: compara el SHA con el release de GitHub, escanéalo en VirusTotal o compila desde el código fuente. Más detalles: [guía de SmartScreen en el sitio web](https://cybergems.org/es/download#smartscreen).

</details>

---

## 🧭 Cómo usar la app

CyberManager es una ventana compacta que puedes mostrar u ocultar desde cualquier aplicación con `Alt+Shift+M`.

1. Pulsa `Alt+Shift+M` y haz clic en la columna **CPU** para ordenar los procesos por uso.
2. Mira los colores del mapa de calor y la línea de tendencia inferior para distinguir un pico de un consumo constante.
3. Pulsa `Alt+Shift+F1` para el widget flotante de métricas, o `Ctrl+1` / `Ctrl+2` / `Ctrl+3` para cambiar de vista.

Las filas rojas indican uso alto de un vistazo. El atajo del widget es configurable y `Alt+C` activa el modo compacto.

Consulta [¿Cómo se usa CyberManager?](https://github.com/CyberGems/CyberManager/wiki/How-Do-You-Use-es) para ver ejemplos cotidianos y las guías completas de la wiki.

---

## 🛠️ Stack tecnológico y arquitectura


### Requisitos del sistema

| Requisito | Mínimo |
|---|---|
| **Sistema operativo** | Windows 10 de 64 bits o posterior |
| **Arquitectura** | x64 |
| **Procesador** | Doble núcleo a 2 GHz o equivalente |
| **Memoria** | 2 GB |
| **Espacio en disco** | ~100 MB |
| **Entorno de ejecución** | Runtime de escritorio .NET 10 incluido |
| **Privilegios** | Usuario estándar tras la instalación (el instalador puede pedir Administrador) |

- **Plataforma:** Windows 10 / 11 (x64)
- **Framework:** .NET 10 + WPF (UI nativa)
- **Arquitectura:** UI nativa con motor NT asíncrono

```
CyberManager.slnx
├── src/CyberManager.Common/   Modelos, catálogos I18n, Configuración
├── src/CyberManager.Core/     ProcessCollector, SystemMetricsCollector (API NT)
├── src/CyberManager.UI/       WPF sin marco, PerformanceView, SettingsView, StartupView, AboutView
└── tests/CyberManager.Tests/  Tests unitarios de Common y Core
```

### Aspectos destacados de la arquitectura

- **Motor nativo NT**: llamadas directas a `NtQuerySystemInformation`, `NtSuspendProcess`, `NtResumeProcess`
- **Recogida asíncrona**: enumeración de procesos en el pool de hilos con instantáneas diferenciales
- **Virtualización de UI**: solo se renderizan las filas visibles en el DataGrid
- **Métricas del sistema**: `GetSystemTimes` + `GlobalMemoryStatusEx` + `GetPerformanceInfo` para la telemetría
- **Extracción de iconos**: tareas limitadas de `SHGetFileInfo` en segundo plano, caché deduplicada y actualización individual de imágenes

### Compilar desde el código fuente (desarrolladores)

Solo necesario si quieres modificar CyberManager o compilarlo tú mismo; los usuarios normales pueden omitir esta sección. CyberManager no necesita archivo de entorno ni servicio externo para compilarse ni ejecutarse.

Requisitos: Windows 10/11 (x64) y el SDK de .NET 10 fijado en `global.json`. Node.js 22 solo hace falta para la comprobación de humo.

```powershell
git clone https://github.com/CyberGems/CyberManager.git
cd CyberManager
dotnet build
dotnet run --project src/CyberManager.UI/CyberManager.UI.csproj
```

`dotnet build` en la raíz compila también el proyecto de tests. Antes de enviar un cambio, ejecuta las comprobaciones que usa CI:

```powershell
dotnet test tests/CyberManager.Tests/CyberManager.Tests.csproj -c Release
pwsh -NoProfile -File scripts/check-i18n.ps1
node scripts/smoke.mjs
```

`--minimized` inicia CyberManager oculto en el área de notificación; el instalador lo usa para la tarea de inicio de sesión. `CM_TOPMOST_TRACE=1` escribe una traza temporal del guard de siempre visible en `%TEMP%\CyberManager\topmost-trace.log`; es un modificador de soporte, no un ajuste de usuario.

### 🌍 Ayuda a traducir

¿Encontraste una redacción mejor o un error en una traducción? Abre un pull request contra el catálogo de un idioma en este repositorio. Cambia solo el valor traducido, usa un pull request por idioma y ejecuta la verificación de localización antes de enviarlo. Consulta la [guía de traducciones](https://cybergems.org/es/translations/) o la [ruta del catálogo y el comando](https://github.com/CyberGems/CyberManager/wiki/Languages-and-Localization-es).

---

## ⌨️ Atajos de teclado

| Tecla | Acción | Ámbito |
|---|---|---|
| `Alt+Shift+M` | Mostrar/ocultar CyberManager | Global |
| `Alt+Shift+F1` | Mostrar/ocultar el widget de métricas (configurable) | Global |
| `Alt+C` | Alternar el modo compacto | Aplicación |
| `Ctrl+1` / `Ctrl+2` / `Ctrl+3` | Cambiar a Procesos / Rendimiento / Configuración | Aplicación |
| `Ctrl+4` | Abrir Rendimiento → Discos | Aplicación / Widget |
| `Ctrl+5` | Abrir Inicio | Aplicación |
| `Ctrl+N` | Ejecutar nueva tarea, con historial reciente | Aplicación |
| `F1` | Abrir Acerca de (también desde el branding) | Aplicación |
| `Alt+M` | Abrir More y enfocar el primer elemento; navegar con flechas | Aplicación |
| `Alt+H` | Abrir el menú de la cabecera Disco en cualquiera de los dos diseños | Aplicación |
| `Ctrl+/` | Abrir la hoja de atajos de teclado | Aplicación |
| `Ctrl+,` | Abrir Configuración | Aplicación |
| `Alt+U` | Buscar actualizaciones / abrir la actualización disponible | Aplicación |
| `Alt+P` | Alternar siempre visible | Aplicación |
| `Win+Arriba` / `Win+Abajo` | Maximiza / restaura o minimiza (gestos de Windows) | Windows |
| `Alt+F4` | Cerrar la app, incluso cuando la X está configurada para minimizar a la bandeja | Aplicación |
| `Ctrl+F` / `Ctrl+E` | Enfocar el cuadro de búsqueda | Aplicación |
| `Ctrl+G` | Alternar la agrupación de procesos | Aplicación |
| `Ctrl+H` | Alternar la ocultación de procesos del sistema | Aplicación |
| `F5` | Actualizar la lista de procesos | Aplicación |
| `Ctrl+R` | Reiniciar el proceso seleccionado | Aplicación |
| `Ctrl+P` | Pausar / reanudar el monitoreo de procesos | Aplicación |
| `Delete` | Finalizar la tarea o tareas seleccionadas | Aplicación |
| `Shift+Delete` | Finalizar árbol de procesos | Aplicación |
| `Ctrl+C` | Copiar la ruta del proceso | Aplicación |
| `Ctrl+I` | Copiar la información del proceso seleccionado (nombre, ruta, metadatos, uso) | Aplicación |
| `Espacio` / `Intro` | Contraer/extender grupo | Aplicación |
| `Escape` | Limpiar la búsqueda / enfocar la cuadrícula | Aplicación |
| `Apps` / `Shift+F10` | Abrir el menú contextual | Aplicación |

---

## ⭐ Dale una estrella a CyberManager

¿Te sirve **CyberManager**? Deja una ⭐ en GitHub para apoyar el desarrollo y ayudar a más personas a encontrarla.

<p align="center">
  <a href="https://github.com/CyberGems/CyberManager">
    <img src="https://cybergems.org/media/star/cybermanager-star-es.gif" alt="Dale una estrella a CyberManager en GitHub" width="680" />
  </a>
</p>

---

## ❤️ Donar

**CyberManager** es 100% gratis y de código abierto. Si te resulta útil, por favor considera [donar](https://cybergems.org/es/donate) o [dar una estrella al repo en GitHub](https://github.com/CyberGems/CyberManager) para apoyar el desarrollo continuo. [Lee la historia completa](https://cybergems.org/es/about/) del proyecto. ¡Gracias! 🙏

<p align="center">
  <a href="https://github.com/sponsors/CyberGems"><img src="https://img.shields.io/badge/Sponsor-GitHub-EA4AAA?style=for-the-badge&logo=githubsponsors&logoColor=white" alt="Patrocinar CyberGems en GitHub" /></a>
</p>

<p align="center">
  <a href="https://www.paypal.com/donate/?hosted_button_id=M4PY3UPJA5Y6Q"><img src="https://img.shields.io/badge/Donar-PayPal-0070BA?style=for-the-badge&logo=paypal" alt="Donar con PayPal" /></a>
</p>

<p align="center">
  <a href="https://ko-fi.com/cybergems"><img src="https://img.shields.io/badge/Apóyame_en_Ko--fi-FF5E5B?style=for-the-badge&logo=ko-fi&logoColor=white" alt="Apóyame en Ko-fi" /></a>
</p>

<p align="center">
  <a href="https://buymeacoffee.com/cybergems"><img src="https://img.shields.io/badge/Invítame_a_un_café-FFDD00?style=for-the-badge&logo=buy-me-a-coffee&logoColor=black" alt="Invítame a un café" /></a>
</p>

<div align="center">

<details>
<summary><b>Donaciones cripto (BTC, ETH, USDT, LTC, DOGE): haz clic para ver las direcciones</b></summary>

| Activo | Dirección | QR |
|---|---|---|
| **<img src="assets/donate/btc.svg" width="18" height="18" alt="" />&nbsp;&nbsp;BTC** | <pre><code>bc1q5mxzz05nmvsheqzx7970euswta3fksxzcfzag4</code></pre> | <img src="assets/donate/qr-btc.png" width="90" height="90" alt="QR de BTC" /> |
| **<img src="assets/donate/eth.svg" width="18" height="18" alt="" />&nbsp;&nbsp;ETH** | <pre><code>0x79b703Ec0f77493679Fcd280aF3b983E20c580B8</code></pre> | <img src="assets/donate/qr-eth.png" width="90" height="90" alt="QR de ETH" /> |
| **<img src="assets/donate/usdt.svg" width="18" height="18" alt="" />&nbsp;&nbsp;USDT (ERC20 / BEP20)** | <pre><code>0x79b703Ec0f77493679Fcd280aF3b983E20c580B8</code></pre> | <img src="assets/donate/qr-eth.png" width="90" height="90" alt="QR de USDT" /> |
| **<img src="assets/donate/usdt.svg" width="18" height="18" alt="" />&nbsp;&nbsp;USDT (TRC20)** | <pre><code>TSVbSk1HSyZ1NprCnAYiw56ECwXgH887mD</code></pre> | <img src="assets/donate/qr-usdt-tron.png" width="90" height="90" alt="QR de USDT TRC20" /> |
| **<img src="assets/donate/ltc.svg" width="18" height="18" alt="" />&nbsp;&nbsp;LTC** | <pre><code>LWGnEHgcFCE2BRkzLnsdPDD8Y8ZeDK577X</code></pre> | <img src="assets/donate/qr-ltc.png" width="90" height="90" alt="QR de LTC" /> |
| **<img src="assets/donate/doge.svg" width="18" height="18" alt="" />&nbsp;&nbsp;DOGE** | <pre><code>DRJ8XKP6PiSZ2amMWDeBawkfD2Sy2WTBsy</code></pre> | <img src="assets/donate/qr-doge.png" width="90" height="90" alt="QR de DOGE" /> |

> ⚠️ Envía solo el activo seleccionado en la red indicada. Usar la red incorrecta provocará la pérdida permanente de fondos.

</details>

</div>

---

## 📄 Licencia

CyberManager se distribuye bajo los términos de la Licencia Pública General GNU v3.0. Consulta [LICENSE](LICENSE) para el texto completo de la licencia.

Este proyecto usa asistentes de programación con IA. Consulta la [declaración de uso de IA](AI-DISCLOSURE.es.md).

Copyright (C) 2026 CyberGems

---

## ❓ Preguntas frecuentes

Para preguntas frecuentes, guías de solución de problemas e instrucciones detalladas de configuración, visita las [Preguntas frecuentes](https://github.com/CyberGems/CyberManager/wiki/FAQ-es) o la [documentación en línea](https://cybergems.org/es/docs/cybermanager/FAQ).

---

<div align="center" style="background:#0D0F17; border:1px solid rgba(0,255,255,0.12); border-radius:12px; padding:28px 20px; margin-top:32px;">

### ¡Gracias por usar CyberManager! 🎉

Creado por [**CyberGems**](https://cybergems.org/es/)

</div>
<p align="center">
  <a href="https://www.reddit.com/submit?url=https%3A%2F%2Fcybergems.org%2Fes%2Fapps%2Fcybermanager%2F&title=CyberManager%3A%20herramienta%20de%20escritorio%20gratuita%20y%20de%20c%C3%B3digo%20abierto%20para%20Windows"><img src="https://img.shields.io/badge/Compartir_en_Reddit-FF4500?style=for-the-badge&logo=reddit&logoColor=white" alt="Compartir en Reddit" /></a>
  &nbsp;<a href="https://twitter.com/intent/tweet?text=CyberManager%3A%20herramienta%20de%20escritorio%20gratuita%20y%20de%20c%C3%B3digo%20abierto%20para%20Windows&url=https%3A%2F%2Fcybergems.org%2Fes%2Fapps%2Fcybermanager%2F"><img src="https://img.shields.io/badge/Compartir_en_X-1DA1F2?style=for-the-badge&logo=x&logoColor=white" alt="Compartir en X" /></a>
  &nbsp;<a href="https://www.facebook.com/sharer/sharer.php?u=https%3A%2F%2Fcybergems.org%2Fes%2Fapps%2Fcybermanager%2F"><img src="https://img.shields.io/badge/Compartir_en_Facebook-1877F2?style=for-the-badge&logo=facebook&logoColor=white" alt="Compartir en Facebook" /></a>
  &nbsp;<a href="mailto:?subject=CyberManager%3A%20herramienta%20de%20escritorio%20gratuita%20y%20de%20c%C3%B3digo%20abierto%20para%20Windows&body=CyberManager%3A%20herramienta%20de%20escritorio%20gratuita%20y%20de%20c%C3%B3digo%20abierto%20para%20Windows%20https%3A%2F%2Fcybergems.org%2Fes%2Fapps%2Fcybermanager%2F"><img src="https://img.shields.io/badge/Compartir_por_Email-EA4335?style=for-the-badge&logo=gmail&logoColor=white" alt="Compartir por correo" /></a>
  &nbsp;<a href="https://t.me/share/url?url=https%3A%2F%2Fcybergems.org%2Fes%2Fapps%2Fcybermanager%2F&text=CyberManager%3A%20herramienta%20de%20escritorio%20gratuita%20y%20de%20c%C3%B3digo%20abierto%20para%20Windows"><img src="https://img.shields.io/badge/Compartir_en_Telegram-26A5E4?style=for-the-badge&logo=telegram&logoColor=white" alt="Compartir en Telegram" /></a>
  &nbsp;<a href="https://www.linkedin.com/sharing/share-offsite/?url=https%3A%2F%2Fcybergems.org%2Fes%2Fapps%2Fcybermanager%2F"><img src="https://img.shields.io/badge/Compartir_en_LinkedIn-0A66C2?style=for-the-badge&logo=linkedin&logoColor=white" alt="Compartir en LinkedIn" /></a>
</p>

---

## 🔗 Ver también

Más aplicaciones gratuitas, de código abierto y con la privacidad primero de [**CyberGems**](https://github.com/CyberGems):

| App | Descripción |
|:---:|---|
| 🕐&nbsp;[**CyberClock**](https://github.com/CyberGems/CyberClock#readme) | Reloj de escritorio con analógico y digital, calendario, temporizador, cronómetro y módulo de relajación. |
| 📢&nbsp;[**CyberFeeds**](https://github.com/CyberGems/CyberFeeds#readme) | Lector RSS y Atom de alto rendimiento y local-first, creado para la velocidad, la privacidad y la lectura limpia. |
| 🚀&nbsp;[**CyberLauncher**](https://github.com/CyberGems/CyberLauncher#readme) | Lanzador de aplicaciones de Windows con esquinas calientes, programador, monitor de sistema y terminal integrada. |
| 📝&nbsp;[**CyberNotes**](https://github.com/CyberGems/CyberNotes#readme) | App de notas centrada en la privacidad con texto enriquecido, carpetas, pestañas y almacenamiento local protegido con bcrypt. |
| ⚡&nbsp;[**CyberPaste**](https://github.com/CyberGems/CyberPaste#readme) | Gestor de portapapeles con la privacidad primero para texto, código, imágenes, HTML y archivos. |
| 📸&nbsp;[**CyberSnap**](https://github.com/CyberGems/CyberSnap#readme) | Suite de captura y anotación de pantalla con herramientas vectoriales, OCR de alta velocidad, grabación de pantalla y selector de color. |
| ⭐&nbsp;[**CyberTray**](https://github.com/CyberGems/CyberTray#readme) | Lanzador de bandeja de alto rendimiento con hotspots, monitoreo de sistema, gestor de procesos y una estantería con búsqueda de apps, archivos y enlaces. |
| 💫&nbsp;[**CyberViewer**](https://github.com/CyberGems/CyberViewer#readme) | Visor y editor de imágenes completo diseñado para usuarios casuales y avanzados. |
| 🛡️&nbsp;[**CyberWall**](https://github.com/CyberGems/CyberWall#readme) | Cortafuegos de Windows fácil de usar con reglas por aplicación en tiempo real gracias al motor kernel WFP. |

➡️ **[Todas las aplicaciones en cybergems.org](https://cybergems.org/es/)**
