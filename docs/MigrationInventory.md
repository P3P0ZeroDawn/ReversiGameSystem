# Plan de cierre

Actualizado el 17 de diciembre de 2026. Este inventario resume el estado confirmado y
el trabajo restante. Git conserva el historial. No sustituye al diseño, al catálogo
WCF ni a las observaciones académicas.

## Estado actual

La implementación funcional y el bloque acordado de cobertura de los CU están cerrados.
No queda una migración general de servicios por comenzar. Una nueva corrección requiere
un defecto concreto o una discrepancia comprobada; no se reabren mejoras ya aceptadas.

| Bloque cerrado | Evidencia y alcance |
| --- | --- |
| Funcionalidad y cliente | Gameplay, invitados, observación, historial, perfil, preferencias, cuentas y amistades revisados en sus alcances. Pedro confirmó los recorridos manuales acordados. |
| Recuperación ante fallos | Listas conservan datos confirmados; chat conserva mensajes y borrador. SQL restaurado permite reintentar. Un InvalidSession explícito limpia sesión y canales; una indisponibilidad no invalida por sí sola la sesión. Arranque sin BD falla de forma controlada, sin cascada de workers. |
| Sesiones | Vigencia de una hora, con protección durante partida y lobby conectado. Al concluir o retirar la protección se renueva cuando corresponde. Pedro comprobó también la protección del lobby y cerró el punto. Los observadores no conceden protección. |
| Partidas inconclusas | Desconexión sin recuperación concluye sin ganador, con Inconclusive y ConnectionLost, sin estadísticas. Abandono voluntario conserva victoria del rival. César probó el cambio y Pedro aplicó las migraciones 20261207 y 20261208. |
| Cuentas y correo | Login, registro y recuperación comprobados; códigos con límites temporales y por intentos, reutilización sin reenvío y entrega mediante cola. Cuentas desactivadas reservan correo y nombre. Cambios de nombre rechazan el mismo nombre y conservan el último valor confirmado ante una respuesta incierta. |
| Imágenes e idioma | Persistencia en servidor y tratamiento de archivos revisados; no borrar una imagen posiblemente referenciada ante resultado incierto. Preferencias persistentes y respaldo en-US comprobados. |
| Amistades e interfaz | Fotos, búsquedas sin amigos ya añadidos, solicitudes recibidas en ventana flotante, canal recuperable e indicador de pendientes cerrados. Los ajustes visuales aceptados no se vuelven a implementar. |
| Pruebas de CU | 07dae2e añade 18 métodos, con 20 casos, para las brechas funcionales acordadas. Se comprueban rechazos y conservación de estado. El catálogo contiene únicamente pruebas automatizadas y sus resultados ejecutados; no equivale a probar todas las combinaciones posibles de fallos. |
| Mantenibilidad y ejecutor | 1110fa7 corrige aserciones, cancelación mediante TestContext y comprobaciones de excepciones. MSTest es el único ejecutor; se retiraron Program y ClientTestSuite del proyecto de pruebas cliente. No cambió código productivo. |
| Verificación local | Pasaron 1.433 pruebas del servidor sin BD y 130 con LocalDB. Cliente: 748 fuera del bloque MatchScreenTests; una ejecución separada aprobó 68 de pantallas e historial, con solapamiento del historial respecto al primer grupo. Compilaciones con advertencias como errores y diagnósticos locales limpios. |
| SonarCloud | Análisis de 1110fa7 confirmado: Quality Gate OK, cero avisos abiertos, bugs y vulnerabilidades; cobertura 80,8 % global y 82,3 % nueva; duplicación 1,3 % global y 0,4 % nueva. Evidencia histórica para ese commit. |

## Orden de trabajo para el ordinario

El estándar aprobado está publicado en `c665201` (revisado y actualizado con el profesor).
Las observaciones son la fuente de los escenarios. Este plan registra la ejecución
acordada entre Pedro y César y los criterios para cerrar cada bloque.

| ID | Trabajo pendiente | Responsable | Criterio de cierre |
| --- | --- | --- | --- |
| ORD-01 | Definir la matriz de escenarios y operaciones que requieren trazabilidad o no repudio. | Ambos | **Acuerdos cerrados** en [OrdinaryWorkMatrices.md](OrdinaryWorkMatrices.md) (alcance de no repudio, C1–C5 y textos base de mensajes). |
| ORD-02 | Revisar fallo de persistencia al terminar una partida y desconexión después de guardarla. | César en servidor y Pedro en cliente | Cumplir los casos de persistencia de la matriz. Retomar el bloque pausado solo tras acordarlo. |
| ORD-03 | Revisar mensajes y visibilidad del estado en cliente. | Pedro | Distinguir operación afectada, conexión interrumpida, sesión vencida o inválida y resultado de guardado según la señal disponible. Mensajes localizados, sin culpar al usuario ni prometer un resultado incierto. |
| ORD-04 | Revisar diagnóstico del servidor y correlación cliente-servidor. | César en servidor y Pedro en cliente | Una comprobación representativa demuestra que el identificador que devuelve el servidor coincide con el que registra el cliente. Distinguir el identificador del cliente del identificador del servidor cuando ambos existan. Revisar eventos y trazas sanitizadas. |
| ORD-05 | Contrastar y completar evidencia automatizada de los CU. | Pedro en cliente y César en servidor | Cubrir el principal, todos los de excepción y de preferencia todos los alternos, con un mínimo exigido de tres. Actualizar las dos hojas por CU del Sheets actual con resultados ejecutados que cada integrante pueda explicar manualmente. |
| ORD-06 | Sincronizar `.editorconfig` con el estándar publicado. | Pedro, con revisión de César | El IDE acepta `_camelCase` para estáticos mutables y conserva PascalCase para constantes y `static readonly`. Validar precedencia con casos pequeños y registrar las reglas que requieren revisión manual. |
| ORD-07 | Alinear código propio de cliente, servidor y pruebas. | Pedro en cliente y César en servidor | Resolver discrepancias con las reglas aprobadas y comprobar referencias, compilación y pruebas afectadas. Integrar junto con ORD-06 para evitar una etapa con avisos contradictorios. |
| ORD-08 | Completar la justificación de tecnologías en la documentación de entrega. | Ambos, por tecnología que mantengan | Revisar la sección 3.6. Relacionar cada elección con necesidades del proyecto, experiencia del equipo, integración, madurez, soporte y costo. Respaldar las afirmaciones con fuentes verificables y citar solo evidencia o comparaciones que realmente se hayan realizado. |
| ORD-09 | Ejecutar escenarios de revisión en equipos distintos y preparar defensa. | Ambos | Registrar resultado observado por escenario y conservar la evidencia del commit que se entregará. Cerrar o anotar los límites que queden tras la revisión. |

### Plan único de ejecución (por fases)

