# Inventario actual de migración

Actualizado el 8 de diciembre de 2026. Este archivo conserva el estado vigente y los
pendientes de cierre. Git conserva el historial y los resultados de cada alcance.
Una implementación o una prueba aprobada no demuestra cobertura completa de sus casos de uso.

## Ubicación y siguiente bloque

Estamos cerrando funcionalidad y comprobando flujos antes de la revisión general de código,
pruebas y entrega. Amistades queda cerrada en el alcance descrito abajo.

Texto vacío de observación comprobado; partida y perfil ya incorporan medidas contra recortes.
No se identificó una corrección nueva en esa revisión. Conservar la comprobación visual de
tamaños y escalado en el cierre general, sin tratarla como un defecto reproducido.
Prioridad actual pedida por Pedro: SonarCloud y cobertura del 80 %, global y de código nuevo.
César mantiene los ajustes de temporizadores; ya se integraron en ee985f7. Su justificación
completa y el límite efectivo de recuperación siguen bajo su revisión, sin duplicar trabajo.

Orden posterior:

1. Completar los pendientes funcionales y de interfaz que se confirmen.
2. Justificar temporizadores y plazos frente a la configuración efectiva de WCF.
3. Contrastar todos los flujos de los CU con evidencia y revisar pruebas, excepciones y código.
4. Confirmar el quality gate, completar cobertura útil y generar el informe del commit final.
5. Consolidar documentación y ensayar la defensa individual.

## Bloques cerrados y límites de comprobación

| Bloque | Estado vigente y evidencia |
| --- | --- |
| Listas y fallos de conexión | Pedro comprobó reapertura de menú, unión, observación e historial sin servidor. Se conservan filas confirmadas y no se informa vacío por un fallo. Amigos conserva su panel y muestra presencia desconocida sin canal. |
| Perfil, botones y preferencias | Preferencias completas implementadas. Idioma persistente, reintentos y operaciones recuperables comprobados por Pedro en sus alcances. No se añade un botón de recarga de preferencias. |
| BD interrumpida durante preferencias y chat | Comprobado manualmente: se conservan valores, mensajes y borrador; al restaurar SQL se puede reintentar. Los mensajes fallidos no se reenviaron automáticamente. Logs contrastados por correlación. |
| Arranque sin BD | Rechazo controlado antes de crear workers si fallan CancelInterruptedMatches o WarmUp. Pedro confirmó un único diagnóstico de arranque, sin fallos en cascada de workers. |
| Reinicio del servidor | Pedro confirmó regreso al login ante InvalidSession explícito, con un aviso y limpieza de estado y canales. La falta de respuesta no invalida por sí sola la sesión. |
| Organización de Communication | Archivos y namespaces por funcionalidad; infraestructura compartida separada. Reorganización verificada sin cambios funcionales. No repetir la antigua migración de Services. |
| Sesiones | Una hora de vigencia, protegida para participantes de partidas en curso. Al concluir reciben una nueva hora. El lobby conectado también protege a su creador según la ampliación del 9 de diciembre; observadores no conceden protección. Pedro comprobó vencimiento fuera de partida y protección dentro usando temporalmente un minuto; el valor definitivo volvió a una hora. |
| Registro e imágenes | Preparación y hash antes de guardar imagen. Un rechazo confirmado permite limpiar; una excepción con resultado incierto no autoriza borrar una imagen posiblemente referenciada. Pruebas de propagación y conservación aprobadas. |
| Identidad almacenada | Servidor valida correo, identificador y nombre antes de emitir código y al completar login. El log identifica cuenta y campo sin incluir el valor inválido. Correo comprobado manualmente; identificador y nombre cuentan con pruebas automatizadas. |
| Idioma almacenado | Respaldo a en-US para valores vacíos o no soportados; es-MX y en-US válidos se conservan. Leer no modifica la BD. Pedro confirmó el respaldo y la conservación de la preferencia elegida. |
| Login y recuperación | Flujos manuales confirmados por Pedro. Recuperación usa respuesta no reveladora y un formulario conjunto de código y contraseñas. PasswordInput y CodeInput ya existen; corresponde revisar su cobertura, no implementarlos de nuevo. |
| Límites de login | Cinco solicitudes de credenciales y cinco comprobaciones por minuto, una emisión por minuto y cinco errores totales por código. Se reutiliza el código vigente sin reenviar correo. El quinto error acumulado devuelve ExpiredVerificationCode y cierra la captura. Pedro comprobó que el límite temporal y el total son independientes. |
| Registro de cuentas desactivadas | Correo y nombre permanecen reservados. Pedro probó cuentas activas y desactivadas; se rechaza sin emitir código ni correo. La reactivación posterior de una cuenta fue una modificación manual suya en BD. |
| Nombre de usuario | Sesiones actualizadas tras guardar; nombres ocupados incluyen cuentas desactivadas. Mismo nombre ignorando mayúsculas y espacios exteriores rechazado en cliente y servidor. Diálogo conserva texto para reintentar; ante confirmación perdida conserva el último nombre conocido sin afirmar que SQL no cambió. Pedro confirmó los recorridos. |

