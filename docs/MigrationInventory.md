# Inventario actual de migración

Este inventario muestra únicamente el estado vigente y el siguiente trabajo. El historial
de cambios permanece en Git y no se repite aquí.

## Cierre del proyecto: actualización del 7 de diciembre de 2026

El objetivo es cerrar funcionalidad, verificación y entrega sin perder los pendientes
acordados. Este archivo distingue cambios implementados de comportamientos comprobados.
El historial de migraciones permanece en Git; no se usa como lista de trabajo actual.

### Estado comprobado y límites

- Preferencias completas implementadas en cliente y servidor. Pedro comprobó el guardado
  del idioma, su recuperación y el cierre de sesión. No corresponde volver a implementar
  el servicio como si solo existiera el idioma.
- `7f99cee`: tratamiento recuperable de ServiceFault en Configuración y cambio de idioma.
  Conserva valores confirmados y evita alertas tardías de una sesión anterior. Pasaron
  81 pruebas relacionadas y 29 tras el último ajuste; falta el fallo de BD manual en WPF.
- `301cb42`: tratamiento recuperable del chat al abrirlo, consultar historial y enviar.
  Conserva mensajes y borrador no confirmado; distingue historial no disponible de vacío.
  Logs con operación exacta y correlaciones. Pasaron 31 pruebas existentes; no demuestran
  por sí solas el nuevo escenario completo de fallo de BD durante el chat.
- `51aae04`: seis pruebas de recuperación de perfil con SQL LocalDB temporal y WCF local,
  registradas como TC-1079 a TC-1084 en Servidor y Servidor - Casos de Uso. Pasaron junto
  con las relacionadas: 13 de 13. Falta el recorrido con WPF y net.tcp reales.
- Las pruebas anteriores de cancelación de diálogos, imágenes e idioma y su registro en
  el anexo se conservan. Sus ejecuciones anteriores no verifican cambios posteriores.
- Siguen identificados dos avisos S3877 en Dispose de utilidades de pruebas. No se ha
  suprimido la regla ni modificado el estándar para ocultarlos.

### Secuencia aprobada: correcciones independientes

1. Pantallas y listas: implementado y comprobado manualmente por Pedro el 7 de diciembre.
   Confirmó el recorrido acordado de carga, servidor apagado y reapertura de pantallas.
   Al reabrir menú, unión, observación e historial se recuperan las filas desde
   los clientes existentes antes de consultar. Amigos conserva su panel y presenta
   presencia desconocida sin canal; clasificación mantiene sus filas ante fallos.
   Una desconexión no confirma listas vacías. La copia de clasificación se renueva al
   cambiar de sesión, sin modificar todavía la detección de sesiones inválidas.
   Verificación: 120 pruebas relacionadas aprobadas, incluidas cuatro nuevas de reapertura,
   en `obj/ScreenRecoveryReview/retained-screens.trx`; compilación Release correcta.
2. Botones, preferencias y mensajes: implementados en un bloque independiente; los límites
   de comprobación visual y las ejecuciones disponibles se detallan a continuación.
   Cambiar nombre ya no exige cargar estadísticas; confirma la escritura antes de cambiar
   la sesión local. Ver estadísticas permite reconsultar el perfil sin datos previos.
   Desactivación conserva confirmaciones y disponibilidad tras errores; se impiden acciones
   concurrentes y las no autorizadas. Preferencias reutiliza su copia confirmada y mantiene
   los valores anteriores ante guardado fallido. Pedro confirmó el resto del comportamiento
   y rechazó el botón adicional de recarga: se retiró, junto con su propiedad y recursos.
   Se consulta al entrar y se reintenta con NetworkRecovered mientras la pantalla y sesión
   sigan vigentes. La suscripción se retira al salir y no se crean temporizadores nuevos.
   Un fallo exclusivo de BD no dispara ese evento; volver a entrar permite reintentar.
   Sin copia previa, los ajustes quedan protegidos y se explica cómo reintentar. Un fallo
   al descargar el fondo no invalida las preferencias que sí se confirmaron.
   Compilación Release con advertencias tratadas como errores correcta y 128 pruebas
   relacionadas aprobadas en `obj/ProfilePreferenceRetry/profile-preference-retry-final.trx`.
   Incluye reintentos, estado confirmado, controles WPF, cancelaciones y desactivación.
   Tras retirar el botón pasaron 71 pruebas relacionadas con preferencias, idioma y
   heartbeat, incluidas recuperación con pantalla abierta y ausencia de recarga al salir,
   en `obj/ProfilePreferenceRetry/preferences-network-recovery.trx`. Compilación correcta.
   Falta comprobar visualmente este último ajuste de recuperación automática, manteniendo
   el mismo proceso de servidor; el reinicio y la sesión inválida pertenecen al bloque 3.
   Mensajes de consultas revisados en español e inglés: historial y repetición tienen
   textos específicos de indisponibilidad; las listas de partidas también. Se retiraron
   instrucciones de actualizar donde no existe ese botón y se distingue ServiceUnavailable
   de ServiceFault y rechazos de negocio. Se revisaron además los textos compartidos de
   clasificación, perfil/estadísticas, preferencias y amistades. No se afirma que una
   consulta fallida confirme ausencia de datos ni que un guardado desconocido no ocurrió.
   Compilación correcta, recursos XML válidos sin claves duplicadas y 39 pruebas relacionadas
   aprobadas en `obj/QueryMessagesReview/query-failure-messages.trx`. Falta comprobar
   visualmente los nuevos mensajes; no equivale a revisión completa de todos los textos.
3. Reinicio del servidor y sesión inválida: implementado y comprobado manualmente por
   Pedro el 7 de diciembre; se conserva como commit independiente. Sin respuesta del servidor se conserva la sesión. InvalidSession explícito
   del heartbeat o SessionFault equivalente en los clientes inicia la invalidación central.
   Se comprueba el token antes y después de encolar en el dispatcher: respuestas antiguas
   no cierran una sesión nueva. Se limpian estado y canales; MainWindow vuelve al login
   con un único aviso. Los rechazos de recuperación de canales usan el mismo flujo.
   Los logs indican rechazo de sesión y limpieza, sin registrar el token ni atribuir un
   reinicio que el cliente no puede demostrar. No cambian contratos ni intervalos.
   La limpieza compartida también evita reiniciar el heartbeat al cerrar la aplicación.
   Verificación: compilación Release correcta y 162 pruebas relacionadas aprobadas en
   `obj/SessionInvalidationReview/session-invalidation-integration.trx`. Las pruebas WPF
   verifican navegación al login, un solo aviso, conservación sin conexión, descarte de
   clientes y protección ante respuestas tardías. Tras ampliar la comprobación de limpieza,
   las 10 pruebas específicas pasan en `obj/SessionInvalidationReview/session-navigation-final.trx`,
   incluida la inutilización del canal anterior. Un host WCF comprueba el aviso de
   rechazo desde perfil en `obj/SessionInvalidationReview/session-invalidation.trx`.
   Pedro confirmó el funcionamiento del recorrido manual acordado con reinicio del servidor.
   Las pruebas automatizadas complementan esa comprobación y conservan los límites indicados.