| Fase       | Ref.            | Tarea concreta                                                                                                                                                                                                                                                                                                                                                          | Responsable                        | Estado                                     |
| ---------- | --------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------------- | ------------------------------------------ |
| **Fase 1** | `ORD-01`        | Definir matriz de trazabilidad, alcance de no repudio, escenarios `C1`–`C5` y textos base en [OrdinaryWorkMatrices.md](OrdinaryWorkMatrices.md).                                                                                                                                                                                                                        | Pedro y César                      | **Cerrada**                                |
| **Fase 2** | `ORD-06`        | Sincronizar `.editorconfig` con el estándar aprobado y validar precedencia.                                                                                                                                                                                                                                                                                             | Pedro (revisión César)             | **Cerrada**                                |
| **Fase 2** | `ORD-08`        | Completar justificación de tecnologías en sección 3.6 con fuentes/papers verificables.                                                                                                                                                                                                                                                                                  | Pedro y César *(por tecnología)*   | Pendiente                                  |
| **Fase 2** | `ORD-04` / `C2` | Confirmar estado del heartbeat ligero de gameplay y justificar intervalos (heartbeat 5 s, umbral 15 s, ventana 30 s), timeouts efectivos de WCF y márgenes de despacho.                                                                                                                                                                                                 | César                              | Pendiente                                  |
| **Fase 2** | `ORD-04`        | Precisar datos mínimos de arranque con esquema (tablas vacías, datos malformados, sin esquema, BD homónima), permisos mínimos, secretos, limitaciones WCF sin transporte seguro y evidencia de permisos/entorno/fallos de log.                                                                                                                                          | César *(apoyo Pedro en entorno)*   | Pendiente                                  |
| **Fase 2** | Limpieza / BD   | Revisar la Base de datos (tablas, columnas y datos como `AccountSettings.timeZoneId`) para verificar que todo esté siendo útil antes de limpiar en Fase 3.                                                                                                                                                                                                              | Pedro y César                      | **Cerrada**                                  |
| **Fase 3** | `ORD-02` / `C4` | Retomar `1dbf7f5` y auditar rutas de finalización de partida en servidor (`ConnectionLost`, `ForfeitMatch`, `PlacePiece`, timeouts) para confirmar guardado previo y `IsPersistencePending`.                                                                                                                                                                            | César                              | **Cerrada**                                |
| **Fase 3** | `ORD-02` / `C4` | Revisar flujo al pulsar «Continuar» tras conclusión con servidor caído (sin insinuar fallo de guardado si `IsPersistencePending = false`) y ajustar pruebas de frontera (`MatchPersistenceNoticeTests`, `MatchConclusionPersistenceTests`, `MatchScreenTests.Persistence`).                                                                                             | Pedro                              | **Cerrada**                                |
| **Fase 3** | `ORD-03` / `C5` | Definir cómo exponer al cliente el fallo definitivo de la cola SMTP tras agotar reintentos máximos y mostrarlo en UI (polling por `CorrelationId` y contrato `IssuedVerificationCode`, ver nota técnica de Fase 3 en [OrdinaryWorkMatrices.md](OrdinaryWorkMatrices.md)).                                                                                            | César (servidor) y Pedro (cliente) | Servidor: **Cerrada**. Cliente: **Cerrada**. |
| **Fase 3** | `ORD-03`        | Actualizar recursos (`es-MX` / `en-US`) con mensajes aprobados para menú con BD caída, `C2`, `C3` (`InvalidSession` invitado vs. registrada), `C4` y `C5`.                                                                                                                                                                                                              | Pedro                              | **Cerrada**                                  |
| **Fase 3** | `ORD-04`        | Elegir operación reproducible con error remoto, comprobar coincidencia exacta de `CorrelationID` cliente-servidor y revisar causa real, severidad y sanitización de logs.                                                                                                                                                                                               | César (servidor) y Pedro (cliente) | **Cerrada**                                  |
| **Fase 3** | `ORD-07`        | Recontar y renombrar campos `s_` propios (`_camelCase`), resolver discrepancias del estándar (`3.1`, `3.11`, `3.14`, `3.16`, `4.8`, `5.13` en `FriendRepository`, `5.26`, `5.27` en `ReversiBoard`, dobles sin Stub/Fake, sincronización redundante, duplicación entre capas), proxy asíncrono (si aplica) y retirar residuos (`.trash`, `AccountSettings.timeZoneId`, pendientes para revisión separada de BD/limpieza). | Pedro (cliente) y César (servidor) | **Cerrada** *(residuos BD/repo aparte)* |
| **Fase 3** | Visual / Logo   | Realizar comprobación visual final (escala/legibilidad en distintas resoluciones, idioma inicial, correos e identidad visible de invitados) y añadir el logo dentro de la entrega.                                                                                                                                                                                      | Pedro                              | Pendiente                                  |
| **Fase 4** | `ORD-05`        | Inventariar flujos de CU (principal, todas las excepciones, ≥3 alternos), completar fichas reproducibles y publicar resultados reales en las dos hojas del Sheets (*Cliente* y *Servidor*).                                                                                                                                                                             | Pedro (cliente) y César (servidor) | Pendiente                                  |
| **Fase 4** | `ORD-09`        | Ejecutar `C1`–`C5` (participantes y espectadores), cortes de red y escenarios pendientes en equipos distintos con el commit final (conservando evidencia Hamachi), cerrar correspondencia doc-código y ensayar defensa individual sin IA.                                                                                                                               | Pedro y César                      | Pendiente                                  |

Criterios de revisión para cada bloque de `ORD-03`:

- Inventariar las operaciones y sus rutas indirectas de error, incluidos callbacks o tareas automáticas cuando correspondan.
- Revisar mensajes en español e inglés: operación afectada, causa conocida y acción útil, con consecuencias importantes y sin afirmar resultados inciertos ni mostrar identificadores técnicos al jugador.
- Comprobar la reacción de la interfaz: conservar datos y texto, restaurar botones y evitar alertas duplicadas. Mostrar el indicador de cada panel durante sus consultas y operaciones pendientes, no solo al entrar, y retirarlo al terminar sin mover el contenido: indicador compacto junto al título, con columna horizontal estable y sin una fila adicional. Aplicar la misma presentación a los diálogos que permanecen abiertos durante una petición y a la creación y configuración de partidas. Las solicitudes de código de login y recuperación muestran un único mensaje modal de progreso; la entrada del código de login solo aparece tras aceptar las credenciales. Evitar repetir el indicador con otro texto de actividad. Dejar el aviso de sesión inválida al manejador global: revisar también mutaciones de cuenta, amistades, lobby y gameplay antes de cerrar sus bloques. Mantener avisos en panel para actualizaciones automáticas del menú y alertas para consultas explícitas fuera de él, según lo acordado.
- Revisar los logs de cliente y servidor de las operaciones del bloque: nombre semántico, causa sanitizada, nivel por impacto, contexto suficiente, correlación coincidente cuando exista petición remota y ausencia de registros duplicados del mismo fallo. Distinguir `ClientIncidentId`, `CorrelationId` y `RecoveryId`; no exigir correlación remota para fallos exclusivamente locales. Coordinar con César el registro del rechazo de sesión tras reinicio: el cliente registra la invalidación, pero el servidor omite actualmente ese fault declarado; registrar operación, motivo y correlación sin exponer el token.
- Contrastar el flujo con el CU vigente en `Documentación.md`, sin modificar documentos archivados ni ampliar contratos sin acuerdo.
- Comprobar los escenarios aplicables con servidor disponible o detenido, BD disponible o inaccesible, fallo entre solicitud y respuesta, recuperación del servicio, cancelación y respuestas tardías.
- Revisar estándar, nombrado, complejidad y avisos locales pertinentes; ejecutar las pruebas automatizadas afectadas y separar sus resultados de la comprobación manual.

Revisión de perfil y cuenta de `ORD-03`: **Cerrada**. Pedro comprobó los flujos manuales,
incluido el guardado de la foto con fallo de su carga posterior.