### Amistades

- `a8c7eff`: búsqueda excluye amistades aceptadas vigentes, en ambos sentidos. Pedro comprobó
  que eliminar una amistad permite encontrar nuevamente al jugador; 17 pruebas SQL aprobadas.
- `48bbcbe`: solicitudes recibidas en ventana flotante, con el menú cargado. Refrescar amigos
  reutiliza el canal conectado y mantiene su recuperación; 62 pruebas del cliente aprobadas.
  Pedro confirmó aceptar, rechazar y cerrar sin la alerta adicional anterior.
- `b162b5f`: servidor registra modificaciones confirmadas con IDs; cliente identifica la
  operación cuyo resultado no pudo confirmar. Pasaron 142 pruebas del servidor y 62 del cliente.
  Pedro comprobó los logs de envío, rechazo, aceptación y eliminación.
- `864c199`: indicador de solicitudes recibidas pendientes en el menú. Se actualiza al conectar,
  recuperar y recibir o resolver solicitudes; un fallo conserva el último valor confirmado.
  Pasaron 66 pruebas del cliente y Pedro confirmó el indicador manualmente.
- Aclaración de Pedro: el fallo histórico era el vencimiento del canal antes de configurar
  recuperación, no minimizar. Los fallos de LoadFriends de la última prueba fueron provocados
  al detener el servidor para comprobar los logs; no quedan como defecto de aceptación.
- Fuera del alcance acordado: mostrar solicitudes enviadas, cancelar solicitudes y ampliar
  el catálogo para esas operaciones. No reabrirlos sin una nueva decisión del equipo.

### Partidas inconclusas y coordinación con César

César implementó la finalización sin ganador por pérdida de conexión al vencer los 30 segundos,
con estado Inconclusive, motivo ConnectionLost y exclusión de estadísticas. El abandono
voluntario conserva la victoria del rival; no confundirlo con desconexión o inactividad.
Actualizó contratos y proxy, persistencia, historial, repetición y vista de espectadores.
El callback de abandono excluye la sesión que lo solicitó, que ya recibe la respuesta remota.

Pedro confirmó que César probó el comportamiento y que aplicó ambas migraciones:

- `20261207_GameMatchInconclusiveStatus.sql`.
- `20261208_GameMatchConnectionLostEndReason.sql`.

Esto sustituye la antigua instrucción de no aplicar esas migraciones y la regla de victoria
por agotar la reconexión. No se ejecutaron nuevamente sus pruebas durante la reconciliación
del inventario. Mantener pendiente el contraste completo de CU, catálogo, diseño y pruebas
con los cambios integrados, sin presentarlo como una nueva migración por implementar.

## Pendientes funcionales y de interfaz

Cada punto requiere comprobar su estado actual antes de modificarlo.

- Texto vacío de observación cerrado: muestra «No hay partidas en curso» y su equivalente
  inglés solo ante respuesta correcta. Dos pruebas WPF existentes aprobadas en
  `obj/FriendshipReview/observable-empty-message-review.trx`; los fallos usan otro mensaje.