El bloque de pantallas y listas está subido en `fff5ca5`; botones, preferencias y mensajes
están en `8d4b94a`. La invalidación de sesión se conserva como tercer commit independiente.

### Reorganización de Client.Communication

La invalidación de sesión está subida en `1111da1` y fue comprobada manualmente por Pedro.
El siguiente alcance reorganiza los archivos existentes por funcionalidad y alinea sus
namespaces: Accounts, Authentication, Chat, Friendships, Leaderboards, Matches, Preferences
y Profiles. Infrastructure reúne canales, llamadas remotas, fábrica y diagnóstico común;
Configuration y Properties conservan su finalidad. Services deja de existir en este proyecto.

Se actualizaron referencias de Presentation y Client.Tests. El proxy generado permanece
intacto y no se modificaron contratos ni lógica de operaciones. Una comparación mecánica
de 183 fuentes confirmó cuerpos equivalentes, descontando namespaces, imports y referencias
de tipos calificadas. Compilación Release correcta. El análisis de estilo detectó un import
innecesario de las pruebas, corregido. La suite completa del cliente pasó: 659 de 659,
sin casos omitidos, en `obj/CommunicationReorg/communication-feature-folders.trx`.
Los imports se ordenaron con System primero y alias al final. Se movieron 22 archivos,
sin cambiar los cuerpos de operaciones ni modificar el servidor. La reorganización se
entrega en un commit independiente del cambio funcional de invalidación.

### Vigencia de sesiones y protección de partidas

Decisión aprobada: la sesión dura una hora. Los participantes de partidas en curso,
incluidos invitados y partidas contra el sistema, quedan protegidos del vencimiento
por antigüedad. Al terminar la partida reciben una nueva hora desde la finalización,
aunque la sincronización con BD esté pendiente. Esperar en el lobby u observar no
concede protección. Los heartbeats no renuevan la vigencia. Cerrar sesión y revocar
una cuenta siguen siendo efectivos; no cambian los 30 segundos de reconexión ni los
turnos. Encadenar partidas puede mantener abierta la sesión indefinidamente.

SessionStore conserva la vigencia y los identificadores de partidas que protegen cada
sesión. Gameplay registra la protección al comenzar y comunica las transiciones al
finalizar, sin contratos WCF nuevos ni dependencia desde Accounts hacia Matches.
Compilación Release con advertencias tratadas como errores correcta. Pasaron 175 pruebas
relacionadas de sesiones, gameplay y presencia, incluidas 24 nuevas, en
`obj/SessionLifetime/session-lifetime-final.trx`. Comprueban protección, renovación,
exclusión de observadores, revocación y finalización por jugada, inactividad y abandono.
Pedro comprobó manualmente con vigencia temporal de un minuto que la sesión vence fuera
de partidas y permanece válida mientras juega. Se retiró el ajuste temporal: la vigencia
definitiva vuelve a una hora. El aviso del cliente indica que la sesión finalizó y pide
iniciar sesión nuevamente, sin atribuir una causa que el contrato no distingue.

Los logs de apertura identifican el vencimiento inicial. Cada renovación confirmada
registra cuenta o invitado saneado, partida y nueva fecha UTC, sin tokens ni correos;
repetir la finalización no duplica el aviso. El vencimiento efectivo conserva su evento.
Compilación Release correcta y 97 pruebas de sesiones aprobadas, incluidas siete nuevas,
en `obj/SessionLifetime/session-renewal-logging-final.trx`. Revisión propia del alcance.

### Siguiente bloque

1. Reapertura de las listas para unirse, observables e historial con servidor apagado:
   comprobada manualmente por Pedro. Las tres conservan filas ante error y reemplazan
   datos solo ante éxito; una respuesta correcta vacía sí elimina las filas anteriores.
   El historial vacío requiere una consulta confirmada. Pasaron 60 pruebas relacionadas,
   incluidas once ejecuciones nuevas (cinco previas y seis de unión autenticada/invitada),
   en `obj/MatchListsReview/match-lists-expanded-final.trx`. Compilación Release con
   advertencias tratadas como errores correcta. Los hosts WCF comprueban rechazo,
   ServiceFault y respuesta vacía; no simulan caída real de SQL ni inspección visual.
2. Configuración y chat ante caída y recuperación de BD: comprobados manualmente.
   Bloque cerrado para los recorridos descritos; se revisaron mensajes y logs reales.
   Pedro comprobó que Configuración conserva el valor confirmado y muestra la alerta
   recuperable al intentar guardar sin BD. Los logs reales enlazan ChangePieceStyle con
   UpdatePlayerPreferences, y LoadPreferences con GetPlayerPreferences, mediante las
   mismas correlaciones; el servidor registra fallos al abrir la conexión SQL.
   Pedro confirmó que al restaurar SQL, manteniendo cliente y servidor abiertos, se
   recuperó el funcionamiento. Configuración queda comprobada.
   Pedro comprobó chat con dos cuentas: envío normal, alertas recuperables sin SQL,
   conservación del borrador y conversación, ausencia de los intentos fallidos al restaurar
   SQL y envío correcto al reintentar. Los cinco fallos de SendChatMessage coinciden entre
   cliente y servidor por correlación, con excepciones de acceso SQL. La recuperación
   del envío fue observada manualmente; no se añade un log por cada mensaje enviado.
   Se acortó el aviso en ambos idiomas, manteniendo «no pudimos confirmar» y la referencia.
   Esta prueba no garantiza ausencia de duplicados ante una confirmación perdida después
   del commit; no se modifica el protocolo ni se añade reenvío automático.
   FailureDiagnostics añade «The database operation could not be completed.» al encontrar
   una SqlException, conservando el mismo registro y su detalle técnico, sin cambios en el
   cliente. Compilación Release correcta; 28 pruebas existentes de diagnóstico, formato
   seguro y manejo de errores aprobadas en
   `obj/SessionLifetime/database-diagnostic-message.trx`. Revisión propia del ajuste;
   Pedro comprobó el texto nuevo con un fallo SQL real y confirmó su funcionamiento.
3. Contrastar todos los flujos principales, alternos y de excepción de los CU con pruebas
   existentes y evidencia manual. Identificar los ausentes antes de implementar pruebas.
   Cubrir las brechas automatizables y registrar en el anexo solo resultados ejecutados.
4. Revisar SonarCloud del commit vigente y cubrir código relevante sin pruebas. La cobertura
   por líneas y el quality gate no demuestran cobertura funcional de todos los flujos.

Para casos de mal uso, revisar primero el comportamiento actual y comprobarlo manualmente
cuando corresponda. No crear una prueba de sistema para cada escenario por defecto.
Mantener las pruebas existentes y decidir nuevas pruebas por riesgo y repetibilidad.
No esperar a SonarCloud durante el desarrollo; consultar el resultado posteriormente.