Revisión de amistades de `ORD-03`: **Cerrada**. Pedro comprobó los mensajes y las reacciones
para envío desde búsqueda o perfil, aceptación, rechazo y eliminación, incluida la consulta
posterior fallida. Los logs y las pruebas automatizadas distinguen ambos resultados.
Correo (`C5`): **Cerrada**. El cliente ya consume `IssuedVerificationCode` y consulta
el envío cada 2 segundos, durante un máximo de 12 segundos, en registro y login.
La consulta termina al cerrar el diálogo y conserva el resultado entre intentos del código.
Recuperación no consulta el envío. Recursos en ambos idiomas y pruebas automatizadas añadidos.
La recuperación del login sustituye el código vigente ante envío fallido, referencia ausente
o seguimiento desconocido, solo en una nueva solicitud explícita y respetando los límites
existentes. Los envíos pendientes o aceptados conservan su código y referencia originales.
La reserva de cola precede al guardado. Pedro comprobó manualmente la recuperación ante fallo
y pérdida de seguimiento. Los mensajes aprobados se aplicaron en ambos idiomas, incluyendo
consulta inicial y fin de espera sin afirmar un fallo de envío. Los avisos se verifican con
pruebas automatizadas; las invitaciones quedaron cerradas en su propio bloque. Registro comparte
el seguimiento y los mensajes, pero cada nueva solicitud emite un código, sin la reutilización
específica del login. Recuperación conserva el aviso neutral y no expone el estado de envío.

Correcciones adicionales de amistades: **Cerrada**. Fotos en los resultados de búsqueda y
cierre de diálogos de la sesión anterior al volver automáticamente al login, incluso con
una petición pendiente.

Lobby de `ORD-03`: **Cerrada**. Mensajes por operación para crear, preparar una partida
con un amigo, unirse, cambiar el tiempo, cancelar e iniciar contra el sistema. Se distinguen
conexión y error del servidor, sin referencias técnicas en pantalla. Se conservan el código
introducido, la duración pendiente y los últimos datos recibidos; al reconectar se aplica la
configuración recuperada. Indicadores por acción y prevención de avisos redundantes.
Pedro comprobó los flujos manuales con servidor y BD disponibles o inaccesibles. Los avisos
del envío de correos se revisan por separado en el bloque de invitaciones.

Invitaciones de `ORD-03`: **Cerrada**. La sala se abre al crear la partida y consulta el
correo cada 2 segundos durante un máximo de 12 segundos, reutilizando la correlación WCF
existente y `GetEmailDeliveryStatus`, sin ampliar contratos. Distingue envío pendiente,
aceptado por el proveedor, fallido y desconocido; un fallo del correo no cancela la partida.
Al salir de la sala o comenzar la partida se cancela la consulta. Mensajes en ambos idiomas,
registros enlazados de partida y correo, y pruebas automatizadas implementados. Pedro comprobó
los flujos manualmente; revisados los logs de envío aceptado, fallo SMTP, SQL inaccesible y
pérdida de comunicación, con correlaciones coincidentes entre cliente y servidor.

Trazabilidad de `ORD-04`: **Cerrada**. Pedro consultó su perfil con SQL Server detenido
y el servidor de aplicación encendido el 2026-12-29. El servidor registró `GetPlayerProfile`
a las 12:42:12 y el cliente `LoadProfile` a las 12:42:16, ambos con nivel `Error` y
`CorrelationId = bb43d2b1-49ab-47c6-821e-1be0e073ad4e`. El cotejo de los archivos comprobó
con una aserción la igualdad exacta y un evento de esa operación por extremo. El cliente
recibió un `ServiceFault`; el servidor conservó la cadena `EntityException`, `SqlException`
y `Win32Exception`. El `ClientIncidentId` local es independiente de la correlación remota.
Fuentes: `client-20261229-124045-47db0393a6934da987279cfacad04402.log` y
`server-20261229.log`. Es evidencia manual con cotejo de logs, no una prueba añadida al
catálogo automatizado. Revisada la traza completa: nivel `Error` adecuado para la consulta
fallida, un evento por extremo y sin credenciales, cadenas de conexión ni sentencias SQL.
El fallo cercano de `SweepChannels` corresponde a otra operación y correlación. Se detectó
que las pilas conservaban directorios locales del código fuente. Corregidos los diagnósticos
propios de cliente y servidor para omitir esos directorios y conservar clase, método,
archivo y línea, también en causas internas y respaldos que usan estos formateadores.
Pasaron 37 pruebas de cliente y 68 de servidor; las nuevas verifican ocultamiento de
raíces y conservación de ubicaciones en las excepciones principal e interna. Pedro repitió
la consulta con ambos ejecutables recompilados: los eventos del cliente de las 13:09:59,
13:10:17 y 13:10:25 coinciden uno a uno con los del servidor mediante las correlaciones
`f922cd9d-9785-4fca-8d30-2f3ff6fa013b`, `8dba98b7-60e5-416b-9e08-e3f4d20f6a5b` y
`9bc9c247-1895-4dc3-a1dd-c2ec93704e19`. En los tres casos se conservan nivel `Error`, código
SQL `2`, métodos, archivos y líneas, sin rutas absolutas. Las aperturas repetidas son
peticiones distintas, no duplicados de un mismo fallo. Fuente del cliente:
`client-20261229-130813-c4f49bc96b4e473c8e169ae5fe7654fa.log`; servidor:
`server-20261229.log`. Esta comprobación no cierra los pendientes de temporizadores,
permisos, secretos ni escenarios de entorno de `ORD-04`.

Revisión transversal de `ORD-03`: **Cerrada**. Corregidos los avisos de cierre de sesión
(error remoto y comunicación) e instrucciones del menú; conservan el contexto y registran
el diagnóstico sin referencias técnicas en las alertas. El login conserva el idioma activo
si no puede aplicar el guardado, permite entrar y muestra una advertencia única sin cambiar
la preferencia persistida. Eliminados el aviso genérico de operación fallida, sus rutas
sin consumidores y ocho claves obsoletas en cada idioma; las pruebas de recursos y avisos
por operación están actualizadas. Se conservan el diagnóstico central y el aviso de errores
no controlados. La regresión de los consumidores afectados pasó 322 pruebas.

Gameplay de `ORD-03`: **Cerrada**. Aplicados mensajes por operación en entrada, jugadas,
abandono, chat, recuperación y observación. Los fallos técnicos remotos se manejan en la
pantalla; tras una jugada o abandono con resultado incierto se consulta el tablero antes de
permitir otra acción. Se conservan tablero, historial y borrador, sin reenviar jugadas.
Los fallos secundarios de historial no cierran la observación. Conclusiones con explicación
de jugadas automáticas por inactividad y aviso de datos pendientes solo cuando lo informa
el servidor; la vista final ignora cambios de conexión. Logs de transporte con nombre de
operación y diagnósticos locales sin identificadores técnicos en los mensajes al jugador.
Pedro comprobó el bloque con tres clientes y bloqueo selectivo de puertos. Corregidos el
turno detenido en cero, la recuperación de conclusiones inconclusas, los títulos del chat
y la distinción entre una partida retirada de la lista y un código introducido inválido.
La jugada pendiente tiene una previsualización visual sin modificar el tablero confirmado;
el aviso de envío aparece después de 500 ms. La consulta del tablero informa solo el turno
confirmado; una reconexión real informa que volvió la conexión. La falta de respuesta y las
posibles jugadas automáticas se explican durante la recuperación, sin repetirlo al terminar.
Corregida la reconstrucción de la versión final desde BD: conserva el incremento de
conclusión por desconexión, abandono o inactividad sin duplicarlo al finalizar por tablero.
Pruebas con LocalDB cubren la conclusión, guardado, retirada de memoria y consulta posterior,
con y sin jugadas previas. Pedro repitió la prueba con el servidor recompilado, 500 ms de
latencia y 50 % de pérdida en los puertos 8096 y 8097. Ambos clientes salieron del estado
activo mediante conclusión o vencimiento local de reconexión; los logs confirman los
finales inconclusos de las partidas 10177 y 10178.