- Partida y perfil ya usan Viewbox uniforme sobre una superficie de diseño 1280 × 800.
  El botón de cambiar nombre usa texto con ajuste de línea. Revisión de fuentes sin un
  defecto nuevo identificado; no se realizó una inspección visual de distintas resoluciones.
  Conservar esa comprobación de legibilidad y recortes en el cierre general de interfaz.
- Uniformar escala y uso del espacio en partida, unión, historial y perfil respecto al menú.
  Solicitudes ya es flotante; conservar su diseño aprobado. Comprobar tamaños y escalado.
- Contrastar el uso completo del espacio en leaderboard con la distribución ya implementada;
  no repetir la mejora visual sin comprobar primero el supuesto problema.
- Integrar el logo cuando Pedro tenga el recurso; acordar menú e icono y formatos necesarios.
- Contrastar idioma de apertura, correos e identidad visible de invitados, manteniendo el
  nombre elegido y la preferencia persistida; Invitado en español y Guest en inglés.
- Protección de lobby ampliada por decisión de Pedro el 9 de diciembre: la sesión creadora,
  autenticada o invitada, no vence por la hora mientras mantiene conectividad y una sala
  en espera. Al iniciar se activa gameplay antes de retirar la protección del lobby;
  cancelar o limpiar la sala retira su protección y renueva una hora si la sesión aún existe.
  Cierre, revocación y detección de desconexión siguen efectivos. No protege observadores
  ni otras sesiones de la misma cuenta. Sin cambios WCF, BD o temporizadores.
  Compilación Release correcta y 209 pruebas relacionadas aprobadas, incluidas once nuevas,
  en `obj/LobbySessionProtection/lobby-session-protection.trx`. Revisión propia del cambio;
  falta comprobación manual con ejecutables actualizados.
- Verificar la demora de invitaciones con la cola actual. SendTemplatedEmail ya reserva y
  confirma entrega a la cola; no afirmar que espera SMTP sin medirlo. Revisar también el
  tratamiento de un fallo de reserva y la confirmación que recibe el usuario.
- Contrastar el diálogo de código de login: debe esperar credenciales válidas, pero no la
  entrega del correo. El mecanismo de cola y el rate limiting ya están implementados.
- Revisar el control visual del muteo activo y la habilitación al vencer durante una partida,
  sin sustituir la validación autoritativa del servidor ni crear timers redundantes.
- Verificar que un nuevo intento explícito tras agotarse la recuperación automática se maneje
  según la sesión vigente y el estado de la partida. No reenviar comandos inciertos.
- Un reenvío voluntario de código vigente requeriría un flujo distinto; retomar login no lo
  solicita. No añadirlo al alcance actual sin diseñarlo y aprobarlo por separado.

## Temporizadores, canales y concurrencia

- Inventariar intervalos, tiempos máximos de operaciones, reintentos y WCF efectivo en cliente
  y servidor. Justificar matemáticamente plazos, latencia, concurrencia y márgenes; contrastar
  con pruebas y recalcular los valores que no cumplan el comportamiento acordado.
- Diseñar un heartbeat de gameplay más ligero que consultar el estado completo, conservando
  sincronización al reconectar. Cualquier cambio contractual se coordina antes con César.
- Verificar aviso al detectar pérdida del heartbeat, descarte de canales obsoletos y distintas
  variantes de corte de red. No cerrar una sesión solo por indisponibilidad del servidor.
- Contrastar el ciclo completo de reconexión de participantes y espectadores con la regla nueva
  de partidas inconclusas; observadores no activan los plazos de abandono de participantes.
- Revisar dos cambios de nombre simultáneos y apertura de sesión durante un cambio. Las
  pruebas del bloque cerrado no demuestran ese orden concurrente.

## Casos de mal uso y seguridad

Revisar primero la implementación y comprobar manualmente cuando corresponda. No crear una
prueba de sistema para cada escenario; conservar automatización proporcional al riesgo.
Usar copias desechables y no borrar datos de trabajo para simular una BD vacía.

- Arranque e interacción con esquema instalado sin datos, tablas vacías, datos truncados o
  malformados y falta de esquema. Precisar qué significa BD en cero y sus datos mínimos.