Arranque sin BD: se mantiene el rechazo controlado si no puede completarse la preparación.
El log `server-20261207_001.log` identificó un fallo SQL de CancelInterruptedMatches y
dos cancelaciones esperadas del correo, que se iniciaba antes de preparar la BD.
Cambio aprobado e implementado: Program cancela partidas anteriores y ejecuta WarmUp
antes de crear workers; el catch conserva la excepción y registra StartupOperation.
EmailDeliveryWorker espera a sus consumidores y registra una sola parada sin adjuntar
la cancelación esperada. Los fallos reales de envío y los fatales conservan su tratamiento.
Compilación Release correcta y 49 pruebas relacionadas aprobadas, incluidas cuatro nuevas,
en `obj/StartupReview/startup-email-shutdown.trx`. Una ejecución del servidor real con
conexión aislada a un puerto local sin SQL terminó con código 1, un solo fallo de arranque,
operación CancelInterruptedMatches y diagnóstico de BD, sin pilas de cancelación ni
mensajes de cierre del correo. Evidencia en `obj/StartupReview/unavailable-database-stdout.log`.
Revisión propia del alcance. Pedro confirmó la prueba manual sin SQL Server; la última
ejecución en `server-20261207_001.log`, a las 01:51 UTC del 8 de diciembre, registra un
solo fallo de arranque en CancelInterruptedMatches, sin paradas del correo ni pilas de
cancelación. Punto cerrado con esa evidencia y las pruebas de cierre del correo.

### Revisión de autenticación y cuentas

Primera revisión de CU-01, CU-02, CU-05, CU-10 y CU-28 en la primera entrega, junto con
login, cierre e invalidación de sesión. Perfil y cambio de nombre se revisan en el bloque siguiente.
Pasaron 241 pruebas existentes del servidor (aplicación, contratos y WCF local con dobles)
y 116 del cliente (ViewModels, diálogos y transporte local), sin BD de trabajo ni SMTP real.
Evidencia: `obj/AccountsReview/accounts-functional-review.trx` y
`obj/AccountsReview/client-accounts-functional-review.trx`. No se ejecutaron en esta pasada
las pruebas de repositorios SQL ni se verificó cada flujo completo en WPF contra SQL real.

Hallazgo por inspección: SaveVerifiedAccount guarda la imagen antes de CreateAccount;
una excepción puede dejar un archivo residual, pero no demuestra que la cuenta no se haya
guardado: podría fallar la confirmación del commit. Perfil y preferencias ya conservan
las imágenes ante ese resultado incierto. No borrar automáticamente el archivo por una
excepción. El test existente cubre UsernameUnavailable y elimina la imagen; el de WCF
comprueba el ServiceFault técnico, sin verificar la conservación del archivo.
Criterio aprobado y aplicado: preparar datos y hash antes de guardar la imagen; conservar
la distinción entre éxito, rechazo e incertidumbre. Se reutilizaron los dobles existentes
para verificar que la excepción original se propaga y que la imagen guardada no se elimina.
Compilación Release correcta; 22 pruebas de registro y su límite WCF aprobadas, incluidas
dos nuevas, en `obj/AccountsReview/registration-image-preservation.trx`. Revisión propia.
No se introduce reconciliación ni se declara limpieza completa ante resultados inciertos.
Este alcance queda cerrado; los demás pendientes de autenticación continúan abiertos.

Discrepancias documentales: CU-02 aún separa código y contraseña y revela la inexistencia
de una cuenta; el cliente ya usa un formulario conjunto y respuesta no reveladora.
Los CU de correo describen aviso inmediato de fallo, pero el envío aprobado usa cola
asíncrona. Los CU continúan pendientes de actualización autorizada. El catálogo incorpora
ahora RateLimitExceeded para login; su implementación y comprobaciones se describen abajo.
La política de cuentas desactivadas quedó acordada y verificada; otros datos malformados
continúan pendientes según el alcance descrito abajo.
Revisión propia: estas ejecuciones no demuestran cobertura total de todos los flujos.

Coordinación con César: los cambios integrados incorporan constantes y soporte de
persistencia para Inconclusive/NO_CONTEST y la migración
`20261207_GameMatchInconclusiveStatus.sql`, pero todavía no implementan esa regla de
finalización. Pedro indicó no aplicar la migración ni modificar ese comportamiento
por ahora. Mantenerlo separado de la revisión de autenticación y confirmar con César
la implementación completa antes de retomarlo.

### Revisión de perfil y cambio de nombre

CU-03 y CU-04 contrastados con cliente, servidor y pruebas existentes. Pasaron 95 pruebas
del servidor y 29 del cliente; no equivalen a cobertura completa de todos sus flujos.
Primer bloque aprobado e implementado en servidor: tras guardar correctamente el nombre,
PlayerProfileApplicationService llama a SessionStore.UpdateAccountUsername. Se actualizan
las sesiones de esa cuenta bajo el bloqueo de memoria existente, sin cambiar tokens,
vencimientos ni actividad. Username admite modificación interna como ExpiresAtUtc; los
participantes nuevos copian el nombre actualizado y los ya creados conservan su nombre.
La comprobación de ocupación incluye cuentas desactivadas, conservando transacción y
restricción única SQL. Rechazos y excepciones no modifican el nombre de las sesiones.
Compilación Release correcta y 150 pruebas relacionadas aprobadas en
`obj/ProfileReview/profile-session-username.trx`; después se amplió la prueba de vencimientos
distintos para dos sesiones y pasaron los 17 casos de cambio de nombre en
`obj/ProfileReview/profile-username-expirations.trx`. Revisión propia; Pedro confirmó el
cambio de nombre y la creación posterior de una partida con la misma sesión.
Tras esa comprobación se retiró el nombre del log de éxito: conserva únicamente AccountId.
El servidor y el cliente rechazan el nombre actual después de quitar espacios exteriores
e ignorar mayúsculas, según la decisión de Pedro. Se conserva InvalidUsername en WCF,
ampliando su definición en el catálogo; el cliente distingue localmente Unchanged y
muestra «Escribe un nombre distinto al actual» sin enviar la solicitud.
Compilaciones correctas: 66 pruebas del servidor y 43 del cliente aprobadas en
`obj/ProfileReview/username-unchanged-server.trx` y
`obj/ProfileReview/username-unchanged-client.trx`. Incluyen privacidad del log y variantes
del mismo nombre. Revisión propia; Pedro confirmó manualmente ambos ajustes y cerró este
bloque. `server-20261208.log` registra el cambio de la cuenta 7 a las 23:54:08 UTC sin
incluir el nombre, seguido de la creación de la partida 10119 y cierre normal de sesión.
El rechazo local del mismo nombre está confirmado por Pedro; no requiere un log servidor
porque el cliente no envía esa solicitud. El resto de ajustes del diálogo continúa pendiente.
Estas pruebas no verifican el orden de dos cambios de nombre simultáneos sobre la misma
cuenta ni la apertura concurrente de una sesión durante el cambio.
Bloque del diálogo implementado: UsernameUnavailable vuelve a abrir la captura conservando
el texto ingresado. Fallos de conexión usan el mensaje propio de cambio de nombre; los
ServiceFault conservan su diagnóstico y correlación mediante ClientErrorHandler, con un
mensaje específico. No se afirma que la BD mantuvo el nombre anterior cuando falta la
confirmación; se conserva en pantalla el último nombre confirmado y se indica consultar
el perfil antes de reintentar. No se reenvía automáticamente una modificación incierta.
Compilación Debug correcta y 39 pruebas de perfil aprobadas en
`obj/ProfileReview/username-dialog-recovery.trx`, incluidas seis nuevas de diálogo ocupado,
mensajes en ambos idiomas y fallo de respuesta después de guardar en el servidor simulado.
Revisión propia del ajuste; Pedro confirmó la prueba manual. El log servidor registra
UsernameUnavailable a las 00:15:03 UTC del 9 de diciembre y cambios confirmados sin nombre
a las 00:15:12 y 00:15:16. El log cliente registra la desconexión de ChangeUsername a las
00:15:33 UTC. Esta evidencia manual cubre ocupación, éxito y falta de conexión; el resultado
incierto después de guardar está cubierto por el servidor simulado de las pruebas.
CU-04 FA-03 exige volver a la captura tras nombre ocupado. FE-02 debe precisarse en una
actualización documental autorizada: conservar en pantalla el último nombre confirmado
no garantiza que SQL mantuvo el anterior si se perdió la confirmación. No se editó el CU.
Sin cambios WCF ni de servidor en este bloque de interfaz. Pedro dio el punto por cerrado.