Fotos de creadores en partidas disponibles: **Cerrada**. `AvailableMatch.CreatorAccountId`
opcional añadido con aprobación, catálogo actualizado y proxy regenerado. La lista consulta
la foto por cuenta, conserva el avatar predeterminado ante fallos y descarta respuestas de
sesiones o listas anteriores. Pedro comprobó el flujo con el servidor recompilado.
El aviso de entrada como invitado informa también de la restricción de fotos de perfil.

Recuperación del envío de login (`C5`): **Cerrada**. Implementada sin ampliar el catálogo
WCF; Pedro comprobó la recuperación con el servidor recompilado. No se altera el seguimiento
privado de recuperación de contraseña ni se añaden reintentos automáticos.
La repetición revisada entre `SessionClient` y `AccountClient` se conserva por acuerdo del equipo.

Presentación de horas: **Cerrada**. Cabeceras de logs y respaldo de emergencia en hora local
con nombre de zona y formato uniforme, independiente del idioma de la interfaz. Las pantallas conservan la hora del equipo. Tras cargar las
preferencias al iniciar sesión, el cliente guarda `TimeZoneInfo.Local.Id` solo cuando cambia,
sin sobrescribir los demás ajustes ni impedir el acceso si falla; reintenta en otro login.
Login y recuperación utilizan la zona guardada para la hora del correo. Registro y zonas
ausentes o inválidas muestran la vigencia desde la solicitud, obtenida de la duración real.
UTC se conserva en BD, contratos y cálculos. Pedro comprobó manualmente el guardado, los
correos y las horas de los logs. Aplicado el formato acordado:
fechas localizadas en correos y pantallas con año de cuatro dígitos, reloj de 12 horas y
AM/PM literales en ambos idiomas, y nombre de zona estándar o de verano según la
fecha. Los nombres se traducen con `TimeZoneNames` en presentación y correo, sin modificar
el identificador guardado ni la conversión horaria. La dependencia JSON se fija en una
versión corregida. Los logs mantienen el nombre del sistema operativo y formato uniforme.
Pedro comprobó visualmente horas y nombres de zona en ambos idiomas. Revisados los logs de
la prueba; cliente y servidor mantienen formateadores propios con el mismo formato, sin
compartir archivos de implementación entre ambos. Registrar la nueva biblioteca en la
justificación de tecnologías cuando se retome ese documento. Invitaciones quedó cerrada en su propio bloque.
`AccountSettings.timeZoneId` conserva su uso funcional. La revisión del esquema y los
catálogos de la Fase 2 queda cerrada; no corresponde eliminar ese campo.

Fotos en solicitudes de amistad: **Cerrada**. La lista carga la foto del remitente con el
servicio de perfiles existente, conserva el avatar predeterminado ante fallos y descarta
respuestas de sesiones o listas anteriores. Pedro comprobó las fotos manualmente; las
pruebas cubren también los fallos y el enlace visual. Invitaciones quedó cerrada en su propio bloque.

Limpieza de BD e instalación reproducible: **Cerrada**. Retiradas las cinco columnas
sin uso con sus migraciones y modelo EF actualizado. El script único
`database/CreateDatabaseSchema.sql` crea el esquema final, catálogos, login, usuario,
rol y permisos por tabla. `scripts/Initialize-Reversi.ps1` configura la instalación,
separa `.env.server` y `.env.client` y permite preparar el firewall. Pedro comprobó
desde cero registro, login, idioma, preferencias, partida y repetición. El seed
`database/test-data/SeedValidTestData.sql` contiene siete partidas y 268 movimientos
válidos; incluye la corrección de inactividad sin jugada en el tercer turno agotado.

Datos malformados del alcance acordado: **Cerrada**. Pedro comprobó correo, hash,
idioma no soportado, zona inexistente, referencias de imágenes inválidas o sin archivo,
fondos y partidas. Separados fallos de datos e imágenes y mejorados los diagnósticos.
Historial, perfil y clasificación conservan partidas válidas y notifican exclusiones
mediante `HasExcludedMatches`; una repetición inválida sigue rechazándose. Probados
los seis tipos de inconsistencia de partidas, exclusión total y restauración. Los logs
reales registran `Warning`, partida, motivo y correlación sin duplicar una exclusión
en una misma consulta. Cierre de ese bloque: `0c23992`.

Ejercicio manual servidor-cliente: **Cerrada** (`933931b`, integrado en `fd95289`).
Pedro añadió `HasInconclusiveMatches`, regeneró el proxy y conectó cliente, ViewModel,
alerta localizada, catálogo y pruebas, incluida la transición `true` a `false`.

Permisos mínimos de `ORD-04`: **Pendiente**. Inventario de solo lectura realizado
el 2026-12-30, sin modificar permisos ni datos. En `ReversiGameSystem` y
`ReversiMalformed_Test`, las identidades de aplicación tienen únicamente su rol
específico, sin `sysadmin`, `db_owner`, `db_datareader` ni `db_datawriter`. La matriz
efectiva coincide con el script: lectura de catálogos, inserción en registros y
actualización solo en las seis tablas previstas; sin DELETE, ALTER ni CONTROL.
También pueden ejecutar `sys.sp_getapplock`. `ReversiPrueba` conserva la identidad
antigua con `db_datareader` y `db_datawriter`; decidir su destino antes de cerrarla.
Los dos `.env` tienen herencia desactivada y acceso para propietario, SYSTEM y
administradores. Imágenes, fondos y logs heredan control total para Pedro y lectura
para el grupo local `CodexSandboxUsers`; los archivos examinados coinciden con esas ACL.
El repositorio y los directorios `bin/Release/net472` heredan además modificación
para grupos/identidades del entorno de desarrollo. Distinguir esa instalación de
una distribución de ejecución antes de proponer restricciones sobre los binarios.
Confirmadas las identidades con ambos ejecutables Debug abiertos: servidor PID 33064
y cliente PID 38656 ejecutados como `PEDRO\pedro`. La sesión SQL 53 corresponde
al PID del servidor, con autenticación SQL y login `reversi_app_malformed_test_login`
sobre `ReversiMalformed_Test`, usuario `reversi_app_user` y rol `reversi_app_role`,
sin `sysadmin`. No se observaron sesiones SQL del PID del cliente. La conexión
observada usa memoria compartida local; no demuestra la configuración de transporte
de un despliegue remoto. Decisión de alcance: se mantienen las identidades Windows
actuales; descartada la cuenta dedicada al servidor. Se conserva explícita la falta
de aislamiento por ACL entre procesos del mismo usuario. Falta completar las
comprobaciones de acceso y diagnóstico indicadas debajo. No considerar completados por este
inventario los escenarios de esquema ausente, BD homónima, configuración o fallo de logs.

Revisión de fotos, fondos y logs de `ORD-04`: **Cerrada** en el alcance de código y
pruebas descrito aquí. Inventario y permisos efectivos comprobados sin alterar ACL;
la decisión de mantener las identidades actuales conserva los límites indicados arriba.
La revisión inicial fue de código y
pruebas existentes, sin cambiar código ni permisos. Pasaron 142 pruebas del servidor
y 96 del cliente seleccionadas para este alcance; se usaron dobles, archivos temporales
y salidas de diagnóstico aisladas. No se alteraron ACL reales ni se volvió a ejecutar
el caso que cambia el atributo de solo lectura de un archivo temporal.

- Fotos y fondos: el repositorio común identifica `UnauthorizedAccessException` y
  `SecurityException` como `AccessDenied` y propaga el fallo. Las pruebas de aplicación
  comprueban la cuenta afectada y conservación de la excepción de lectura. El cliente
  distingue el fallo de imagen del resto de datos y tiene pruebas de aviso único y
  conservación. Añadidas `UpdateImage_SaveAccessDenied_KeepsPreviousReference` y
  `ChangeBoardBackground_SaveAccessDenied_KeepsPreviousReference`, reutilizando el Stub
  de imágenes con `SaveFailure`. Ambas comprueban denegación y conservación de la
  referencia anterior. Son fallos simulados en aplicación, no denegaciones de ACL reales.
