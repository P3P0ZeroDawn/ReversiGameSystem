---
materia: Tecnologias
fecha: 19-10-2026
tipo: apunte
---
# Revisión del proyecto 1
- Darle prioridad la modo online ya que será el evaluado.
	- El modo offline se consideraria un extra
- Partir de un supuesto
	- Limite de por ejemplo 4 partidas de 2 jugadores
	- Comprobar la concurrencia sería bueno (Cuantos soporta el sistema)
- Server y cliente
	- Considerar que logica se quedara en un cliente y cual en el server
	- Pensar segun rendimiento
		- **Opcion 1:** Servidor con gran logica
			- Transfiere los datos de las partidas a todos los clientes
		- **Opción 2:** Servidor solo comunica a clientes
	- Buscar como los clientes podrian disminuir las peticiones invalidas de jugadas
	- Trade-off de codigo repetido o acoplamiento por modificación de capa compartida
	- **Conclusión:** se va el motor de juego del cliente
- Two-tier
	- Si se quieren 3 niveles se puede simular la tercera con un **Contenedor**
- Proyectos y soluciones
	- Contratos en el server
	- Pruebas separados de cliente y server
		- Pruebas de sistema **(No obligatorio)**
		- Pruebas de integración **Obligatorias**
	- Adaptación a objetos del dominio
		- Evitar conflictos con los de Entity (por los nombres)
		- Usar DTOs pero propios

Decisiones tomadas para el apartado del diseño:
- Se descarta el modo offline para la versión entregable
	- Se considera un extra, por lo que solo si el tiempo lo permite, será una funcionalidad extra al final (en el mantenimiento).
- El supuesto de "20 jugadores concurrentes" pasara a ser de 8 jugadores concurrentes
	- Para la parte de desarrollo y tecnologica, se buscara la manera de comprobar el limite de jugadores cuando el sistema este en funcionamiento
- Trade off del modulo de juego en cliente y server
	- Se elimina el modulo compartido entre cliente y server
	- El modulo y motor de juego se mantiene en el server
	- El cliente solo tendrá una versión ligera del modulo de juegos (solo validaciones de jugadas posibles):
		- Permite retroalimentación en la interfaz
		- Mejora usabilidad
		- Disminuye la posibilidad de jugadas invalidas desde el cliente, disminuyendo las solicitudes al server (performance)
		- Se tendrá este código repetido e independiente en cliente y server
- El sistema pasara a ser 3 niveles
	- Cliente
	- Servidor
	- Base de datos

# Revisión de proyecto 2

**Estandar**
- En los logs, añadir un ejemplo en cada caso
- Considerar que logs deben tratarse distinto
	- Si hay logs criticos que deben notificar a alguien
	- 

**Código**
- En las excepciones consideran si agruparlas con when en el catch o si es necesario conocerlas de manera individual
- Tener dos soluciones
- Contracs
	- Con los data contrac no hay tanto problea
	- Con los services contracs y callbacks, priorizar

# Revisión del proyecto 3

**Contratos:**
- **Async**: los métodos del repositorio si es valido su uso
	- el método del contrato no deberia llevar async, eso lo resuelve wcf
	- El cliente y server si pueden utilizar para evitar bloquearlo
- **Callbacks**:
	- Okey
- **Nombrado de entradas y salidas**
	- Sobreingeniería de nombrado
	- Aluden más a una acción que a un objeto
	- Porque un outcome y no otro objeto (decidir por método cual es mejor opción)
- **Excepciones:**
	- Pensar en que momento lanzar las excepciones del server al cliente y no solo se mantenga en el server

**Código:**
- **Ejecución:**
	- Correcto

# Revisión del proyecto 4
no agrupar codigos de retorno, si lo hacemos justificar y hacerlo BIEN

definir servicios → hacer mas con menos, sobre todo en las interfaces de callback

una interfaz con 10 metodos → violacion de responsabilidades

callback → 2, 3 metodos max, 1 es lo mejor

Receta para saber si estamos enfermos:

Si la interfaz de callback tiene algo como OnNotifyPlayerRemove(…), OnNotifyPlayerAdded(…), OnNotifyPlayerDead(…) estamos enfermos porque muy seguramente son metodos redundantes, se pueden resolver con uno solo, ahi si podemos tener diferentes estados con ENUM