### Incidencia con servidor apagado

El log real identificó un cierre por OperationCanceledException durante LoadFriends
al cargar el menú. La cancelación interna de la suscripción no se convertía en un estado
recuperable. Se corrigió únicamente ese límite de suscripción, sin ampliar los catches
globales. La cancelación se diagnostica en Debug; los fallos de conexión conservan su
tratamiento y diagnóstico de transporte existentes.

También se corrigió AvailableMatchesPage: comprobaba solo excepciones e ignoraba el
estado devuelto por StartCatalog. Ahora muestra el rechazo o indisponibilidad y detiene
las consultas si no se confirmó la apertura. No presenta una lista vacía como respuesta
válida ni continúa automáticamente con consultas de unión y observación tras ese fallo.

Verificación: compilación Release con advertencias tratadas como errores correcta;
23 pruebas relacionadas aprobadas en `obj/OfflineReview/offline-catalog-final.trx`,
incluidas tres nuevas sobre cancelación y endpoints locales sin servidor. La regresión
reproduce cancelación con una consulta WCF pendiente. Falta repetir manualmente el
recorrido reportado con el servidor real apagado y los ejecutables recién compilados.
La reapertura sin conexión fue confirmada por Pedro al cerrar el bloque de pantallas;
esto no verifica todavía la recuperación de sesión tras reiniciar el servidor.

### Revisión de otras consultas del cliente

Inspección de conservación de datos, no certificación de todos sus flujos:

- Clasificación, amigos, solicitudes, búsqueda de jugadores, perfil y movimientos del
  espectador actualizan sus datos confirmados ante éxito. No se encontró en esos puntos
  el mismo reemplazo por una lista vacía ante error. Vaciar la búsqueda al borrar el texto
  y limpiar los datos al cerrar sesión son acciones intencionales que deben conservarse.
- Corregido en el alcance actual: amigos mantiene el panel y las filas confirmadas ante
  indisponibilidad. Cuando el canal no está conectado, la presencia se muestra desconocida,
  sin indicadores verdes antiguos. La reconexión vuelve a presentar la presencia confirmada.
  Clasificación ya no desconecta sus filas al recibir un rechazo de consulta.
- Búsqueda y solicitudes conservan sus entradas y ocultan los mensajes de vacío antes de
  consultar. Los fallos técnicos identifican FindPlayers y LoadPendingRequests en los logs,
  con mensajes específicos; búsqueda advierte que los datos pueden ser de otro criterio.
  Se mantienen las limpiezas al cerrar sesión y no se muestran alertas de sesiones previas.
- Verificación del alcance social: compilación Release con advertencias tratadas como
  errores correcta y 52 pruebas relacionadas aprobadas, incluidas tres nuevas sobre
  conservación y presencia desconocida/recuperada. Evidencia en
  `obj/SocialListsReview/retained-social-lists-final.trx`. Pedro confirmó visualmente la
  conservación al reabrir sin conexión. La sesión tras reiniciar el servidor sigue pendiente.
- No extender la conservación a otra cuenta, sesión o entidad: las limpiezas por cambio de
  identidad y los valores predeterminados de imágenes tienen responsabilidades diferentes.

### Orden de cierre

1. Contrastar los casos de uso con lo implementado y acordar con César los archivos compartidos.
   Identificar funcionalidad ausente o rota antes de dedicar el cierre solo a una métrica.
2. Revisar primero los casos de mal uso y fallos de infraestructura descritos abajo. Corregir
   los defectos y verificar el estándar en cada alcance, con evidencia reproducible.
3. Completar las pruebas y revisar excepciones y logs. Continuar la cobertura y emitir el
   informe de SonarCloud del commit final; el gate no sustituye las pruebas funcionales.
4. Consolidar los entregables vigentes en un documento y ensayar la defensa individual.
   Comprobar cada pendiente anterior antes de marcar el plan como terminado.

### Indicaciones adicionales de la revisión académica

- Primera comprobación manual: arranque y recorridos con BD vacía en un entorno desechable.
  Definir si «BD en cero» significa esquema vacío de datos o instalación desde cero, verificar
  migraciones y datos mínimos necesarios, y registrar el resultado sin borrar la BD de trabajo.
- Probar también un esquema instalado con tablas sin datos y una BD con datos malformados
  o inconsistentes. Preparar los casos en una copia desechable y comprobar el diagnóstico
  del servidor, la respuesta del cliente y que no se produzcan escrituras parciales indebidas.
- Incluir modificación de paquetes en la red y suplantación de identidad (spoofing) en un
  entorno de prueba autorizado. Precisar qué identidad se suplanta y qué protección ofrece
  la configuración WCF efectiva; registrar las limitaciones sin presuponer cifrado o
  autenticación de transporte. Comprobar autorización por sesión y manejo de mensajes inválidos.
- Probar indisponibilidad de BD y red, configuración e IP inválidas, permisos denegados y
  fallos del sistema operativo o filesystem. Incluir entradas truncadas, typos y contraseñas
  débiles. Revisar las consultas y validaciones frente a inyecciones.
- Documentar los casos por funcionalidad: precondiciones, postcondiciones, procedimiento,
  resultado esperado y obtenido, flujo normal, al menos tres flujos alternos y todos los
  flujos de excepción aplicables. Relacionarlos con las pruebas automatizadas y manuales.