- Caída y recuperación de SQL durante operaciones. Preferencias, chat y arranque sin BD ya
  tienen evidencia; no extender esa confirmación a todas las funcionalidades.
- Sustitución de la BD por otra con el mismo nombre manteniendo abierto el servidor, seguida
  de una operación autenticada tras restablecer el acceso.
- Red e internet interrumpidos, servidor apagado, correo indisponible, IP y configuración
  inválidas, permisos denegados y fallos de filesystem o del sistema operativo.
- Manipulación de paquetes y suplantación en un entorno autorizado. Precisar identidad y
  autorización por sesión; declarar las limitaciones reales del transporte WCF configurado.
- Validaciones frente a inyección, contraseñas débiles y entradas truncadas o incorrectas.
- Permisos mínimos de SQL y filesystem; protección explícita de secretos y claves.
  Distinguir hash de contraseñas de cifrado de secretos recuperables.
- Revisión opcional del diagnóstico de hash corrupto frente a contraseña incorrecta, sin
  duplicar las comprobaciones de formato, iteraciones y tamaños que ya hace PasswordHasher.

## Revisión total de código, errores y logs

- Recorrer las operaciones remotas y comprobar propagación, recuperación, restauración de
  controles y conservación de estado confirmado; no enmascarar excepciones.
- Cliente: mensajes específicos de la operación y acción posible, sin detalles técnicos ni
  afirmaciones de éxito no confirmado. Servidor: causa técnica sanitizada y correlación.
- Revisar niveles, incluido Critical ante configuración o permisos cuando corresponda;
  evitar duplicar el diagnóstico del manejador centralizado.
- Durante partidas, comprobar pérdida de conexión, recuperación, éxito y vencimiento de los
  30 segundos, distinguiendo cierre voluntario. Incluir fallos al escribir los propios logs.
- Los formatos revisados de cliente, consola y archivo del servidor ya usan UTC ISO 8601.
  No convertir lógica UTC a hora local como una nueva corrección; falta la auditoría general
  de consistencia, severidad, correlaciones y ausencia de datos sensibles.
- Revisar servidor, cliente, pruebas y utilidades contra el estándar congelado, sin editarlo.
  Incluir advertencias IDE y Sonar, especialmente MatchRepository; complejidad objetivo 10,
  nombrado semántico, guardas, parámetros, comentarios y clases o wrappers innecesarios.
- Revisar duplicación entre capas, incluidas constantes y límites. Compartir solo una misma
  regla cuando tenga sentido, sin crear dependencias o abstracciones para reunir literales.
- Revisar archivos residuales y datos o columnas sin efecto funcional antes de retirarlos.
  AccountSettings.timeZoneId se consulta y guarda, pero las fechas visibles usan la zona local
  del equipo. Evaluar necesidad y compatibilidad contractual antes de proponer su eliminación.

## Pruebas, cobertura y SonarCloud

- Contrastar cada flujo principal, alterno y de excepción de los CU con pruebas y evidencia
  manual. Identificar ausencias antes de añadir pruebas; documentar solo resultados ejecutados.
- Revisar la estructura y el nombrado de todas las pruebas. Preferir una sola aserción;
  permitir varias excepcionalmente para el mismo resultado cuando separar duplique preparación.
- Comprobar ejecución individual desde Visual Studio y suite completa, incluido aislamiento
  del entorno WPF. Las ejecuciones por alcance no certifican toda la suite del estado final.
- Revisar funcionalidades permitidas de invitados, observación autenticada sin restricción a
  partidas públicas, gameplay, sistema automático, inactividad, reconexión, chat, imágenes,
  preferencias, sesión y recursos de idioma; incluir fallos y cancelaciones.
- Conservar las pruebas de cancelación de diálogos, imágenes e idioma y el anexo existente.
  TC-1079 a TC-1084 cubren perfil con SQL LocalDB y WCF local; no sustituyen WPF/net.tcp real.
- Inventariar qué prueba cada caso y su nivel. La cobertura por líneas no demuestra cobertura
  completa de los CU ni justifica pruebas que solo reproducen la implementación.
