# Inventario actual de migración

Este inventario muestra únicamente el estado vigente y el siguiente trabajo. El historial
de cambios permanece en Git y no se repite aquí.

## Cierre del proyecto: actualización del 7 de diciembre de 2026

Objetivo solicitado por Pedro: completar el cierre del proyecto sin perder los pendientes
acordados. Las nuevas observaciones amplían el plan existente, no lo sustituyen.
Las notas mencionan acceso a ordinario con proyecto completo, pruebas completas y documentación
al 80–90 %. Las fechas de revisión final del 10 u 11 de diciembre quedan por confirmar.

Último alcance verificado: 17 casos nuevos cubren cancelaciones de selección y confirmación
de imágenes y fallos de recursos de idioma; 120 pruebas relacionadas pasan juntas y la
compilación no presenta advertencias. Las pruebas sustituyen la respuesta del selector
nativo, conservando el procesamiento de imágenes y los diálogos reales de confirmación.
Los diálogos y las pruebas de cancelación anteriores están subidos en `df06944`, integrado
con los cambios remotos en `6508dc0`. El anexo ya incorpora los 58 casos recientes ejecutados,
de los cuales 46 están reflejados también en la hoja de casos de uso.
Estas verificaciones no se reejecutaron durante esta actualización del plan y no equivalen
a una ejecución completa de las suites. Las cifras anteriores de cobertura y el análisis
de `286ea7a` son históricos; consultar SonarCloud sobre el commit final antes de emitir el informe.
La tabla histórica de migraciones y el bloque de trabajo futuro requieren reconciliación
con la implementación y con César antes de usarlos para decidir qué falta implementar.

Alcance actual de BD: seis pruebas de perfil verifican fallo técnico, mensaje seguro,
correlación con el log, canal abierto y recuperación tras el bloqueo inicial de SqlClient.
Pasan junto con las pruebas relacionadas: 13 de 13 en `profile-recovery-release.trx`.
El host usa SQL LocalDB temporal y WCF local; falta el recorrido con WPF y net.tcp reales.
Una sonda temporal confirmó que MSTest conserva el fallo original y, mediante el diagnóstico
sanitizado compartido, las causas de limpieza. No forma parte de la suite entregable.
Se mantienen identificados dos avisos S3877 en Dispose de las utilidades de pruebas:
los fallos de limpieza se propagan de forma agregada; no se suprimió la regla ni se cambió
el estándar. La revisión total de cierre sigue pendiente.
Las seis pruebas de BD aún deben añadirse al anexo externo: su actualización quedó bloqueada
por falta de acceso al conector de Sheets y al navegador en esta sesión.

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
  ArgumentException o ArgumentOutOfRangeException. Justificar la relación con constantes
  y DRY, distinguiendo límites de negocio de nombres de parámetros expresados con nameof.
  Preparar la propuesta de estándar antes de editarlo, con fuentes y ejemplos simples.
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

1. Revisar el diseño del manejo de excepciones y validar la siguiente migración del cliente:
   preferencias completas según el catálogo, comenzando por el idioma ya persistido.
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

6. El pipeline de SonarCloud y la publicación de cobertura ya funcionan. Continuar con el
   quality gate y revisar las exclusiones de código generado. La revisión general de las pruebas
   sigue pendiente: los resultados actuales no sustituyen esa revisión.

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

9. Revisar posteriormente el estándar contra las convenciones acordadas y el código vigente.
   Comprobar claridad y coherencia de ejemplos, nombrado semántico y cuestiones del lenguaje
   adoptadas. Revisar los métodos pendientes con complejidad mayor que 10 por responsabilidad,
   sin crear intermediarios para reducir la métrica, y alinear el umbral de los analizadores
   locales con Sonar. Validar cualquier propuesta de cambio antes de modificar el estándar.

Tras cerrar la revisión de pruebas, continuar en este orden:

1. Recorrer todos los flujos del cliente y revisar el manejo de excepciones: propagación,
   recuperación, mensajes al usuario y registros; comprobar que no se oculten fallos.
2. Revisar la consistencia de todo el código del cliente frente al estándar y al diseño
   acordado, incluyendo responsabilidades de Page, ViewModel y Client, nombrado y duplicación.
3. Antes de cerrar el proyecto, realizar una revisión total del código propio del servidor
   y del cliente contra todas las secciones aplicables del estándar y las convenciones
   acordadas. Incluir pruebas y utilidades; los analizadores complementan la inspección,
   pero no sustituyen las revisiones de cada alcance ni demuestran por sí solos cumplimiento.

La ampliación a todas las preferencias queda pendiente de validar el diseño antes de implementar.
Los recorridos manuales pendientes de los alcances recientes fueron confirmados por Pedro.

## Revisión acordada el 28 de noviembre de 2026

Comprobado manualmente por Pedro: migración SQL aplicada y partidas contabilizadas
correctamente; login, registro y recuperación operativos con el diálogo de código anticipado.
La revisión de usabilidad de recuperación descrita abajo sigue pendiente.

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

- Revisar y decidir la política de nuevo registro con el correo de una cuenta desactivada.
  Actualmente el repositorio mantiene ocupado tanto el correo como el nombre de usuario,
  sin excluir cuentas desactivadas. No implementar reactivación implícita sin acordarla.