- Revisar permisos efectivos del usuario de persistencia en SQL y los permisos del filesystem.
  Verificar mecanismos explícitos de protección de secretos, distinguir hash de contraseñas
  de cifrado de secretos recuperables y comprobar la protección de las claves necesarias.
- Ante errores, los mensajes mostrados y los logs deben ser descriptivos y consistentes
  con la situación observada. Distinguir rechazos de validación o negocio de fallos de
  comunicación o infraestructura, sin atribuir una causa que todavía no se conoce.
  El cliente debe explicar qué operación no pudo completarse y qué puede hacer el usuario,
  sin detalles técnicos ni afirmaciones de éxito no confirmado. Los logs deben identificar
  la operación y conservar causa técnica sanitizada, severidad y correlación coherentes.
  «Todo el detalle» no autoriza a registrar credenciales, tokens ni información sensible.
- Revisar guardas de constructores y cuándo corresponde ArgumentNullException,
  ArgumentException o ArgumentOutOfRangeException. Justificar constantes y DRY frente a
  nameof. El estándar está congelado: no modificarlo como parte de esta revisión.
- Revisar agrupamiento semántico de parámetros y documentación de contratos públicos.
  Eliminar comentarios innecesarios y justificar los patrones retirados, sin añadir clases
  o intermediarios para cumplir métricas. Mantener el estándar agnóstico al proyecto y con
  prácticas justificadas; aclarar la nota «sin reglas» antes de convertirla en una instrucción.
- La consolidación documental debe incluir requisitos, modelo de dominio, casos de uso,
  prototipos y diagramas vigentes. Justificar los frameworks frente a las restricciones,
  incorporar seguridad y pruebas y adjuntar el informe de análisis estático.
- El documento integrado necesita portada, índice, introducción a la problemática y
  referencias finales. El despliegue va en anexos; cada figura debe tener pie y referencia
  desde el texto. Acordar con César el documento de destino y la responsabilidad de edición.
- Incorporar conclusiones del equipo y conclusiones individuales con lecciones aprendidas,
  incluido el uso de IA. Declarar explícitamente en qué apartados y actividades se utilizó.
- Evidenciar actividad real del repositorio desde el inicio, diversidad de cambios y
  contribución de cada integrante. No asignar porcentajes sin contrastarlos con el trabajo.
- Ensayar sin IA: cada integrante debe localizar el código, explicar los flujos, modificarlo
  manualmente y justificar sus decisiones. Preparar también los fallos y su recorrido al log.
  La comprensión pendiente de ejercitar no se considera demostrada por una prueba que pasa.
- Condiciones señaladas como excluyentes: proyecto incompleto, incumplimientos del estándar,
  código que no pueda explicarse, duplicación, complejidad excesiva y clases innecesarias.

## Puntos nuevos de la revisión 8 del 4 de diciembre de 2026

Se añaden al plan existente sin sustituir pendientes ni modificar su orden. Los casos de
fallos de BD y red, las pruebas pendientes y la revisión de logs ya estaban contemplados;
las siguientes precisiones amplían esos puntos.

- Aclarar la nueva regla de cancelación sin estadísticas ante fallos de red, frente al
  abandono por vencimiento de los 30 segundos que existe actualmente. Definir qué ocurre
  si se desconecta un jugador, ambos o el servidor, y distinguirlo del abandono voluntario.
  No cambiar la implementación hasta acordar esos escenarios.
- Comprobar la sustitución de una BD por otra con el mismo nombre mientras el servidor
  continúa ejecutándose. Incluir recuperación de una operación autenticada después de
  bajar y restablecer la BD, además de los casos de ausencia de esquema y datos ya previstos.
- Revisar el nivel Critical solicitado para los escenarios de configuración y permisos,
  y la consistencia del diagnóstico de login y registro. Conservar stacktrace y una causa
  descriptiva sanitizada sin revelar la estructura interna de la BD.
- Verificar que el cliente avise cuando detecte la pérdida del heartbeat y que no queden
  canales obsoletos en las distintas variantes de corte de red.
- Permitir un nuevo intento de conexión al realizar una operación después de agotarse la
  recuperación automática, respetando la vigencia de la sesión y el estado de la partida.

- Revisar las advertencias de compilación, estilo del IDE y Sonar en el código propio, incluidas las observadas en MatchRepository. Corregirlas conforme al estándar y las responsabilidades del método; no ocultarlas ni dividir código solo para reducir una métrica.

## Criterios adicionales de entrega final

Fuente: apartado «Para entrega final» de las observaciones académicas, revisado el 7 de
diciembre. Estos criterios completan los requisitos documentales y funcionales anteriores.

- Comprobar que el documento integrado contiene las versiones finales de cada elemento
  solicitado. Añadir a la comprobación explícita el diagrama de clases y el modelo de BD,
  además de los diagramas y contenidos ya incluidos en el plan. No considerar completo un
  apartado solo porque existe su título o un enlace.
- Verificar la correspondencia de esos modelos con el código y las migraciones que se
  entregarán. Mantener las figuras en anexos con pie y referencia desde el texto, según
  la organización acordada para el documento.
- Demostrar cliente y servidor en máquinas distintas dentro de la misma red, con la
  configuración de entrega y recorridos representativos. Registrar condiciones, resultado
  y commit probado; las pruebas locales en un solo equipo no sustituyen esta comprobación.
- Entregar el proyecto funcional junto con pruebas reproducibles que evidencien sus casos
  de uso. Cerrar el reporte de pruebas con resultados realmente obtenidos y generar el
  reporte de análisis de código del estado final, sin presentar evidencias anteriores como
  verificación de cambios posteriores.

## Prioridad inmediata del cliente

El guardado del idioma y su recuperación al iniciar sesión están comprobados manualmente.

1. Completar la revisión transversal del cliente ya migrado: responsabilidades, estados,
   excepciones y consumo de contratos. Preferencias completas ya están implementadas.
2. Justificar matemáticamente todos los temporizadores y plazos del cliente y del servidor frente
   a las configuraciones efectivas de WCF. Inventariar intervalos, timeouts, duración de operaciones,
   concurrencia y origen de cada plazo; explicitar supuestos de latencia y márgenes. Contrastar el
   cálculo con pruebas y modificar o recalcular los valores que no cumplan el comportamiento acordado.
3. Al finalizar las migraciones, revisar todas las pruebas de cliente y servidor: uniformar
   su estructura atómica y nombrado según el estándar y las observaciones académicas,
   identificar y cubrir los flujos importantes, incluidos fallos y recuperación, y comprobar
   su ejecución individual en Visual Studio. Las pruebas actuales siguen pendientes de esta
   revisión aunque estén pasando; evitar reorganizarlas parcialmente durante cada migración.
   En un paso posterior, documentar todas las pruebas existentes, qué comportamiento verifica
   cada una y su nivel; validar la cobertura real por flujo e identificar los escenarios ausentes.
   Criterio confirmado el 3 de diciembre: preferir una sola aserción por prueba. Permitir varias
   únicamente en casos excepcionales que comprueben el mismo resultado y cuya separación
   introduzca preparación realmente redundante. Revisar también las pruebas heredadas con
   este criterio, compatible con la sección 9.4; conservar la atomicidad como prioridad.