- Logs cliente: el archivo principal usa `AuditTo`; los fallos de I/O o acceso activan
  `EmergencyFailureLog`, que intenta AppData y después Temp. Las pruebas comprueban el
  evento original, correlación, sanitización y el estado cuando todos los destinos fallan.
  Añadida `RecordFailure_FirstEmergencyDirectoryUnavailable_UsesSecondBackup`: provoca
  el fallo del log principal y del primer respaldo con rutas temporales bloqueadas por
  directorios/archivos y comprueba el incidente y la correlación en el segundo destino.
- Logs servidor: aplicada la corrección en `Program.RunWithFileLogging`. Prepara la
  carpeta y fuerza la apertura del archivo con un primer evento antes de iniciar los
  servicios o consultar la BD. Un fallo inicial informa por stderr mediante el respaldo
  sanitizado y devuelve código 1. `SelfLog` se conecta durante la vida del logger para
  detectar fallos del sink; su texto crudo se descarta porque puede contener datos privados.
  El aviso distingue preparación fallida de archivo posiblemente incompleto durante
  ejecución. Este último no interrumpe los servicios; se conserva el tratamiento previo
  del código de salida si falla también stderr. El callback se retira después de cerrar
  el logger. Se mantienen consola, rotación diaria, límite de tamaño y siete archivos.
  `FailureDiagnostics.WriteLoggerFallback` admite ausencia de excepción para notificaciones
  de Serilog, sin fabricar una causa técnica. Las pruebas nuevas provocan fallo de carpeta
  y apertura del archivo sin tocar ACL; el fallo posterior se inyecta desde el formateador
  dentro del sink real. No equivale a una denegación mediante ACL durante la ejecución.
  Pasaron las 1.755 pruebas del servidor, incluidos los 16 casos nuevos de preparación,
  fallo posterior, continuidad, sanitización y retirada del callback. Comprobado el
  arranque normal en `server-20261231.log`: inicialización del archivo a las 10:38:24
  y 10:43:42, seguida de la apertura de servicios. El primer evento solo va al archivo,
  pues la consola se configura después. No se cambiaron cuentas ni permisos.
  Corrección y plan subidos en `e5fcbc0`. Los dos huecos de pruebas de imágenes y el
  segundo respaldo cliente se cubrieron posteriormente: pasaron 32 pruebas del servidor
  y 30 del cliente en los grupos afectados. Ese bloque posterior solo modifica pruebas
  y el Stub, sin cambios de código productivo ni permisos. No cierra el resto de `ORD-04`
  (esquema, BD homónima, configuración y escenarios de entorno aún pendientes).

Arranque y requisitos mínimos de BD de `ORD-04`: **Cerrada** (`15c68b0`).
Se conserva el cierre previo: lecturas de las 13 entidades de EF y catálogos mínimos
antes de limpiar partidas, con 16 casos de arranque y 41 regresiones verificadas.
No es una certificación completa de restricciones, índices, permisos de escritura
ni del origen de una copia compatible de la BD.

Configuración del servidor de `ORD-04`: **Cerrada** en el alcance de validación
previa y diagnóstico seguro. No cierra el resto de configuración/secretos ni WCF.

- Orden de arranque: preparar logs, cargar y validar SMTP, leer/decodificar el secreto
  de verificación y comprobar su longitud con `VerificationCodeProtector`, ejecutar
  `WarmUp` (conexión SQL, lecturas EF y catálogos), cancelar partidas y abrir servicios.
  Los ajustes SMTP y el protector validados se reutilizan; no se vuelve a leer el
  secreto después de la limpieza. La validación SMTP no conecta con el proveedor.
- `ServerConfigurationException` distingue ajustes ausentes, configuración local no
  legible, conexión SQL mal formada o incompleta, SMTP inválido y secreto Base64
  inválido o demasiado corto. Conserva la excepción original cuando existe.
- El host registra una sola entrada Critical y termina con salida 1. Incluye
  `StartupOperation: ValidateStartupRequirements`, `Setting` y un `Reason` controlado,
  sin registrar valores configurados, credenciales, conexiones o mensajes libres de
  las excepciones. Los fallos reales de SQL mantienen el diagnóstico técnico previo;
  los de catálogos mantienen `MissingRequirement`.
- Corregido el remitente SMTP sin arroba que aceptaba el analizador anterior:
  reutiliza `EmailPolicy` del dominio. El host SMTP debe ser un nombre o IP sin URL,
  ruta ni puerto. No se añadieron validadores de correo duplicados.
- `ServerConfigurationTests` usa valores ficticios, proveedores internos de lectura y
  un archivo temporal para la lectura entre comillas; nunca busca los `.env` reales.
  Comprueba precedencia, ausencia, lectura denegada simulada, SQL sin conectar, SMTP,
  secreto válido/inválido y omisión de datos privados del diagnóstico.
- Verificación: pasaron 108 casos seleccionados de configuración y regresión (SMTP,
  modelo EF, protector, arranque con LocalDB desechable y sanitización). El orden previo
  a la limpieza se revisó en `Program`; no se ejecutó el host completo ni se modificó
  la BD actual. Compilación sin errores y análisis local sin avisos nuevos en el alcance;
  permanecen 77 avisos anteriores fuera de estos cambios. Revisión propia del estándar.
- Pedro comprobó las nueve pruebas manuales con una copia aislada y configuración
  ficticia. El log `server-20261231.log` confirma entre 12:38 y 12:40: contraseña SMTP
  ausente; puerto, seguridad, host y remitente inválidos; secreto Base64 inválido o
  demasiado corto; conexión SQL mal formada o sin Database. Cada ejecución tiene un
  solo Critical con ajuste y motivo, traza sin raíz local, y no abre servicios.
  No aparecen los valores ficticios, contraseñas, secreto ni conexión SQL completa.
  El código de salida 1 fue comprobado por Pedro; no se deduce del archivo de log.
- Revisión propia final: nombres, constantes, comentarios públicos, uso de genéricos,
  recursos, catches específicos o filtros limitados, conservación de excepciones y
  diagnóstico seguro. No se cambiaron credenciales, ACL, identidades ni bases actuales.
- Siguiente bloque: configuración ausente/inválida del cliente (incluido el nombre de
  host mal formado), diagnóstico y pruebas aisladas. Después, corregir la referencia
  antigua a `.env.example` y cerrar la revisión de protección de secretos. Mantener
  pendientes las limitaciones WCF y la evidencia de C2 que corresponde a César.