- Revisar los dos avisos S3877 identificados en Dispose de utilidades de pruebas. No suprimir
  reglas ni modificar el estándar para ocultarlos; confirmar su estado en la pasada general.
- Pipeline comprobado en ee985f7: compilaciones, cuatro grupos de pruebas, fusión de cobertura
  y publicación correctos tras los ajustes de César. No necesita una reparación adicional.
  Último análisis publicado: 76,8 % global y 78,5 % nuevo; solo falla new_coverage >= 80 %.
  Con ese denominador faltaban 395 líneas globales y 154 de código nuevo.
- Pruebas ampliadas de registro, login, menú y amistades, y del ejecutor periódico.
  Verificación local: 710 pruebas del cliente, 44 de pantallas de partidas en proceso separado
  y diez del ejecutor periódico aprobadas. Compilaciones con advertencias como errores correctas.
  Medición: al menos 418 líneas antes descubiertas ahora ejecutadas en siete archivos;
  proyección sobre el denominador anterior cercana al 80,2 % global. Pendiente confirmación
  del análisis de CI; no declarar todavía el quality gate aprobado.
  Pedro aprobó constructores internos con ViewModels para menú y búsqueda; no se cambian
  contratos ni reglas de negocio. Se reutilizan el host WPF y dobles existentes.
  Comparar cobertura local contra las líneas del análisis publicado, ajustando la numeración
  donde cambian constructores. Una proyección local no sustituye el siguiente análisis de CI.
- Analizar cuando el alcance lo justifique; no esperar ejecuciones de SonarCloud. Emitir el
  informe del commit final y no presentar resultados anteriores como validación de cambios nuevos.

## Documentación y defensa

- Registrar decisiones aprobadas aún ausentes del diseño, comprobando primero la implementación
  vigente. Actualizar CU solo en un alcance documental autorizado.
- Discrepancias identificadas: CU-02 aún separa código y contraseñas y revela inexistencia de
  cuenta; CU de correo describen un fallo inmediato frente a la cola; CU-04 FE-02 debe distinguir
  último nombre mostrado de resultado SQL incierto. Contrastar también partidas inconclusas
  con CU y catálogo, sin editar ahora documentos propiedad de César.
- Corregir en un alcance autorizado el resumen XML de GetPendingFriendRequests en
  FriendshipService: menciona enviadas y recibidas, aunque solo devuelve recibidas.
- Consolidar requisitos, modelos de dominio, clases y BD, casos de uso, prototipos y diagramas
  vigentes. Comprobar correspondencia con el código y las migraciones entregadas.
- Justificar frameworks, seguridad y pruebas; portada, índice, problemática, referencias,
  conclusiones de equipo e individuales y declaración concreta de uso de IA.
- Figuras en anexos con pie y referencia desde el texto; despliegue también en anexos.
- Casos de prueba con precondiciones, postcondiciones, procedimiento, esperado y obtenido,
  flujo normal, al menos tres alternos cuando apliquen y los de excepción. Mantener el anexo
  de resultados ejecutados y no mezclar pendientes con pruebas hechas.
- Demostrar cliente y servidor en equipos distintos de la misma red, registrando configuración,
  condiciones y commit. Una comprobación local no sustituye esa evidencia.
- Contrastar actividad y contribución real de cada integrante, sin inventar porcentajes.
- Ensayar sin IA: localizar código, explicar flujos y fallos, justificarlo y modificarlo
  manualmente. Pruebas aprobadas no demuestran comprensión individual.

## Criterios y límites de cierre

Un servicio se considera revisado cuando su flujo es legible, respeta ServerStructure.md y
el diseño del cliente, evita duplicación innecesaria y trata fallos con verificación proporcional.
El cierre total exige funcionalidad completa, estándar, ausencia de complejidad y duplicación
injustificadas, documentación vigente y capacidad de defensa individual.

César mantiene el servidor: coordinar archivos compartidos y no repetir migraciones históricas.
El catálogo WCF y las observaciones mantienen su autoridad; este inventario no los sustituye.
Esta reconciliación modifica únicamente el inventario, no el estándar ni Documento-Entrega.md.