4. Revisar qué se registra en los logs, por qué y con qué nivel. Durante una partida,
   registrar la pérdida de conexión, los intentos de recuperación, la reconexión lograda
   y el vencimiento de la ventana de 30 segundos. Distinguir cierre voluntario de corte
   inesperado, correlacionar los eventos sin tokens ni contenido del chat y evitar
   mensajes repetidos en cada tick.
5. Generalizar los límites recuperables de las operaciones remotas del cliente: registrar
   e informar los fallos sin cerrar la aplicación, restaurar controles y conservar el
   estado confirmado. Mantener el cierre global para errores no recuperados.

6. Reparar el pipeline de SonarCloud: Pedro reportó que volvió a fallar. Revisar el error
   de la ejecución vigente cuando corresponda este bloque, recuperar el análisis y la
   publicación de cobertura, y después continuar con el quality gate y las exclusiones
   de código generado. No esperar sus ejecuciones durante el desarrollo. La revisión
   general de las pruebas sigue pendiente; los resultados actuales no la sustituyen.

La verificación debe cubrir gameplay/MVVM, rival automático e inactividad, reconexión de 30 segundos,
chat (muteo y límite de mensajes), idioma persistente, cierre de sesión, clasificación de excepciones
y registros sin datos sensibles. Incluir fallos durante la reconexión y al escribir los logs.

7. Revisar declaraciones duplicadas entre capas, incluidas constantes y límites.
   Distinguir valores que representan una misma regla de aquellos con responsabilidades
   independientes. Diseñar su ubicación y forma de reutilización antes de modificar código,
   evitando dependencias entre capas o abstracciones creadas solo para compartir literales.

8. Revisar las decisiones acordadas durante el desarrollo y documentar las que todavía
   no estén registradas en el diseño. Contrastar los acuerdos con la implementación vigente,
   confirmar con el equipo cualquier discrepancia y actualizar los documentos correspondientes
   con su justificación, sin duplicar información ni presentar pendientes como decisiones aprobadas.

9. Revisar el código contra el estándar congelado y las convenciones acordadas, incluidos
   nombrado y métodos con complejidad mayor que 10. Corregir por responsabilidad sin crear
   intermediarios para reducir la métrica. Contrastar los umbrales locales con Sonar.
   Cualquier discrepancia documental se comunica; no autoriza editar el estándar.

Tras cerrar la revisión de pruebas, continuar en este orden:

1. Recorrer todos los flujos del cliente y revisar el manejo de excepciones: propagación,
   recuperación, mensajes al usuario y registros; comprobar que no se oculten fallos.
2. Revisar la consistencia de todo el código del cliente frente al estándar y al diseño
   acordado, incluyendo responsabilidades de Page, ViewModel y Client, nombrado y duplicación.
3. Antes de cerrar el proyecto, realizar una revisión total del código propio del servidor
   y del cliente contra todas las secciones aplicables del estándar y las convenciones
   acordadas. Incluir pruebas y utilidades; los analizadores complementan la inspección,
   pero no sustituyen las revisiones de cada alcance ni demuestran por sí solos cumplimiento.

Las confirmaciones manuales anteriores corresponden a sus alcances concretos; no cierran
los nuevos escenarios de fallo de Configuración y chat indicados al inicio.

## Pendientes anteriores por contrastar

La lista conserva asuntos acordados anteriormente; no significa que todos sigan sin
implementar. Antes de actuar, contrastar código, pruebas y confirmaciones del equipo.
La apertura del código de login debe esperar credenciales válidas, pero no al correo.

### Comprobación manual y nuevos pendientes

Pedro confirmó correctamente todos los recorridos manuales pendientes de los alcances
recientes, incluido el cierre de registro y operaciones de cuenta. Los puntos siguientes
son mejoras o defectos pendientes; no forman parte de esa comprobación satisfactoria.

- Diseñar un heartbeat ligero para mantener y comprobar el canal de gameplay sin solicitar
  el estado completo de la partida en cada comprobación. Conservar la recuperación del
  estado al reconectar y las reglas de presencia y abandono; justificar los plazos frente
  a WCF y validar cualquier cambio contractual antes de implementarlo.
- Corregir la demora al crear una partida por invitación: actualmente se espera al envío
  del correo. Diseñar la respuesta de la interfaz y el tratamiento de fallos sin presentar
  como confirmada una invitación que el servidor todavía no ha aceptado.
- Revisar el idioma de los correos y el idioma con el que abre la aplicación, contrastando
  la preferencia persistida y la cultura seleccionada. Definir la fuente de cada idioma.
- Hacer que la clasificación aproveche todo el espacio disponible del menú, incluido su
  contenido, de forma consistente con la lista de amigos.
- Mostrar un indicador de solicitudes de amistad nuevas o pendientes y mantenerlo coherente
  al consultar, recibir y resolver solicitudes.
- Reproducir y corregir el cierre de sesión y la cancelación de partida tras esperar mucho
  tiempo en la pantalla de configuración. Distinguir vencimiento de sesión, cierre del
  canal y expiración del lobby; revisar su relación con las partidas antes llamadas zombies.
- Localizar la presentación de invitados: usar Invitado en español y Guest en inglés,
  conservando el nombre elegido y sin alterar la identidad o el token de la sesión.
- Corregir el login para que la ventana del código se abra en cuanto el servidor valide
  usuario y contraseña, sin esperar a que termine el envío del correo. Con credenciales
  inválidas no debe abrirse. Esta decisión sustituye la apertura anticipada aprobada
  anteriormente para login. Diseñar la separación de validación y entrega del correo,
  incluyendo el tratamiento de fallos del envío, y validar el impacto contractual antes
  de implementarla.

### Autenticación y cuentas

- Política de registro con cuentas desactivadas cerrada: Pedro aprobó conservar reservados
  su correo y nombre de usuario, sin reactivación mediante un nuevo registro. La
  implementación existente ya consulta todas las cuentas en CheckRegistrationAvailability
  y vuelve a comprobar la unicidad al guardar, dentro de la transacción de registro.
  Devuelve EmailUnavailable o UsernameUnavailable; el cliente muestra el mensaje de dato
  ocupado. Si falla la disponibilidad inicial no se emite código ni se encola correo.
  No se cambió la política ni los contratos. Se ampliaron las pruebas SQL existentes
  con seis ejecuciones para cuentas desactivadas: disponibilidad, rechazo al guardar,
  ausencia de cuenta duplicada y conservación del estado DEACTIVATED.
  Compilación Release correcta y 45 pruebas relacionadas aprobadas en
  `obj/AccountsReview/deactivated-registration-policy.trx`, incluyendo SQL LocalDB temporal,
  aplicación y frontera WCF. Revisión propia de las pruebas; el agente no modificó cuentas
  de la base de trabajo. Pedro confirmó la prueba manual con correos de cuentas activa y
  desactivada. `server-20261208.log` registra ambos rechazos EmailUnavailable a las
  21:57:34 y 22:00:35 UTC, sin emisión de código ni correo para esas solicitudes.
  El acceso posterior de la cuenta 13 corresponde a una reactivación manual en BD,
  confirmada por Pedro; no fue consecuencia del registro. Punto cerrado.
  Rechazo inicial de registro con identidad ocupada: ahora registra un Warning con el
  motivo y correo enmascarado, indicando que no se emitió código ni se encoló correo.
  No consulta el estado de la cuenta ni duplica el registro del manejador global.
  Compilación Release correcta y 22 pruebas de registro y auditoría aprobadas en
  `obj/AccountsReview/registration-availability-logging.trx`, incluidas cuatro nuevas.