Configuración del cliente de `ORD-04`: **Cerrada**.
Validación local antes de abrir la ventana principal, sin conectar al servidor.
Dirección inválida o archivo ilegible: alerta específica localizada, un Critical con
ajuste y motivo controlado y cierre con código 1. Sin configuración se conserva
localhost y se registra Information indicando explícitamente el respaldo; localhost
configurado no se marca como respaldo. Se reutilizan diálogo, logging sanitizado y
respaldo de emergencia existentes, sin compartir implementación con el servidor.
Pruebas aisladas con archivo temporal y valores ficticios; no se leen credenciales.
Verificación posterior a la interrupción: 67 pruebas seleccionadas correctas,
sin omisiones, incluidas alerta única por tipo de fallo y redacción específica en
es-MX/en-US, configuración, preferencias y logging. El analizador local no reportó
avisos en los archivos modificados de este bloque; permanecen avisos anteriores fuera
del alcance. Revisados imports, tuplas con nombres, líneas, limpieza de recursos,
catches limitados y ausencia de valores configurados en diagnósticos. La prueba
unitaria de alerta cuenta la llamada al servicio; falta comprobar visualmente el
arranque real, cierre con código 1 y mensaje de fallback en una copia aislada.
Comprobación manual detectó ArgumentNullException por StartupUri = null antes del
aviso específico (logs 2026-12-31 13:18, 13:19 y 13:23). Corregida retirando esa
asignación no admitida por WPF; el cierre explícito y retorno impiden continuar el
arranque. Pedro repitió los tres rechazos y confirmó las alertas específicas. Los logs
de 13:29, 13:30 y 13:31 confirman un Critical por ejecución con ajuste y motivo seguro,
sin UnhandledDispatcherOperation ni valores rechazados; cierre del logger correcto.
La ausencia de CorrelationId remoto es esperada: no se envía una solicitud. Confirmados en
logs el fallback localhost y ausencia del evento con localhost explícito.
Siguiente bloque: conexión SQL válida sin permisos suficientes, separando lectura
y escritura; no modificar permisos de la base actual.

SQL conectado con permisos insuficientes de `ORD-04`: **Cerrada** para los tres
casos representativos acordados, comprobados manualmente en BD desechable por Pedro.
No se modificó código ni se ejecutaron cambios de permisos desde el agente.

- Lectura denegada: log del 2026-12-31 13:49:25, Critical durante
  `ValidateStartupRequirements`, `CheckMappedRead` de Account y SQL 229. No abre
  servicios. Tras restaurar el permiso, escucha correctamente a las 13:50:27.
- Escritura de limpieza denegada: 14:22:59, Critical en `CancelInterruptedMatches`,
  SQL 229. Tras restaurar UPDATE, a las 14:23:49 cancela una partida pendiente y abre
  servicios. Pedro confirmó mediante consulta la conservación previa de la partida.
- Escritura de preferencias denegada: `UpdatePlayerPreferences` registra Error y SQL
  229 a las 14:25 y 14:26. Cliente y servidor comparten, entre otras, la correlación
  `05789a13-09be-4f31-91b8-5900838f3776`. El cliente identifica SavePreferences y no
  confunde el rechazo técnico con un fallo de conexión. Las trazas están sanitizadas.
  Pedro confirmó datos anteriores conservados y guardado correcto al restaurar el
  permiso sin reiniciar servicios. Ese éxito no tiene evento explícito de auditoría;
  su evidencia es la comprobación manual, no la mera ausencia de errores en el log.
- No se añadieron pruebas automatizadas de DENY; las pruebas existentes de rollback
  por rechazo de SQL siguen siendo evidencia complementaria, no equivalentes a esta
  prueba real de permisos. No se certifica toda la matriz de permisos por estos casos.
- El cierre global de ORD-04 conserva los pendientes de protección de secretos,
  referencia antigua a `.env.example`, limitaciones WCF, instalación antigua
  `ReversiPrueba` y evidencia de C2 coordinada con César.

Protección local de configuración de `ORD-04`: **Cerrada** en el despliegue acordado.
Corregida la referencia del proyecto de persistencia de `.env.example` a
`.env.server.example`, sin copiar configuración real a la salida ni modificar
Documentación.md. Persistencia compila sin errores ni advertencias.
`git check-ignore -v` confirma que `.env.server` y `.env.client` están ignorados;
`git ls-files` solo incluye las dos plantillas, no los archivos reales.

Pedro explicó que movió los archivos para las pruebas y los copió de vuelta. La copia
es la causa probable de la herencia detectada; las ACL por sí solas no demuestran
retrospectivamente qué proceso las modificó. Con autorización explícita se restauraron
únicamente las ACL de ambos archivos usando el mismo procedimiento del instalador.
Comprobación posterior: propietario `PEDRO\pedro`, herencia desactivada y exactamente
tres entradas Allow FullControl no heredadas: propietario, SYSTEM y Administradores.
No se leyó contenido ni se cambiaron credenciales, directorios, binarios o permisos SQL.
Los secretos permanecen en texto en archivos protegidos por ACL; no hay aislamiento
entre procesos del mismo usuario ni frente a administradores. Esa limitación sigue
siendo la decisión de despliegue acordada, no una garantía de cifrado en disco.
La actualización del párrafo de configuración en Documentación.md queda pendiente
por indicación de Pedro; también siguen pendientes las limitaciones WCF y C2 de César.

Transporte WCF de `ORD-04`: revisión de limitaciones y escucha **Cerrada**
dentro del acuerdo académico; sin certificación de resistencia a ataques de red.
Pedro confirma que no utilizar seguridad WCF fue un acuerdo académico del proyecto,
no un cambio pendiente de implementación. Los bindings TCP declarados y los creados
por código usan SecurityMode.None: sin cifrado, integridad criptográfica ni autenticación
del servidor aportados por WCF. Credenciales/códigos/tokens no reciben esa protección
en tránsito. Autorización de aplicación, validaciones, cuotas, timeouts, sanitización
y ACL no sustituyen seguridad de canal. MEX expone contratos a quien pueda alcanzarlo.
Las pruebas de cortes/lag/pérdida no acreditan resistencia a interceptación, alteración
maliciosa ni suplantación. No se propone ampliar ahora el diseño con transporte seguro.

Consulta de solo lectura del entorno actual: no había proceso Server.Host abierto,
por lo que no se puede certificar su dirección de escucha ni alcance real. Falta repetir
con el servidor levantado; localhost en la URI no prueba escucha exclusiva en loopback.
La regla activa del instalador `ReversiGameSystem.Server.Lan` permite TCP en los puertos
WCF para el ejecutable Release, perfiles Domain/Private y origen LocalSubnet.
También hay reglas locales activas del ejecutable Debug que permiten TCP y UDP,
puertos y direcciones Any, perfiles Private/Public: son más amplias y no se deben
confundir con la regla limitada del instalador. Existen reglas amplias adicionales
para ejecutables de pruebas. Ethernet y Tailscale figuran como redes Private.
No se cambiaron reglas, perfiles, permisos ni configuración; la regla del instalador
no restringe por sí sola otras reglas Allow aplicables. La exposición remota completa
no queda demostrada solo por el inventario de reglas nominales.
Comprobación posterior con servidor abierto: PID 34840, ejecutable Debug, escucha
TCP 8090–8099 en 0.0.0.0 e :: (todas las interfaces IPv4/IPv6), no solo loopback.
Coinciden reglas activas de Debug Allow TCP/UDP, puertos/direcciones Any y perfiles
Private/Public. Con Ethernet y Tailscale en Private, la regla TCP habilita ese acceso
según sus filtros; la regla limitada del instalador no aplica a este proceso porque
apunta a Release y no restringe el Allow de Debug. No se observaron listeners UDP
mediante esta consulta TCP; la existencia de la regla UDP no demuestra su uso.
No se realizó conexión desde otro equipo ni se descartaron políticas adicionales de
bloqueo/ruta: escucha y coincidencia de reglas no garantizan alcance extremo a extremo.
No se cambiaron reglas ni configuración. Para describir el despliegue actual debe
indicarse exposición de todas las interfaces con reglas amplias de desarrollo;
no presentarlo como local-only ni limitado a LocalSubnet por la regla de Release.


### Caso, resultado esperado y evidencia

