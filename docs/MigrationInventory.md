# Plan de cierre

Actualizado el 9 de diciembre de 2026. Este inventario resume el estado confirmado y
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
| SonarCloud | Análisis de 1110fa7 confirmado: Quality Gate OK, cero avisos abiertos, bugs y vulnerabilidades; cobertura 80,8 % global y 82,3 % nueva; duplicación 1,3 % global y 0,4 % nueva. Punto cerrado. |

## Siguiente trabajo: documentación de entrega

1. Contrastar el documento final con la implementación vigente y registrar decisiones
   aprobadas todavía ausentes del diseño. No modificar el estándar congelado.
2. Resolver discrepancias documentales concretas: recuperación con respuesta no reveladora
   y formulario conjunto; correo aceptado en cola frente a entrega SMTP; cambio de nombre
   con confirmación incierta; sesión protegida en lobby y partidas inconclusas.
   La descripción histórica de CU-02 todavía separa código y contraseñas. Estas diferencias
   documentales no autorizan cambiar el comportamiento ya aprobado ni reabrir las pruebas.
3. Comprobar requisitos, modelo de dominio, clases, BD y despliegue frente al código y las
   migraciones entregadas. Verificar prototipos, anexos, pies de figura y referencias.
4. Completar justificación de frameworks y seguridad, conclusiones del equipo e individuales,
   declaración de IA y referencias. Contrastar contribuciones con evidencia real.
5. Emitir el reporte de SonarCloud del commit de código entregado e identificarlo expresamente.
   Mantener el catálogo automatizado existente como anexo, sin pruebas manuales ni pendientes.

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
  sensible; no ocultar excepciones ni duplicar el diagnóstico centralizado. UTC ISO 8601 ya
  está unificado y no requiere una conversión nueva a hora local.
- Confirmar permisos mínimos y protección de secretos. Documentar las limitaciones de WCF
  sin seguridad de transporte y de las pruebas de manipulación de paquetes o suplantación;
  no presentar SonarCloud como garantía frente a esos escenarios.

## Limpieza y comprobación final

- Revisar residuos y columnas o datos sin efecto funcional antes de eliminarlos. Incluye
  .trash y AccountSettings.timeZoneId: su retirada requiere comprobar uso y compatibilidad.
- Cerrar el contraste del estándar congelado en las zonas todavía no verificadas, incluida
  duplicación de reglas o constantes entre capas. Cero avisos de Sonar no certifica por sí
  solo todas las convenciones. No añadir abstracciones únicamente para reunir literales.
- Confirmar con el equipo si resta evidencia de cambios de nombre concurrentes. No queda
  registrado como defecto ni autoriza ampliar el comportamiento sin un escenario concreto.
- Una comprobación visual final puede revisar escala y legibilidad en distintas resoluciones,
  idioma inicial, correos e identidad visible de invitados. No hay un nuevo defecto de recorte
  o leaderboard confirmado. Logo: pendiente solo si Pedro aporta y mantiene ese recurso
  dentro de la entrega; no bloquea por sí mismo el cierre funcional acordado.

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