- Diseñar e implementar rate limiting en login, contemplando solicitud y comprobación del
  código, concurrencia y recuperación tras el límite; definir los umbrales con el equipo.
- Revisar el vencimiento de sesión de extremo a extremo. El servidor revoca sesiones vencidas
  y devuelve InvalidSession; comprobar callbacks, estado local, avisos y navegación en todas
  las pantallas, incluyendo partidas activas. Definir el comportamiento antes de uniformarlo.
- Restaurar en recuperación el texto no revelador: si existe una cuenta habilitada asociada
  al correo, recibirá el código. Mostrarlo en el formulario sin afirmar que el envío ocurrió.
  El servidor conserva actualmente la respuesta no reveladora para cuentas inexistentes.
- Reunir código de recuperación, nueva contraseña y confirmación en el mismo formulario:
  ResetPassword recibe correo, código y nueva contraseña en una sola operación. No presentar
  el paso del código como una validación que todavía no se ha realizado.
- Añadir la opción de mostrar u ocultar la contraseña en todos los campos correspondientes,
  inicialmente oculta y sin registrar ni persistir el texto por esta función.
- Diseñar entradas compactas con una casilla por carácter de código, conservando pegado,
  navegación por teclado y validación preventiva. Diferenciar códigos numéricos de códigos
  de partida y respetar sus caracteres permitidos.
- Investigar el login con datos de cuenta inconsistentes, como correo vacío tras una edición
  manual en SQL. Distinguir el diagnóstico técnico del rechazo de credenciales en los logs
  del servidor, sin exponer datos sensibles ni detalles técnicos al cliente. Registrar el
  identificador de cuenta y el campo inconsistente, sin incluir su contenido.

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
- Pendiente habilitar las funcionalidades permitidas para invitados en el cliente.
  La observación seguirá excluida para invitados.

## Criterio de finalización

Un servicio queda migrado cuando su flujo es legible, sigue la estructura descrita en
`ServerStructure.md`, no contiene capas o modelos duplicados, comunica correctamente los
fallos esperados y cuenta con verificación proporcional. Todo el servidor se completará
antes de comenzar la revisión equivalente del cliente.

## Inventario histórico del servidor por conciliar

La tabla siguiente pertenece a una etapa anterior. No representa el estado actual de los
servicios ni autoriza a repetir sus migraciones. Contrastar cada pendiente con el código y
con César antes de decidir trabajo de cierre.

| Funcionalidad | Estado | Siguiente trabajo |
| --- | --- | --- |
| Manejo global de errores | Implementado | Confirmar su uso uniforme al migrar cada ServiceApi. |
| Perfil de jugador | Migrado | Añadir o completar pruebas directas de repositorio y revisar reglas transversales finales. |
| Clasificación | Migrado | Añadir o completar pruebas directas de repositorio y revisar reglas transversales finales. |
| Sesiones | Parcial | Eliminar APIs propias con `out`, excepciones de rechazo y ceremonia restante. |
| Verificación y correo | Parcial | Revisar el bloqueo por identidad, nombres, modelos y pruebas de concurrencia. |
| Partidas y lobby | Parcial | Unificar `MatchResult<T>` y `MatchStatus`, retirar resultados duplicados y excepciones esperadas, y reducir el alcance de los bloqueos. |
| Chat de partida | Parcial | Alinear resultados, repositorio, callbacks y manejo de errores con la migración de partidas. |
| Amistades y presencia | Pendiente | Introducir el ApplicationService necesario, separar estado de transporte y simplificar concurrencia y publicación. |
| Registro de cuenta | Pendiente | Sustituir `UseCase`, `Handler` y Store heredados por el flujo acordado y un repositorio agnóstico a tecnología. |
| Juego después del lobby | Incompleto | Implementar y migrar las operaciones que actualmente permanecen sin soporte. |
| Composición del host | Parcial | Uniformar la construcción después de estabilizar todos los servicios. |

## Orden acordado

1. Partidas, lobby y chat.
2. Amistades y presencia.
3. Sesiones, verificación y correo.
4. Registro de cuenta.
5. Juego y operaciones todavía no soportadas.
6. Revisión transversal de perfil, clasificación, repositorios y host.
7. Verificación completa del servidor.
8. Revisión del cliente con el mismo enfoque.

## Trabajo futuro del cliente

- Ante una desconexión, el cliente intentará reconstruir la conexión y volver a abrir sus
  canales de callback durante un máximo total de 30 segundos.
- El cliente no reenviará automáticamente comandos cuyo resultado sea desconocido, como el
  envío de un mensaje. Después de reconectarse, consultará el estado vigente y reconciliará
  la información antes de permitir otro intento.
- Si la conexión no se recupera dentro del plazo, el cliente informará la desconexión y
  abandonará el flujo remoto afectado de forma controlada.

## Evidencia disponible

En la revisión del 7 de noviembre de 2026, la solución del servidor compiló, las 198
pruebas aisladas pasaron y las comprobaciones reales de base de datos de partidas pasaron.
Esta evidencia corresponde al código revisado en ese momento; cada migración posterior
debe volver a ejecutar las comprobaciones afectadas.

## Límites documentales

- El catálogo WCF conserva la autoridad sobre contratos y compatibilidad remota.
- Las observaciones académicas conservan el registro original de cada revisión.
- Este archivo no describe pasos históricos, comandos de despliegue ni propuestas del
  estándar.