revisar nombres de parametros para eliminar sufijos y prefijos innecesarios

revisar capas en las dos soluciones

cliente las normales eso ahi todo bien

que las capas no tengan dependencias raras ahi

logeo a bitacoras ya debemos tenerlo controlado y categorizado en el estandar

revisar violaciones de codigo

documentar si tenemos encadenamiento de excepciones

optimizacion en transferencia de imagenes por ejemplo

el ultimo dia vamos a tener una revision sin ia pero con acceso a internet para poder arreglar rapido algun problema en aprox 10 min por si tenemos algun error

servidor:

en un lugar solo los contratos

en otro solo las implementaciones

explicitar que estamos usando llamadas a procedimientos remotos 
no ocultar excepciones
por qué tantos void de retorno, revisar tipos de respuesta para saber si convienen los primitivos (boolean?)
revisar que los parámetros sean entendibles a nivel de lectura
cambios en la bd que se deriven de los contratos, preferencia de img personalizada en bd
estandarizar descripciones de cada contrato
documentar 3 parámetros máximo primitivos todo lo demás wrapped
que revise el estándar y proponga updates
refactorizar capa de persistencia hacia un repository mas puro con interfaces y luego implementaciones
nuestras excepciones están bien, documentar como quedamos
revisar en el contrato de leaderboards la excepción para mantener consistencia
revisar en friendship service sobreingenieria en el nombrado de los objetos
considerar reconexión
accountsummary en findplayers poco semántico
joinmatch y joinmatchbycode son el mismo
onmatchsettingschanged es innecesario (revisar por que esta)

# Revisión del proyecto 5

Return que impacta la legibilidad de código: Return con `{}`, con cuerpos de inicialización VS una simple asignación
- Clase MatchLobbyService linea 257
- Porque validar el nulo y no un valor para validación
	- En que momento si era nulo
	- En que momento me dice que algo sucedio
	- Aplicar el razonamiento de los enums con el estado de resultado

En los métodos `TryGetGuesto(Out TipoObjeto _objeto)` porque es necesario que sea un Try y no porque un retorno normal

En las Excepciones propias, razonar porque la necesitamos y porque no el uso de Excepciones del sistema
- Seguir lanzando excepciones y cachando en la capa de Aplicación? teniendo en cuenta el Manejador centralizado

Definir un mecanismo que permita comprobar la estructura de archivos, flujos verificando que se sigue los patrones definidos (Service, ApplicationService, Repository)

Revisar los nombres ambiguos `Get`
Revisar números mágicos

Definir:
- Que patrón de DTO vamos a ocupar
- Como se estructurara Models y si se separara o no
- Las excepciones personalizadas, decidir si se van
- Que patrón estamos ocupando en WPF (MVC, MVVM)

# Revisión del proyecto 6

- Revisar el nombre de los métodos (aun no son descriptivos)
- En MatchStateSnapchot:
	- Revisar bien porque existe y porque existe asi
	- Considerar el ancho de banda que se esta consumiendo
	- Revisar las estadisticas del envio, para revisar si es la opción adecuada ante performance o gran cantidad de mensajes (sobrecarga)
- En GameplayMatchApplicationService:
	- El método PlacePiece tiene 2 responsabilidades
		- Verifica si es valido
		- Lo pone
		- *Buscar refactorización y división*
		- *Revisar el resto de métodos, que antes igual están realizando validaciones*
- Todo lo que se hace debe tener facilidad de prueba
- Pruebas:
	- Deben ser atomicas
	- Deben tener elementos verificables concretos que muestren que la prueba es exitosa
	- Las pruebas tienen varios Assert 
	- Las pruebas deben tener:
		- Resultado esperado
		- Resultado obtenido
	- Nombrado:
		- `Test_FuncionalidadProbando_FlujoProbando_SiEsExitoso` (**Sugerencia**)
		- Se puede pensar si omitir el Test, si ya esta en un proyecto de prueba
	- Deben seguir el principio de responsabilidad unica
	- Los comentarios de Arrange... esta de más