| Co la revisión | Qué comprobar |
| --- | --- |
| 1. SQL Server cae durante una partida con dos cuentas registradas | Identificar qué sigue en memoria y qué operación de persistencia falla. El cliente indica la operación afectada y el servidor registra la causa exacta. Registrar el aviso, el diagnóstico y la recuperación al restablecer SQL. |
| 2. Se interrumpe la red del servidor con un invitado y una cuenta registrada | Comprobar aviso y recuperación si la sesión sigue válida. Anotar el resultado fuera de la ventana y el diagnóstico disponible en cada extremo. |
| 3. El servidor se detiene abruptamente y reinicia con un invitado y una cuenta registrada | Distinguir la desconexión del rechazo posterior de la sesión. Verificar el mensaje al invitado y el retorno al flujo de acceso si el servidor ya no reconoce la sesión. |
| 4. Se detiene el servidor con la pantalla de resultado abierta | Separar una partida con resultado ya guardado de un intento de guardado fallido o pendiente. En el primer caso comprobar aviso de conexión y verificar el puntaje al volver a entrar. En el segundo, comprobar que el cliente advierte la incertidumbre sin afirmar que se guardó y revisar qué ocurre al reintentar. |
| 5. Se intenta registrar una cuenta con SMTP inaccesible | Verificar que el usuario no puede completar el registro mientras SMTP esté caído y que puede finalizarlo al restablecerlo. Comprobar los mensajes y logs de ambas fases. Distinguir solicitud aceptada, entrega del código y registro completado. |

Para cada prueba de CU registrar identificador, flujo, precondiciones, entradas, pasos
numerados, salida esperada, salida obtenida y postcondiciones. En UI, identificar las
acciones y el texto observable. Incluir el evento esperado, la correlación y la traza
sanitizada cuando correspondan. El resultado obtenido debe permitir comprobar qué
sucedió. Usar pruebas unitarias, de integración o de sistema según el comportamiento.
El catálogo de pruebas automatizadas conserva ese alcance. La ejecución manual queda
como evidencia de revisión fuera del catálogo.

### ORD-05. Elaborar el reporte reproducible de pruebas de CU

1. Inventariar los identificadores y nombres de los CU de la especificación vigente.
   Para cada CU, identificar el flujo principal, cada alterno y cada excepción con
   su identificador original o, si carece de él, con sección y paso de origen.
2. Cruzar cada flujo con el catálogo actual y con el método y las aserciones de la
   prueba. Registrar por separado la evidencia directa, la cobertura parcial y
   la falta de evidencia. Una prueba que toca un método sin comprobar la salida
   del flujo no lo cubre. Incluir el flujo principal y todos los flujos de
   excepción. Para los alternos el mínimo exigido es tres y se prefiere incluir
   todos los documentados. Si el CU tiene menos de tres, registrar la discrepancia
   y revisarla con el equipo sin inventar flujos.
3. Completar una ficha por caso usando el formato de abajo. Probar que una segunda
   persona pueda reconstruir la prueba a partir de la ficha y los artefactos
   referenciados, sin consultar a quien la escribió. El detalle debe ser suficiente
   también para convertir la ficha en una prueba automatizada.
4. Actualizar las pruebas existentes cuando su expectativa haya cambiado y añadir
   únicamente las comprobaciones faltantes. Usar el nivel que observa el resultado:
   unidad para reglas aisladas, integración para persistencia o frontera WCF y
   cliente para interacción y mensajes. Se acepta cualquier nivel adecuado al
   flujo. Cada integrante debe poder explicar manualmente los pasos, las
   aserciones y cómo comprobó el resultado obtenido.
5. Ejecutar los casos y capturar resultados y enlaces reales antes de publicar
   cambios en el catálogo. Publicar las fichas en el Sheets actual, que quedará
   con dos hojas: **Cliente por casos de uso** y **Servidor por casos de uso**.
   Conservar los escenarios manuales en la evidencia de revisión fuera del
   catálogo automatizado.

| Campo obligatorio | Qué registrar |
| --- | --- |
| Identificación y trazabilidad | ID de prueba, CU, flujo y paso que la originan. En la evidencia automatizada, proyecto, clase, método y caso parametrizado si aplica. Indicar commit y versión de migraciones o esquema cuando intervenga SQL. |
| Precondiciones y entradas | Tipo de usuario, sesión y rol, idioma, estado de partida y datos iniciales. Especificar valores de prueba, configuración, equipos y dependencia defectuosa cuando corresponda. Evitar datos personales y secretos. |
| Procedimiento numerado | Pantalla o punto de entrada, clics y selecciones, texto ingresado y orden exacto. Indicar en qué paso se corta o restaura la dependencia, qué operación se dispara, qué se espera antes de continuar y cómo dejar el entorno limpio. Para una prueba sin interfaz, describir el equivalente en preparación, acción y observación. |
| Resultado esperado en cliente | Pantalla, estado de controles, aviso y texto literal en el idioma probado. Identificar el recurso cuando exista. Si el caso no tiene mensaje, registrar qué estado sustituye esa evidencia. |
| Resultado esperado en servidor | Operación, categoría del logger, nivel, plantilla y campos que deben coincidir. Indicar la traza esperada si existe excepción, dónde se captura el identificador y cómo se coteja. Si no corresponde un log, justificarlo. |
| Salidas y postcondiciones | Respuesta o estado observable, datos guardados o conservados, efectos que deben quedar intactos y condición de recuperación o reintento. |
| Resultado obtenido | Valores reales observados, texto o evento registrado, evidencia de estado final y vínculo a la ejecución. «Pasó» o «falló» puede quedar como veredicto complementario. Si no se ejecutó, registrarlo sin completar valores por inferencia. |

### ORD-01 a ORD-04. Desglosar decisiones antes de corregir

- **Trazabilidad y no repudio.** Por operación candidata, registrar qué acción y
  resultado deben poder verificarse, con qué evidencia y para qué consumidor.
  La finalización de partida es la única operación que señaló el profesor. Revisar
  con el equipo si otras operaciones lo requieren y justificar su inclusión.
  Distinguir qué demuestra un log, una respuesta confirmada y un cambio persistido.
  Un log por sí solo no demuestra que se guardó el resultado.
- **Conclusión de partida.** Distinguir el resultado determinado por el juego
  de la confirmación de guardado. Si SQL cae al finalizar, el cliente muestra el
  resultado que conoce y advierte que podría no haberse guardado. Se conserva
  el reintento del servidor. Si el guardado se confirmó, se muestra la conclusión
  normal. Probar en servidor qué estado sale hacia cliente en cada caso.
  En cliente, comprobar texto y estado visible de ambas conclusiones. Añadir el
  recorrido separado de desconexión al pulsar «Continuar» tras una conclusión
  confirmada y verificar el puntaje al volver a iniciar sesión. La pausa de ORD-02
  sigue vigente.
- **Mensajes y visibilidad.** Inventariar los mensajes genéricos por operación,
  pantalla y señal recibida. Diseñar el texto esperado antes de cambiar recursos.
  Empezar por menú con SQL caído, partida con red caída, reinicio e invalidez de
  sesión, conclusión y registro sin SMTP. Reutilizar un mensaje cuando las causas
  tengan el mismo significado y acción para el usuario. Mantener mensajes distintos
  cuando cambien las consecuencias o el siguiente paso. Evitar atribuir culpa y
  detalles internos. Para el caso 1, indicar la operación afectada en el cliente
  y reservar el diagnóstico de SQL para el log del servidor.
- **Correlación.** Elegir una operación reproducible que alcance el servidor y
  genere una respuesta de error. Ejecutarla desde el cliente, recuperar el evento
  del servidor y comprobar con una aserción el valor correspondiente del cliente.
  Verificar el mismo identificador y no solo que los dos lados tengan algún valor.
  Para un corte previo a la recepción por el servidor, registrar la traza local y
  dejar constancia de que ese intento puede carecer de evento remoto.