- Rate limiting de login implementado: cinco intentos de credenciales y cinco comprobaciones
  por minuto, más una emisión de código por minuto por cuenta. Las ventanas comienzan al
  registrar la primera operación admitida de cada tipo. LoginAttemptLimiter
  pertenece a Application y comparte la instancia entre llamadas del servicio; usa el
  IUtcClock del host y un lock corto sin acceso a BD ni correo dentro del bloqueo.
  Correo y nombre de una misma cuenta comparten AccountId. Para cuentas inexistentes se
  normaliza el identificador; los identificadores malformados comparten una entrada.
  Se admiten hasta 1024 identidades por operación para acotar memoria; si no hay espacio
  tras retirar entradas vencidas, se rechaza temporalmente hasta liberar una ventana.
  Los rechazos no prolongan la espera. Reiniciar el servidor reinicia este estado en RAM.
  Ajuste tras la prueba manual: agotar las comprobaciones también impide solicitar otro
  código mientras siga vigente esa ventana. La comprobación y el registro de solicitud
  ocurren bajo el mismo lock. El bloqueo de solicitudes no impide confirmar el último
  código válido si quedan comprobaciones disponibles. No se genera ni reemplaza un código
  ni se encola correo cuando se rechaza la solicitud por el bloqueo de comprobación.
  Tras validar credenciales, se consulta el código persistido y se reanuda el login si
  continúa vigente, no consumido ni invalidado y con intentos disponibles. Se devuelve
  su vencimiento original sin escribir, reenviar ni reemplazarlo, incluso tras el minuto
  de espera de emisión. Cancelar el diálogo no invalida ese código.
  Si no existe un código reutilizable, RecordCodeIssuance reserva atómicamente la única
  emisión del minuto antes de generar y guardar otro. El reenvío voluntario antes de que
  caduque un código requiere un flujo explícito distinto; volver al login no lo solicita.
  Una contraseña incorrecta no reserva emisión. Un fallo técnico durante la emisión
  conserva la espera, evitando repetir inmediatamente una operación con resultado incierto.
  Esta regla no altera los reintentos existentes del correo en segundo plano.
  Se conserva el máximo existente de cinco fallos por código; solicitar otro código no
  reinicia el contador temporal de comprobaciones. El quinto fallo acumulado devuelve
  ExpiredVerificationCode, incluso repartido entre distintas ventanas de un minuto.
  El código anterior continúa rechazado tras vencer el límite temporal; solo uno nuevo
  permite otro proceso. Inexistentes y consumidos siguen devolviendo InvalidVerificationCode.
  VerificationStatus.AttemptsExhausted es una causa interna para mapear al fault existente
  y distinguirla de Expired por tiempo en el mismo log. No se añade otro valor contractual.
  El mensaje localizado explica tiempo o intentos agotados y el cliente cierra su captura.
  La consulta de cuenta sigue necesitando
  BD: este control no sustituye una defensa general contra saturación o múltiples identidades.
  Catálogo y enum del proxy actualizados con SessionFailure.RateLimitExceeded a partir de
  metadatos generados, conservando las interfaces asíncronas existentes del cliente.
  El cliente muestra un aviso localizado de esperar hasta un minuto: no abre el código
  tras rechazo inicial y sale del ciclo de comprobación si el rechazo ocurre después.
  No cambia partidas ni sesiones abiertas. Rate limiting cerrado con la confirmación manual
  de Pedro. El último recorrido de `server-20261208.log` registra cuatro InvalidVerificationCode
  y el quinto ExpiredVerificationCode con causa AttemptsExhausted a las 18:01:19 UTC.
  Se contrastó también el solapamiento entre códigos: una solicitud rechazada por frecuencia
  no se compara ni incrementa fallos del código. Ambos límites son independientes.
  Cancelar y retomar reutiliza el código activo; el reenvío voluntario permanece separado.
  Compilaciones Release del servidor y Debug del cliente correctas. Pasaron 186 pruebas del
  servidor en `obj/AccountsReview/verification-lifetime-attempts-final.trx`, incluidas SQL
  LocalDB y WCF con fallos espaciados; y 25 del cliente en
  `obj/AccountsReview/expired-code-dialog.trx`, con cierre y mensajes en ambos idiomas.
  Las pruebas previas del limitador cubren concurrencia y capacidad acotada. Revisión propia
  del ajuste; estas comprobaciones no sustituyen la revisión total de estándar pendiente.
- Vencimiento de sesión implementado y comprobado en el bloque descrito arriba: una hora,
  protección en partidas y regreso al login ante InvalidSession. No equivale a haber probado
  manualmente el aviso desde cada pantalla; conservar esa comprobación en el cierre transversal.
- Recuperación ya muestra el texto no revelador en el formulario, cubierto en ambos idiomas
  por PasswordRecoveryDialogTests. No afirmar que el proveedor ya entregó el correo.
- Recuperación ya reúne código, nueva contraseña y confirmación en NewPasswordDialogWindow;
  ResetPassword los comprueba conjuntamente. Actualizar el CU cuando el equipo lo autorice.
- La opción de mostrar y ocultar contraseña ya usa PasswordInput en login, registro,
  recuperación, modificación y confirmación de contraseña actual. Contrastar las pruebas
  del control en el cierre general, sin volver a implementar esta funcionalidad.
- Las entradas de códigos ya usan CodeInput en los diálogos de verificación y recuperación;
  completar su contraste de pegado, teclado y CodeKind en la revisión general de controles.
- Correo almacenado validado por SessionApplicationService con EmailPolicy antes de emitir
  el código y antes de completar la sesión, incluida la segunda lectura posterior a verificar
  el código. Un dato inconsistente registra un único Error con AccountId y Field; el cliente
  conserva sus rechazos contractuales y no recibe datos internos. No se emite correo ni código
  cuando falla la validación inicial. Compilación Release correcta; 88 pruebas relacionadas
  aprobadas, incluidas 16 nuevas, en `obj/AccountsReview/stored-account-email.trx`.
  Se reutilizan los dobles; OnVerificationAttempt permite simular corrupción entre lecturas.
  Revisión propia del alcance. Pedro comprobó el caso real: el último log registra dos
  rechazos con AccountId y Field: EmailAddress, sin emitir código para esos intentos.
  Tras corregir el dato, se emitió el código, el proveedor aceptó el correo y se abrió y
  cerró la sesión correctamente. Validación del correo almacenado cerrada con esta evidencia.