- Logs
	- Si no se logra acceder al archivo, mandarlo al visor de evento del Sistema operativo
- Bug en el cliente
	- El cliente deja de ver el resto de jugadores activos
	- Bug donde no logra realizar una operación con el server
	- Bug donde pierde la conexión pero continua o nose q
- Formato de los correos
	- Mejora (decisión propia)

- Revisar **Rendimiento**, **Facilidad de prueba** y **Facilidad de modificación** del proyecto

# Revisión del proyecto 7

**Servidor**
`GameplayServiceAPI`
- Revisar quien trabaja con las excepciones que se lanzan en el código
	- Las excepciones como `InvalidOperationValue`
- Revisar la linea 23 y 24 por código duplicado
- Revisar lo del los TimeSpan
	- Revisar la justificación de porque se hace asi y porque no se modifica la configuración de WCF

**Cliente**
- Revisar el recursos que se nos esta consumiendo el timer
- Debemos justificar de porque es la mejor opción

El plan de migración del Cliente

**Sonarqube y reporte**
- Cumplir las métricas

**Pruebas y excepciones**
- Revisar los casos que se estan probando
- Revisar los casos que provocan o lanzan una excepción, deben probarse
- En las excepciones que suceden:
	- revisar quien debe saber que ocurrio una excepción
	- si se le propagan excepciones al usuario
		- Revisar el feedback
		- Revisar que la excepción que se le lanza, sea realmente algo que debe conocer el usuario
			- Revisar que no sea de diseño, programación
- Revisar los logs
	- Revisar el tipo de hora que se registra en los logs

**Resumen:**
- Terminar el resto de funcionalidades
- Justificar y revisar las decisiones de implementación a partir de atributos de calidad y estándares
	- El manejo de excepciones
	- La configuración de la comunicación
	- Como se realiza la persistencia
- Revisar y probar distintos casos de prueba, incluyendo excepciones

# Revisión del proyecto 8

## Pruebas realizadas durante la revisión

### Base de datos

| # | Escenario probado | Resultado obtenido | Comportamiento esperado | Acciones / Salida a revisar |
| :--- | :--- | :--- | :--- | :--- |
| 1 | Cambiar el nombre a la base de datos y probar con un usuario sin permisos | Dio error en el cliente y salió en el log del servidor | Lanza excepción, el mensaje es descriptivo, debe haber traza (*stacktrace*) y debe estar clasificado como **crítico** (usuario sin permisos) | Verificar clasificación crítica y trazabilidad completa |
| 2 | Base de datos vacía con un nuevo usuario con permisos | Error y log en el servidor | Lanza excepción, mensaje descriptivo en los logs, debe haber traza y debe estar clasificado como **crítico** | Revisar la salida: debería ser más descriptiva con un mensaje claro |
| 3 | Base de datos y servidor levantados y conectados; se elimina la BD y se crea una con el mismo nombre | Error y log en el servidor | Lanza excepción *(pendiente completar/validar comportamiento esperado)* | Revisar la salida: indicar que no se pudo conectar y ser consistente con el resto de operaciones (como la prueba de *login*) |

### Red
1. **Pruebas de fallas de conexión de red durante una partida:**
   - Ajustar y definir reglas justas de comportamiento del servidor y del cliente cuando hay desconexión.
   - Revisar el comportamiento de los clientes.
   - Garantizar que no queden **canales zombies**.
   - Diferenciar un abandono frente a una falla de red.
2. **Variantes de la desconexión:** Probar cómo responden los clientes ante distintos escenarios de desconexión.
3. **Partida en ejecución — escenarios a probar:**
   - Pierden conexión los clientes.
   - Pierde conexión el servidor.
   - Ausencia de la base de datos.
4. **Auditoría de mensajes y trazas:** Verificar que los mensajes, logs y el *stacktrace* correspondan a lo que está pasando y que no se revele información sensible.

## Detalles técnicos y reglas por revisar