- **SMTP.** Intentar un registro de prueba con el proveedor inaccesible. Verificar
  que el usuario no puede completarlo, aunque se haya aceptado la solicitud.
  Registrar qué persiste, qué mensaje muestra el cliente y qué registra el worker
  al fallar o reintentar. Restablecer SMTP, completar el registro y comprobar el
  estado final de la cuenta y la evidencia de ambas fases.

### ORD-08. Justificar cada framework

Usar una ficha por tecnología en la sección 3.6. Indicar dónde interviene y qué
restricción o necesidad del dominio resuelve. Evaluar requisitos actuales y futuros,
flexibilidad, extensibilidad, experiencia del equipo y curva de aprendizaje. Revisar
documentación, madurez, soporte, actualizaciones previstas, integración y costo de
adopción y mantenimiento. Comparar con una alternativa viable o una solución propia.
Vincular la elección con rendimiento, mantenibilidad y esfuerzo de desarrollo. Citar
papers o artículos verificables que respalden la evaluación y documentación primaria
para las características del framework. Sustentar la comparación en fuentes
verificables y evidencia ya disponible del proyecto.

### Alcance de conformidad del código

Volver a contar los campos `s_` antes de renombrarlos. Se habían identificado 35 en
código propio. Excluir archivos generados. Revisar también descartes y parámetros
genéricos (3.1 y 3.16), nombres de pruebas y dobles (3.14), alias (4.8), cancelación
(5.26) y acceso por nombre a elementos de tuplas (5.27). En particular, comprobar la
desestructuración de direcciones en `ReversiBoard`. Mantener la convención aprobada
`_camelCase` para estáticos mutables y retirar `s_`.

Siguen pendientes las discrepancias anteriores con reglas vigentes: constantes locales
camelCase (3.11), lambdas de una letra (3.1), sintaxis de consulta LINQ en
`FriendRepository` (5.13), nombres de dobles sin Stub/Fake y la revisión de sincronización
redundante. El inventario anterior no certificauimiento global.

## Bloque pausado: aviso ante fallo de persistencia final

- Implementación en `1dbf7f5`: intentar guardar la conclusión antes de notificarla;
  advertir solo si falla y conservar los reintentos. Incluye contrato y proxy.
- Las comprobaciones automatizadas dirigidas pasaron, pero Pedro indicó que el alcance
  no está terminado. No cerrarlo ni continuar su implementación durante la pausa.
- Al retomar ORD-02, partir de `MatchPersistenceNoticeTests`,
  `MatchConclusionPersistenceTests` y `MatchScreenTests.Persistence`. Revisar qué cubren
  sobre estado y qué falta comprobar en mensajes o en la frontera entre capas.

## Documentación de entrega

Pedro confirmó que la documentación ya fue entregada. Se revisaron reglas y CU, frontera,
requisitos, seguridad y reporte de SonarCloud; se incorporaron los diagramas de clases.
Mantener cerrada la entrega anterior. La observación nueva de frameworks corresponde a ORD-08.
Conservar los cambios locales existentes
y mantener el catálogo automatizado como anexo, sin añadir comprobaciones manuales.

Los documentos de entrega y el catálogo WCF se editan solo dentro de un alcance autorizado.
César mantiene el servidor; coordinar modificaciones compartidas antes de realizarlas.

## Temporizadores y canales: coordinar con César

- Los ajustes de ee985f7 ya están integrados: heartbeat de sesión de 5 s y umbral de
  conectividad de 15 s. No volver a implementarlos ni reducir la ventana de 30 s sin acuerdo.
- Completar la justificación de intervalos, timeouts efectivos de WCF y márgenes de despacho.
  Distinguir detección de caída, inicio de recuperación y finalización inconclusa.
- Confirmar con César el estado del heartbeat ligero de gameplay antes de proponer cambios.
  Consultar un snapshot al recuperar no es por sí mismo un heartbeat redundante.
- Cerrar la evidencia de participantes y espectadores ante cortes de red en equipos distintos,
  aviso de pérdida de conectividad y recuperación explícita cuando todavía sea válida la sesión.
  No reenviar automáticamente comandos cuyo resultado sea incierto.

## Seguridad, fallos y logs: cierre de evidencia

Revisar la implementación primero y usar comprobaciones manuales proporcionales. No crear
una prueba de sistema por cada caso de mal uso. Usar datos desechables, nunca borrar la BD
de trabajo para simular fallos.

- Precisar los datos mínimos para arrancar con esquema instalado; distinguir tablas vacías,
  datos malformados y ausencia de esquema. Incluir sustitución de BD por otra con igual nombre.
- Completar los escenarios aún sin evidencia de permisos SQL/filesystem, correo o internet
  indisponibles, configuración inválida y fallos al escribir logs. Las comprobaciones ya
  realizadas de preferencias, chat y arranque sin BD no se extienden a todas las operaciones.
- Contrastar mensajes y logs con la causa real: operación identificable, severidad adecuada,
  correlación y traza sanitizada. No exponer credenciales, datos personales ni estructura SQL
  sensible; no ocultar excepciones ni duplicar el diagnóstico centralizado. Las cabeceras de
  logs ya usan hora local con nombre de zona y formato uniforme en ambos extremos; la BD y
  los cálculos conservan UTC. No volver a implementar la conversión ya comprobada.
- Confirmar permisos mínimos y protección de secretos. Documentar las limitaciones de WCF
  sin seguridad de transporte y de las pruebas de manipulación de paquetes o suplantación;
  no presentar SonarCloud como garantía frente a esos escenarios.

## Limpieza y comprobación final

- Si surge la necesidad de retirar las variantes síncronas sin llamadas en el cliente,
  comprobar si el generador WCF permite producir un proxy solo asíncrono. En ese caso,
  regenerarlo con esa opción y verificar los flujos afectados sin cambiar el contrato
  del servidor. Cualquier ajuste debe quedar en la configuración del generador.

- La limpieza acordada de columnas y catálogos está cerrada. Conservar
  `AccountSettings.timeZoneId`, que se usa para los correos. Cualquier residuo adicional
  del repositorio requiere comprobar uso antes de eliminarlo; no reabrir lo ya validado.
- Cerrar el contraste del estándar congelado en las zonas todavía no verificadas, incluida
  duplicación de reglas o constantes entre capas. Cero avisos de Sonar no certifica por sí
  solo todas las convenciones. No añadir abstracciones únicamente para reunir literales.
- Cambios de nombre concurrentes: cerrado sin evidencia adicional ni cambios (confirmado por el equipo).
- Una comprobación visual final puede revisar escala y legibilidad en distintas resoluciones,
  idioma inicial, correos e identidad visible de invitados. No hay un nuevo defecto de recorte
  o leaderboard confirmado. Logo: confirmado para añadir dentro de la entrega (responsable: Pedro).

## Entrega y defensa individual

- Comprobar cliente y servidor en equipos distintos con la configuración y el commit entregados.
  Conservar la evidencia ya obtenida por Hamachi y completar únicamente lo que falte.
- Ensayar sin IA la localización de archivos y el recorrido de jugadas, mensajes, presencia,
  sesiones, persistencia y fallos. Cada integrante debe justificar y modificar código a mano.
- Cerrar cuando documentación y evidencia correspondan al código entregado. No confundir
  pruebas aprobadas con comprensión individual ni con cobertura de cualquier fallo imaginable.

## Fuera del alcance acordado

Mostrar solicitudes enviadas, cancelarlas o añadir reenvío voluntario del código vigente
requiere otra decisión. No ampliar contratos o funcionalidades para completar este cierre.
El diagnóstico adicional de hash corrupto sigue siendo una mejora opcional, no un bloqueo.