- Identificador y nombre almacenados validados en el servidor: ValidateStoredAccount exige
  AccountId positivo y reutiliza UsernamePolicy, conservando la comprobación del correo.
  Se detiene en el primer campo inválido y registra un único diagnóstico, sin valores del
  nombre ni nuevos estados contractuales. Las comprobaciones se realizan antes de emitir
  código y en ambas lecturas al completar el login. El cliente conserva sus validaciones.
  Las pruebas de correo se agruparon con las de identidad en StoredAccountDataTests,
  reutilizando los dobles existentes y cubriendo cambios durante la verificación.
  Compilación Release correcta; 108 pruebas relacionadas aprobadas, incluidas 20 nuevas,
  en `obj/AccountsReview/stored-account-identity.trx`. Revisión propia del alcance.
  Alcance de implementación cerrado. Pedro reportó una comprobación manual; el último
  intento de `server-20261207_001.log` registra Field: EmailAddress para la cuenta 13.
  Esa evidencia confirma el rechazo del correo; las validaciones nuevas de identificador
  y nombre están comprobadas automáticamente, sin evidencia manual específica en ese log.
- Idioma almacenado inconsistente: respaldo aprobado a `en-US` para valores vacíos o no
  soportados. LocalePolicy comparte la regla entre login y preferencias; `es-MX` y `en-US`
  válidos se conservan. Las consultas no escriben ni modifican el objeto almacenado.
  Un guardado confirmado sí puede persistir el inglés efectivo junto con las preferencias;
  seleccionar español sigue guardando español. Warning incluye cuenta, campo e idioma
  efectivo, sin el valor inválido original. Los errores reales de recursos del cliente
  mantienen su tratamiento de error y no se ocultan mediante este respaldo.
  Compilación Release con advertencias como errores correcta; 192 pruebas relacionadas
  aprobadas, incluidas 22 nuevas, en `obj/AccountsReview/stored-locale-fallback-final.trx`.
  Revisión propia del alcance. Pedro confirmó la prueba manual; `server-20261208.log`
  registra el respaldo a inglés para la cuenta 7 al emitir el código, abrir la sesión y
  consultar preferencias, seguido de cierre normal. Punto cerrado.
- El estado activo y el formato del hash ya se comprueban; PasswordHasher también limita
  iteraciones y tamaños. Evitar duplicar esas validaciones; su diagnóstico técnico puede
  revisarse después para distinguir corrupción del hash de contraseña incorrecta.

### Interfaz y conexiones

- Corregir el texto vacío de partidas para observar: indicar que no hay partidas en curso,
  distinguiendo lista vacía de funcionalidad no disponible o fallo de consulta.
- Evitar que los indicadores de presencia se recorten en partidas con poco espacio.
  Propuesta por validar: redistribuirlos de forma adaptable conservando contenido legible,
  con el tablero ajustado al espacio restante.
- Corregir el recorte del texto para cambiar nombre de usuario en el perfil; considerar
  ajuste de texto y distribución adaptable sin reducir su legibilidad.
- Uniformar escala y tamaño de componentes respecto al menú principal en partida, unión,
  historial, perfil y solicitudes de amistad. Mantener desplazamiento cuando haga falta
  y comprobar tamaños de ventana y escalado de pantalla.
- Excluir amigos actuales de la búsqueda o indicar su relación y deshabilitar solicitudes
  redundantes. Mantener la validación autoritativa en el servidor.
- Diagnosticar la pérdida de la lista de amigos al minimizar y restaurar. Verificar el canal
  WCF y su ciclo de vida, conservar la última lista confirmada ante fallos y diseñar la
  recuperación automática sin depender de que la ventana tenga foco. No dar por confirmada
  la causa antes de reproducirla.
- Integrar el logo que Pedro preparará en assets: acordar su uso en menú principal e icono
  de aplicación y los formatos necesarios cuando el recurso esté disponible.

### Logs y verificación

- Revisar y corregir la presentación de zona horaria en logs de cliente y servidor.
  Identificar el formato actual; acordar UTC explícito o representación local con offset,
  conservando la correlación entre equipos y sin alterar fechas UTC de la lógica de negocio.
  El logger de archivo del cliente utiliza actualmente UTC con formato ISO 8601.
- Incluir pruebas proporcionales de los cambios y verificación manual de las interfaces.
- Antes del cierre, revisar archivos residuales y datos sin uso en la base de datos.
  Contrastar sus referencias y finalidad antes de eliminarlos; distinguir datos de prueba
  descartables de información histórica que debe conservarse.
  Incluir columnas sin efecto funcional: AccountSettings.timeZoneId se consulta, valida y
  guarda, pero las fechas visibles usan la zona local del equipo mediante ToLocalTime.
  Revisar su necesidad y compatibilidad contractual antes de proponer su retirada.

## Observación de partidas

- Cuentas autenticadas: listar todas las partidas en curso, incluidas partidas por
  invitación y contra el sistema; los invitados no consultan ni muestran esta sección.
- `GetObservableMatches` completa la consulta ausente en el catálogo. No altera la
  consulta de salas en espera para unirse.
- `MatchInformationPage` conserva su modo de espectador: tablero y movimientos vigentes,
  sin jugadas, chat ni abandono. Reutiliza callbacks y la recuperación de 30 segundos.
- La presencia y los plazos de abandono corresponden exclusivamente a participantes.
- Recorridos manuales pendientes confirmados por Pedro. Las pruebas automatizadas de
  reconexión están aprobadas; la revisión general de su cobertura sigue pendiente.
- El juego como invitado ya se implementó; contrastar la cobertura de sus funcionalidades
  permitidas. La observación sigue excluida para invitados.

## Criterio de finalización

Un servicio queda migrado cuando su flujo es legible, sigue la estructura descrita en
`ServerStructure.md`, no contiene capas o modelos duplicados, comunica correctamente los
fallos esperados y cuenta con verificación proporcional. La existencia de una implementación
no equivale a revisión final completada en servidor o cliente.

## Reconciliación con el servidor

César mantiene el servidor. Contrastar con él cualquier pendiente antes de tocar archivos
compartidos. No repetir las antiguas migraciones de sesiones, amistades, registro, correo,
partidas o gameplay a partir de estados históricos de este inventario.

La recuperación de 30 segundos y la consulta del estado tras reconectar ya están
implementadas. Revisar sus plazos efectivos y la regla académica de cancelación indicada
arriba antes de cambiar el comportamiento. No reenviar automáticamente comandos cuyo
resultado se desconoce; consultar y reconciliar primero el estado confirmado.

## Límites documentales

- El catálogo WCF conserva la autoridad sobre contratos y compatibilidad remota.
- Las observaciones académicas conservan el registro original de cada revisión.
- Este archivo no describe pasos históricos, comandos de despliegue ni propuestas del
  estándar.