### Logs, excepciones y seguridad
- Los logs del servidor deben mostrar la traza del error, **sin mostrar la estructura interna de la base de datos** por seguridad.
- No mostrar información confidencial, sensible o que ponga en riesgo la seguridad (como en la prueba de servidor sin BD, donde no se debe mostrar información interna de la BD que pueda dañar su seguridad).
- Dependiendo de la salida de los logs, el mensaje debe ser más descriptivo e incluirse junto con el *stacktrace*.
- Los logs deben ser lo suficientemente descriptivos e informativos para poder saber qué pasó.
- **No tener logs enmascarados.**
- **El sistema no debe enmascarar excepciones.**
- Las respuestas de las excepciones en *login* y *crear cuenta* deben ser consistentes, ya que en ambos casos se intenta acceder a la base de datos.

### Reglas de negocio y comportamiento de red / cliente
- **Durante la partida:** Cuando los clientes pierden conexión, no considerar ganador a uno por abandono, sino que no se logró finalizar la partida (**regla de negocio:** se cancela y no cuenta para estadísticas).
- Revisar las reglas del juego y el manejo de puntos ante fallos de red.
- **Heartbeat en el cliente:** Cuando el *heartbeat* pierde la conexión con el servidor, informar al usuario.
- **Reconexión manual:** Cuando el cliente pierde la conexión por mucho tiempo (superando el intento de reconexión automático) y después intenta de forma manual a partir de realizar operaciones, debe reconectarse.

## Pruebas pendientes por hacer
- Buscar una operación que necesite *login*, bajar la base de datos y volver a levantarla para validar la recuperación.


## Para entrega final
- Documentación completa en versión final
    - * Introducción  
        * Definición del problema  
        * Objetivo del proyecto  
        * Definición de alcance y reglas del juego  
        * Descripciones de CU  
        * Diagrama de CU  
        * Prototipos  
        * Modelo de dominio  
        * Diagrama de clases  
        * Modelo de BD  
        * Diagrama de despliegue  
        * Estándar de desarrollo  
        * Justificación de la selección de frameworks  
        * Reporte de Pruebas  
        * Reporte de análisis de código  
        * Lecciones aprendidas por integrante de equipo  
        * Conclusiones   
        * Declaración del uso de I.A  
        * Referencias  
          
        
- Proyecto completamente funcional
- Cliente y servidor conectados en máquinas distintas en una misma red
- Proyecto incluye pruebas que evidencien el funcionamiento del mismo

# Revisión ordinario

## Pruebas, trazabilidad y cobertura de flujos
- **Documentación trazable de pruebas:** Contar con documentación de pruebas explícita que permita su trazabilidad completa, enfocándonos únicamente en los casos de prueba (unitarios?) que partan de los casos de uso documentados, sus flujos principales, alternos y de excepcion (idealmente flujo principal, 3 alternos y todos los de excepcion), con pasos detallados y enumerados (a nivel de interacciones, clics, selecciones, etc), resultados comprobables (ejemplo en el cliente: se muestra el mensaje "mensaje textual"; ejemplo en el servidor: se logea "texto textual"), las pruebas deben reflejar en el reporte un alto rigor de manera que se pudieran reconstruir de manera inversa a partir del reporte únicamente, resultado obtenido no es "pasó o falló" sino algo trazable y verificable contra el código. Reporte de prueba debe tener entradas, salida, resultado esperado. Se debe poner en el resultado esperado el logger del server y el mensaje que se muestra en el cliente para corroborar. Se debe poder entregar el reporte a un LLM y que haga la prueba automatizada.
- **Prueba de *gameplay* al guardar partida:** Actualizar la prueba sobre *gameplay* tanto en el cliente como en el servidor para el escenario en que se intenta guardar la partida.
- **Coincidencia de `CorrelationID`:** Implementar/verificar una prueba en el cliente donde se valide la coincidencia del `CorrelationID` entre cliente y servidor.
- **Cobertura de flujos alternos:** Revisar que las pruebas ejecuten varios flujos (escenarios de error, alternos y de excepción) y no únicamente los flujos normales.
- **Trazabilidad y no repudio:** Revisar qué operaciones del sistema requieren trazabilidad y no repudio.
- **Arreglar pruebas**: correspondientes a la modificación realizada en la revisión (diferencias de estado y mensajes al terminar la partida para garantizar el no repudio)

## Usabilidad, mensajes de error y manejo de sesiones
- **Heurística de visibilidad del estado del sistema:** Aplicar y revisar la heurística de visibilidad y estado del sistema en la interfaz para que el usuario siempre conozca qué está ocurriendo.
- Especificar el mensaje actual genérico de error que tienen todas las operaciones en dependencia del contexto.
- **Mensajes de error en el menú cuando la base de datos está caída (Cliente):**
  - Revisar la claridad y consistencia de los mensajes mostrados al usuario en el menú ante la caída de la BD (por ejemplo: *"No se pudo cargar los amigos"*).
- **Escenario en partida cuando el servidor se cae / disponibilidad de sesión:**
  - Mostrar un mensaje claro para el usuario que explique por qué su sesión ya no está disponible (*"¿Por qué mi sesión ya no es disponible?"*).
  - Analizar y diferenciar explícitamente dos escenarios:
    1. **El servidor se va y regresa.**
    2. **La sesión es inválida.**
  - Identificar y comunicar las razones por las cuales la sesión de un usuario puede volverse inválida.
  - Revisar si el manejo de ambos escenarios corresponde a una **generalización analizada** y no a una **generalización forzada**.
  - El usuario al leer un mensaje no debe considerar en ningún momento que una circunstancia que ocurrió fue su culpa, la manera de redactar debe usar este enfoque.

## Estándar de codificación
- **Eliminación del prefijo `s_` en atributos `static`:**
  - No se utilizará el prefijo `s_` para atributos estáticos, ya que es una convención heredada de C (lenguaje en el que no existe propiamente la palabra reservada `static` con el mismo enfoque); al ser C# un lenguaje más moderno y orientado a objetos que cuenta con la palabra reservada `static`, el prefijo `s_` resulta redundante.
  - Se corregirá esta regla en el documento del estándar, pero **antes de aplicar el cambio se debe notificar al profesor** sobre la modificación que se realizará en dicho documento.

## **Corrección de documentación de entrega**
- Justificar la elección de los frameworks con todo y documentos validados mediante papers o artículos.

Puntos para justificar la elección de frameworks:
- Para decidir si es conveniente utilizar un framework, debemos considerar el dominio del problema, los requerimientos actuales y futuros del proyecto, las necesidades de flexibilidad y extensibilidad, la experiencia del equipo de desarrollo y el esfuerzo necesario para aprender a utilizarlo. También debemos evaluar la calidad de su documentación, su madurez, el soporte disponible, las actualizaciones previstas, la facilidad de integración con otras tecnologías y los costos de adopción y mantenimiento. A partir de estos criterios, podemos realizar pruebas piloto y comparar aspectos como el rendimiento, la mantenibilidad y el esfuerzo de desarrollo para determinar si los beneficios de la reutilización justifican su incorporación al proyecto o si resulta más conveniente desarrollar una solución propia.
## **Casos probados durante la revisión**

### Caso 1

Entrar a partida en flujo feliz con dos jugadores registrados
Apagar base de datos
Se debe avisar al cliente un error en db (conexión) y hacer trazabilidad a la prueba el stacktrace

## Caso 2

Entrar a partida en flujo feliz con un invitado y un jugador registrado
Apagar red del servidor
Se debe avisar un error de conexión con el servidor y trazar a la prueba el stacktrace

## Caso 3

Entrar a partida en flujo feliz con un invitado y un jugador registrado
Apagar el servidor abruptamente y levantarlo lo más rápido posible
Se debe avisar al cliente que hubo un error de desconexión y al invitado que debe volver a iniciar su cuenta

### Caso 4

Entrar a la partida y jugar, alguien gana y termina la partida completa. Al terminar cuando sale el mensaje "Partida terminada" y está el botón "Continuar", bajar el servidor, el mensaje debe ser que el servidor se desconectó, pero el resultado de la partida ya está guardado entonces no debe decir un mensaje referente a esto, al volver a entrar en la cuenta, el puntaje de la partida ya se guardó.

Cambiar a que el mensaje no diga que se guardó si no se guardó.

## Caso 5

Registrar cuenta pero sin acceso al smtp, ver como reacciona el cliente (la cuenta sí se registra)