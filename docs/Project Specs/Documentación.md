# Documentación del Proyecto: Sistema de Juego Reversi (SJR)

**Proyecto:** ReversiGameSystem — Sistema de Juego Reversi (Cliente-Servidor en Línea)  
**Integrantes del equipo:**
- César Daniel Ortega Castillejos
- Pedro Enrique Sánchez Rodríguez
---

# Índice

1. [[#Introducción a la problemática]]
	- [[#1.1 Objetivo del proyecto]]
	- [[#1.2 Alcance del proyecto]]
2. [[#Reglas del juego]]
3. [[#Diseño]]
	- [[#3.1 Frontera del sistema y actores]]
	- [[#3.2 Especificación de requisitos]]
	- [[#3.3 Casos de uso]]
	- [[#3.4 Modelo de dominio y base de datos]]
	- [[#3.5 Prototipos de interfaz e internacionalización]]
	- [[#3.6 Arquitectura y justificación de frameworks y tecnologías]]
	- [[#3.7 Documentación del código y estándar de desarrollo]]
	- [[#3.8 Diagramas de clases de implementación]]
4. [[#Pruebas]]
	- [[#4.1 Estrategia de pruebas]]
	- [[#4.2 Casos de prueba principales]]
	- [[#4.3 Análisis estático de código (SonarQube)]]
5. [[#Manejo seguro de la información]]
	- [[#5.1 Protección de secretos y configuración]]
	- [[#5.2 Protección de contraseñas y códigos de verificación]]
	- [[#5.3 Permisos a nivel de base de datos]]
	- [[#5.4 Permisos y seguridad a nivel de sistema de archivos]]
	- [[#5.5 Bitácora, sanitización y manejo de excepciones]]
	- [[#5.6 Comunicación remota (WCF)]]
6. [[#Conclusiones]]
	- [[#6.1 Conclusiones del equipo]]
	- [[#6.2 Conclusiones individuales]]
7. [[#Referencias]]
8. [[#Uso de Inteligencia Artificial]]
9. [[#Anexos]]
	- [[#Anexo A: Diagrama de despliegue y vistas arquitectónicas de soporte]]
	- [[#Anexo B: Documentos anexos independientes]]
	- [[#Anexo C: Figuras de diseño e interfaz]]
		- [[#C.5 Diagramas de clases de implementación]]

---

# Introducción a la problemática

**Reversi** es un juego de estrategia para dos jugadores que se juega sobre un tablero cuadriculado de 8×8 casillas con fichas de dos colores, normalmente negro y blanco. Cada jugador, por turnos, coloca una ficha de su color de modo que atrape, en línea recta (horizontal, vertical o diagonal), una o más fichas del oponente entre la ficha nueva y otra ficha propia; las fichas atrapadas se voltean y pasan a ser del jugador que movió. La partida termina cuando ningún jugador puede mover y gana quien tenga más fichas de su color en el tablero. Sus reglas son sencillas, pero la estrategia es profunda, lo que lo hace adecuado para partidas breves, competitivas y fáciles de aprender. El detalle de las reglas se describe en la sección siguiente.

El proyecto consiste en el desarrollo de un **Sistema de Juego de Reversi (SJR)** con arquitectura cliente-servidor, orientado a permitir que los usuarios jueguen partidas de Reversi contra otros jugadores, invitados o un oponente controlado por el sistema. La aplicación contempla la creación y administración de cuentas, personalización de preferencias, creación y unión a partidas mediante códigos, registro de movimientos, historial y estadísticas, gestión de amistades y comunicación mediante chat con mecanismos de moderación y sanciones temporales.

El sistema también considera aspectos de **internacionalización y localización**, permitiendo manejar distintos idiomas y configuraciones regionales sin depender de textos específicos almacenados en la base de datos. La persistencia de la información se implementa en **SQL Server**, utilizando un modelo relacional normalizado, restricciones de integridad y mecanismos de seguridad basados en autenticación y permisos específicos para el acceso a la base de datos.

La problemática central es que un juego por turnos en línea exige reglas justas, un estado de partida consistente entre los participantes y persistencia confiable de cuentas, estadísticas e historial. Si el cliente tuviera autoridad sobre las reglas, un jugador podría manipular jugadas, provocar desincronización del tablero o alterar resultados. Por ello, el servidor mantiene la autoridad sobre las reglas, los turnos y temporizadores, la moderación del chat y la persistencia, mientras que el cliente de escritorio se encarga de la presentación y de validaciones ligeras que mejoran la experiencia del jugador.

## 1.1 Objetivo del proyecto

Desarrollar un sistema cliente-servidor de escritorio que permita jugar Reversi en línea entre dos participantes o contra un oponente controlado por el sistema. El servidor debe validar las jugadas y mantener el estado compartido de las partidas. La aplicación debe ofrecer gestión de cuentas y funciones sociales, con personalización de la interfaz y consulta de resultados, conforme a los requisitos y restricciones del proyecto.

## 1.2 Alcance del proyecto

El entregable comprende el cliente de escritorio para Windows, el servidor de aplicación y la persistencia en SQL Server. Incluye las siguientes capacidades:

- **Cuentas y personalización:** registro, inicio de sesión con verificación por correo y acceso como invitado; recuperación y cambio de contraseña, consulta y modificación del perfil, desactivación de cuenta y preferencias de idioma e imágenes. La interfaz está disponible en español e inglés.
- **Partidas:** creación y configuración de salas, invitación a amigos y unión por código, juego contra otro participante o contra el sistema, control de turnos y movimientos automáticos por inactividad. Incluye recuperación ante desconexiones temporales y observación de partidas para usuarios registrados.
- **Funciones sociales:** búsqueda de jugadores, solicitudes y gestión de amistades, consulta de presencia y chat de partida entre usuarios registrados, con moderación y muteos temporales.
- **Consulta de resultados:** historial de partidas, reproducción de movimientos y consulta de estadísticas y clasificación de jugadores registrados.

El escenario operativo definido contempla ocho jugadores activos en cuatro partidas simultáneas. Las operaciones de verificación dependen de un proveedor externo de correo SMTP. El modo sin conexión y los clientes web o móviles quedan fuera del alcance; la administración de la infraestructura de red y de los servicios externos corresponde al entorno de despliegue.

La [[#3.1 Frontera del sistema y actores|sección 3.1]] detalla la frontera del sistema y la [[#3.2 Especificación de requisitos|sección 3.2]] establece los requisitos que delimitan estas capacidades. Las reglas específicas de las partidas se presentan en [[#Reglas del juego]].

---

# Reglas del juego

- **Tablero y comienzo:** Se utiliza un tablero de 8 × 8 casillas, con columnas A–H y filas 1–8. Las blancas comienzan en D4 y E5; las negras, en D5 y E4. Inician las negras.
- **Movimiento válido:** La casilla debe estar vacía y la ficha colocada debe encerrar una línea continua de fichas contrarias entre ella y otra del mismo color. Se voltean todas las fichas encerradas en cada dirección horizontal, vertical o diagonal válida.
- **Paso de turno:** Si un participante no tiene movimientos válidos, se omite su turno. Si ninguno puede mover, termina la partida, aunque queden casillas vacías.
- **Tiempo por turno:** El valor predeterminado es de 40 segundos. El creador puede configurarlo entre 10 y 120 segundos antes de comenzar. El servidor controla su vencimiento; el cliente muestra los segundos restantes.
- **Inactividad:** En los dos primeros turnos consecutivos agotados, el servidor realiza una jugada válida aleatoria. Al tercer agotamiento consecutivo, el jugador pierde sin otra jugada automática. Una jugada manual válida reinicia su contador individual.
- **Oponente del sistema:** El humano ocupa el primer asiento y el sistema el segundo. El sistema selecciona una jugada válida aleatoria después de aproximadamente cinco segundos. El humano conserva el tiempo configurado. Estas partidas no cuentan para las estadísticas.
- **Finalización y resultado:** La partida termina por falta de movimientos, tablero lleno, tercer agotamiento consecutivo o abandono voluntario. Por puntuación, gana quien tenga más fichas; cualquier igualdad produce empate. Por inactividad o abandono voluntario gana el oponente.
- **Pérdida de conexión:** Tras detectar la desconexión del participante, el servidor concede 30 segundos para recuperar su conexión. El turno sigue corriendo. Si vence la ventana y la partida sigue activa, concluye como Inconclusa por pérdida de conexión, sin ganador ni cómputo estadístico. Cerrar la vista como observador no constituye abandono.
- **Estadísticas:** Solo se contabilizan las partidas finalizadas habilitadas para estadísticas entre cuentas registradas. Se excluyen partidas contra el sistema, con invitados o inconclusas.
- **Chat:** Se habilita para participantes de una partida en curso entre cuentas registradas. No está disponible contra el sistema ni cuando alguno es invitado. Admite hasta 200 caracteres por mensaje y dos mensajes por cuenta en una ventana de un segundo.
- **Moderación:** El contenido prohibido se bloquea y genera una infracción. Tres infracciones en 24 horas aplican un muteo de diez minutos; se consideran entre partidas. El muteo impide enviar hasta su vencimiento, sin impedir leer. No se contempla suspensión automática de la cuenta por esta política.
- **Personalización:** Las fotos de perfil pueden mostrarse en las fichas; el sistema utiliza su avatar de robot. El fondo y las fichas personalizadas afectan únicamente la vista del usuario que activa esas preferencias, conservando la distinción entre colores.

---

# Diseño

## 3.1 Frontera del sistema y actores

La frontera del Sistema de Juego Reversi (SJR) delimita las capacidades bajo responsabilidad directa del software desarrollado (cliente WPF, servidor WCF y esquema de persistencia en SQL Server) frente a los servicios externos de los que depende.

### Dentro de la frontera del sistema

1. **Gestión de cuentas, acceso e identidad:**
	- Registro de nuevas cuentas de jugador con generación, envío y validación de códigos de verificación temporales por correo electrónico.
	- Autenticación segura de credenciales, soporte para autenticación de dos factores (2FA), control de presencia/sesión activa y restablecimiento o cambio de contraseña.
	- Acceso en **modo invitado** sin crear una cuenta. Permite jugar con identidad temporal, sin acceso a perfiles de cuenta, historial personal, estadísticas, observación ni funcionalidades sociales. Las partidas pueden conservarse en el servidor sin generar estadísticas del invitado.
2. **Perfil, personalización e internacionalización:**
	- Consulta de perfil propio y perfil público de otros jugadores.
	- Edición de datos de perfil (como nombre de usuario), carga y almacenamiento seguro de imagen de perfil y personalización del fondo del tablero.
	- Selección y persistencia de preferencias de idioma (`es-MX` / `en-US`) para cuentas registradas y cambio dinámico en la interfaz para invitados.
3. **Administración de partidas y motor autoritativo de Reversi:**
	- Creación de partidas públicas o privadas por invitación, configuración del tiempo antes de comenzar y unión a partidas disponibles. Las privadas no aparecen en la lista pública y validan al destinatario de la invitación. Las cuentas registradas pueden observar partidas en curso públicas o privadas, sin ocupar un asiento.
	- Alternativa de partida contra un oponente controlado por el sistema ante ausencia de otro jugador.
	- Validación autoritativa en el servidor de cada jugada conforme a las reglas de Reversi, cálculo de flanqueo y volteo, control de turnos y temporizadores, jugada automática durante los dos primeros agotamientos consecutivos, derrota en el tercero y abandono voluntario. Se concede una ventana de reconexión de 30 segundos tras detectar la desconexión, sin detener el turno; su vencimiento concluye la partida activa como Inconclusa, sin ganador. El estado se difunde a los clientes y se sincroniza con la base de datos; ante un fallo de persistencia se conserva en memoria y se reintenta el guardado.
	- Consulta de las reglas de Reversi durante una partida en curso.
4. **Historial, estadísticas y clasificación:**
	- Persistencia de partidas finalizadas o inconclusas y su secuencia de movimientos.
	- Consulta del historial personal y repetición de jugadas para cuentas registradas. Las estadísticas y la clasificación consideran únicamente partidas finalizadas habilitadas para su cómputo; excluyen las partidas contra el sistema, con invitados o inconclusas.
5. **Interacción social y moderación:**
	- Búsqueda de cuentas activas, envío de solicitudes de amistad, aceptación o rechazo de solicitudes recibidas y eliminación de amistades. La búsqueda excluye la cuenta propia y los amigos aceptados. No se incluye cancelación de solicitudes enviadas.
	- Chat entre participantes de partidas en curso formadas por cuentas registradas, con historial y detección de contenido prohibido. No se habilita contra el sistema ni con invitados. Admite hasta 200 caracteres por mensaje y dos mensajes por cuenta en una ventana de un segundo. Tres infracciones en 24 horas aplican un muteo de diez minutos, sin impedir la lectura del chat.
6. **Bitácora y auditoría operativa:**
	- Registro estructurado y sanitizado de eventos relevantes y fallos técnicos para trazabilidad y diagnóstico sin exponer datos confidenciales ni detalles internos al cliente.

### Fuera de la frontera del sistema

- **`DEP-01` — Servicio externo de correo electrónico (SMTP):** El sistema delega en un proveedor SMTP externo la entrega física de los correos con códigos de verificación, restablecimiento de contraseña y 2FA. 
- **Entorno de ejecución e infraestructura de red:** La conectividad de red entre cliente y servidor, así como la administración del sistema operativo anfitrión y de la instancia de SQL Server como servicio base, pertenecen al entorno de despliegue y no forman parte de la lógica construida.

### Actores e interesados

Los actores principales son el jugador con cuenta registrada y el invitado con sesión temporal. El proveedor SMTP es un servicio externo colaborador; el oponente automático forma parte del sistema. La siguiente tabla identifica a los interesados y las fuentes de restricciones; sus entradas no representan necesariamente actores del diagrama de casos de uso:

| ID         | Actor / Stakeholder          | Relación e interés principal                                                                                                                                                                  |
| ---------- | ---------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **STK-01** | **Jugador**                  | Usuario principal de los servicios de partida, comunicación y consulta. Busca jugar de forma sencilla, justa y confiable, conservar su progreso y recuperarse ante interrupciones temporales. |
| **STK-02** | **Equipo de desarrollo**     | Responsable de diseñar, implementar, probar, desplegar y mantener el sistema. Requiere cambios localizados, módulos comprobables de forma independiente y control de dependencias.               |
| **STK-05** | **Adversario**               | Puede intentar manipular el cliente, enviar jugadas ilegales, alterar mensajes o acceder sin autorización.                                                                                    |
| **STK-06** | **Autoridad organizacional** | Establece restricciones obligatorias de alcance, tecnología, proceso y criterios de evaluación.                                                                                               |
| **STK-07** | **Responsable del producto** | Define capacidades y prioriza valor dentro del tiempo disponible.                                                                                                                             |

---

## 3.2 Especificación de requisitos

### Requisitos funcionales

#### Módulo Jugador y cuenta (`JUG`)
- **RF-JUG-01:** El sistema debe autenticar las credenciales de acceso de un jugador.
- **RF-JUG-02:** El sistema debe permitir la edición de los datos de perfil del jugador.
- **RF-JUG-03:** El sistema debe permitir el registro de jugadores.
- **RF-JUG-04:** El sistema debe permitir jugar sin necesidad de una cuenta de jugador.
- **RF-JUG-05:** El sistema debe permitirle al jugador consultar su información de perfil.
- **RF-JUG-06:** El sistema debe permitir consultar la información de perfil pública de otro jugador.
- **RF-JUG-07:** El sistema debe enviar un código de verificación temporal por correo electrónico para confirmar el registro de una cuenta nueva.
- **RF-JUG-08:** El sistema debe enviar un código de verificación temporal por correo electrónico para autorizar el restablecimiento de la contraseña.
- **RF-JUG-09:** El sistema debe validar las credenciales antes de solicitar el código de inicio de sesión por correo; la interfaz no debe esperar la entrega física del mensaje.
- **RF-JUG-10:** El sistema debe permitir desactivar la cuenta propia tras verificar la contraseña actual, conservar su historial y revocar sus sesiones. El correo de una cuenta desactivada permanece reservado.
- **RF-JUG-11:** El sistema debe guardar las preferencias de idioma y personalización de cuentas registradas; los invitados pueden cambiar el idioma localmente.
- **RF-JUG-12:** El sistema debe limitar los intentos de inicio de sesión y las comprobaciones de códigos. Los códigos tienen vigencia de cinco minutos y dejan de ser utilizables tras cinco comprobaciones incorrectas.
- **RF-JUG-13:** La solicitud de recuperación no debe revelar si el correo corresponde a una cuenta activa. La confirmación debe recibir el código y la nueva contraseña en un mismo formulario.

#### Módulo Partida y reglas de juego (`PAR`)
- **RF-PAR-01:** El sistema debe controlar el tiempo límite asignado a cada turno de juego.
- **RF-PAR-02:** El sistema debe ejecutar una jugada válida aleatoria en los dos primeros turnos consecutivos agotados por un participante.
- **RF-PAR-03:** El sistema debe declarar la derrota al tercer turno consecutivo agotado, sin otra jugada automática. Una jugada manual válida reinicia el contador individual.
- **RF-PAR-04:** El sistema debe validar jugadas conforme a las reglas de Reversi.
- **RF-PAR-05:** El sistema debe calcular el resultado de una jugada.
- **RF-PAR-06:** El sistema debe compartir el nuevo estado del tablero al realizarse una nueva jugada.
- **RF-PAR-07:** El sistema debe permitir la creación de partidas.
- **RF-PAR-08:** El sistema debe permitir a un jugador unirse a una partida cuando la partida aún no inicia y hay un cupo disponible.
- **RF-PAR-09:** El creador debe poder configurar el tiempo por turno entre 10 y 120 segundos antes de iniciar; el valor predeterminado es de 40 segundos.
- **RF-PAR-10:** El sistema debe permitir una alternativa de juego contra el sistema ante la ausencia de oponente.
- **RF-PAR-11:** El sistema debe permitir la consulta de las reglas de Reversi durante una partida en curso.
- **RF-PAR-12:** El sistema debe permitir a cuentas registradas observar partidas en curso, públicas o privadas, sin ocupar un asiento ni alterar su resultado al cerrar la vista.
- **RF-PAR-13:** El sistema debe permitir recuperar la conexión durante 30 segundos desde la detección de desconexión, manteniendo el turno en marcha. Si la ventana vence y la partida sigue activa, debe concluir como Inconclusa, sin ganador.
- **RF-PAR-14:** El abandono voluntario de un participante debe finalizar la partida y conceder la victoria al oponente.
- **RF-PAR-15:** El servidor debe conservar el estado de juego aceptado en memoria y reintentar la sincronización ante indisponibilidad de la base de datos, sin revertir jugadas confirmadas por ese motivo.

#### Módulo Social y Moderación (`SOC`)
- **RF-SOC-01:** El sistema debe transmitir mensajes de hasta 200 caracteres entre participantes de una partida en curso entre cuentas registradas, con un límite de dos mensajes por cuenta en una ventana de un segundo.
- **RF-SOC-02:** El sistema debe registrar las violaciones al código de conducta detectadas en el chat.
- **RF-SOC-03:** El sistema debe aplicar un muteo de diez minutos al acumular tres infracciones de chat en 24 horas, considerando las infracciones de la cuenta entre partidas.
- **RF-SOC-04:** El sistema debe permitir buscar cuentas activas, enviar solicitudes de amistad, consultar las recibidas pendientes, aceptarlas o rechazarlas y eliminar amistades existentes, evitando relaciones duplicadas.
- **RF-SOC-05:** El sistema debe permitirle al jugador consultar si cuenta con un muteo activo.

#### Módulo Historial (`HIS`)
- **RF-HIS-01:** El sistema debe registrar el resultado y motivo de conclusión de las partidas, distinguiendo una partida inconclusa de una victoria, derrota o empate.
- **RF-HIS-02:** El sistema debe permitir la consulta de partidas pasadas.
- **RF-HIS-03:** El sistema debe permitir consultar estadísticas y clasificación calculadas únicamente con partidas finalizadas habilitadas para estadísticas, excluyendo sistema, invitados e inconclusas.

### Restricciones tecnológicas, supuestos y condiciones organizacionales

- **RES-TEC-01:** La persistencia deberá implementarse utilizando Entity Framework.
- **RES-TEC-02:** La comunicación remota entre cliente y servidor deberá implementarse mediante WCF.
- **RES-TEC-03:** El cliente de escritorio deberá implementarse utilizando Windows Presentation Foundation (WPF).
- **RES-TEC-04:** La persistencia relacional del sistema deberá utilizar Microsoft SQL Server.
- **ASM-01 (Postergado):** El modo offline se excluye del entregable principal para priorizar la arquitectura cliente-servidor en línea acordada con `STK-06`.
- **ASM-02 (Actualizado):** Se asume un alcance operativo base de 8 jugadores activos concurrentes (4 partidas simultáneas de 2 jugadores).
- **ORG-01 / ORG-02 / ORG-03:** Equipo de desarrollo de dos personas dentro del periodo escolar asignado, asumiendo diseño, implementación, pruebas, documentación y despliegue.

---

## 3.3 Casos de uso

**Nota:** **SJR** = Sistema de Juego de Reversi. **FN** = Flujo normal. **FA** = Flujo alterno. **FE** = Flujo de excepción.

### Índice de Casos de Uso

| ID    | Nombre                                                                          |
| ----- | ------------------------------------------------------------------------------- |
| CU-01 | [[#CU-01 Crear cuenta\|Crear cuenta]]                                           |
| CU-02 | [[#CU-02 Reiniciar contraseña\|Reiniciar contraseña]]                           |
| CU-03 | [[#CU-03 Mostrar información de cuenta\|Mostrar información de cuenta]]         |
| CU-04 | [[#CU-04 Modificar nombre de usuario\|Modificar nombre de usuario]]             |
| CU-05 | [[#CU-05 Modificar contraseña\|Modificar contraseña]]                           |
| CU-06 | [[#CU-06 Guardar foto de perfil\|Guardar foto de perfil]]                       |
| CU-07 | [[#CU-07 Mostrar estadísticas del jugador\|Mostrar estadísticas del jugador]]   |
| CU-08 | [[#CU-08 Guardar fondo del tablero\|Guardar fondo del tablero]]                 |
| CU-09 | [[#CU-09 Modificar idioma de interfaz\|Modificar idioma de interfaz]]           |
| CU-10 | [[#CU-10 Desactivar cuenta\|Desactivar cuenta]]                                 |
| CU-11 | [[#CU-11 Crear partida\|Crear partida]]                                         |
| CU-12 | [[#CU-12 Mostrar información de partida\|Mostrar información de partida]]       |
| CU-13 | [[#CU-13 Mostrar partidas disponibles\|Mostrar partidas disponibles]]           |
| CU-14 | [[#CU-14 Modificar partida\|Modificar partida]]                                 |
| CU-15 | [[#CU-15 Unirse a partida\|Unirse a partida]]                                   |
| CU-16 | [[#CU-16 Realizar movimiento\|Realizar movimiento]]                             |
| CU-17 | [[#CU-17 Abandonar partida\|Abandonar partida]]                                 |
| CU-18 | [[#CU-18 Mostrar historial de partidas\|Mostrar historial de partidas]]         |
| CU-19 | [[#CU-19 Mostrar información de movimiento\|Mostrar información de movimiento]] |
| CU-20 | [[#CU-20 Consultar instrucciones\|Consultar instrucciones]]                     |
| CU-21 | [[#CU-21 Enviar solicitud de amistad\|Enviar solicitud de amistad]]             |
| CU-22 | [[#CU-22 Mostrar solicitudes de amistad\|Mostrar solicitudes de amistad]]       |
| CU-23 | [[#CU-23 Responder solicitud de amistad\|Responder solicitud de amistad]]       |
| CU-24 | [[#CU-24 Mostrar amigos\|Mostrar amigos]]                                       |
| CU-25 | [[#CU-25 Eliminar amigo\|Eliminar amigo]]                                       |
| CU-26 | [[#CU-26 Enviar mensaje\|Enviar mensaje]]                                       |
| CU-27 | [[#CU-27 Leer mensajes\|Leer mensajes]]                                         |
| CU-28 | [[#CU-28 Entrar como invitado\|Entrar como invitado]]                           |

Véase la [[#Figura 3.1|Figura 3.1]] en el Anexo C. El actor abstracto «Usuario del juego» reúne las funciones comunes que heredan Jugador e Invitado. Cada especialización conserva sus funciones específicas y el servicio de correo se representa como actor externo mediante notación rectangular.

---

Los identificadores **GUI-** nombran vistas o mensajes conceptuales; varios pueden presentarse como diálogos dentro de una misma pantalla. FN significa flujo normal, FA flujo alterno y FE flujo de excepción.

Condiciones comunes de los casos de uso:

- El cliente valida antes de enviar; el servidor comprueba las reglas y la autorización. Una sesión inválida o vencida exige volver a iniciar sesión.
- Cancelar antes de confirmar no envía la modificación. Cerrar una pantalla después de enviar no garantiza cancelar una operación que ya procesa el servidor.
- Si se pierde la respuesta de una modificación, el resultado queda sin confirmar: el servidor pudo completarla. El cliente conserva su último estado confirmado, sin asegurar éxito ni reversión.
- Una consulta fallida se informa como falta de disponibilidad, no como una lista vacía. Los datos confirmados disponibles se conservan sin presentarlos como recién actualizados. Los errores recuperables no cierran la aplicación.
- Los mensajes describen la operación afectada. Los detalles técnicos quedan en la bitácora con correlación, sin contraseñas, códigos de verificación ni otros secretos.

### CU-01 Crear cuenta

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** cree una cuenta proporcionando sus datos y verificando que tiene acceso al correo electrónico indicado para poder jugar.

#### Precondiciones

- El **Jugador** no debe tener una sesión iniciada.
- Debe existir comunicación entre el cliente y el servidor.
- El **Jugador** debe disponer de acceso al correo electrónico que desea registrar.

#### Disparador

El **Jugador** selecciona la opción Crear cuenta en la **GUI-LoginScreen**.

#### Flujo normal

1. El **SJR** muestra la **GUI-AccountCreation** con los campos para el nombre de usuario, correo electrónico, contraseña y confirmación de contraseña.
2. El **Jugador** ingresa su nombre de usuario, correo electrónico, contraseña y confirmación de contraseña.
3. Opcionalmente, el **Jugador** selecciona una foto de perfil.
4. El **SJR** comprueba que la foto de perfil seleccionada sea válida. (**FA-07**)
5. El **Jugador** selecciona la opción de continuar con el registro.
6. El **SJR** verifica que todos los datos obligatorios hayan sido proporcionados. (FA-09)
7. El **SJR** valida el formato del correo electrónico. (FA-08)
8. El **SJR** valida el formato del nombre y comprueba su disponibilidad. (**FA-05**) (**FA-10**)
9. El **SJR** comprueba que el correo no pertenezca a otra cuenta, activa o desactivada. (**FA-06**)
10. El **SJR** comprueba que ambas contraseñas coincidan y cumplan la política establecida. (**FA-01) (FA-02)**
11. El **SJR** reserva capacidad de envío, genera un código de seis dígitos válido por cinco minutos y programa el correo en segundo plano. (**FE-02**)
12. El **SJR** muestra la **GUI-ConfirmationCodeRequired** con el campo para ingresar el código recibido.
13. El **SJR** inicia en segundo plano la consulta del estado del envío, durante un máximo de doce segundos. (**FE-02**)
14. El **SJR** actualiza el aviso de la **GUI-ConfirmationCodeRequired** con el estado del envío. (**FE-02**)
15. El **Jugador** introduce el código en el campo.
16. El **Jugador** selecciona la opción para validar el código recibido.
17. El **SJR** comprueba que el código corresponda al proceso de registro, se encuentre vigente y no haya sido utilizado. (**FA-03) (FA-04)**
18. El **SJR** cierra la **GUI-ConfirmationCodeRequired**
19. El **SJR** almacena de forma segura la contraseña.
20. El **SJR** crea una **Cuenta** con estado activo en la base de datos a partir de los datos proporcionados e invalida el código de verificación utilizado. (**FE-03**)
21. El **SJR** muestra la **GUI-AccountCreationSuccessful** informando que la cuenta fue creada correctamente con la opción para cerrar.
22. El **Jugador** selecciona la opción para cerrar la **GUI-AccountCreationSuccessful**
23. El **SJR** cierra la **GUI-AccountCreationSuccessful** y muestra la **GUI-LoginScreen** con el correo registrado; no inicia sesión automáticamente.

#### Flujos alternos

**FA-01. Contraseñas diferentes**

1. El **SJR** muestra la **GUI-PasswordMismatch** informando al jugador que las contraseñas no coinciden y con la opción para cerrarla.
2. El **Jugador** selecciona la opción para cerrar la **GUI-PasswordMismatch**
3. El **SJR** cierra la **GUI-PasswordMismatch**
4. El flujo continúa en el paso 2 del FN.

**FA-02. Contraseña no cumple la política**

1. El **SJR** muestra la **GUI-InvalidPasswordFormat** informando qué requisitos no se cumplen y con la opción para cerrarla.
2. El **Jugador** selecciona la opción para cerrar la **GUI-InvalidPasswordFormat**.
3. El **SJR** cierra la **GUI-InvalidPasswordFormat**.
4. El flujo continúa en el paso 2 del FN.

**FA-03. Código incorrecto**

1. El **SJR** muestra la **GUI-InvalidConfirmationCode** indicando que se rechazó el código porque es incorrecto y con la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-InvalidConfirmationCode**.
3. El **SJR** cierra la **GUI-InvalidConfirmationCode**.
4. El flujo continúa en paso 15 del FN.

**FA-04. Código expirado**

1. El **SJR** informa que el código venció por tiempo o por cinco comprobaciones incorrectas.
2. El **Jugador** cierra el aviso.
3. Termina el intento; para obtener otro código debe iniciar otra solicitud de registro.

**FA-05. Nombre de usuario ocupado**

1. El **SJR** muestra la **GUI-UsernameAlreadyTaken** indicando que el nombre ya pertenece a otra cuenta y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-UsernameAlreadyTaken**.
3. El **SJR** cierra la **GUI-UsernameAlreadyTaken**.
4. El flujo continúa en el paso 2 del FN.

**FA-06. Correo electrónico ya registrado**

1. El **SJR** muestra la **GUI-EmailAlreadyTaken** indicando que el correo pertenece a otra cuenta y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-EmailAlreadyTaken**.
3. El **SJR** cierra la **GUI-EmailAlreadyTaken**.
4. El flujo continúa en el paso 2 del FN.

**FA-07. Imagen de perfil inválida o no procesable**

1. El **SJR** muestra la **GUI-ImageNotSupported** indicando que la imagen seleccionada de perfil no es válida y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-ImageNotSupported**.
3. El **SJR** cierra la **GUI-ImageNotSupported**.
4. El flujo continúa en el paso 3 del FN.

**FA-08. Formato de correo inválido**

1. El **SJR** muestra la **GUI-InvalidEmailFormat** indicando que el formato del correo no es válido y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-InvalidEmailFormat**.
3. El **SJR** cierra la **GUI-InvalidEmailFormat**.
4. El flujo continúa en el paso 2 del FN.

**FA-09. Datos faltantes**

1. El **SJR** muestra la **GUI-MissingRequiredInformation** indicando que los datos requeridos no están completos y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-MissingRequiredInformation**.
3. El **SJR** cierra la **GUI-MissingRequiredInformation**.
4. El flujo continúa en el paso 2 del FN.

**FA-10. Nombre con formato inválido**

1. El **SJR** informa los requisitos incumplidos y permite corregir el nombre en el formulario.
2. El flujo continúa en el paso 2 del FN.

**FA-11. Cancelación de la confirmación**

1. El **Jugador** cierra el diálogo sin confirmar el registro.
2. El **SJR** conserva la pantalla de creación y descarta los datos temporales de confirmación del intento.

#### Flujos de excepción

**FE-01. Fallo de comunicación**

1. El **SJR** informa que no pudo completar o confirmar el registro y mantiene la pantalla disponible.
2. Si la creación ya fue enviada, se aplica la condición común de resultado sin confirmar.

**FE-02. Fallo en la solicitud, el envío o el seguimiento del correo**

Si falla la reserva de envío o el guardado del código:

1. El **SJR** muestra la **GUI-VerificationCodeRequestError** indicando que no pudo solicitar el código, con la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-VerificationCodeRequestError**.
3. El **SJR** cierra la **GUI-VerificationCodeRequestError**.
4. El **SJR** conserva la **GUI-AccountCreation** con los datos ingresados.
5. Termina el intento de solicitar el código.

Si la solicitud fue aceptada, pero falla el envío o su seguimiento:

1. El **SJR** actualiza el aviso de la **GUI-ConfirmationCodeRequired** indicando si el correo no pudo enviarse, no se pudo consultar su estado o terminó el tiempo de consulta sin un resultado definitivo.
2. El flujo continúa en el paso 15 del FN.

**FE-03. Error al almacenar la cuenta**

1. El **SJR** no informa éxito sin confirmación e indica que no pudo completar o confirmar el registro.
2. Si el código ya fue consumido, debe solicitarse otro para reiniciar el registro.

#### Postcondiciones

**En caso de éxito:**

- Existe una nueva cuenta activa.
- El nombre y correo son únicos.
- La contraseña queda almacenada de forma segura.
- El correo fue verificado.
- El código utilizado quedó invalidado.

**En caso de fallo:**

- No existe una cuenta utilizable creada parcialmente.

### CU-02 Reiniciar contraseña

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** establezca una nueva contraseña mediante la verificación del acceso al correo electrónico asociado a su **Cuenta**.

#### Precondiciones

- El **Jugador** no debe tener una sesión iniciada.
- Debe existir comunicación entre el cliente y el servidor.
- El **Jugador** debe disponer de acceso al correo electrónico asociado a su **Cuenta**.

#### Disparador

El **Jugador** selecciona la opción Reiniciar contraseña en la **GUI-LoginScreen**.

#### Flujo normal

1. El **SJR** solicita el correo en la **GUI-PasswordReset**.
2. El **Jugador** proporciona el correo y continúa. (**FA-01**) (**FA-02**) (**FA-09**)
3. El **SJR** busca una cuenta activa. Si existe, genera un código de seis dígitos válido por cinco minutos y programa su envío en segundo plano. (**FA-03**) (**FE-02**)
4. El **SJR** comunica que, si existe una cuenta válida asociada, recibirá un correo; no revela el resultado de la búsqueda.
5. El **SJR** muestra la **GUI-NewPasswordRequired** con el código, nueva contraseña y confirmación en un mismo formulario.
6. El **Jugador** introduce los tres valores y confirma. (**FA-09**)
7. El **SJR** comprueba formato del código, coincidencia de contraseñas y política de contraseña. (**FA-04**) (**FA-07**) (**FA-08**)
8. El servidor verifica que el código corresponda al correo y a la recuperación, esté vigente y no esté consumido. (**FA-04**) (**FA-05**) (**FA-06**)
9. El **SJR** consume el código y sustituye el hash de la contraseña. (**FE-01**) (**FE-03**)
10. El **SJR** informa el éxito y vuelve a la **GUI-LoginScreen** con el correo proporcionado, sin iniciar sesión.

#### Flujos alternos

**FA-01. Correo no proporcionado**

1. El **SJR** solicita el dato obligatorio y permite corregirlo en el paso 2 del FN.

**FA-02. Formato de correo inválido**

1. El **SJR** informa el formato inválido y permite corregirlo en el paso 2 del FN.

**FA-03. Correo sin cuenta activa asociada**

1. El **SJR** no programa un correo y devuelve la misma confirmación no reveladora del paso 4 del FN.
2. Continúa mostrando el formulario, sin revelar si existe la cuenta. La confirmación posterior no permite restablecer una cuenta inexistente o desactivada.

**FA-04. Código incorrecto o con formato inválido**

1. El **SJR** informa que el código no es válido y permite volver al paso 6 del FN mientras el intento siga vigente.
2. Las comprobaciones incorrectas en el servidor consumen los intentos disponibles del código.

**FA-05. Código vencido o con intentos agotados**

1. Al superar cinco minutos o alcanzar cinco comprobaciones incorrectas, el código deja de ser utilizable.
2. El **SJR** informa su vencimiento y termina el intento. Para continuar debe iniciarse otra recuperación.

**FA-06. Código consumido o inexistente**

1. El **SJR** devuelve la respuesta de código inválido, sin revelar si fue usado.
2. El jugador puede reiniciar la recuperación si no dispone de un código vigente.

**FA-07. Contraseñas diferentes**

1. El **SJR** señala la diferencia y mantiene el formulario para corregirla en el paso 6 del FN.

**FA-08. Contraseña fuera de política**

1. El **SJR** informa los requisitos incumplidos y mantiene el formulario para corregirlos en el paso 6 del FN.

**FA-09. Cancelación**

1. El **Jugador** cierra el diálogo antes de confirmar.
2. El **SJR** permanece en el inicio de sesión sin solicitar el cambio de contraseña.

#### Flujos de excepción

**FE-01. Fallo de comunicación**

1. El **SJR** informa que no pudo completar o confirmar la recuperación y mantiene disponible el inicio de sesión.
2. Si se perdió la respuesta de la actualización, no garantiza que la contraseña anterior siga vigente.

**FE-02. No se puede preparar el correo**

1. Si falla la reserva de envío o el guardado del código, el **SJR** informa que la solicitud no pudo completarse.
2. Tras aceptar la solicitud, los problemas del proveedor se gestionan y registran en segundo plano.

**FE-03. Error al sustituir la contraseña**

1. El **SJR** no presenta el cambio como confirmado e informa el fallo.
2. El código puede haber sido consumido antes del fallo; en ese caso debe iniciarse otra recuperación.

#### Postcondiciones

**En caso de éxito:**

- La contraseña nueva sustituye a la anterior y se almacena mediante un hash seguro.
- El código consumido no puede reutilizarse. El jugador permanece sin sesión iniciada.

**En caso de fallo:**

- No se informa éxito sin confirmación; ante pérdida de respuesta se aplica la condición común de resultado sin confirmar.

### CU-03 Mostrar información de cuenta

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** consulte la información autorizada de su propia **Cuenta** o la información pública de la **Cuenta** de otro **Jugador**.

#### Precondiciones

- El **Jugador** debe tener una sesión de cuenta registrada y activa.
- Debe existir comunicación entre el cliente y el servidor.

#### Disparador

El **Jugador** selecciona la opción para consultar un perfil propio o de otro **Jugador**.

#### Flujo normal

1. El **Jugador** selecciona el perfil que desea consultar.
2. El **SJR** obtiene el identificador de la **Cuenta** seleccionada.
3. El **SJR** verifica que la **Cuenta** exista y se encuentre activa. (**FA-01**)
4. El **SJR** determina si la **Cuenta** consultada pertenece al **Jugador** autenticado. (**FA-02**)
5. El **SJR** consulta el nombre de usuario, foto de perfil e información pública de la **Cuenta**. (**FA-04**) (**FE-02**)
6. El **SJR** obtiene las estadísticas disponibles del **Jugador**. (**FA-03**)
7. El **SJR** muestra la **GUI-AccountInformation** con la información permitida.
8. El **Jugador** consulta la información mostrada.
9. El **Jugador** selecciona la opción para cerrar la **GUI-AccountInformation**.
10. El **SJR** cierra la **GUI-AccountInformation** y muestra la GUI desde la cual se realizó la consulta.

#### Flujos alternos

**FA-01. Cuenta inexistente o desactivada**

1. El **SJR** muestra la **GUI-AccountNotAvailable** indicando que la **Cuenta** solicitada no se encuentra disponible y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-AccountNotAvailable**.
3. El **SJR** cierra la **GUI-AccountNotAvailable**.
4. Termina el caso de uso.

**FA-02. Consulta de la cuenta propia**

1. El **SJR** determina que la **Cuenta** pertenece al **Jugador** autenticado.
2. El **SJR** incluye la información privada autorizada, como el correo electrónico.
3. El flujo continúa en el paso 5 del FN.

**FA-03. Jugador sin partidas finalizadas**

1. El **SJR** determina que no existen partidas finalizadas para calcular estadísticas.
2. El **SJR** muestra los valores estadísticos correspondientes en cero.
3. El flujo continúa en el paso 7 del FN.

**FA-04. Cuenta sin foto de perfil personalizada**

1. El **SJR** determina que la **Cuenta** no posee una foto de perfil personalizada.
2. El **SJR** utiliza la imagen de perfil predeterminada.
3. El flujo continúa en el paso 6 del FN.

#### Flujos de excepción

**FE-01. No se puede conectar con el servidor**

1. El **SJR** muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-ServerConnectionFailed**.
3. El **SJR** cierra la **GUI-ServerConnectionFailed**.
4. Termina el caso de uso.

**FE-02. Error al consultar la información de la cuenta**

1. El **SJR** muestra la **GUI-AccountInformationRetrievalError** indicando que no fue posible obtener la información con la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-AccountInformationRetrievalError**.
3. El **SJR** cierra la **GUI-AccountInformationRetrievalError**.
4. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- Se muestra el perfil autorizado; el correo solo se presenta al propietario.

**En caso de fallo:**

- Se conservan los datos confirmados disponibles. Si falla la imagen, puede mantenerse la anterior o la predeterminada sin cerrar la aplicación.

### CU-04 Modificar nombre de usuario

#### Actor principal

Jugador.

#### Objetivo

Permitir que un Jugador modifique el nombre de usuario asociado a su propia **Cuenta.**

#### Precondiciones

- El **Jugador** debe tener una sesión iniciada.
- La **Cuenta** debe encontrarse activa.
- Debe existir comunicación entre el cliente y el servidor.

#### Disparador

El **Jugador** selecciona la opción para modificar su nombre de usuario en la **GUI-AccountInformation**.

#### Flujo normal

1. El **SJR** muestra la **GUI-UsernameModification** con el nombre de usuario actual y el campo para ingresar uno nuevo.
2. El **Jugador** ingresa el nuevo nombre de usuario.
3. El **Jugador** selecciona la opción para confirmar.
4. El **SJR** verifica que el nuevo nombre haya sido proporcionado. (FA-01)
5. El **SJR** verifica el formato y que el nombre difiera del actual. (**FA-02**) (**FA-05**)
6. El **SJR** comprueba que el nuevo nombre no se encuentre utilizado por otra **Cuenta**. (FA-03)
7. El **SJR** sustituye el nombre de usuario anterior por el nuevo. (FE-02)
8. El **SJR** cierra la **GUI-UsernameModification**.
9. El **SJR** muestra la **GUI-UsernameModificationSuccessful** indicando que el cambio se realizó efectivamente y con la opción para cerrar.
10. El **Jugador** selecciona la opción para cerrar la **GUI-UsernameModificationSuccessful**.
11. El **SJR** cierra la **GUI-UsernameModificationSuccessful** y muestra la **GUI-AccountInformation** actualizada.

#### Flujos alternos

FA-01. Nombre de usuario no proporcionado

1. El SJR muestra la **GUI-MissingRequiredInformation** indicando que faltan datos requeridos y con la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-MissingRequiredInformation**.
3. El SJR cierra la **GUI-MissingRequiredInformation**.
4. El flujo continúa en el paso 2 del FN.

FA-02. Nombre de usuario con formato inválido

1. El SJR muestra la **GUI-InvalidUsernameFormat** indicando que el nombre no sigue el formato permitido y con la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-InvalidUsernameFormat**.
3. El SJR cierra la **GUI-InvalidUsernameFormat**.
4. El flujo continúa en el paso 2 del FN.

FA-03. Nombre de usuario ocupado

1. El SJR muestra la **GUI-UsernameAlreadyTaken** indicando que el nombre ya fue usado en otra cuenta y con la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-UsernameAlreadyTaken**.
3. El SJR cierra la **GUI-UsernameAlreadyTaken**.
4. El flujo continúa en el paso 2 del FN.

FA-04. El jugador cancela la modificación

1. El Jugador selecciona la opción para cancelar.
2. El SJR cierra la **GUI-UsernameModification**.
3. El SJR muestra la **GUI-AccountInformation** sin realizar cambios.
4. Termina el caso de uso.

**FA-05. El nombre no cambia**

1. El **SJR** compara el nombre propuesto y el actual sin distinguir mayúsculas ni espacios exteriores.
2. Si son iguales, pide un nombre distinto y vuelve al paso 2 del FN sin guardar.

#### Flujos de excepción

FE-01. No se puede conectar con el servidor

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed**.
3. El SJR cierra la **GUI-ServerConnectionFailed**.
4. Termina el caso de uso.

FE-02. Error al actualizar la cuenta

1. El SJR conserva en la vista el último nombre confirmado, sin asegurar la reversión de un cambio cuya respuesta se perdió.
2. El SJR muestra la **GUI-UsernameModificationPersistenceError** indicando que ocurrió un error al guardar el cambio y con la opción para cerrar.
3. El Jugador selecciona la opción para cerrar la **GUI-UsernameModificationPersistenceError**.
4. El SJR cierra la **GUI-UsernameModificationPersistenceError**.
5. Termina el caso de uso.

#### Postcondiciones

En caso de éxito:

- La **Cuenta** conserva el nuevo nombre de usuario.
- El nuevo nombre continúa siendo único dentro del sistema.

En caso de fallo:

- Se conserva el último nombre confirmado en la vista; una nueva consulta permite comprobar un cambio sin respuesta.

### CU-05 Modificar contraseña

#### Actor principal

Jugador.

#### Objetivo

Permitir que un Jugador autenticado sustituya la contraseña de su Cuenta después de comprobar su contraseña actual.

#### Precondiciones

- El Jugador debe tener una sesión iniciada.
- La Cuenta debe encontrarse activa.
- Debe existir comunicación entre el cliente y el servidor.

#### Disparador

El Jugador selecciona la opción para modificar contraseña desde la **GUI-AccountInformation**.

#### Flujo normal

1. El SJR muestra la **GUI-PasswordModification** con los campos para contraseña actual, nueva contraseña y confirmación de nueva contraseña.
2. El Jugador proporciona los tres valores.
3. El Jugador selecciona la opción para confirmar.
4. El SJR verifica que todos los campos requeridos hayan sido proporcionados. (FA-01)
5. El SJR comprueba que las contraseñas nuevas coincidan. (FA-03)
6. El SJR verifica la política de contraseña. (FA-04)
7. El servidor comprueba la contraseña actual. (FA-02)
8. El SJR almacena de forma segura la nueva contraseña sustituyendo la anterior. (FE-02)
9. El SJR cierra la **GUI-PasswordModification**.
10. El SJR muestra la **GUI-PasswordModificationSuccessful** indicando que la modificación de la contraseña se realizó correctamente y la opción para cerrar.
11. El Jugador selecciona la opción para cerrar la **GUI-PasswordModificationSuccessful**.
12. El SJR cierra la **GUI-PasswordModificationSuccessful** y muestra la **GUI-AccountInformation**.

#### Flujos alternos

FA-01. Datos faltantes

1. El SJR muestra la **GUI-MissingRequiredInformation** indicando que faltan datos requeridos y con la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-MissingRequiredInformation**.
3. El SJR cierra la **GUI-MissingRequiredInformation**.
4. El flujo continúa en el paso 2 del FN.

FA-02. Contraseña actual incorrecta

1. El SJR muestra la **GUI-CurrentPasswordIncorrect** indicando que la contraseña actual ingresada no es correcta y con la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-CurrentPasswordIncorrect**.
3. El SJR cierra la **GUI-CurrentPasswordIncorrect**.
4. El flujo continúa en el paso 2 del FN.

FA-03. Nuevas contraseñas diferentes

1. El SJR muestra la **GUI-PasswordMismatch** indicando que las contraseñas no coinciden y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-PasswordMismatch**.
3. El SJR cierra la **GUI-PasswordMismatch**.
4. El flujo continúa en el paso 2 del FN.

FA-04. Nueva contraseña no cumple la política

1. El **SJR** muestra la **GUI-InvalidPasswordFormat** informando qué requisitos no se cumplen y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-InvalidPasswordFormat**.
3. El **SJR** cierra la **GUI-InvalidPasswordFormat**.
4. El flujo continúa en el paso 2 del FN.

FA-05. El jugador cancela la modificación

1. El **Jugador** selecciona la opción para cancelar.
2. El **SJR** cierra la **GUI-PasswordModification**.
3. Termina el caso de uso.

#### Flujos de excepción

FE-01. No se puede conectar con el servidor

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed**.
3. El SJR cierra la **GUI-ServerConnectionFailed**.
4. Termina el caso de uso.

FE-02. Error al almacenar la nueva contraseña

1. El SJR no presenta el cambio como confirmado si no recibe su confirmación.
2. El **SJR** muestra la **GUI-PasswordModificationPersistenceError** indicando que no fue posible actualizar la contraseña y la opción para cerrar.
3. El **Jugador** selecciona la opción para cerrar la **GUI-PasswordModificationPersistenceError**.
4. El **SJR** cierra la **GUI-PasswordModificationPersistenceError**.
5. Termina el caso de uso.

#### Postcondiciones

En caso de éxito:

- La contraseña anterior ha sido sustituida.
- La nueva contraseña queda almacenada de forma segura.

En caso de fallo:

- Un rechazo confirmado no cambia la contraseña. Si se pierde la respuesta, no se garantiza cuál contraseña quedó vigente.

### CU-06 Guardar foto de perfil

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** seleccione una imagen para utilizarla como foto de perfil asociada a su **Cuenta**.

#### Precondiciones

- Para modificar una foto existente, se requiere una cuenta registrada y consultar el perfil propio.
- Durante CU-01, la selección se conserva temporalmente hasta crear la cuenta.

#### Disparador

El **Jugador** selecciona la opción para cambiar su foto de perfil en la **GUI-AccountInformation** o **GUI-AccountCreation**.

#### Flujo normal

1. El **Jugador** selecciona cambiar la foto.
2. El **SJR** abre el selector de archivos del equipo.
3. El **Jugador** selecciona una imagen almacenada en su equipo. (**FA-02**)
4. El **SJR** comprueba que sea PNG o JPEG procesable, de hasta 5 MiB y 4096 píxeles por lado. (**FA-01**)
5. El **SJR** muestra la **GUI-ProfileImageModificationConfirmation** solicitando confirmación del usuario para utilizar la imagen seleccionada.
6. El **Jugador** confirma que desea utilizar la imagen seleccionada. (**FA-03**)
7. El **SJR** cierra la **GUI-ProfileImageModificationConfirmation**.
8. El servidor recodifica la imagen a JPEG con fondo blanco y dimensión máxima de salida de 256 píxeles, y guarda su asociación a la cuenta. Durante el registro se aplica FA-04. (**FE-02**) (**FE-01**)
9. El **SJR** sustituye la foto anterior (si existía una) asociada a la **Cuenta** del **Jugador**.
10. El **SJR** muestra la **GUI-ProfileImageModificationSuccessful** indicando que la modificación se realizó correctamente y la opción para cerrar.
11. El **Jugador** selecciona la opción para cerrar la **GUI-ProfileImageModificationSuccessful**.
12. El **SJR** cierra la **GUI-ProfileImageModificationSuccessful**.
13. El **SJR** muestra la **GUI-AccountInformation** o  **GUI-AccountCreation** con la nueva imagen.

#### Flujos alternos

**FA-01. Imagen inválida o no procesable**

1. El **SJR** muestra la **GUI-ImageNotSupported** indicando que la imagen seleccionada no es válida y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-ImageNotSupported**.
3. El **SJR** cierra la **GUI-ImageNotSupported**.
4. El flujo continúa en el paso 2 del FN.

**FA-02. El jugador cancela la selección del archivo**

1. El **Jugador** cierra el selector sin escoger una imagen.
2. El **SJR** conserva la foto anterior.
3. Termina la selección sin modificar la foto.

**FA-03. El jugador cancela antes de guardar**

1. El **Jugador** selecciona cancelar.
2. El **SJR** cierra la **GUI-ProfileImageModificationConfirmation**.
3. El **SJR** conserva la foto anterior.
4. Termina el caso de uso.

**FA-04. Selección durante el registro**

1. El **SJR** conserva la selección y su vista previa en la **GUI-AccountCreation**.
2. No guarda una foto en el servidor ni muestra éxito de actualización todavía.
3. La imagen se envía al completar CU-01; cancelar el registro descarta la selección temporal.

#### Flujos de excepción

**FE-01. No se puede conectar con el servidor**

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed**.
3. El SJR cierra la **GUI-ServerConnectionFailed**.
4. Termina el caso de uso.

**FE-02. Error al almacenar la imagen**

1. El **SJR** conserva en la vista la fotografía confirmada, sin garantizar reversión ante pérdida de respuesta.
2. El **SJR** muestra la **GUI-ProfileImagePersistenceError** indicando que no fue posible actualizar la foto de perfil y la opción para cerrar.
3. El **Jugador** selecciona la opción para cerrar la **GUI-ProfileImagePersistenceError**.
4. El **SJR** cierra la **GUI-ProfileImagePersistenceError**.
5. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- En una cuenta existente, la fotografía confirmada queda asociada a la cuenta en el servidor. En el registro queda seleccionada hasta completar CU-01.

**En caso de fallo:**

- Se conserva en la vista la foto confirmada o predeterminada; un resultado sin respuesta no se presenta como éxito.

### CU-07 Mostrar estadísticas del jugador

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** consulte las estadísticas obtenidas a partir de las partidas finalizadas de un jugador.

#### Precondiciones

- El **Jugador** debe tener una sesión de cuenta registrada y activa.
- Debe existir comunicación entre el cliente y el servidor.

#### Disparador

El **Jugador** selecciona la opción para consultar las estadísticas de un perfil.

#### Flujo normal

1. El **SJR** identifica al **Jugador** cuyas estadísticas serán consultadas.
2. El **SJR** consulta sus partidas finalizadas habilitadas para estadísticas, excluyendo partidas contra el sistema, con invitados o inconclusas. (**FA-01**)
3. El **SJR** valida los datos de las partidas consultadas. (**FA-02**)
4. El **SJR** determina el resultado obtenido en cada partida.
5. El **SJR** calcula el total de partidas jugadas, victorias, derrotas y empates.
6. El **SJR** calcula el porcentaje de victorias cuando corresponda.
7. El **SJR** muestra la **GUI-PlayerStatistics** con los valores calculados.
8. El **Jugador** consulta las estadísticas.
9. El **Jugador** selecciona la opción para cerrar.
10. El **SJR** cierra la **GUI-PlayerStatistics**.

#### Flujos alternos

**FA-01. Jugador sin partidas finalizadas**

1. El **SJR** determina que no existen partidas contabilizables y no hubo partidas excluidas por datos inconsistentes. Si hubo exclusiones, continúa en **FA-02**.
2. El **SJR** muestra la **GUI-PlayerStatistics** con valores iniciales en cero.
3. El flujo continúa en el paso 8 del FN.

**FA-02. Algunas partidas tienen datos inconsistentes**

1. El **SJR** excluye del cálculo las partidas cuyos datos no permiten reconstruir un resultado válido.
2. El **SJR** registra el motivo de exclusión en la bitácora del servidor.
3. El **SJR** calcula las estadísticas con las partidas válidas; si ninguna puede contabilizarse, los valores son cero.
4. El **SJR** muestra la **GUI-PlayerStatistics** con los valores calculados.
5. El **SJR** muestra la **GUI-PlayerStatisticsExcludedMatches** indicando que algunas partidas no fueron consideradas y con la opción para cerrar.
6. El **Jugador** selecciona la opción para cerrar la **GUI-PlayerStatisticsExcludedMatches**.
7. El **SJR** cierra la **GUI-PlayerStatisticsExcludedMatches**.
8. El flujo continúa en el paso 8 del FN.

#### Flujos de excepción

**FE-01. No se puede conectar con el servidor**

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed**.
3. El SJR cierra la **GUI-ServerConnectionFailed**.
4. Termina el caso de uso.

**FE-02. Error al consultar las partidas**

1. El **SJR** muestra la **GUI-StatisticsRetrievalError** indicando que no fue posible recuperar las estadísticas del jugador y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-StatisticsRetrievalError**.
3. El **SJR** cierra la **GUI-StatisticsRetrievalError**.
4. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- El **Jugador** visualiza estadísticas calculadas a partir de las partidas registradas.

**En caso de fallo:**

- No se modifica ninguna información persistente.

### CU-08 Guardar fondo del tablero

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** establezca una imagen personalizada como fondo de su tablero sin modificar la visualización del oponente.

#### Precondiciones

- El **Jugador** debe tener una sesión de cuenta registrada y activa.

#### Disparador

El **Jugador** selecciona la opción para personalizar el fondo del tablero en la **GUI-Settings**.

#### Flujo normal

1. El **SJR** muestra la **GUI-BackgroundImageConfiguration** con una selección de archivos del dispositivo del **Jugador**.
2. El **Jugador** selecciona una imagen. (**FA-02**)
3. El **SJR** comprueba que la imagen sea válida. (**FA-01**)
4. El **SJR** cierra la **GUI-BackgroundImageConfiguration**.
5. El **SJR** muestra la **GUI-BackgroundImageConfigurationConfirmation** solicitando la confirmación del **Jugador** para usar la imagen.
6. El **Jugador** confirma el cambio. (**FA-03**)
7. El **SJR** cierra la **GUI-BackgroundImageConfigurationConfirmation**.
8. El servidor valida el PNG o JPEG de hasta 5 MiB y 4096 píxeles por lado, lo recodifica a JPEG con fondo blanco y dimensión máxima de salida de 1024 píxeles, y guarda su referencia. Se mantiene un fondo vigente por cuenta y se limpia el sustituido después de confirmar el cambio. (**FE-02**)
9. El **SJR** muestra la **GUI-BackgroundImageConfigurationSuccessful** indicando que la imagen se configuró correctamente y la opción para cerrar.
10. El **Jugador** selecciona la opción para cerrar la **GUI-BackgroundImageConfigurationSuccessful**
11. El **SJR** cierra la **GUI-BackgroundImageConfigurationSuccessful** y muestra la **GUI-Settings**.

#### Flujos alternos

**FA-01. Imagen inválida**

1. El **SJR** muestra la **GUI-ImageNotSupported** indicando que la imagen seleccionada no es válida y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-ImageNotSupported**.
3. El **SJR** cierra la **GUI-ImageNotSupported**.
4. El flujo continúa en el paso 2 del FN.

**FA-02. Cancelación de selección**

1. El **Jugador** cancela el selector.
2. El **SJR** cierra la **GUI-BackgroundImageConfiguration**.
3. Termina el caso de uso.

**FA-03. El jugador decide conservar el fondo actual**

1. El **Jugador** cancela la modificación.
2. El **SJR** cierra la **GUI-BackgroundImageConfigurationConfirmation**.
3. Termina el caso de uso.

#### Flujos de excepción

**FE-01. No se puede conectar con el servidor**

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed**.
3. El SJR cierra la **GUI-ServerConnectionFailed**.
4. Termina el caso de uso.

**FE-02. Error al guardar la configuración**

1. El **SJR** muestra la **GUI-BackgroundImageConfigurationPersistenceError** indicando que no se pudo guardar la imagen y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-BackgroundImageConfigurationPersistenceError**.
3. El **SJR** cierra la **GUI-BackgroundImageConfigurationPersistenceError**.
4. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- El fondo queda almacenado como preferencia del **Jugador**.
- El fondo personalizado únicamente afecta la vista del **Jugador** que lo configuró.

**En caso de fallo:**

- La vista conserva la configuración confirmada. Si se perdió la respuesta, una nueva consulta permite comprobar el cambio.

### CU-09 Modificar idioma de interfaz

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** seleccione uno de los idiomas soportados por el **SJR** para visualizar la interfaz.

#### Precondiciones

- La aplicación debe estar abierta; no es obligatorio tener una sesión iniciada.

#### Disparador

El **Jugador** selecciona la opción para modificar el idioma en la **GUI-LoginScreen** o **GUI-MainMenu**.

#### Flujo normal

1. El **SJR** muestra la **GUI-LanguageSettings** con los idiomas soportados.
2. El **Jugador** selecciona un idioma. (**FA-03) (FA-02)**
3. El **SJR** muestra la **GUI-LanguageChangeConfirmation** solicitando confirmación al **Jugador** sobre el cambio de idioma.
4. El **Jugador** confirma el cambio. (**FA-04**)
5. El **SJR** comprueba que el idioma continúe disponible entre los idiomas soportados. (**FA-01**)
6. El **SJR** cierra la **GUI-LanguageChangeConfirmation**.
7. El **SJR** cierra la **GUI-LanguageSettings**.
8. Con una cuenta registrada, el **SJR** intenta guardar el idioma en el servidor, salvo que ya coincida con la última preferencia guardada conocida. Sin sesión o como invitado, el cambio es local. (**FE-01**)
9. El **SJR** carga los recursos correspondientes al idioma seleccionado. (**FE-02**)
10. El **SJR** actualiza los textos de la interfaz.

#### Flujos alternos

**FA-01. Idioma no disponible**

1. El **SJR** muestra la **GUI-LanguageNotAvailable** indicando que el idioma seleccionado no está disponible y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-LanguageNotAvailable**.
3. El **SJR** cierra la **GUI-LanguageNotAvailable**.
4. El **SJR** conserva el idioma anterior.
5. Termina el caso de uso.

**FA-02. El jugador selecciona el idioma que ya se encuentra activo**

1. El **SJR** detecta que no existe cambio.
2. El **SJR** conserva la configuración actual.
3. Termina el caso de uso.

**FA-03. El jugador cancela**

1. El **Jugador** selecciona cancelar.
2. El **SJR** cierra la **GUI-LanguageSettings**.
3. Termina el caso de uso.

**FA-04. El jugador no confirma el cambio**

1. El **Jugador** selecciona cancelar.
2. El **SJR** cierra la **GUI-LanguageChangeConfirmation**.
3. El **SJR** cierra la **GUI-LanguageSettings**.
4. Termina el caso de uso.

#### Flujos de excepción

**FE-01. Error al almacenar la preferencia**

1. El **SJR** carga los recursos del idioma seleccionado y actualiza la interfaz localmente. Si los recursos no pueden cargarse, continúa en **FE-02**.
2. El **SJR** muestra la **GUI-LanguageSettingsPersistenceError** indicando que el idioma cambió en este equipo, pero no se pudo guardar la preferencia o no se recibió la respuesta del guardado. El aviso distingue la falta de comunicación de un error informado por el servidor y advierte que al volver a entrar podría aparecer el idioma anterior.
3. El **Jugador** selecciona la opción **Cerrar**.
4. El **SJR** cierra la **GUI-LanguageSettingsPersistenceError** y mantiene el idioma seleccionado en la interfaz.
5. Termina el caso de uso, sin registrar como guardada una preferencia cuyo guardado no se haya confirmado ni reintentar automáticamente el envío.

**FE-02. Error al cargar los recursos del idioma**

1. El **SJR** conserva el idioma anterior en la interfaz; si el guardado remoto ya fue confirmado, el servidor puede conservar la preferencia nueva.
2. El **SJR** muestra la **GUI-LanguageResourcesError** indicando que ocurrió un error al cargar los recursos del idioma seleccionado y la opción cerrar.
3. El **Jugador** selecciona la opción cerrar.
4. El **SJR** cierra la **GUI-LanguageResourcesError**.
5. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- Con cuenta registrada y guardado confirmado, el idioma queda asociado a la cuenta y se intenta aplicar al iniciar sesión. Si no está disponible en el cliente o fallan sus recursos, se conserva el idioma actual y se muestra la **GUI-SavedLanguageWarning**, sin impedir el acceso ni modificar la preferencia guardada. Sin sesión o como invitado, el cambio se aplica localmente.
- Los textos propios del sistema se muestran utilizando el idioma seleccionado.

**En caso de fallo:**

- Si falla el guardado y los recursos están disponibles, el idioma seleccionado permanece activo localmente y se advierte que podría no recordarse al volver a entrar. La última preferencia guardada conocida se conserva separada del idioma mostrado.
- Si falla la carga de recursos, permanece el idioma anterior en la interfaz. El servidor puede haber guardado el nuevo idioma aunque no se haya recibido su respuesta.
- Al volver a seleccionar el idioma que coincide con la última preferencia guardada conocida, no es necesario realizar otro guardado; esto no comprueba que el servidor esté disponible.

### CU-10 Desactivar cuenta

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** desactive su propia **Cuenta** conservando la información histórica necesaria.

#### Precondiciones

- El **Jugador** debe tener una sesión iniciada.
- La **Cuenta** debe encontrarse activa.

#### Disparador

El **Jugador** selecciona la opción Desactivar cuenta desde la **GUI-AccountInformation** en su propio perfil.

#### Flujo normal

1. El **SJR** muestra la **GUI-AccountDeactivationConfirmation** solicitando confirmación.
2. El **Jugador** confirma y proporciona su contraseña actual; el servidor la verifica. (**FA-02**) (**FA-03**)
3. El **SJR** comprueba que el **Jugador** no participe en una partida activa. (**FA-01**)
4. El **SJR** modifica el estado de la **Cuenta** a desactivada sin eliminarla físicamente. (**FE-01**) (**FE-02**)
5. El **SJR** conserva las partidas, movimientos, mensajes y resultados históricos asociados.
6. El **SJR** termina la sesión del **Jugador**.
7. El **SJR** muestra la **GUI-AccountDeactivationSuccessful** indicando que la desactivación se realizó correctamente y la opción cerrar.
8. El **Jugador** selecciona la opción para cerrar la **GUI-AccountDeactivationSuccessful**.
9. El **SJR** cierra la **GUI-AccountDeactivationSuccessful**.
10. El **SJR** muestra la **GUI-LoginScreen**.

#### Flujos alternos

**FA-01. Existe una partida activa**

1. El **SJR** muestra la **GUI-ActiveMatchPreventsAccountDeactivation** indicando que una cuenta no puede ser desactivada durante una partida activa y la opción cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-ActiveMatchPreventsAccountDeactivation**.
3. El **SJR** cierra la **GUI-ActiveMatchPreventsAccountDeactivation**.
4. La **Cuenta** permanece activa.
5. Termina el caso de uso.

**FA-02. El jugador cancela la desactivación**

1. El **Jugador** selecciona cancelar.
2. El **SJR** cierra la **GUI-AccountDeactivationConfirmation**.
3. La **Cuenta** permanece activa.
4. Termina el caso de uso.

**FA-03. Contraseña actual incorrecta**

1. El **SJR** rechaza la desactivación e informa que la contraseña actual no es correcta.
2. La cuenta permanece activa; el jugador puede volver a iniciar la operación.

#### Flujos de excepción

**FE-01. No se puede conectar con el servidor**

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed**.
3. El SJR cierra la **GUI-ServerConnectionFailed**.
4. Termina el caso de uso.

**FE-02. Error al modificar el estado de la cuenta**

1. El **SJR** no confirma la desactivación y aplica la condición de resultado sin confirmar si se pierde la respuesta.
2. El **SJR** muestra la **GUI-AccountDeactivationPersistenceError** indicando que ocurrió un error al modificar el estado de la cuenta y la opción cerrar.
3. El **Jugador** selecciona la opción para cerrar la **GUI-AccountDeactivationPersistenceError**.
4. El **SJR** cierra la **GUI-AccountDeactivationPersistenceError**.
5. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- La **Cuenta** queda desactivada.
- El **Jugador** deja de poder utilizarla.
- La información histórica permanece almacenada.
- Se revocan las sesiones y el correo sigue reservado, sin permitir otra cuenta con él.

**En caso de fallo:**

- Un rechazo confirmado conserva la cuenta activa. Si se pierde la respuesta, debe comprobarse su estado antes de asegurar que no fue desactivada.

### CU-11 Crear partida

#### Actor principal

**Jugador**

#### Objetivo

Permitir que un **Jugador** cree una nueva **Partida** de Reversi contra otro **Jugador** o contra un oponente controlado por el **SJR**.

#### Precondiciones

- El **Jugador** debe tener una sesión de **Cuenta** iniciada o el **Invitado** debe tener una sesión temporal activa.
- Debe existir comunicación entre el cliente y el servidor.

#### Disparador

El **Jugador** selecciona la opción Crear partida desde la **GUI-MainMenu**.

#### Flujo normal

1. El **SJR** muestra la **GUI-MatchCreation** con la configuración de tiempo disponible por turno.
2. El **Jugador** establece un tiempo entre 10 y 120 segundos. (**FA-01**)
3. El **Jugador** selecciona la opción para crear la **Partida**. (**FA-04**)
4. El **SJR** comprueba que la configuración proporcionada sea válida. (**FA-02**)
5. El **SJR** crea una nueva **Partida**. (**FE-01**) (**FE-02**)
6. El **SJR** registra al **Jugador** creador como primer participante.
7. El **SJR** genera un **Código de partida** que identifica de forma única a la **Partida** mientras se encuentre disponible.
8. El **SJR** asocia el **Código de partida** con la **Partida** creada.
9. El **SJR** establece la distribución inicial válida del tablero de Reversi.
10. El **SJR** establece la **Partida** en estado Esperando.
11. El **SJR** cierra la **GUI-MatchCreation**.
12. El **SJR** muestra la **GUI-WaitingForOpponent** mostrando el **Código de partida** y la opción para jugar contra el sistema
13. Después de cierta cantidad de tiempo, otro **Jugador** se conecta a la partida. (**FA-03**)
14. El **SJR** asigna la configuración inicial del tablero y el turno inicial.
15. El **SJR** establece la **Partida** en estado En curso.
16. El **SJR** deja de aceptar nuevas conexiones mediante el **Código de partida**.
17. El **SJR** muestra la **GUI-Game**.

#### Flujos alternos

**FA-01. Utilizar tiempo predeterminado**

1. El **Jugador** no modifica el tiempo por turno.
2. El **SJR** asigna 40 segundos por turno.
3. El flujo continúa en el paso 4 del FN.

**FA-02. Configuración de tiempo inválida**

1. El **SJR** muestra la **GUI-InvalidTurnTime** indicando que la configuración ingresada de tiempo no es válida y la opción cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-InvalidTurnTime**.
3. El **SJR** cierra la **GUI-InvalidTurnTime**.
4. El flujo continúa en el paso 2 del FN.

**FA-03. Crear partida contra el SJR**

1. El **Jugador** selecciona jugar contra un oponente controlado por el **SJR**.
2. El **SJR** incorpora el oponente del sistema a la partida en espera existente, sin crear otra partida.
3. El **SJR** asigna la configuración inicial del tablero y el turno inicial.
4. El **SJR** establece la **Partida** en estado En curso.
5. El **SJR** deja de aceptar conexiones mediante el **Código de partida.**
6. El **SJR** muestra la **GUI-Game**.
7. Termina el caso de uso.

**FA-04. El jugador cancela la creación**

1. El **Jugador** selecciona cancelar.
2. El **SJR** cierra la **GUI-MatchCreation**.
3. El **SJR** muestra la **GUI-MainMenu**.
4. Termina el caso de uso.

**FA-05. Jugador cancela búsqueda de oponente**

1. El **Jugador** selecciona cancelar.
2. El **SJR** invalida el **Código de partida**.
3. El **SJR** cierra la **GUI-WaitingForOpponent**.
4. El **SJR** muestra la **GUI-MainMenu**.
5. Termina el caso de uso.

**FA-06. Partida por invitación**

1. Una cuenta registrada selecciona un amigo para invitarlo y configura la partida.
2. El **SJR** crea una partida privada y prepara la invitación; la entrega del correo se procesa en segundo plano.
3. La partida no se publica en la lista de partidas disponibles y su ingreso se valida contra el destinatario de la invitación.
4. El creador permanece en espera hasta que se incorpore el destinatario o cancele la partida.

#### Flujos de excepción

**FE-01. No se puede conectar con el servidor**

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed**.
3. El SJR cierra la **GUI-ServerConnectionFailed**.
4. Termina el caso de uso.

**FE-02. Error al crear la partida**

1. El **SJR** evita dejar una **Partida** parcialmente registrada.
2. El **SJR** muestra la **GUI-MatchCreationPersistenceError** indicando que no se pudo crear la partida y la opción cerrar.
3. El **Jugador** selecciona la opción para cerrar la **GUI-MatchCreationPersistenceError**.
4. El **SJR** cierra la **GUI-MatchCreationPersistenceError**.
5. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- Existe una nueva **Partida**.
- El tablero posee la configuración inicial válida.
- El **Jugador** creador se encuentra registrado como participante.
- La **Partida** queda Esperando o En curso según el tipo de oponente.
- El código permite localizarla mientras espera y deja de admitir participantes al comenzar.
- Contra el sistema, el humano ocupa el asiento 1 y el sistema el 2; no se habilita chat ni cómputo estadístico.

**En caso de fallo:**

- No queda una **Partida** parcialmente creada.

### CU-12 Mostrar información de partida

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** consulte la información y el estado correspondiente a una **Partida**.

#### Precondiciones

- El **Jugador** debe tener una sesión de cuenta registrada y activa.
- Debe existir comunicación con el servidor.

#### Disparador

El **Jugador** selecciona una **Partida** para consultar su información.

#### Flujo normal

1. El **SJR** obtiene el identificador de la **Partida** seleccionada. (**FE-02**)
2. El **SJR** verifica que la **Partida** exista. (**FA-01**)
3. El **SJR** consulta los participantes.
4. El **SJR** consulta el estado de la **Partida**.
5. El **SJR** consulta la configuración de tiempo.
6. El **SJR** obtiene el último estado válido del tablero.
7. El **SJR** obtiene la cantidad de fichas de cada participante.
8. El **SJR** consulta los movimientos registrados.
9. El **SJR** obtiene el resultado si la **Partida** se encuentra finalizada. (**FA-02**)
10. El **SJR** muestra la **GUI-MatchInformation**.
11. El **Jugador** consulta la información.
12. El **Jugador** selecciona la opción para cerrar.
13. El **SJR** cierra la **GUI-MatchInformation**.

#### Flujos alternos

**FA-01. Partida inexistente**

1. El **SJR** muestra la **GUI-MatchNotFound** indicando que la partida seleccionada no existe y la opción cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-MatchNotFound**.
3. El **SJR** cierra la **GUI-MatchNotFound**.
4. Termina el caso de uso.

**FA-02. Partida aún no finalizada**

1. El **SJR** determina que todavía no existe un resultado definitivo.
2. El **SJR** muestra el estado actual sin resultado final.
3. El flujo continúa en el paso 10 del FN.

**FA-03. Repetición de una partida del historial**

1. El **SJR** muestra los movimientos recuperados y permite avanzar, retroceder o reproducirlos sobre el tablero.
2. La repetición no modifica la partida ni vuelve a ejecutar sus reglas en el servidor.

**FA-04. Observación de una partida en curso**

1. Una cuenta registrada consulta las partidas observables en curso, públicas o por invitación.
2. Al seleccionar una, el **SJR** valida que siga activa y abre la vista como observador, sin asiento de jugador.
3. El observador recibe los cambios del tablero y puede recuperar su canal ante una desconexión. Cerrar la vista no modifica la partida ni su resultado.
4. Los invitados no tienen acceso a esta opción.

#### Flujos de excepción

**FE-01. No se puede conectar con el servidor**

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed**.
3. El SJR cierra la **GUI-ServerConnectionFailed**.
4. Termina el caso de uso.

**FE-02. Error al obtener la partida**

1. El **SJR** muestra la **GUI-MatchInformationRetrievalError** indicando que los datos de la partida seleccionada no pudieron ser recuperados y la opción cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-MatchInformationRetrievalError**.
3. El **SJR** cierra la **GUI-MatchInformationRetrievalError**.
4. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- El **Jugador** visualiza la información vigente o histórica de la **Partida**.

**En caso de fallo:**

- No se presenta información fallida como actualizada; el estado confirmado disponible se conserva conforme a las condiciones comunes.

### CU-13 Mostrar partidas disponibles

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** consulte las **Partidas** creadas por otros jugadores que aún se encuentran disponibles para unirse.

#### Precondiciones

- El **Jugador** debe tener una sesión iniciada.

#### Disparador

El **Jugador** selecciona la opción Unirse a una partida desde la **GUI-MainMenu**.

#### Flujo normal

1. El **SJR** consulta las partidas públicas en estado Esperando con creador activo, excluyendo la partida propia.
2. El **SJR** excluye aquellas que ya poseen dos participantes.
3. El **SJR** excluye las partidas contra un oponente controlado por el **SJR**.
4. El **SJR** muestra la **GUI-AvailableMatches** con las partidas disponibles. (**FA-01**)
5. El **Jugador** consulta la lista (la cual se actualiza automáticamente en tiempo real mediante notificaciones del servidor mientras permanezca abierta).
6. El **Jugador** puede seleccionar una **Partida** para iniciar CU-15 Unirse a partida.

#### Flujos alternos

**FA-01. No existen partidas disponibles**

1. El **SJR** muestra la **GUI-AvailableMatches** sin partidas y un mensaje indicando que actualmente no existen partidas disponibles con la opción para cerrar.
2. El **Jugador** puede esperar a que aparezcan nuevas partidas o cerrar la GUI.

**FA-02. El jugador cierra la lista**

1. El **Jugador** selecciona la opción para volver.
2. El **SJR** cierra la **GUI-AvailableMatches**.
3. El **SJR** muestra la **GUI-MainMenu**.
4. Termina el caso de uso.

#### Flujos de excepción

**FE-01. No se puede conectar con el servidor**

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed**.
3. El SJR cierra la **GUI-ServerConnectionFailed**.
4. Termina el caso de uso.

**FE-02. Error al consultar las partidas**

1. El **SJR** muestra la **GUI-AvailableMatchesRetrievalError** indicando que no pudo consultar las partidas disponibles y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-AvailableMatchesRetrievalError**.
3. El **SJR** cierra la **GUI-AvailableMatchesRetrievalError**.
4. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- El **Jugador** dispone de una lista actualizada de partidas a las que puede unirse.

**En caso de fallo:**

- Se conserva la lista confirmada disponible y se informa el fallo; una falta de conexión no se presenta como ausencia de partidas.

### CU-14 Modificar partida

#### Actor principal

**Jugador creador**.

#### Objetivo

Permitir que el **Jugador creador** modifique la configuración permitida de una **Partida** antes de que esta haya comenzado.

#### Precondiciones

- El **Jugador** debe tener una sesión iniciada.
- El **Jugador** debe ser el creador de la **Partida**.
- La **Partida** debe encontrarse en estado Esperando.

#### Disparador

El **Jugador creador** selecciona la opción para modificar la configuración de una **Partida** creada.

#### Flujo normal

1. El **SJR** muestra la **GUI-MatchSettings** con la configuración actual de tiempo disponible por turno y la opción para guardar.
2. El **Jugador creador** modifica el tiempo disponible por turno.
3. El **Jugador creador** selecciona la opción para guardar. (**FA-04**)
4. El **SJR** verifica que la **Partida** continúe en estado Esperando. (**FA-01**)
5. El **SJR** verifica que el **Jugador** continúe siendo el creador. (**FA-02**)
6. El **SJR** valida que el tiempo esté entre 10 y 120 segundos. Si coincide con el actual, termina sin enviar una modificación. (**FA-03**)
7. El **SJR** actualiza la configuración de la **Partida**. (**FE-02**)
8. El **SJR** muestra la **GUI-MatchSettingsModificationSuccessful** indicando que la configuración fue modificada exitosamente y la opción para cerrar.
9. El **Jugador** selecciona la opción para cerrar la **GUI-MatchSettingsModificationSuccessful**.
10. El **SJR** cierra la **GUI-MatchSettingsModificationSuccessful**.
11. El **SJR** muestra la **GUI-WaitingForOpponent**.

#### Flujos alternos

**FA-01. La partida ya comenzó**

1. El **SJR** muestra la **GUI-MatchAlreadyStarted** indicando que la partida ya comenzó y por tanto no puede editarse y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-MatchAlreadyStarted**
3. El **SJR** cierra la **GUI-MatchAlreadyStarted**.
4. Termina el caso de uso.

**FA-02. El jugador no es el creador**

1. El **SJR** muestra la **GUI-UnauthorizedMatchModification** indicando que no tiene autorización para modificar los ajustes de esta partida y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-UnauthorizedMatchModification**.
3. El **SJR** cierra la **GUI-UnauthorizedMatchModification**.
4. Termina el caso de uso.

**FA-03. Configuración inválida**

1. El **SJR** muestra la **GUI-InvalidTurnTime** indicando que el valor introducido para el tiempo no es válido y la opción cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-InvalidTurnTime**.
3. El **SJR** cierra la **GUI-InvalidTurnTime**.
4. El flujo continúa en el paso 2 del FN.

**FA-04. El jugador cancela**

1. El **Jugador** selecciona cancelar.
2. El **SJR** cierra la **GUI-MatchSettings**.
3. No se realizan cambios.
4. Termina el caso de uso.

#### Flujos de excepción

**FE-01. No se puede conectar con el servidor**

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed**.
3. El SJR cierra la **GUI-ServerConnectionFailed**.
4. Termina el caso de uso.

**FE-02. Error al actualizar la partida**

1. El **SJR** conserva en la vista la última configuración confirmada; si se perdió la respuesta, no asegura que el cambio fue revertido.
2. El **SJR** muestra la **GUI-MatchSettingsPersistenceError** indicando que no fue posible modificar la configuración de la partida y la opción para cerrar.
3. El **Jugador** selecciona la opción para cerrar la **GUI-MatchSettingsPersistenceError**.
4. El **SJR** cierra la **GUI-MatchSettingsPersistenceError**.
5. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- La **Partida** conserva la nueva configuración.
- Su estado y tablero permanecen sin modificaciones.

**En caso de fallo:**

- Un rechazo conserva la configuración anterior. Si se pierde la respuesta, la vista mantiene la última confirmada hasta consultar el estado vigente.

### CU-15 Unirse a partida

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** se incorpore como segundo participante de una **Partida** disponible.

#### Precondiciones

- El **Jugador** debe tener una sesión de cuenta registrada o de invitado activa.
- Debe existir una **Partida** disponible a la cual se desea unir.

#### Disparador

El **Jugador** selecciona una **Partida** en la **GUI-AvailableMatches** o selecciona la opción Unirse mediante código.

#### Flujo normal

1. El jugador no selecciona Unirse mediante código (**FA-04**)
2. El **SJR** obtiene el identificador de la **Partida** seleccionada.
3. El **SJR** vuelve a consultar el estado actual de la **Partida**.
4. El **SJR** verifica que continúe en estado Esperando. (**FA-01**)
5. El **SJR** verifica que solamente tenga un participante. (**FA-01**)
6. El **SJR** comprueba que el **Jugador** no sea el creador de la misma **Partida**. (**FA-02**)
7. El **SJR** registra al **Jugador** como segundo participante. (**FE-02**)
8. El **SJR** asigna los elementos necesarios para iniciar la partida conforme a las reglas del juego.
9. El **SJR** establece el turno inicial.
10. El **SJR** modifica el estado de la **Partida** a En curso.
11. El **SJR** cierra la **GUI-AvailableMatches**.
12. El **SJR** muestra la **GUI-Game** a ambos participantes.

#### Flujos alternos

**FA-01. La partida dejó de estar disponible**

1. El **SJR** muestra la **GUI-MatchNoLongerAvailable** indicando que la partida ya no se encuentra disponible y la opción de cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-MatchNoLongerAvailable**.
3. El **SJR** cierra la **GUI-MatchNoLongerAvailable**.
4. El flujo continúa en CU-13 Mostrar partidas disponibles.

**FA-02. El jugador intenta unirse a su propia partida**

1. El **SJR** muestra la **GUI-CannotJoinOwnMatch** indicando que un jugador no puede unirse a su propia partida y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-CannotJoinOwnMatch**.
3. El **SJR** cierra la **GUI-CannotJoinOwnMatch**.
4. El flujo continúa en CU-13.

**FA-03. El jugador cancela antes de unirse**

1. El **Jugador** cancela la selección.
2. No se modifica la **Partida**.
3. Termina el caso de uso.

**FA-04. Unirse directamente mediante código de partida**

1. El **Jugador** selecciona la opción Unirse mediante código.
2. El **SJR** muestra la **GUI-JoinMatchByCode** con el campo para ingresar el **Código de partida**.
3. El **Jugador** ingresa el código.
4. El **Jugador** selecciona la opción para unirse.
5. El **SJR** verifica que se haya proporcionado un código y que cumpla el formato establecido. (**FA-05**)
6. El **SJR** busca una partida disponible y verifica la autorización de la invitación si es privada. (**FA-06**) (**FA-07**)
7. El **SJR** obtiene el identificador de la **Partida** correspondiente.
8. El **SJR** cierra la **GUI-JoinMatchByCode**.
9. El flujo continúa en el paso 3 del FN.

**FA-05. Código de partida vacío o con formato inválido**

1. El **SJR** muestra la **GUI-InvalidMatchCodeFormat** indicando que debe proporcionarse un código válido y la opción para cerrar.
2. El **Jugador** o **Invitado** selecciona la opción para cerrar la **GUI-InvalidMatchCodeFormat**.
3. El **SJR** cierra la **GUI-InvalidMatchCodeFormat**.
4. El flujo continúa en el paso 3 del FA-04.

**FA-06. Código inexistente o correspondiente a una partida no disponible**

1. El **SJR** no encuentra una **Partida** disponible asociada al código ingresado.
2. El **SJR** muestra la **GUI-MatchCodeNotAvailable** indicando que el código no corresponde a una partida disponible y la opción para cerrar.
3. El **Jugador** o **Invitado** selecciona la opción para cerrar la **GUI-MatchCodeNotAvailable**.
4. El **SJR** cierra la **GUI-MatchCodeNotAvailable**.
5. El flujo continúa en el paso 3 del FA-04.

**FA-07. Invitación no autorizada o no confirmada**

1. El **SJR** rechaza el ingreso a una partida privada si la cuenta no corresponde al destinatario o la invitación todavía no está confirmada.
2. No incorpora otro participante ni inicia la partida por ese intento.

#### Flujos de excepción

**FE-01. No se puede conectar con el servidor**

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed**.
3. El SJR cierra la **GUI-ServerConnectionFailed**.
4. Termina el caso de uso.

**FE-02. Error al registrar al segundo participante**

1. El **SJR** evita modificar parcialmente la **Partida**.
2. El **SJR** muestra la **GUI-JoinMatchPersistenceError** indicando que no fue posible unirse a la partida y la opción cerrar.
3. El **Jugador** selecciona la opción para cerrar la **GUI-JoinMatchPersistenceError**.
4. El **SJR** cierra la **GUI-JoinMatchPersistenceError**.
5. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- La **Partida** posee exactamente dos participantes.
- La **Partida** se encuentra En curso.
- Existe un turno inicial definido.
- El **Código de partida** deja de permitir el ingreso de nuevos participantes.
- Si participa un invitado, el chat se deshabilita para ambos y la partida no cuenta para estadísticas. Entre cuentas registradas se habilita su cómputo conforme al resultado final.

**En caso de fallo:**

- El **Jugador** no queda parcialmente asociado a la **Partida**.
- Un rechazo confirmado no modifica la disponibilidad del código. Si se perdió la respuesta, debe consultarse la partida para conocer el resultado.

### CU-16 Realizar movimiento

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que el **Jugador** cuyo turno se encuentra activo realice un movimiento válido conforme a las reglas de Reversi y actualizar el estado de la **Partida**.

#### Precondiciones

- El **Jugador** debe tener una sesión iniciada.
- El **Jugador** debe ser participante de la **Partida**.
- La **Partida** debe encontrarse En curso.
- Debe corresponderle el turno al **Jugador**.

#### Disparador

Comienza el turno del **Jugador** en la **GUI-Game**.

#### Flujo normal

1. El **SJR** determina las posiciones válidas disponibles para el **Jugador**. (**FA-02**)
2. El **SJR** identifica visualmente las posiciones válidas en el tablero.
3. El **SJR** inicia el temporizador del turno utilizando el tiempo configurado para la **Partida**. (**FA-03**) (**FA-04**)
4. El **Jugador** selecciona una posición del tablero.
5. El cliente impide enviar posiciones fuera de los movimientos válidos conocidos. El servidor vuelve a validar posición, turno y versión esperada antes de aplicar la jugada. (**FA-01**) (**FA-07**)
6. El **SJR** determina las fichas que deben cambiar conforme a las reglas de Reversi.
7. El **SJR** incorpora el movimiento al estado autorizado en memoria y encola su sincronización a la base de datos, indicando su origen manual. (**FE-02**)
8. El **SJR** actualiza el estado del tablero.
9. El **SJR** reinicia el contador de agotamientos consecutivos del **Jugador**, debido a que realizó el movimiento dentro del tiempo disponible.
10. El **SJR** actualiza la cantidad de fichas de cada participante.
11. El **SJR** determina las posiciones válidas para el oponente. (**FA-05**) (**FA-06**)
12. El **SJR** cambia el turno al oponente.
13. El **SJR** actualiza la **GUI-Game** mostrando el nuevo estado del tablero, puntuación y turno.
14. Termina el caso de uso.

#### Flujos alternos

**FA-01. Posición inválida**

1. El **SJR** rechaza la posición seleccionada.
2. El **SJR** mantiene sin cambios el estado del tablero.
3. El **SJR** mantiene activo el turno actual.
4. El flujo continúa en el paso 4 del FN mientras el tiempo no haya terminado.

**FA-02. El jugador no tiene movimientos válidos al comenzar su turno**

1. El **SJR** determina que el **Jugador** no posee posiciones válidas.
2. El **SJR** comprueba si el oponente posee movimientos válidos. (**FA-06**)
3. El **SJR** omite el turno del **Jugador**.
4. El **SJR** asigna el turno al oponente.
5. El **SJR** actualiza la **GUI-Game**.
6. Termina el caso de uso.

**FA-03. Se agota el tiempo por primera o segunda vez consecutiva**

1. El temporizador llega a cero antes de que el **Jugador** realice un movimiento.
2. El **SJR** incrementa el contador de agotamientos consecutivos del **Jugador**.
3. El **SJR** obtiene las posiciones válidas disponibles.
4. El **SJR** selecciona aleatoriamente una posición válida.
5. El **SJR** determina las fichas que deben cambiar.
6. El **SJR** registra el **Movimiento** indicando que fue realizado automáticamente debido al agotamiento del tiempo.
7. El **SJR** actualiza el tablero y la cantidad de fichas.
8. El **SJR** determina las posiciones válidas del oponente.
9. Si la partida puede continuar, el **SJR** cambia el turno al oponente.
10. El **SJR** actualiza la **GUI-Game**.
11. Termina el caso de uso.

**FA-04. Se agota el tiempo por tercera vez consecutiva**

1. El temporizador llega a cero.
2. El **SJR** determina que corresponde al tercer turno consecutivo en que el **Jugador** agota su tiempo.
3. El **SJR** finaliza la **Partida** por inactividad.
4. El **SJR** registra al oponente como ganador conforme a las reglas establecidas. (**FE-03**)
5. El **SJR** registra el motivo de finalización como Inactividad.
6. El **SJR** muestra la **GUI-MatchResult**.
7. Termina el caso de uso.

**FA-05. El oponente no tiene movimientos válidos pero el jugador actual sí**

1. El **SJR** determina que el oponente no posee movimientos válidos.
2. El **SJR** comprueba que el **Jugador** que acaba de mover sí posee nuevas posiciones válidas.
3. El **SJR** omite el turno del oponente.
4. El **SJR** vuelve a asignar el turno al **Jugador**.
5. El **SJR** inicia un nuevo temporizador.
6. El **SJR** actualiza la **GUI-Game**.
7. Termina el caso de uso.

**FA-06. Ninguno de los jugadores tiene movimientos válidos**

1. El **SJR** determina que ninguno de los dos participantes posee movimientos válidos.
2. El **SJR** cuenta las fichas correspondientes a cada jugador.
3. El **SJR** determina el resultado conforme a las reglas de Reversi.
4. El **SJR** modifica el estado de la **Partida** a Finalizada. (**FE-03**)
5. El **SJR** registra el resultado y la fecha de finalización.
6. El **SJR** muestra la **GUI-MatchResult** con el resultado definitivo.
7. Termina el caso de uso.

**FA-07. Turno o versión desactualizados**

1. El servidor rechaza una solicitud que no corresponda al turno o a la versión vigente.
2. El cliente recupera el estado autorizado antes de permitir una nueva jugada.

#### Flujos de excepción

**FE-01. Pérdida de comunicación durante una jugada**

1. El cliente no presenta una jugada como confirmada si no recibió la confirmación del servidor.
2. Inicia la recuperación del canal y conserva el último tablero confirmado; el turno sigue corriendo en el servidor.
3. Al recuperar la conexión, consulta el estado vigente, que puede incluir la jugada cuya respuesta se perdió. No reenvía a ciegas esa jugada.
4. Si vence la ventana de reconexión y la partida sigue activa, el servidor la concluye como Inconclusa por pérdida de conexión, sin ganador.

**FE-02. Indisponibilidad de persistencia durante la sincronización**

1. El estado confirmado en memoria sigue siendo la autoridad de la partida; no se revierte una jugada aceptada porque la base no esté disponible.
2. El servidor registra el fallo y conserva el trabajo pendiente para reintentar la sincronización, con una espera de cinco segundos ante fallos.
3. Los clientes continúan recibiendo el estado de juego. No se muestra una alerta de guardado por cada reintento interno.

**FE-03. Resultado pendiente de sincronización**

1. La partida terminada en memoria no acepta nuevos movimientos.
2. El servidor conserva el resultado pendiente y reintenta guardarlo cuando la base vuelve a estar disponible.
3. El historial y las estadísticas pueden no reflejar el resultado hasta completar la sincronización. No se garantiza recuperar cambios solo en memoria tras detener el proceso servidor.

#### Postcondiciones

**En caso de éxito con continuación de la partida:**

- Existe un movimiento válido confirmado en memoria, con su sincronización persistente pendiente o completada.
- El tablero corresponde al movimiento realizado.
- La cantidad de fichas se encuentra actualizada.
- El turno siguiente ha sido determinado correctamente.

**En caso de éxito con finalización:**

- La **Partida** se encuentra Finalizada.
- Existe un resultado definitivo y un motivo de finalización.
- No se permiten movimientos posteriores.

**En caso de fallo:**

- El cliente conserva su último estado confirmado hasta recuperar el autorizado por el servidor. Un fallo de SQL no revierte un estado ya aceptado en memoria.

### CU-17 Abandonar partida

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** abandone una **Partida** en curso, provocando su finalización conforme a las reglas establecidas.

#### Precondiciones

- El **Jugador** debe participar en una **Partida** En curso.

#### Disparador

El **Jugador** selecciona la opción para abandonar la partida en la **GUI-Game**.

#### Flujo normal

1. El **SJR** muestra la **GUI-AbandonMatchConfirmation** solicitando confirmación al usuario antes de abandonar.
2. El **Jugador** confirma que desea abandonar la **Partida**. (**FA-01**)
3. El **SJR** verifica que la **Partida** continúe En curso. (**FA-02**)
4. El **SJR** registra que el **Jugador** abandonó la **Partida**.
5. El **SJR** establece al otro participante como ganador conforme a las reglas establecidas.
6. El **SJR** modifica el estado de la **Partida** a Finalizada.
7. El **SJR** registra Abandono como motivo de finalización. (**FE-02**)
8. El **SJR** conserva todos los movimientos anteriores.
9. El **SJR** confirma el abandono al solicitante y notifica el resultado al oponente.
10. El jugador que abandonó cierra la confirmación.
11. El **SJR** devuelve al jugador que abandonó a la **GUI-MainMenu**.
12. Termina el caso de uso.

#### Flujos alternos

**FA-01. El jugador cancela el abandono**

1. El **Jugador** selecciona cancelar.
2. El **SJR** cierra la **GUI-AbandonMatchConfirmation**.
3. El **SJR** muestra nuevamente la **GUI-Game**.
4. La **Partida** continúa.
5. Termina el caso de uso.

**FA-02. La partida ya había finalizado**

1. El **SJR** detecta que la **Partida** ya no se encuentra En curso.
2. El **SJR** no registra un abandono adicional.
3. El **SJR** muestra la **GUI-MatchResult** existente.
4. Termina el caso de uso.

**FA-03. El usuario es observador**

1. Cierra la vista y su canal de observación.
2. No solicita abandono ni modifica la partida de los participantes.

#### Flujos de excepción

**FE-01. No se puede confirmar el abandono**

1. El **SJR** informa el fallo de comunicación y no presenta la operación como confirmada.
2. La pérdida de respuesta no prueba que el servidor rechazara el abandono; al recuperar la conexión se consulta el estado vigente.
3. Agotar la ventana de reconexión mientras la partida sigue activa causa una conclusión Inconclusa, distinta del abandono voluntario.

**FE-02. Error al sincronizar la finalización**

1. El servidor mantiene el resultado confirmado en memoria y registra el fallo de persistencia.
2. Conserva la sincronización pendiente y reintenta, sin deshacer el abandono ni aceptar nuevas jugadas.

#### Postcondiciones

**En caso de éxito:**

- La **Partida** queda Finalizada.
- Se conserva su historial de movimientos.
- Se registra Abandono como motivo de finalización.

**En caso de fallo o cancelación:**

- No se registra un abandono incompleto.

### CU-18 Mostrar historial de partidas

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** consulte las **Partidas** en las que ha participado y sus resultados.

#### Precondiciones

- El **Jugador** debe tener una sesión de cuenta registrada y activa.

#### Disparador

El **Jugador** selecciona la opción para el historial de partidas en la **GUI-MainMenu**.

#### Flujo normal

1. El **SJR** consulta las partidas Finalizadas o Inconclusas asociadas a la cuenta, incluidas las jugadas contra el sistema. (**FE-01**) (**FE-02**)
2. El **SJR** valida los datos de las partidas consultadas. (**FA-02**)
3. El **SJR** obtiene para cada partida válida el oponente, fecha, estado, resultado, puntaje final y motivo de finalización cuando corresponda.
4. El **SJR** ordena las partidas por fecha de creación descendente.
5. El **SJR** muestra la **GUI-MatchHistory** con las partidas válidas. (**FA-01**) (**FA-02**) (**FA-03**)
6. El **Jugador** consulta el historial.
7. El **Jugador** puede seleccionar una partida para iniciar CU-12 Mostrar información de partida.
8. El **Jugador** selecciona la opción para cerrar la **GUI-MatchHistory**.
9. El **SJR** cierra la **GUI-MatchHistory**.

#### Flujos alternos

**FA-01. El jugador no posee partidas**

1. Si la consulta no encuentra partidas y tampoco hubo registros excluidos, el **SJR** muestra la **GUI-MatchHistory** sin registros y un mensaje informativo indicando que no se tienen partidas registradas y con la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-MatchHistory**.
3. El **SJR** cierra la **GUI-MatchHistory**.
4. Termina el caso de uso.

**FA-02. Algunas partidas tienen datos inconsistentes**

1. El **SJR** excluye las partidas con datos inconsistentes.
2. El **SJR** registra el motivo de exclusión en la bitácora del servidor.
3. El **SJR** muestra la **GUI-MatchHistory** con las partidas válidas. Si todas fueron excluidas, la lista queda sin entradas y no se muestra el mensaje que afirma que el **Jugador** no tiene partidas registradas.
4. El **SJR** muestra la **GUI-MatchHistoryExcludedMatches** indicando que algunas partidas no se muestran porque sus datos están incompletos o son inconsistentes, con la opción para cerrar.
5. El **Jugador** selecciona la opción para cerrar la **GUI-MatchHistoryExcludedMatches**.
6. El **SJR** cierra la **GUI-MatchHistoryExcludedMatches**.
7. El flujo continúa en el paso 6 del FN.

**FA-03. El historial contiene partidas inconclusas**

Este flujo se aplica si no se mostró el aviso de **FA-02**.

1. El **SJR** muestra la **GUI-MatchHistoryInconclusiveMatches** indicando que el historial contiene partidas inconclusas, con la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-MatchHistoryInconclusiveMatches**.
3. El **SJR** cierra la **GUI-MatchHistoryInconclusiveMatches**.
4. El flujo continúa en el paso 6 del FN.

#### Flujos de excepción

**FE-01. Error de conexión**

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed**.
3. El SJR cierra la **GUI-ServerConnectionFailed**.
4. Termina el caso de uso.

**FE-02. Error al consultar el historial**

1. El **SJR** muestra la **GUI-MatchHistoryRetrievalError** indicando que no fue posible consultar los datos del historial de partidas y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-MatchHistoryRetrievalError**.
3. El **SJR** cierra la **GUI-MatchHistoryRetrievalError**.
4. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- El **Jugador** visualiza las partidas válidas de su historial y recibe el aviso correspondiente si hubo registros excluidos.

**En caso de fallo:**

- Se conservan los registros confirmados disponibles y se informa la indisponibilidad, sin presentarla como un historial vacío.

### CU-19 Mostrar información de movimiento

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** consulte la información de los **Movimientos** registrados en una **Partida**.

#### Precondiciones

- El **Jugador** debe tener acceso a la **Partida** consultada.

#### Disparador

El **Jugador** selecciona la opción para consultar los movimientos de una **Partida**.

#### Flujo normal

1. El **SJR** obtiene el identificador de la **Partida**.
2. El **SJR** consulta sus **Movimientos**.
3. El **SJR** ordena los movimientos conforme a su secuencia.
4. El **SJR** obtiene para cada movimiento el jugador, posición, fecha y hora local, cantidad de fichas volteadas y origen manual o automático (agrupando en *automático* tanto movimientos por vencimiento de turno como los realizados por el sistema, sin distinción en la vista).
5. El **SJR** muestra la **GUI-MovementHistory** con la información de los **Movimientos** y la opción para cerrar. (**FA-01**)
6. El **Jugador** consulta la información.
7. El **Jugador** selecciona la opción para cerrar la **GUI-MovementHistory**.
8. El **SJR** cierra la **GUI-MovementHistory**.

#### Flujos alternos

**FA-01. Partida sin movimientos registrados**

1. El **SJR** muestra la información de la partida sin entradas de movimientos.
2. No inventa movimientos para reconstruir un historial vacío.

#### Flujos de excepción

**FE-01. Error de conexión**

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed**.
3. El SJR cierra la **GUI-ServerConnectionFailed**.
4. Termina el caso de uso.

**FE-02. Error al recuperar los movimientos**

1. El **SJR** muestra la **GUI-MovementHistoryRetrievalError** indicando que ocurrió un error al recuperar el historial de **Movimientos** de la **Partida** y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-MovementHistoryRetrievalError**.
3. El **SJR** cierra la **GUI-MovementHistoryRetrievalError**.
4. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- El **Jugador** visualiza el historial ordenado de movimientos.

**En caso de fallo:**

- Se informa el fallo sin presentar los datos disponibles como una recuperación completa y actualizada.

### CU-20 Consultar instrucciones

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** consulte las instrucciones y reglas de Reversi disponibles en el idioma configurado.

#### Precondiciones

- El **SJR** debe disponer de los recursos de instrucciones correspondientes.

Durante una partida, las instrucciones incluyen el color asignado y el tiempo configurado.

#### Disparador

El **Jugador** selecciona la opción para consultar las instrucciones.

#### Flujo normal

1. El **SJR** determina el idioma configurado para el **Jugador**.
2. El **SJR** carga las instrucciones correspondientes a dicho idioma. (**FE-01**)
3. El **SJR** muestra la **GUI-Instructions** con las instrucciones de Reversi en el idioma actualmente configurado y la opción para cerrar**.**
4. El **Jugador** consulta las instrucciones.
5. El **Jugador** selecciona la opción para cerrar la **GUI-Instructions**.
6. El **SJR** cierra la **GUI-Instructions**.
7. El **SJR** muestra la **GUI** desde la cual se realizó la consulta.

#### Flujos alternos

**FA-01. Consulta desde una partida**

1. El **Jugador** selecciona el botón de instrucciones desde la **GUI-Game**.
2. El **SJR** muestra la **GUI-Instructions** sobre el contexto de la partida.
3. Después de cerrarla, el **SJR** vuelve a mostrar la **GUI-Game**.

**FA-02. Consulta desde una pantalla distinta**

1. El **SJR** conserva la pantalla desde la cual fueron abiertas las instrucciones.
2. Al cerrar la **GUI-Instructions**, vuelve a mostrarla.

#### Flujos de excepción

**FE-01. No se pueden cargar las instrucciones**

1. El **SJR** muestra la **GUI-InstructionsLoadingError** indicando que ocurrió un error al cargar las instrucciones en el idioma actualmente seleccionado y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-InstructionsLoadingError**.
3. El **SJR** cierra la **GUI-InstructionsLoadingError**.
4. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- El **Jugador** visualiza las instrucciones.
- No se modifica ninguna información de la **Partida** ni de la **Cuenta**.

**En caso de fallo:**

- El estado previo del sistema permanece sin modificaciones.

### CU-21 Enviar solicitud de amistad

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** envíe una solicitud de amistad a otro **Jugador**.

#### Precondiciones

- El **Jugador** debe tener una sesión de cuenta registrada y activa.
- La **Cuenta** destinataria debe encontrarse activa.

#### Disparador

El **Jugador** selecciona la opción para agregar amigo desde el perfil de otro **Jugador, **GUI-AccountInformation**.

El **Jugador** abre la ventana flotante **GUI-AddFriends** desde el menú, busca por nombre y selecciona enviar solicitud. La búsqueda excluye su propia cuenta, las inactivas y los amigos aceptados. Una solicitud pendiente puede aparecer, pero no permite duplicarla.

#### Flujo normal

1. El **SJR** identifica al **Jugador** solicitante y al destinatario.
2. El **SJR** verifica que no correspondan a la misma **Cuenta**. (**FA-01**)
3. El **SJR** comprueba que no exista una relación de amistad aceptada entre ambos. (**FA-02**)
4. El **SJR** comprueba que no exista una solicitud pendiente equivalente. (**FA-03**)
5. El **SJR** crea una **Solicitud de amistad** en estado Pendiente. (**FE-02**)
6. El **SJR** muestra la **GUI-FriendRequestSent** indicando que se envió la solicitud de amistad al jugador con la opción para cerrar.
7. El **Jugador** selecciona la opción para cerrar la **GUI-FriendRequestSent**.
8. El **SJR** cierra la **GUI-FriendRequestSent**.

#### Flujos alternos

**FA-01. El jugador intenta agregarse a sí mismo**

1. El **SJR** muestra la **GUI-CannotAddYourself** indicando que no puedes enviarte una solicitud de amistad a tí mismo y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-CannotAddYourself**.
3. El **SJR** cierra la **GUI-CannotAddYourself**.
4. Termina el caso de uso.

**FA-02. Los jugadores ya son amigos**

1. El **SJR** muestra la **GUI-FriendshipAlreadyExists** indicando que los jugadores ya son amigos y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-FriendshipAlreadyExists**.
3. El **SJR** cierra la **GUI-FriendshipAlreadyExists**.
4. Termina el caso de uso.

**FA-03. Ya existe una solicitud pendiente**

1. El **SJR** muestra la **GUI-FriendRequestAlreadyPending** indicando que ya existe una solicitud pendiente y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-FriendRequestAlreadyPending**.
3. El **SJR** cierra la **GUI-FriendRequestAlreadyPending**.
4. Termina el caso de uso.

**FA-04. La cuenta destinataria dejó de estar disponible**

1. El **SJR** muestra la **GUI-AccountNotAvailable** indicando que la cuenta seleccionada ya no está disponible y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-AccountNotAvailable**.
3. El **SJR** cierra la **GUI-AccountNotAvailable**.
4. Termina el caso de uso.

#### Flujos de excepción

**FE-01. Error de conexión**

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed**.
3. El SJR cierra la **GUI-ServerConnectionFailed**.
4. Termina el caso de uso.

**FE-02. Error al registrar la solicitud**

1. El **SJR** muestra la **GUI-FriendRequestPersistenceError** indicando que no se pudo registrar la solicitud de amistad y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar **GUI-FriendRequestPersistenceError**.
3. El **SJR** cierra la **GUI-FriendRequestPersistenceError**.
4. No queda una solicitud parcialmente registrada.
5. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- Existe una nueva **Solicitud de amistad** Pendiente entre ambos jugadores.

**En caso de fallo:**

- No se crea una relación o solicitud duplicada.

### CU-22 Mostrar solicitudes de amistad

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** consulte las solicitudes de amistad pendientes que ha recibido.

#### Precondiciones

- El **Jugador** debe tener una sesión de cuenta registrada y activa.

#### Disparador

El **Jugador** selecciona la opción para ver solicitudes de amistad en la **GUI-MainMenu**.

#### Flujo normal

1. El **SJR** consulta las solicitudes dirigidas al **Jugador**.
2. El **SJR** selecciona únicamente aquellas en estado Pendiente.
3. El **SJR** obtiene el jugador solicitante y la fecha de cada solicitud.
4. El **SJR** muestra la **GUI-FriendRequests**. (**FA-01**)
5. El **Jugador** consulta las solicitudes.
6. El **Jugador** puede seleccionar una para iniciar CU-23 Responder solicitud de amistad.

#### Flujos alternos

**FA-01. No existen solicitudes pendientes**

1. El **SJR** muestra la **GUI-FriendRequests** indicando que no existen solicitudes pendientes.
2. El **Jugador** cierra la GUI.
3. Termina el caso de uso.

#### Flujos de excepción

**FE-01. Error de conexión**

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed**.
3. El SJR cierra la **GUI-ServerConnectionFailed**.
4. Termina el caso de uso.

**FE-02. Error al consultar las solicitudes**

1. El **SJR** muestra la **GUI-FriendRequestsRetrievalError** indicando que ocurrió un error al consultar las solicitudes y con la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-FriendRequestsRetrievalError**.
3. El **SJR** cierra la **GUI-FriendRequestsRetrievalError**.
4. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- El **Jugador** visualiza sus solicitudes Pendientes.

**En caso de fallo:**

- Se conserva la última lista confirmada disponible y se informa que no pudo actualizarse; no se presenta el fallo como ausencia de solicitudes.

### CU-23 Responder solicitud de amistad

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que el **Jugador** destinatario acepte o rechace una solicitud de amistad pendiente.

#### Precondiciones

- El **Jugador** debe tener una sesión de cuenta registrada y activa.
- Debe existir una solicitud Pendiente dirigida al **Jugador**.

#### Disparador

El **Jugador** selecciona una solicitud desde la **GUI-FriendRequests**.

#### Flujo normal

1. El **SJR** muestra la solicitud y las opciones Aceptar, Rechazar y Cancelar. (**FA-04**)
2. El **Jugador** selecciona Aceptar. (**FA-01**)
3. El **SJR** verifica que la solicitud continúe en estado Pendiente. (**FA-02**)
4. El **SJR** verifica que el **Jugador** sea su destinatario. (**FA-03**)
5. El **SJR** cambia el estado de la solicitud a Aceptada. (**FE-02**)
6. El **SJR** establece la relación de amistad entre ambos jugadores.
7. El **SJR** muestra la **GUI-FriendRequestAccepted** indicando que la solicitud de amistad fue aceptada de manera exitosa y la opción para cerrar.
8. El **Jugador** selecciona la opción para cerrar la **GUI-FriendRequestAccepted**.
9. El **SJR** cierra la **GUI-FriendRequestAccepted**.
10. El **SJR** actualiza la **GUI-FriendRequests**.

#### Flujos alternos

**FA-01. Rechazar solicitud**

1. El **Jugador** selecciona Rechazar.
2. El **SJR** verifica que la solicitud continúe Pendiente.
3. El **SJR** cambia su estado a Rechazada.
4. El **SJR** muestra la **GUI-FriendRequestRejected** indicando que se rechazó la solicitud correctamente y la opción para cerrar.
5. El **Jugador** selecciona la opción para cerrar la **GUI-FriendRequestRejected**.
6. El **SJR** cierra la **GUI-FriendRequestRejected**.
7. Termina el caso de uso.

**FA-02. La solicitud ya fue resuelta**

1. El **SJR** muestra la **GUI-FriendRequestAlreadyProcessed** indicando que la solicitud seleccionada ya fue procesada anteriormente y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-FriendRequestAlreadyProcessed**.
3. El **SJR** cierra la **GUI-FriendRequestAlreadyProcessed**.
4. El **SJR** actualiza la lista de solicitudes.
5. Termina el caso de uso.

**FA-03. El jugador no es el destinatario**

1. El **SJR** rechaza la operación.
2. El **SJR** muestra la **GUI-UnauthorizedFriendRequestModification** indicando que la solicitud no está asociada al **Jugador** y la opción para cerrar.
3. El **Jugador** selecciona la opción para cerrar la **GUI-UnauthorizedFriendRequestModification**.
4. Termina el caso de uso.

**FA-04. El jugador cancela**

1. El **Jugador** cierra la información de la solicitud.
2. No se modifica su estado.
3. Termina el caso de uso.

#### Flujos de excepción

**FE-01. Error de conexión**

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed**.
3. El SJR cierra la **GUI-ServerConnectionFailed**.
4. Termina el caso de uso.

**FE-02. Error al actualizar la solicitud**

1. El **SJR** conserva en la vista el último estado confirmado, sin asegurar que una solicitud sin respuesta no fue actualizada.
2. El **SJR** muestra la **GUI-FriendRequestPersistenceError** indicando que ocurrió un error al actualizar el estado de la solicitud y la opción cerrar.
3. El **Jugador** selecciona la opción para cerrar la **GUI-FriendRequestPersistenceError**.
4. El **SJR** cierra la **GUI-FriendRequestPersistenceError**.
5. Termina el caso de uso.

#### Postcondiciones

**En caso de aceptación:**

- La solicitud queda Aceptada.
- Ambos jugadores mantienen una relación de amistad.

**En caso de rechazo:**

- La solicitud queda Rechazada.
- No se crea una relación de amistad.

**En caso de fallo:**

- Si se perdió la respuesta, una nueva consulta determina si la solicitud ya fue aceptada o rechazada.

### CU-24 Mostrar amigos

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** consulte la lista de jugadores con los que mantiene una relación de amistad aceptada.

#### Precondiciones

- El **Jugador** debe tener una sesión de cuenta registrada y activa.

#### Disparador

El **Jugador** accede al panel de amigos integrado en la **GUI-MainMenu**.

#### Flujo normal

1. El **SJR** consulta las relaciones de amistad del **Jugador**. (**FE-01**) (**FE-02**)
2. El **SJR** selecciona únicamente las relaciones aceptadas y válidas.
3. El **SJR** obtiene nombre y presencia de los amigos de cuentas activas. Las fotos se cargan por separado; si una falla, se mantiene la confirmada o la predeterminada sin descartar la lista.
4. El **SJR** muestra la **GUI-Friends** con la lista de amigos. (**FA-01**)
5. El **Jugador** consulta su lista de amigos.
6. El **Jugador** puede seleccionar un amigo para consultar su perfil o iniciar CU-25 Eliminar amigo.

#### Flujos alternos

**FA-01. El jugador no tiene amigos**

1. Tras una consulta exitosa sin amistades, el **SJR** mantiene el panel visible e informa que el jugador aún no tiene amigos.
2. El jugador puede buscar usuarios para enviar una solicitud o continuar en el menú.

#### Flujos de excepción

**FE-01. Error de conexión**

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed**.
3. El SJR cierra la **GUI-ServerConnectionFailed**.
4. Termina el caso de uso.

**FE-02. Error al consultar las amistades**

1. El **SJR** muestra la **GUI-FriendsRetrievalError** indicando que ocurrió un error al consultar las amistades del **Jugador** y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-FriendsRetrievalError**.
3. El **SJR** cierra la **GUI-FriendsRetrievalError**.
4. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- El **Jugador** visualiza sus amistades válidas.

**En caso de fallo:**

- El panel conserva la última lista confirmada y muestra un aviso de disponibilidad. No presenta la presencia como recién comprobada si el canal está desconectado.

### CU-25 Eliminar amigo

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** termine una relación de amistad existente con otro **Jugador**.

#### Precondiciones

- El **Jugador** debe tener una sesión de cuenta registrada y activa.
- Debe existir una relación de amistad aceptada.

#### Disparador

El **Jugador** selecciona la opción Eliminar amigo desde la **GUI-Friends**.

#### Flujo normal

1. El **SJR** muestra la **GUI-RemoveFriendConfirmation** solicitando confirmación al usuario antes de eliminar la amistad.
2. El **Jugador** confirma que desea eliminar la amistad. (**FA-01**)
3. El **SJR** verifica que la relación continúe existiendo. (**FA-02**)
4. El **SJR** verifica que el **Jugador** pertenezca a la relación.
5. El **SJR** desactiva la relación de amistad. (**FE-02**)
6. El **SJR** conserva las partidas y mensajes históricos existentes.
7. El **SJR** muestra la **GUI-FriendRemoved** indicando que la amistad fue eliminada de manera exitosa y la opción para cerrar.
8. El **Jugador** selecciona la opción para cerrar la **GUI-FriendRemoved**.
9. El **SJR** cierra la **GUI-FriendRemoved**.
10. El **SJR** actualiza la **GUI-Friends**.

#### Flujos alternos

**FA-01. El jugador cancela**

1. El **Jugador** selecciona cancelar.
2. El **SJR** cierra la **GUI-RemoveFriendConfirmation**.
3. La relación permanece activa.
4. Termina el caso de uso.

**FA-02. La relación ya no existe**

1. El **SJR** muestra la **GUI-FriendshipNotFound** con un mensaje informativo indicando que no se encontró la relación de amistad y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-FriendshipNotFound**.
3. El **SJR** cierra la **GUI-FriendshipNotFound**.
4. El **SJR** actualiza la lista de amigos.
5. Termina el caso de uso.

#### Flujos de excepción

**FE-01. Error de conexión**

1. El **SJR** muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-ServerConnectionFailed**.
3. El **SJR** cierra la **GUI-ServerConnectionFailed**.
4. Termina el caso de uso.

**FE-02. Error al eliminar la relación**

1. El **SJR** no confirma la eliminación y conserva la última lista confirmada hasta una nueva consulta.
2. El **SJR** muestra la **GUI-FriendRemovalPersistenceError** indicando que ocurrió un error al eliminar la amistad y la opción cerrar.
3. El **Jugador** selecciona la opción para cerrar la **GUI-FriendRemovalPersistenceError**.
4. El **SJR** cierra la **GUI-FriendRemovalPersistenceError**.
5. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- Los jugadores dejan de mantener una relación de amistad activa.
- El historial de partidas y mensajes no es eliminado.

**En caso de fallo:**

- Un rechazo confirmado no elimina la relación. Si se perdió la respuesta, una nueva consulta permite comprobar si la eliminación llegó a realizarse.

### CU-26 Enviar mensaje

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** envíe un mensaje dentro de una conversación autorizada, aplicando las reglas de moderación definidas por el **SJR**.

#### Precondiciones

- El **Jugador** debe tener una sesión de cuenta registrada y activa.
- El jugador debe participar en una partida en curso entre cuentas registradas. No se habilita chat contra el sistema ni si algún participante es invitado.
- Debe existir comunicación entre el cliente y el servidor.

#### Disparador

El **Jugador** escribe un mensaje en la **GUI-Chat** y selecciona la opción para enviarlo.

#### Flujo normal

1. El **SJR** obtiene el contenido escrito por el **Jugador**.
2. El **SJR** comprueba que el contenido no esté vacío ni supere 200 caracteres. (**FA-01**) (**FA-06**)
3. El **SJR** verifica que el **Jugador** continúe autorizado para participar en la conversación. (**FA-02**)
4. El **SJR** consulta si el **Jugador** posee un **Muteo** vigente. (**FA-03**)
5. El **SJR** comprueba el límite de dos mensajes por cuenta en una ventana de un segundo y analiza el contenido con las reglas de moderación. (**FA-04**) (**FA-07**)
6. El **SJR** determina que el mensaje no contiene ninguna palabra o expresión prohibida.
7. El **SJR** crea el **Mensaje** asociándolo con el **Jugador**, la conversación y la fecha y hora correspondientes. (**FE-02**)
8. El **SJR** almacena el **Mensaje**.
9. El **SJR** muestra el mensaje en la **GUI-Chat** de los participantes autorizados.
10. El **SJR** limpia el campo utilizado para escribir el mensaje.

#### Flujos alternos

**FA-01. Mensaje vacío**

1. El **SJR** no crea ningún **Mensaje**.
2. El **SJR** muestra la **GUI-EmptyMessageNotAllowed** indicando que el mensaje debe tener contenido y la opción para cerrar.
3. El **Jugador** selecciona la opción para cerrar la **GUI-EmptyMessageNotAllowed**.
4. El **SJR** cierra la **GUI-EmptyMessageNotAllowed**.
5. Termina el caso de uso.

**FA-02. Jugador no autorizado para la conversación**

1. El **SJR** rechaza el envío.
2. El **SJR** muestra la **GUI-UnauthorizedChatAccess** indicando que el **Jugador** no está autorizado para hablar en la conversación y la opción cerrar.
3. El **Jugador** selecciona la opción para cerrar la **GUI-UnauthorizedChatAccess**.
4. El **SJR** cierra la **GUI-UnauthorizedChatAccess**.
5. Termina el caso de uso.

**FA-03. Jugador con muteo vigente**

1. El **SJR** determina que existe un **Muteo** cuya fecha de finalización todavía no ha pasado.
2. El **SJR** no crea el **Mensaje**.
3. El **SJR** muestra la **GUI-PlayerMuted** indicando que el **Jugador** no puede enviar mensajes y la fecha u hora de finalización del muteo y la opción cerrar.
4. El **Jugador** selecciona la opción para cerrar la **GUI-PlayerMuted**.
5. El **SJR** cierra la **GUI-PlayerMuted**.
6. Termina el caso de uso.

**FA-04. Se detecta contenido prohibido**

1. El **SJR** determina la regla de moderación infringida.
2. El **SJR** impide el envío del **Mensaje**.
3. El **SJR** registra una **Infracción de chat** asociada al **Jugador**, la conversación, la regla detectada y la fecha y hora. (**FE-03**)
4. El **SJR** consulta las infracciones anteriores correspondientes.
5. El **SJR** comprueba las infracciones de la cuenta durante las últimas 24 horas; al alcanzar tres, aplica un muteo de diez minutos. (**FA-05**)
6. El **SJR** muestra la **GUI-MessageBlocked** indicando que el contenido no puede enviarse por contener contenido prohibido y la opción cerrar.
7. El **Jugador** selecciona la opción para cerrar la **GUI-MessageBlocked**.
8. El **SJR** cierra la **GUI-MessageBlocked**.
9. Termina el caso de uso.

**FA-05. La infracción requiere aplicar un muteo**

1. El **SJR** determina, conforme a la política de moderación, que corresponde aplicar un **Muteo**.
2. El **SJR** verifica que no exista otro **Muteo** activo.
3. El **SJR** registra el motivo, fecha de inicio y fecha de finalización del **Muteo**. (**FE-04**)
4. El **SJR** muestra la **GUI-PlayerMuted** informando la sanción y su duración y la opción para cerrar.
5. El **Jugador** selecciona la opción para cerrar la **GUI-PlayerMuted**.
6. El **SJR** cierra la **GUI-PlayerMuted**.
7. Termina el caso de uso.

**FA-06. Mensaje demasiado largo**

1. El **SJR** impide enviar más de 200 caracteres e informa el límite.
2. El jugador conserva el borrador para corregirlo.

**FA-07. Límite de frecuencia alcanzado**

1. Si ya existen dos mensajes de la cuenta en la ventana de un segundo, el **SJR** rechaza el nuevo envío e informa que debe esperar.
2. Se conserva el borrador y no se crea otro mensaje por ese intento.

#### Flujos de excepción

**FE-01. No se puede conectar con el servidor**

1. El **SJR** no considera enviado el **Mensaje**.
2. El **SJR** muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
3. El **Jugador** selecciona la opción para cerrar la **GUI-ServerConnectionFailed**.
4. El **SJR** cierra la **GUI-ServerConnectionFailed**.
5. Termina el caso de uso.

**FE-02. Error al almacenar el mensaje**

1. El **SJR** no muestra el mensaje como enviado.
2. El **SJR** muestra la **GUI-MessagePersistenceError** indicando que ocurrió un error al almacenar el mensaje y la opción cerrar.
3. El **Jugador** selecciona la opción para cerrar la **GUI-MessagePersistenceError**.
4. El **SJR** cierra la **GUI-MessagePersistenceError**.
5. Termina el caso de uso.

**FE-03. Error al registrar la infracción**

1. El **SJR** no permite enviar el contenido detectado como prohibido.
2. El **SJR** muestra la **GUI-ModerationPersistenceError** indicando que ocurrió un error al registrar la infracción y la opción cerrar.
3. El **Jugador** selecciona la opción para cerrar la **GUI-ModerationPersistenceError**.
4. El **SJR** cierra la **GUI-ModerationPersistenceError**.
5. Termina el caso de uso.

**FE-04. Error al registrar el muteo**

1. La infracción y el muteo se guardan en una misma transacción; un fallo no implica una infracción confirmada con un muteo guardado por separado.
2. El **SJR** no informa que el muteo fue aplicado si no pudo persistirse correctamente.
3. El **SJR** muestra la **GUI-MutePersistenceError** indicando que ocurrió un error al registrar el muteo del **Jugador** y la opción cerrar**.**
4. El **Jugador** cierra el aviso del fallo de moderación.
5. El **SJR** conserva la conversación y el borrador sin afirmar que la sanción fue guardada.
6. Termina el caso de uso.

#### Postcondiciones

**En caso de envío exitoso:**

- Existe un nuevo **Mensaje** asociado al **Jugador** y a la conversación.
- El mensaje se encuentra disponible para los participantes autorizados.

**En caso de detección de contenido prohibido:**

- El **Mensaje** no es enviado.
- La infracción queda registrada cuando la operación puede completarse correctamente.
- Puede existir un nuevo **Muteo** cuando la política de moderación lo determine.

**En caso de fallo:**

- Se conservan el borrador y los mensajes confirmados; el borrador se limpia solo tras confirmar el envío. Perder la respuesta no garantiza que el mensaje no exista en el servidor.
- No se considera aplicado un **Muteo** que no haya sido persistido.

### CU-27 Leer mensajes

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** autorizado consulte los mensajes pertenecientes a una conversación.

#### Precondiciones

- El **Jugador** debe tener una sesión de cuenta registrada y activa.
- El jugador debe participar en una partida en curso entre cuentas registradas. No se habilita chat contra el sistema ni si algún participante es invitado.

#### Disparador

El **Jugador** abre la **GUI-Chat** correspondiente a una conversación.

#### Flujo normal

1. El **SJR** identifica la conversación solicitada.
2. El **SJR** verifica que el **Jugador** tenga autorización para consultarla. (**FA-01**)
3. El **SJR** consulta los **Mensajes** pertenecientes a la conversación.
4. El **SJR** obtiene el emisor, contenido, fecha y hora de cada mensaje.
5. El **SJR** ordena los mensajes por su número de secuencia y evita duplicados.
6. El **SJR** muestra los mensajes en la **GUI-Chat**. (**FA-02**)
7. El **Jugador** consulta los mensajes.
8. Mientras la **GUI-Chat** permanezca abierta, el **SJR** incorpora los nuevos mensajes autorizados que sean recibidos. (**FA-03**)

#### Flujos alternos

**FA-01. Jugador no autorizado**

1. El **SJR** rechaza la consulta.
2. El **SJR** muestra la **GUI-UnauthorizedChatAccess** indicando que el **Jugador** no está autorizado para leer la conversación y la opción cerrar.
3. El **Jugador** selecciona la opción para cerrar la **GUI-UnauthorizedChatAccess**.
4. El **SJR** cierra la **GUI-UnauthorizedChatAccess**.
5. Termina el caso de uso.

**FA-02. Conversación sin mensajes**

1. El **SJR** muestra la **GUI-Chat** sin mensajes históricos.
2. El **Jugador** puede permanecer en la conversación o cerrarla.

**FA-03. Se recibe un nuevo mensaje mientras el chat está abierto**

1. El **SJR** recibe el nuevo **Mensaje**.
2. El **SJR** lo incorpora una sola vez, respetando su número de secuencia.
3. El flujo continúa en el paso 7 del FN.

#### Flujos de excepción

**FE-01. No se puede conectar con el servidor**

1. El **SJR** muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-ServerConnectionFailed**.
3. El **SJR** cierra la **GUI-ServerConnectionFailed**.
4. Termina el caso de uso.

**FE-02. Error al obtener los mensajes**

1. El **SJR** muestra la **GUI-MessageRetrievalError** indicando que ocurrió un error al obtener los mensajes de la conversación y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-MessageRetrievalError**.
3. El **SJR** cierra la **GUI-MessageRetrievalError**.
4. El **SJR** no presenta información incompleta como si correspondiera al historial completo.
5. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- El **Jugador** visualiza los mensajes autorizados en orden cronológico.

**En caso de fallo:**

- Se mantienen los mensajes confirmados disponibles y se informa el fallo. Al recuperar el canal se consulta el historial sin duplicar mensajes.

### CU-28 Entrar como invitado

#### Actor principal

**Invitado**.

#### Objetivo

Permitir que un **Invitado** acceda a las funcionalidades de juego sin crear una **Cuenta**, utilizando un nombre temporal identificado mediante un prefijo reservado y aceptando las restricciones correspondientes al modo invitado.

#### Precondiciones

- El **Invitado** no debe tener una sesión de **Cuenta** iniciada.
- El **SJR** debe encontrarse en la **GUI-LoginScreen**.
- Para utilizar funcionalidades de juego en línea, debe existir comunicación entre el cliente y el servidor.

#### Disparador

El **Invitado** selecciona la opción Jugar como invitado en la **GUI-Login**.

#### Flujo normal

1. El **SJR** muestra la **GUI-GuestAccess** informando las restricciones correspondientes al modo invitado:
	- Las estadísticas del **Invitado** no serán almacenadas.
	- El **Invitado** no podrá utilizar el chat.
	- El **Invitado** no podrá consultar, enviar, responder ni eliminar relaciones de amistad.
	- La identidad utilizada será temporal y no corresponde a una **Cuenta** registrada.
2. El **SJR** muestra en la **GUI-GuestAccess** un campo para ingresar el nombre que utilizará el **Invitado**.
3. El **Invitado** ingresa el nombre que desea utilizar.
4. El **Invitado** selecciona la opción para continuar aceptando las restricciones informadas. (**FA-04**)
5. El **SJR** verifica que el nombre haya sido proporcionado. (**FA-01**)
6. El **SJR** verifica que el nombre cumpla las reglas de formato establecidas. (**FA-02**)
7. El **SJR** verifica que el nombre temporal resultante no se encuentre utilizado por otra sesión de invitado activa. (**FA-03**)
8. El **SJR** antepone al nombre proporcionado el prefijo reservado `Guest-`.
9. El **SJR** crea una sesión temporal de **Invitado** utilizando el nombre resultante. (**FE-01**)
10. El **SJR** impide al invitado acceder a perfiles de cuenta, historial y estadísticas persistentes, observación, preferencias remotas, chat y amistades; permite jugar y cambiar el idioma localmente.
11. El **SJR** cierra la **GUI-GuestAccess**.
12. El **SJR** muestra la **GUI-MainMenu** identificando al usuario mediante su nombre temporal y habilitando únicamente las funcionalidades disponibles para el **Invitado**.

#### Flujos alternos

**FA-01. Nombre de invitado no proporcionado**

1. El **SJR** muestra la **GUI-MissingRequiredInformation** indicando que debe proporcionarse un nombre y la opción para cerrar.
2. El **Invitado** selecciona la opción para cerrar la **GUI-MissingRequiredInformation**.
3. El **SJR** cierra la **GUI-MissingRequiredInformation**.
4. El flujo continúa en el paso 3 del FN.

**FA-02. Nombre de invitado con formato inválido**

1. El **SJR** muestra la **GUI-InvalidGuestUsernameFormat** indicando que el nombre proporcionado no cumple con el formato permitido y la opción para cerrar.
2. El **Invitado** selecciona la opción para cerrar la **GUI-InvalidGuestUsernameFormat**.
3. El **SJR** cierra la **GUI-InvalidGuestUsernameFormat**.
4. El flujo continúa en el paso 3 del FN.

**FA-03. Nombre temporal actualmente utilizado**

1. El **SJR** determina que el nombre resultante después de agregar el prefijo ya se encuentra asociado a otra sesión activa.
2. El **SJR** muestra la **GUI-GuestUsernameAlreadyInUse** indicando que debe seleccionar otro nombre y la opción para cerrar.
3. El **Invitado** selecciona la opción para cerrar la **GUI-GuestUsernameAlreadyInUse**.
4. El **SJR** cierra la **GUI-GuestUsernameAlreadyInUse**.
5. El flujo continúa en el paso 3 del FN.

**FA-04. El invitado no desea continuar con las restricciones**

1. El **Invitado** selecciona la opción para cancelar.
2. El **SJR** cierra la **GUI-GuestAccess**.
3. El **SJR** permanece en la **GUI-LoginScreen** sin iniciar una sesión de invitado.
4. Termina el caso de uso.

#### Flujos de excepción

**FE-01. No se puede crear la sesión temporal de invitado**

1. El **SJR** muestra la **GUI-GuestSessionCreationError** indicando que no fue posible iniciar la sesión temporal y la opción para cerrar.
2. El **Invitado** selecciona la opción para cerrar la **GUI-GuestSessionCreationError**.
3. El **SJR** cierra la **GUI-GuestSessionCreationError**.
4. No se considera iniciada ninguna sesión de invitado.
5. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- Existe una sesión temporal de **Invitado**.
- La identidad del servidor usa el prefijo reservado `Guest-`; la interfaz localiza su presentación como Guest o Invitado según el idioma.
- No se crea una **Cuenta** en la base de datos.
- No se almacenan estadísticas asociadas al **Invitado**.
- Las funcionalidades de chat y amistades permanecen deshabilitadas para el **Invitado**.
- El **Invitado** puede acceder a las funcionalidades de juego permitidas.

**En caso de fallo o cancelación:**

- No existe una sesión temporal de **Invitado** activa.
- No se crea ningún registro de **Cuenta**.

---

## 3.4 Modelo de dominio y base de datos
Véase la [[#Figura 3.2|Figura 3.2]] en el Anexo C.

Véase la [[#Figura 3.3|Figura 3.3]] en el Anexo C.

---

## 3.5 Prototipos de interfaz e internacionalización

### 3.5.1 Prototipos de la primera entrega

Las Figuras 3.4 a 3.35 presentan los 32 prototipos de análisis CRUD de la primera entrega. Corresponden al diseño inicial de las operaciones y conservan su carácter de prototipos.

**Crear cuenta**

Véase la [[#Figura 3.4|Figura 3.4]] en el Anexo C.

**Mostrar información de cuenta**

Véase la [[#Figura 3.5|Figura 3.5]] en el Anexo C.

**Modificar nombre de usuario**

Véase la [[#Figura 3.6|Figura 3.6]] en el Anexo C.

**Modificar contraseña**

Véase la [[#Figura 3.7|Figura 3.7]] en el Anexo C.

**Reiniciar contraseña**

Véase la [[#Figura 3.8|Figura 3.8]] en el Anexo C.

**Desactivar cuenta**

Véase la [[#Figura 3.9|Figura 3.9]] en el Anexo C.

**Guardar foto de perfil**

Véase la [[#Figura 3.10|Figura 3.10]] en el Anexo C.

**Mostrar estadísticas del jugador**

Véase la [[#Figura 3.11|Figura 3.11]] en el Anexo C.

**Guardar fondo del tablero**

Véase la [[#Figura 3.12|Figura 3.12]] en el Anexo C.

**Crear partida**

Véase la [[#Figura 3.13|Figura 3.13]] en el Anexo C.

**Mostrar información de partida**

Véase la [[#Figura 3.14|Figura 3.14]] en el Anexo C.

**Mostrar partidas disponibles**

Véase la [[#Figura 3.15|Figura 3.15]] en el Anexo C.

**Modificar partida**

Véase la [[#Figura 3.16|Figura 3.16]] en el Anexo C.

**Unirse a partida**

Véase la [[#Figura 3.17|Figura 3.17]] en el Anexo C.

**Abandonar partida**

Véase la [[#Figura 3.18|Figura 3.18]] en el Anexo C.

**Crear movimiento**

Véase la [[#Figura 3.19|Figura 3.19]] en el Anexo C.

**Mostrar información de movimiento**

Véase la [[#Figura 3.20|Figura 3.20]] en el Anexo C.

**Enviar solicitud de amistad**

Véase la [[#Figura 3.21|Figura 3.21]] en el Anexo C.

**Mostrar amigos**

Véase la [[#Figura 3.22|Figura 3.22]] en el Anexo C.

**Responder solicitud de amistad**

Véase la [[#Figura 3.23|Figura 3.23]] en el Anexo C.

**Eliminar amigo**

Véase la [[#Figura 3.24|Figura 3.24]] en el Anexo C.

**Crear mensaje**

Véase la [[#Figura 3.25|Figura 3.25]] en el Anexo C.

**Registrar infracción de chat**

Véase la [[#Figura 3.26|Figura 3.26]] en el Anexo C.

**Leer mensaje**

Véase la [[#Figura 3.27|Figura 3.27]] en el Anexo C.

**Mostrar solicitudes de amistad**

Véase la [[#Figura 3.28|Figura 3.28]] en el Anexo C.

**Mostrar historial de partidas**

Véase la [[#Figura 3.29|Figura 3.29]] en el Anexo C.

**Finalizar partida / Registrar resultado**

Véase la [[#Figura 3.30|Figura 3.30]] en el Anexo C.

**Aplicar muteo a jugador**

Véase la [[#Figura 3.31|Figura 3.31]] en el Anexo C.

**Consultar estado de muteo**

Véase la [[#Figura 3.32|Figura 3.32]] en el Anexo C.

**Generar código de verificación**

Véase la [[#Figura 3.33|Figura 3.33]] en el Anexo C.

**Validar código de verificación**

Véase la [[#Figura 3.34|Figura 3.34]] en el Anexo C.

**Modificar idioma de interfaz**

Véase la [[#Figura 3.35|Figura 3.35]] en el Anexo C.

### 3.5.2 Internacionalización

La siguiente información y las capturas proceden de la segunda entrega. Documentan el avance presentado en esa entrega; sus resultados de prueba no sustituyen una verificación de la versión actual.

#### Culturas objetivo

Para el alcance de este avance se han formalizado y verificado dos culturas lingüísticas específicas:

| **Identificador BCP 47** | **Cultura Lingüística** | **Rol y Definición Arquitectónica** |
| --- | --- | --- |
| **en-US** | Inglés (Estados Unidos) | Cultura Base del sistema. Todos los textos, gramática y mensajes de retroalimentación se originan en este recurso (Resources.resx). |
| **es-MX** | Español (México) | Cultura Adicional provista como localización de soporte internacional (Resources.es-MX.resx). Proporciona traducciones concisas para la terminología y controles del sistema. |

#### Proceso de internacionalización

El modelo de internacionalización en ReversiGameSystem se compone de los siguientes elementos de software:

- Catálogos de Recursos (.resx): Archivos XML gestionados donde residen las cadenas de texto.
- DynamicResource Binding en XAML: Los controles visuales como botones, etiquetas, marcas de agua y títulos emplean enlaces de recursos dinámicos ({DynamicResource ClaveRecurso}). A diferencia de StaticResource, este enlace reacciona instantáneamente cuando el diccionario de recursos de la aplicación es reemplazado en memoria.
- Selector de Idioma (languageComboBox): Control de tipo ComboBox ubicado uniformemente en la esquina superior derecha de las ventanas. Cada elemento contiene un atributo Tag="es-MX" o Tag="en-US". Al seleccionarse un elemento, la aplicación emite una consulta de confirmación mediante DialogService y actualiza CultureInfo.CurrentUICulture y el ResourceDictionary activo.
- Cobertura de Diálogos Modales: Los cuadros de texto auxiliares (TextInputDialogWindow) y advertencias (ConfirmationDialogWindow) heredan o referencian directamente los recursos de la ventana propietaria, manteniendo total consistencia lingüística.

### 3.5.3 Capturas de la segunda entrega

A continuación se presenta el registro visual de cada una de las pantallas y cuadros modales de la aplicación. Por cada componente se ilustra el despliegue bajo la Cultura Base (en-US) y la Cultura Adicional (es-MX), validando la ausencia de truncamientos y la correcta asignación de cadenas internacionalizadas.

**Pantalla de Inicio de Sesión**

*Propósito Funcional: Punto de entrada principal al sistema. Ofrece autenticación con usuario y contraseña, opción de recordar credenciales, acceso directo para registro de nuevas cuentas e ingreso en modalidad de invitado.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.36|Figura 3.36]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.37|Figura 3.37]] en el Anexo C.

**Pantalla de datos faltantes**

*Propósito Funcional: Muestra un mensaje cuando no se ingresaron el correo electrónico y la contraseña*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.38|Figura 3.38]] en el Anexo C.

**Cultura Base(en-US)**

Véase la [[#Figura 3.39|Figura 3.39]] en el Anexo C.

**Pantalla de correo electrónico no valido**

*Propósito Funcional: Muestra un mensaje cuando el correo no es valido*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.40|Figura 3.40]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.41|Figura 3.41]] en el Anexo C.

**Pantalla de Verificación de inicio de sesión**

*Propósito Funcional: Solicita el código de verificación que se envío al correo electrónico para poder iniciar sesión.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.42|Figura 3.42]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.43|Figura 3.43]] en el Anexo C.

**Pantalla de Registro de Cuenta**

*Propósito Funcional: Formulario de registro para nuevos usuarios que incluye captura de nombre, apellidos, correo electrónico, nombre de usuario y contraseña con confirmación.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.44|Figura 3.44]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.45|Figura 3.45]] en el Anexo C.

**Pantalla de Datos Faltantes**

*Propósito Funcional: Muestra un mensaje de datos faltantes para completar el registro de la cuenta.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.46|Figura 3.46]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.47|Figura 3.47]] en el Anexo C.

**Ventana de Correo Electrónico no Válido**

*Propósito Funcional: Muestra un mensaje especificando la estructura de un correo válido.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.48|Figura 3.48]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.49|Figura 3.49]] en el Anexo C.

**Ventana de Contraseñas Diferentes**

*Propósito Funcional: Muestra un mensaje de que la contraseña escrita no es la misma que en la confirmación de la contraseña.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.50|Figura 3.50]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.51|Figura 3.51]] en el Anexo C.

**Ventana de Contraseña Menor de 8 Caracteres**

*Propósito Funcional: Muestra un mensaje indicando que la contraseña debe contener al menos 8 caracteres*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.52|Figura 3.52]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.53|Figura 3.53]] en el Anexo C.

**Ventana de Contraseña Sin Letra Mayúscula**

*Propósito Funcional: Muestra un mensaje indicando que la contraseña debe contener al menos una letra mayúscula*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.54|Figura 3.54]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.55|Figura 3.55]] en el Anexo C.

**Ventana de Contraseña Sin Números**

*Propósito Funcional: Muestra un mensaje indicando que la contraseña debe contener al menos un número decimal*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.56|Figura 3.56]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.57|Figura 3.57]] en el Anexo C.

**Ventana de Contraseña Sin Simbolo**

*Propósito Funcional: Muestra un mensaje indicando que la contraseña debe contener al menos un símbolo.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.58|Figura 3.58]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.59|Figura 3.59]] en el Anexo C.

**Ventana de Contraseña Sin Letra Minúscula**

*Propósito Funcional: Muestra un mensaje indicando que la contraseña debe contener al menos una letra minúscula.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.60|Figura 3.60]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.61|Figura 3.61]] en el Anexo C.

**Ventana de Verificación de Email**

*Propósito Funcional: Solicita el código de verificación que se envío al correo electrónico para poder crear la cuenta.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.62|Figura 3.62]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.63|Figura 3.63]] en el Anexo C.

**Ventana de Reinicio de Contraseña**

*Propósito Funcional: Solicita el correo electrónico de la cuenta, para enviar el código de verificación.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.64|Figura 3.64]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.65|Figura 3.65]] en el Anexo C.

**Ventana de Revisa tu Correo**

*Propósito Funcional: Muestra un mensaje indicando que se envió el código de verificación al correo electrónico.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.66|Figura 3.66]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.67|Figura 3.67]] en el Anexo C.

**Ventana de Entrar como Invitado**

*Propósito Funcional: Diálogo emergente modal empleado para solicitar el apodo o nombre de usuario temporal para la sesión de invitado.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.68|Figura 3.68]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.69|Figura 3.69]] en el Anexo C.

**Pantalla de Menú Principal**

*Propósito Funcional: Menú principal del usuario autenticado . Da acceso directo a la creación de partidas personalizadas, unirse a partidas públicas, consultar historial de partidas, consultar el perfil, opciones, consultar las instrucciones, consultar amigos, agregar amigos, ver solicitudes de amistad y cerrar sesión.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.70|Figura 3.70]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.71|Figura 3.71]] en el Anexo C.

**Pantalla de Menú Principal (Invitado)**

*Propósito Funcional: Menú principal del usuario invitado Da acceso directo a la creación de partidas personalizadas, unirse a partidas públicas, consulta las instrucciones y cerrar sesión.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.72|Figura 3.72]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.73|Figura 3.73]] en el Anexo C.

**Pantalla de Creación de Partida**

*Propósito Funcional: Configuración de parámetros para partidas nuevas: selección del temporizador por turno.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.74|Figura 3.74]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.75|Figura 3.75]] en el Anexo C.

**Pantalla de Sala de Espera de Oponente**

*Propósito Funcional: Sala de espera sincronizada donde se muestra el código único de sala para invitar a otros jugadores y la opción para jugar contra el sistema.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.76|Figura 3.76]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.77|Figura 3.77]] en el Anexo C.

**Pantalla de Tablero de Juego**

*Propósito Funcional: Área principal de interacción lúdica con la cuadrícula de 8x8 casillas, panel de marcadores de fichas blancas y negras, chat, temporizador en tiempo real y botón de abandono.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.78|Figura 3.78]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.79|Figura 3.79]] en el Anexo C.

**Pantalla de Tablero de Juego (Invitado)**

*Propósito Funcional: Área principal de interacción lúdica con la cuadrícula de 8x8 casillas, panel de marcadores de fichas blancas y negras, temporizador en tiempo real y botón de abandono.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.80|Figura 3.80]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.81|Figura 3.81]] en el Anexo C.

**Ventana de Confirmación de Abandono de Partida**

*Propósito Funcional: Diálogo crítico de advertencia que previene el abandono accidental de una partida en curso informando al jugador sobre las consecuencias en su puntuación.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.82|Figura 3.82]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.83|Figura 3.83]] en el Anexo C.

**Pantalla de Partidas Disponibles**

*Propósito Funcional: Explorador de salas públicas activas en el servidor con información del anfitrión, modalidad de juego, temporizador configurado y acción para unirse como retador.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.84|Figura 3.84]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.85|Figura 3.85]] en el Anexo C.

**Pantalla de Ingresar a Partida con Código**

*Propósito Funcional: Ventana que solicita un código de partida para unirse*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.86|Figura 3.86]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.87|Figura 3.87]] en el Anexo C.

**Pantalla de Ingresar a Partida**

*Propósito Funcional: Ventana que solicita confirmación para entrar a una partida*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.88|Figura 3.88]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.89|Figura 3.89]] en el Anexo C.

**Pantalla de Espectar Partida**

*Propósito Funcional: Ventana que muestra una partida, con la información de esta, sus jugadores, el tablero en el estado actual de la partida, y la lista de movimientos.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.90|Figura 3.90]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.91|Figura 3.91]] en el Anexo C.

**Pantalla de Detalles de Movimientos**

*Propósito Funcional: Ventana que muestra detalles  de los movimientos de la partida, como número de movimiento, jugador, posición, fichas afectadas.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.92|Figura 3.92]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.93|Figura 3.93]] en el Anexo C.

**Pantalla de Partidas Anteriores**

*Propósito Funcional: Ventana que muestra el historial de partida e información de ellas, como resultado (Victoria/Derrota), contrincante, fecha.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.94|Figura 3.94]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.95|Figura 3.95]] en el Anexo C.

**Pantalla de Partida Anterior**

*Propósito Funcional: Ventana que muestra una partida, con la información de esta, sus jugadores, el tablero en el estado actual de la partida, y la lista de movimientos, junto con las opciones de ver movimiento anterior, siguiente y reproducir la partida.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.96|Figura 3.96]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.97|Figura 3.97]] en el Anexo C.

**Pantalla de Perfil de jugador**

*Propósito Funcional: Ventana que muestra información del jugador con la sesión actual, como su nombre de usuario, correo y sus estadísticas, también se muestran las opciones para cambiar nombre de usuario, cambiar contraseña, ver estadisticas y desactivar cuenta.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.98|Figura 3.98]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.99|Figura 3.99]] en el Anexo C.

**Pantalla de Perfil de Otro Jugador**

*Propósito Funcional: Ventana que muestra información de un jugador distinto de la sesión actual, como su nombre de usuario y sus estadísticas, también muestra la opción de ver estadísticas.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.100|Figura 3.100]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.101|Figura 3.101]] en el Anexo C.

**Pantalla de Cambiar Nombre de Usuario**

*Propósito Funcional: Ventana que solicita el nuevo nombre de usuario.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.102|Figura 3.102]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.103|Figura 3.103]] en el Anexo C.

**Pantalla de Cambio de Contraseña**

*Propósito Funcional: Ventana que solicita la contraseña actual, la nueva contraseña y la confirmación de la nueva contraseña.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.104|Figura 3.104]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.105|Figura 3.105]] en el Anexo C.

**Pantalla de Opciones**

*Propósito Funcional: Ventana que muestra la configuración del juego actual y permite modificarla.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.106|Figura 3.106]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.107|Figura 3.107]] en el Anexo C.

**Pantalla de Reglas del juego**

*Propósito Funcional: Ventana que muestra las reglas del juego y explica como jugar.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.108|Figura 3.108]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.109|Figura 3.109]] en el Anexo C.

**Pantalla de Agregar Amigos**

*Propósito Funcional: Ventana que muestra la lista de jugadores, un buscador, y las opciones de enviar solicitud de amistad.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.110|Figura 3.110]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.111|Figura 3.111]] en el Anexo C.

**Pantalla de Solicitudes de Amistad**

*Propósito Funcional: Ventana que muestra la lista de solicitudes de amistad actuales.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.112|Figura 3.112]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.113|Figura 3.113]] en el Anexo C.

**Pantalla de Responder Solicitud de Amistad**

*Propósito Funcional: Ventana que muestra información de la solicitud de amistad, y las opciones para aceptar o rechazar.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.114|Figura 3.114]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.115|Figura 3.115]] en el Anexo C.

**Pantalla de Solicitud de Amistad Aceptada**

*Propósito Funcional: Ventana que muestra una confirmación que la solicitud se acepto con exito.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.116|Figura 3.116]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.117|Figura 3.117]] en el Anexo C.

**Pantalla de Eliminar Amigo**

*Propósito Funcional: Ventana que solicita una confirmación para eliminar la amistad.*

**Cultura Adicional (es-MX)**

Véase la [[#Figura 3.118|Figura 3.118]] en el Anexo C.

**Cultura Base (en-US)**

Véase la [[#Figura 3.119|Figura 3.119]] en el Anexo C.

### 3.5.4 Validación de internacionalización registrada en la segunda entrega

#### Enfoque y Criterios de Aceptación

Las pruebas visuales y funcionales se ejecutaron sobre las vistas desarrolladas para el avance del 30% del sistema ReversiGameSystem. Se validaron los siguientes criterios:

1. **Consistencia Lingüística:** Todos los controles (`Label`, `Button`, `TextBlock`, `Title`) deben obtener sus cadenas desde los archivos de recursos (`.resx`) sin textos fijos ("hardcoded").
2. **Cambio de Cultura en Tiempo de Ejecución:** La selección del selector `languageComboBox` debe alternar de forma inmediata entre la culturas `es-MX` y `en-US` mediante el `LocalizationManager`.
3. **Integridad del Layout (Diseño Responsivo):** Ningún contenedor debe recortar textos o desbordar componentes que fuercen barras de desplazamiento (`ScrollBar`) innecesarias al ejecutarse en resoluciones estándar, a menos que la cantidad de contenido interna lo justifique.

#### Casos de Prueba Ejecutados

| **ID Caso** | **Vista / Módulo** | **Propósito de la Prueba** | **Resultado Esperado** | **Estado** |
| --- | --- | --- | --- | --- |
| **CP-INT-01** | `LoginScreenPage.xaml` | Cambio dinámico ES / EN en formulario de acceso. | Todos los campos, enlaces y botones alternan idioma instantáneamente sin desbordar la tarjeta. | **Aprobado** |
| **CP-INT-02** | `GuestDialog` (Modal) | Ajuste responsivo de la ventana modal y textos informativos. | El texto descriptivo realiza salto de línea (`TextWrapping`), se elimina el scroll horizontal y se visualizan los botones de acción. | **Aprobado** |
| **CP-INT-03** | `AccountCreationPage.xaml` | Adaptabilidad de formularios con restricciones y etiquetas extensas. | Los campos conservan alineación y las instrucciones de contraseña no se truncan en ninguna cultura. | **Aprobado** |
| **CP-INT-04** | `ProfilePage.xaml` | Internacionalización de datos estáticos y estados de estadísticas. | Títulos, etiquetas de resumen y botones de acción ("Desactivar cuenta" / "Deactivate account") mantienen el margen simétrico. | **Aprobado** |
| **CP-INT-05** | `OptionsPage.xaml` | Alternancia de etiquetas de configuración y switchers. | Las descripciones de personalización se despliegan completas y alineadas con los controles interactivos. | **Aprobado** |
| **CP-INT-06** | `GameView.xaml` | Corrección de layout del tablero y visualización de turno/puntuación. | El tablero 8x8 escala uniformemente con `Viewbox`; desaparecen las barras de scroll y la información de turno y abandono queda 100% visible. | **Aprobado** |

#### Evidencias Visuales de Validación y Corrección

**Caso Especial: Corrección de Layout y Responsividad en Tablero (`GameView.xaml`)**

- **Problema Detectado:** En resoluciones estándar, la vista original del juego calculaba dimensiones fijas, provocando la aparición de una barra de scroll vertical que ocultaba el indicador de turno y el tiempo restante.
- **Solución Implementada:** Se refactorizó la jerarquía visual envolviendo el tablero y los paneles en un contenedor escalable (`Viewbox Stretch="Uniform"`), eliminando los scrolls indebidos.

Antes:

Véase la [[#Figura 3.120|Figura 3.120]] en el Anexo C.

Corrección

Véase la [[#Figura 3.121|Figura 3.121]] en el Anexo C.

Caso Especial: Corrección de Diálogo Modal de Invitado (`GuestDialog`)

- **Problema Detectado:** Al invocar la ventana modal de acceso de invitado, el contenedor excedía el límite visual provocando scroll horizontal y vertical, recortando el texto explicativo y ocultando los botones "Cancelar" y "Entrar como invitado".
- **Solución Implementada:** Se configuró dimensionamiento automático (`Auto`), márgenes relativos y ajuste de texto, permitiendo desplegar el formulario completo centrado en pantalla.

Antes:

Véase la [[#Figura 3.122|Figura 3.122]] en el Anexo C.

Correción

Véase la [[#Figura 3.123|Figura 3.123]] en el Anexo C.

**Catálogo de Vistas Internacionalizadas (Español vs. Inglés)**

1. Pantalla de Creación de Cuenta (`AccountCreationPage.xaml`)

- **Español (`es-MX`):** Se muestran títulos, placeholders de usuario, correo, contraseña y advertencias en español.
- **Inglés (`en-US`):** Los campos actualizan a "Username", "Password", "Confirm password" y "Create account" sin alterar las proporciones del panel.

Español

Véase la [[#Figura 3.124|Figura 3.124]] en el Anexo C.

Inglés

Véase la [[#Figura 3.125|Figura 3.125]] en el Anexo C.

2. Pantalla de Perfil de Usuario (`ProfilePage.xaml`)

- **Español (`es-MX`):** Los encabezados "Mi perfil" y "Estadísticas", junto con los contadores ("Victorias: No disponible", "Volver al menú") se visualizan en español.
- **Inglés (`en-US`):** El panel actualiza automáticamente a "My profile", "Statistics", "Wins: Not available" y "Back to menu" respetando la grilla.

Español

Véase la [[#Figura 3.126|Figura 3.126]] en el Anexo C.

Inglés

Véase la [[#Figura 3.127|Figura 3.127]] en el Anexo C.

3. Pantalla de Configuración y Opciones (`OptionsPage.xaml`)

- **Español (`es-MX`):** Los conmutadores ("Usar fotos de perfil en las fichas", "Usar un fondo de tablero personalizado") y el botón "Cambiar fondo del tablero" se despliegan en español.
- **Inglés (`en-US`):** Los textos cambian a "Use profile pictures on game pieces", "Use a custom board background" y "Change board background" sin desfases de línea.

Español

Véase la [[#Figura 3.128|Figura 3.128]] en el Anexo C.

Inglés

Véase la [[#Figura 3.129|Figura 3.129]] en el Anexo C.


Las Figuras 3.36 a 3.129 reúnen las capturas de la segunda entrega, incluidas las evidencias de corrección de la distribución visual.

---

## 3.6 Arquitectura y justificación de frameworks y tecnologías

El servidor utiliza una arquitectura en capas: `Host` configura e inicia los componentes; `ServiceApi` expone los servicios WCF; `Contracts` define los mensajes remotos; `Application` coordina las operaciones del sistema; `Domain` contiene las reglas del juego, y `Persistence` implementa el acceso a los datos y las integraciones externas. Las interfaces de repositorio permiten que la lógica de aplicación se pruebe sin depender de una base de datos real. En el cliente, `Presentation` organiza las vistas WPF y sus ViewModels, `Communication` consume los servicios remotos y `Validation` contiene las comprobaciones preventivas de entrada. El despliegue se presenta en la Figura A.1.

### Criterios de selección

Valoramos la reutilización de los frameworks junto con el esfuerzo que requiere aprenderlos, integrarlos y mantenerlos. Estos aspectos forman parte de los beneficios y dificultades descritos por Fayad y Schmidt (1997), y los relacionamos con las necesidades de nuestro juego. También consideramos cómo adaptamos cada framework mediante los puntos de extensión que ofrece, como los manejadores de eventos de WPF y las implementaciones de contratos de WCF. Esta forma de incorporar el comportamiento de la aplicación se describe en el trabajo de Markiewicz y Lucena (2001).

La selección considera el dominio del juego por turnos y los requisitos de comunicación y persistencia. También contempla la posibilidad de ampliar funcionalidades, el esfuerzo de aprendizaje del equipo y la facilidad de integración. La documentación disponible y la madurez de las herramientas reducen la necesidad de resolver problemas de infraestructura desde cero, aunque no eliminan el trabajo de configuración ni el mantenimiento de dependencias.

Las restricciones académicas fijan WPF para el cliente, Entity Framework para persistencia y SQL Server como motor de base de datos. Se exige comunicación remota, pero no que deba utilizarse necesariamente WCF. La elección de WCF y de las bibliotecas auxiliares se justifica por su adecuación al sistema y su integración con la plataforma. C# es el lenguaje de programación y SQL Server es el motor de datos; se incluyen por su relación con los frameworks, aunque no sean frameworks.

### Frameworks utilizados

#### .NET Framework 4.7.2

Elegimos .NET Framework 4.7.2 porque permite integrar el cliente WPF, los servicios WCF y la persistencia con EF6 en el entorno Windows del proyecto. Reutilizamos una plataforma compatible con estos frameworks y sus bibliotecas para coordinar las operaciones del juego. Esta integración facilita seguir una solicitud entre las capas y depurar su ejecución desde Visual Studio.

La experiencia que adquirimos durante el proyecto nos permite trabajar con operaciones asíncronas, concurrencia y contratos tipados. Consultamos la documentación de Microsoft para coordinar estas operaciones y utilizar las bibliotecas de la plataforma. Mantener un entorno común facilita integrar nuevas funcionalidades y revisar el código entre ambos integrantes.

El costo de mantenimiento incluye conservar un entorno de compilación compatible y revisar las dependencias que incorporamos. El despliegue se realiza en Windows, y el soporte de .NET Framework depende del ciclo de vida del sistema operativo instalado (Microsoft, 2021b).

#### Windows Presentation Foundation (WPF)

Utilizamos WPF porque cumple la restricción académica del cliente de escritorio y se adapta a las necesidades visuales del juego. XAML nos permite componer el tablero, los formularios y las listas de jugadores. Los estilos y las plantillas concentran la apariencia de los elementos compartidos, mientras que los bindings relacionan los controles con el estado de los ViewModels (Microsoft, 2025b, 2026f).

Incorporamos el comportamiento del juego mediante manejadores de eventos y bindings, mientras WPF coordina la interacción con los controles. Adaptamos su presentación con estilos y plantillas para mantener diálogos consistentes, indicadores de carga y cabeceras comunes. Los recursos localizados permiten ofrecer español e inglés sin mantener una pantalla diferente para cada idioma.

Nuestra experiencia con WPF se desarrolla al trabajar con XAML, bindings, recursos y el Dispatcher. El aprendizaje se concentra en relacionar el estado del juego con los controles y coordinar las operaciones remotas con el hilo de interfaz. Consultamos la documentación oficial y utilizamos las herramientas de Visual Studio para revisar los enlaces de datos y depurar la actualización de las pantallas.

Frente a construir una infraestructura visual propia, WPF nos permite reutilizar controles y concentrar el esfuerzo en la interacción del jugador. Windows Forms también ofrece una alternativa de escritorio, pero WPF cumple la restricción del proyecto y encaja con la separación entre vistas y ViewModels que utilizamos. El mantenimiento se concentra en los estilos, los recursos y el comportamiento de las pantallas. Al organizar estos elementos de forma compartida, podemos aplicar ajustes visuales de manera consistente en toda la aplicación.

#### Windows Communication Foundation (WCF)

Elegimos WCF porque se integra con .NET Framework y permite expresar la comunicación remota mediante contratos y mensajes tipados. El juego necesita enviar operaciones al servidor y recibir actualizaciones de movimientos, chat y presencia. Los contratos dúplex y sus callbacks permiten cubrir esa comunicación en ambos sentidos (Microsoft, 2021a).

Reutilizamos la serialización, los canales y el despacho de operaciones de WCF. Definimos los contratos del juego e implementamos los servicios que el framework invoca al recibir una solicitud. Los proxies generados permiten consumirlos desde el cliente WPF. Así reducimos el trabajo de comunicación que requeriría una implementación directa sobre sockets y concentramos el desarrollo en los flujos del juego.

La documentación oficial nos orienta para configurar contratos y canales y tratar sus errores. Nuestra experiencia incluye ajustar timeouts y coordinar los callbacks que actualizan el juego. Complementamos esta comunicación con heartbeat y reconexión para detectar interrupciones y recuperar el estado de la partida.

La separación entre contratos, comunicación y lógica de aplicación nos permite ampliar las operaciones de forma controlada. Cada modificación contractual requiere actualizar el proxy, sus consumidores y las pruebas correspondientes; ese trabajo forma parte del costo de mantenimiento de la integración. Las pruebas de comunicación y los escenarios de interrupción nos permiten comprobar que esta organización responde a los flujos del juego.

Por acuerdo académico utilizamos WCF sin seguridad de transporte. Las condiciones de uso y las limitaciones de esa configuración se presentan en la sección 5.6.

#### Entity Framework 6 (EF6)

Utilizamos EF6 porque cumple la restricción de persistencia del proyecto y se integra con SQL Server y .NET Framework. El enfoque Database First nos permite generar las entidades y sus relaciones desde el esquema mediante el modelo EDMX. Esto facilita trabajar con cuentas, partidas y amistades desde C#, manteniendo la correspondencia con la estructura de la base de datos (Microsoft, 2020).

Organizamos el acceso en repositorios para separar las consultas de los casos de uso y conservar las entidades generadas dentro de persistencia. Esta separación nos permite ampliar las operaciones y probar la lógica de aplicación mediante dobles de los repositorios. Utilizamos LINQ para consultar entidades y SQL parametrizado cuando necesitamos expresar directamente una operación sobre la base de datos.

Frente a implementar todo el acceso con ADO.NET, EF6 nos permite reutilizar la materialización de entidades y el seguimiento de cambios. Definimos las consultas y decidimos los límites de las transacciones según cada caso de uso. Utilizamos sus transacciones explícitas para confirmar o revertir juntas las operaciones que lo requieren, como la creación de una partida con sus participantes o el registro de una infracción de chat (Microsoft, 2021c).

Nuestra experiencia con EF6 incluye actualizar el modelo, controlar la duración del contexto y decidir cuándo una consulta requiere seguimiento. Consultamos su documentación para gestionar estos mecanismos y agrupar las escrituras de forma segura. El mantenimiento exige conservar la correspondencia entre el esquema, las entidades generadas y las consultas de los repositorios cada vez que modificamos la persistencia.

EF Core es una alternativa para nuevos desarrollos, pero utiliza una arquitectura diferente y no admite el modelo EDMX que empleamos. EF6 encaja con nuestra organización actual y dispone de una base estable y documentada. Su mantenimiento se centra en correcciones de seguridad, por lo que revisamos la política de soporte y la compatibilidad de los paquetes al actualizar la dependencia (Microsoft, 2022; Microsoft, 2024).

#### MSTest

Utilizamos MSTest para comprobar las reglas del juego y los flujos del cliente y del servidor mediante pruebas automatizadas. Su integración con el Explorador de pruebas de Visual Studio nos permite localizar casos concretos, ejecutarlos de forma individual y seguirlos con el depurador. También podemos ejecutar las suites desde la línea de comandos y el pipeline, conservando una misma organización de las pruebas (Microsoft, 2026d).

MSTest descubre y ejecuta las pruebas y coordina sus métodos de inicialización y limpieza. Nosotros definimos los escenarios y las aserciones que comprueban el resultado esperado. Esta distribución ilustra la inversión de control descrita por Markiewicz y Lucena (2001). Utilizamos casos parametrizados para comprobar una misma regla con distintas entradas y ampliar las comprobaciones sin mantener un ejecutor propio.

Nuestra experiencia con MSTest incluye preparar dobles de servicios, comprobar operaciones asíncronas y aislar las pruebas que utilizan WPF o una base de datos temporal. Consultamos su documentación para elegir las aserciones y gestionar la preparación y liberación de recursos. El esfuerzo de aprendizaje se concentra en diseñar casos que comprueben un comportamiento concreto sin depender del estado dejado por otras pruebas.

NUnit y xUnit también ofrecen alternativas para pruebas en .NET. Elegimos MSTest por su integración con las herramientas que utilizamos y porque nos permite cubrir los distintos niveles de verificación del proyecto. Su mantenimiento comprende revisar los casos cuando cambia un flujo y actualizar de forma compatible el framework, el adaptador y el SDK de pruebas.

### Tecnologías y bibliotecas de apoyo

#### CSharp

Configuramos C# 10.0 como versión del lenguaje y .NET Framework 4.7.2 como destino de ejecución. Esta combinación nos permite utilizar la sintaxis presente en el código, aunque requiere revisar la compatibilidad de las características que añadimos: Microsoft establece C# 7.3 como versión predeterminada para .NET Framework y no respalda de forma general una versión posterior con ese destino (Microsoft, 2026a). Por ello, distinguimos la elección del compilador de la plataforma donde ejecutamos la aplicación.

#### Microsoft SQL Server

Utilizamos SQL Server porque cumple la restricción académica de almacenamiento relacional y se adapta a las relaciones entre cuentas, partidas, participantes y movimientos. Las claves y restricciones nos permiten conservar esas relaciones e impedir duplicados (Microsoft, 2026e). Su integración con EF6 facilita mantener el modelo de persistencia. Centralizamos la creación del esquema, los catálogos y los permisos de aplicación en el script de instalación. Nuestra experiencia incluye administrar estos elementos y comprobar la conservación de datos ante escrituras rechazadas. El mantenimiento comprende actualizar el esquema, preparar respaldos y revisar las condiciones de la edición instalada.

#### Serilog y Microsoft.Extensions.Logging

Utilizamos `Microsoft.Extensions.Logging` para registrar eventos mediante `ILogger<T>` y Serilog para escribir los archivos, manteniendo las llamadas independientes del destino de la bitácora (Microsoft, 2026c; Serilog Contributors, s. f.-a). Reutilizamos su infraestructura para identificar operaciones y correlaciones y configurar la rotación del servidor (Serilog Contributors, s. f.-b). El cliente conserva un archivo por ejecución y aplica nuestra política de retención. Nuestra experiencia incluye seleccionar niveles y comprobar fallos de escritura; mantenemos en el proyecto la sanitización, los formateadores y los respaldos.

#### MailKit y MimeKit

Utilizamos MailKit para conectar con el proveedor SMTP, autenticar el envío y utilizar TLS. MimeKit nos permite construir los mensajes y su contenido HTML (MailKit Contributors, s. f.). Elegimos esta integración para reutilizar el protocolo y sus operaciones asíncronas con cancelación; Microsoft también la señala como alternativa a `System.Net.Mail.SmtpClient`, que no recomienda para desarrollos nuevos (Microsoft, s. f.). Nuestra experiencia incluye configurar el proveedor y distinguir las etapas del envío. Mantenemos la cola, los reintentos y el seguimiento en la aplicación, y revisamos la compatibilidad y las condiciones del proveedor al actualizar la integración.

#### TimeZoneNames y System.Text.Json

Utilizamos TimeZoneNames para mostrar los nombres de zona en el idioma seleccionado en pantallas y correos. La biblioteca utiliza datos de CLDR y TZDB y evita que mantengamos un catálogo propio de traducciones (TimeZoneNames Contributors, s. f.). La integramos en la presentación de fechas y en las plantillas de correo, conservando las conversiones horarias de .NET y UTC para persistencia y cálculos. La documentación y los ejemplos nos permiten trabajar con su API, y comprobamos la presentación en español e inglés. Revisamos sus datos y compatibilidad al actualizarla (NuGet, s. f.-b).

System.Text.Json es una dependencia auxiliar de TimeZoneNames que referenciamos explícitamente para controlar la versión resuelta por NuGet. Proporciona procesamiento JSON compatible con nuestra plataforma; no la utilizamos directamente para serializar las operaciones WCF del juego (Microsoft, 2026b; NuGet, s. f.-a). Mantenemos ambas dependencias mediante la revisión de compatibilidad, avisos de seguridad y carga de nombres localizados.

### Integración y mantenimiento

Comprobamos la integración de estas tecnologías mediante los flujos del juego, las pruebas automatizadas y las revisiones manuales. Al modificar una dependencia revisamos su compatibilidad con la plataforma y repetimos las comprobaciones de los componentes afectados. La documentación oficial y los repositorios citados nos sirven como referencia para mantener esa integración.

---

## 3.7 Documentación del código y estándar de desarrollo

El estándar de codificación se presenta como documento independiente en el Anexo B.

---

## 3.8 Diagramas de clases de implementación

Los diagramas de clases describen la implementación del cliente y del servidor. Se organizan por funcionalidad para facilitar la lectura de las responsabilidades y las relaciones entre clases. Las clases parciales se consolidan en un único tipo dentro de cada vista. Se excluyen las clases de prueba.

Las fuentes editables y el procedimiento de regeneración se conservan en [[../Diagrams/PlantUML/README|Diagramas PlantUML]]. Las figuras se insertan como SVG para conservar su legibilidad al ampliarlas. Las imágenes se presentan en el [[#C.5 Diagramas de clases de implementación|apartado C.5 del Anexo C]]. La siguiente tabla permite localizar cada vista. Los proxies WCF y las entidades generadas por Entity Framework se agrupan aparte de las clases de aplicación. La última vista identifica los tipos residuales de registro que permanecen en el código y están fuera de los servicios WCF activos.

| Área | Figuras del Anexo C |
| --- | --- |
| Cuentas | [[#Figura 3.130\|3.130]], [[#Figura 3.131\|3.131]] |
| Sesiones y autenticación | [[#Figura 3.132\|3.132]], [[#Figura 3.133\|3.133]], [[#Figura 3.134\|3.134]] |
| Verificación y correo | [[#Figura 3.135\|3.135]], [[#Figura 3.136\|3.136]], [[#Figura 3.137\|3.137]], [[#Figura 3.138\|3.138]] |
| Perfil y estadísticas | [[#Figura 3.139\|3.139]], [[#Figura 3.140\|3.140]], [[#Figura 3.141\|3.141]] |
| Preferencias e imágenes | [[#Figura 3.142\|3.142]], [[#Figura 3.143\|3.143]], [[#Figura 3.144\|3.144]], [[#Figura 3.145\|3.145]] |
| Leaderboard | [[#Figura 3.146\|3.146]], [[#Figura 3.147\|3.147]], [[#Figura 3.148\|3.148]] |
| Amistades y presencia | [[#Figura 3.149\|3.149]], [[#Figura 3.150\|3.150]], [[#Figura 3.151\|3.151]], [[#Figura 3.152\|3.152]], [[#Figura 3.153\|3.153]] |
| Lobby e invitaciones | [[#Figura 3.154\|3.154]], [[#Figura 3.155\|3.155]], [[#Figura 3.156\|3.156]], [[#Figura 3.157\|3.157]], [[#Figura 3.158\|3.158]] |
| Catálogo, unión y observación | [[#Figura 3.159\|3.159]], [[#Figura 3.160\|3.160]], [[#Figura 3.161\|3.161]], [[#Figura 3.162\|3.162]], [[#Figura 3.163\|3.163]] |
| Gameplay y reglas | [[#Figura 3.164\|3.164]], [[#Figura 3.165\|3.165]], [[#Figura 3.166\|3.166]], [[#Figura 3.167\|3.167]], [[#Figura 3.168\|3.168]] |
| Chat y moderación | [[#Figura 3.169\|3.169]], [[#Figura 3.170\|3.170]], [[#Figura 3.171\|3.171]], [[#Figura 3.172\|3.172]] |
| Historial y repeticiones | [[#Figura 3.173\|3.173]], [[#Figura 3.174\|3.174]], [[#Figura 3.175\|3.175]] |
| Infraestructura de presentación | [[#Figura 3.176\|3.176]], [[#Figura 3.177\|3.177]], [[#Figura 3.178\|3.178]], [[#Figura 3.179\|3.179]], [[#Figura 3.180\|3.180]] |
| Comunicación y errores del cliente | [[#Figura 3.181\|3.181]], [[#Figura 3.182\|3.182]], [[#Figura 3.183\|3.183]] |
| Infraestructura del servidor | [[#Figura 3.184\|3.184]], [[#Figura 3.185\|3.185]], [[#Figura 3.186\|3.186]], [[#Figura 3.187\|3.187]] |
| Validaciones y auxiliares | [[#Figura 3.188\|3.188]], [[#Figura 3.189\|3.189]], [[#Figura 3.190\|3.190]], [[#Figura 3.191\|3.191]] |
| Proxies WCF: servicios | [[#Figura 3.192\|3.192]], [[#Figura 3.193\|3.193]], [[#Figura 3.194\|3.194]], [[#Figura 3.195\|3.195]], [[#Figura 3.196\|3.196]], [[#Figura 3.197\|3.197]], [[#Figura 3.198\|3.198]] |
| Proxies WCF: modelos de datos | [[#Figura 3.199\|3.199]], [[#Figura 3.200\|3.200]], [[#Figura 3.201\|3.201]], [[#Figura 3.202\|3.202]], [[#Figura 3.203\|3.203]] |
| Entidades y contexto de Entity Framework | [[#Figura 3.204\|3.204]], [[#Figura 3.205\|3.205]], [[#Figura 3.206\|3.206]] |
| Recursos generados del cliente | [[#Figura 3.207\|3.207]] |
| Contratos complementarios | [[#Figura 3.208\|3.208]], [[#Figura 3.209\|3.209]] |

---

# Pruebas

## 4.1 Estrategia de pruebas

Las pruebas comprueban que las reglas del sistema se respeten y que los componentes colaboren correctamente. Se incluyen entradas válidas y casos de rechazo, además de fallos técnicos que pueden afectar una operación. La combinación de pruebas automatizadas y comprobaciones manuales permite detectar regresiones y revisar comportamientos que dependen de la interfaz o de las condiciones reales de ejecución.

### Tipos de pruebas y propósito

| Tipo de prueba | Qué se prueba | Propósito |
| --- | --- | --- |
| **Unitarias** | Reglas de Reversi, validaciones de entrada, decisiones de los servicios de aplicación y estados de los ViewModels. También se comprueban límites de tiempo y transiciones de presencia mediante dependencias controladas. | Permiten localizar errores en una responsabilidad concreta sin depender de una conexión real ni de servicios externos. Facilitan comprobar límites y rechazos de forma repetible. |
| **Integración** | Colaboración entre componentes: consultas y cambios de los repositorios con SQL Server LocalDB, operaciones de imágenes con archivos temporales y comunicación WCF mediante servicios de prueba. Se incluyen callbacks y recuperación del estado del cliente. | Un componente puede funcionar de forma aislada y fallar al integrarse. Estas pruebas detectan problemas de persistencia y comunicación que los dobles de prueba no reproducen por sí solos. |
| **Sistema** | Flujos que enlazan varias funcionalidades, como registrar e iniciar sesión, crear una partida, incorporar al oponente, intercambiar mensajes, realizar jugadas y consultar los resultados. Existen escenarios para partidas con jugadores registrados y para sistema e invitados. | Comprueban que la combinación de servicios respete el recorrido de un caso de uso y que una operación no deje estados incompatibles entre módulos. |
| **Interfaz automatizada** | Comportamiento de controles y pantallas WPF, validación preventiva y cambios visibles de estado. Se complementan con las pruebas de ViewModels, que comprueban la lógica de presentación sin recorrer toda la interfaz. | Permiten detectar regresiones en la interacción del cliente y solicitudes que deberían bloquearse antes de llegar al servidor. No sustituyen la revisión visual de las pantallas. |
| **Manuales y de aceptación** | Recorridos con clientes reales, sincronización del tablero y reconexión ante interrupciones de red. También se revisan el cambio de idioma, la distribución visual y el comportamiento al minimizar y restaurar las ventanas. | Permiten observar la experiencia de uso y la coordinación entre procesos y equipos en condiciones que una prueba aislada no representa completamente. |

### Comportamientos que se verifican

En las operaciones de cuenta se comprueban las validaciones y los estados de sesión. En las partidas se revisan las jugadas legales, el control de turnos y los resultados, junto con la presencia y la recuperación tras una desconexión. Las funcionalidades sociales incluyen solicitudes de amistad y acceso al chat, además de sus restricciones de envío. Los repositorios y las operaciones de imágenes se prueban para comprobar tanto los cambios aceptados como la conservación del estado ante fallos.

El manejo de errores forma parte de las pruebas: se verifica que un rechazo esperado no se confunda con una desconexión, que los fallos técnicos lleguen al responsable de tratarlos y que los registros conserven información útil sin revelar secretos. Los escenarios de mal uso y de indisponibilidad indican qué dependencia se alteró y cuál fue el resultado observado.

### Organización y alcance

Las pruebas automatizadas se agrupan en los proyectos de pruebas del cliente y del servidor y utilizan MSTest. Los dobles manuales permiten controlar las dependencias cuando se quiere aislar un comportamiento; las pruebas que requieren almacenamiento real utilizan datos desechables. Las pruebas de sistema pueden sustituir servicios externos, por lo que su resultado no demuestra por sí solo que un proveedor real de correo esté disponible.

Cada prueba debe centrarse en un comportamiento y un resultado esperado. Se prefiere una sola aserción; se utilizan varias en casos puntuales cuando describen un mismo resultado y separarlas produciría repetición innecesaria. La ejecución puede hacerse por caso o por grupo desde Visual Studio y también en la integración continua. La cobertura ayuda a identificar código que no fue ejercitado, pero no demuestra por sí sola que todos los requisitos estén probados.

---

## 4.2 Casos de prueba principales

El catálogo completo de casos de prueba y su trazabilidad se documentan en el archivo independiente **`ReversiGameSystemTestCases`**, con los campos `ID`, `Nombre`, `CU asociado`, `Flujo`, `Precondiciones`, `Postcondiciones`, `Res. Esperado` y `Res. Obtenido`:

- **`Cliente`** y **`Servidor`**: catálogo completo organizado por solución y módulo (incluye pruebas técnicas y de infraestructura).
- **`Cliente - Casos de Uso`** y **`Servidor - Casos de Uso`**: vistas consolidadas que contienen únicamente las pruebas vinculadas a un Caso de Uso (`CU-XX`), listas para consultarse tanto en Google Sheets como en Excel.

---

## 4.3 Análisis estático de código (SonarQube)

El proyecto utiliza SonarQube Cloud para identificar problemas de confiabilidad, seguridad y mantenibilidad, así como duplicación de código. La cobertura se obtiene al ejecutar las pruebas automatizadas y se importa al análisis; no es una medida producida únicamente por inspección estática.

### Ejecución del análisis

El análisis está integrado en GitHub Actions para los cambios enviados a la rama `master` y las solicitudes de integración dirigidas a ella. El flujo utiliza SonarScanner para .NET 11.2.0 y `dotnet-coverage` 18.12.0. Compila el servidor y el cliente en configuración Release, tratando las advertencias de compilación como errores.

Las pruebas del servidor se ejecutan por separado según requieran o no una base de datos. Para las de persistencia se inicia SQL Server LocalDB. En el cliente, las pruebas de pantallas de partida se ejecutan en un proceso separado del resto de la suite. Los cuatro resultados de cobertura se combinan en un archivo XML que se entrega al analizador.

Se excluyen del análisis los proxies WCF generados y los archivos `*.Designer.cs`, además de las entidades generadas de Entity Framework indicadas en la configuración. Las implementaciones propias del proyecto, incluidos los repositorios, permanecen dentro del alcance. Los archivos SQL se configuran como T-SQL. La documentación narrativa y las capturas no se consideran pruebas ejecutables ni aportan cobertura de C#.

### Resultado consultado

La consulta realizada el **1 de enero de 2027** identificó como último análisis disponible de la rama `master` el ejecutado el **31 de diciembre de 2026 a las 18:05:21, hora de Ciudad de México** (1 de enero de 2027 a las 00:05:21 UTC). Corresponde al proyecto `P3P0ZeroDawn_ReversiGameSystem`, revisión `015ddbbf5a5afebbcf91d0d15ce9231a3fcd73ef` e identificador de análisis `fa58de92-1483-4641-8ed3-e8231d1ea30b`. Las medidas siguientes corresponden a esa revisión.

El **Quality Gate está aprobado** (`OK`). Sus condiciones sobre código nuevo presentan los siguientes resultados:

| Condición sobre código nuevo | Resultado obtenido | Criterio del Quality Gate | Evaluación |
| --- | --- | --- | --- |
| Cobertura | 85.6 % | Al menos 80 % | Cumple |
| Confiabilidad | A | Calificación A | Cumple |
| Seguridad | A | Calificación A | Cumple |
| Mantenibilidad | A | Calificación A | Cumple |
| Densidad de líneas duplicadas | 0.6 % | Como máximo 3 % | Cumple |
| Puntos sensibles de seguridad revisados | 100 % | 100 % | Cumple |

Las medidas globales del proyecto son distintas de las condiciones sobre código nuevo:

| Medida global | Resultado obtenido |
| --- | --- |
| Cobertura | 85.2 % |
| Densidad de líneas duplicadas | 1.8 % |
| Confiabilidad, seguridad y mantenibilidad | A en cada categoría |
| Problemas de confiabilidad reportados (`bugs`) | 0 |
| Vulnerabilidades reportadas | 0 |
| Avisos de mantenibilidad (`code_smells`) | 0 |
| Puntos sensibles de seguridad revisados | 100 % |

Fuente: [panel del proyecto en SonarQube Cloud](https://sonarcloud.io/summary/overall?id=P3P0ZeroDawn_ReversiGameSystem&branch=master), [historial de análisis](https://sonarcloud.io/api/project_analyses/search?project=P3P0ZeroDawn_ReversiGameSystem&branch=master&ps=1) y [Quality Gate del análisis identificado](https://sonarcloud.io/api/qualitygates/project_status?analysisId=fa58de92-1483-4641-8ed3-e8231d1ea30b). Los porcentajes se presentan redondeados a una cifra decimal.

### Interpretación y seguimiento

Se supera el umbral de cobertura del código nuevo en 5.6 puntos porcentuales. El periodo de código nuevo utiliza la comparación con la versión anterior configurada en SonarQube; sus medidas no deben confundirse con las globales.

La cobertura y las calificaciones de SonarQube corresponden a la revisión analizada y complementan las pruebas funcionales y de integración ante fallos de red, base de datos o permisos.

---

# Manejo seguro de la información

Esta sección documenta los mecanismos de seguridad y resguardo de la información implementados en el cliente, el servidor y la persistencia de ReversiGameSystem.

## 5.1 Protección de secretos y configuración

La configuración privada del servidor se obtiene mediante `EnvironmentSettings.ReadRequired`: primero consulta las variables de entorno del proceso y después `.env.server`, buscado desde el directorio del ejecutable o el directorio actual hacia sus directorios superiores. Exige conexión SQL, configuración SMTP y `REVERSI_VERIFICATION_SECRET`, una clave Base64 de al menos 32 bytes. `Program.LoadVerificationCodeProtector` limpia el arreglo temporal decodificado con `Array.Clear`.

El cliente lee únicamente `.env.client` mediante `ClientEnvironmentSettings`; `REVERSI_SERVER_HOST` tiene prioridad si está en el entorno. Cuando no está configurado utiliza `localhost` y registra ese respaldo como `Information`. Una dirección explícita inválida o un archivo encontrado pero ilegible impiden el arranque, con una alerta específica y un diagnóstico sanitizado. Una dirección válida cuyo servidor no responde sigue el manejo normal de fallos de conexión.

El instalador `scripts/Initialize-Reversi.ps1` genera ambos archivos por separado y aplica ACL antes de escribir su contenido: desactiva la herencia y concede control total solo al propietario, SYSTEM y Administradores. Los secretos del servidor permanecen en texto dentro del archivo protegido; no están cifrados en disco ni aislados de otros procesos del mismo usuario o de administradores. Las contraseñas se solicitan sin mostrarlas y la clave de verificación se genera aleatoriamente. `.gitignore` excluye los archivos reales; `.env.server.example` y `.env.client.example` son las plantillas versionadas. Copiar los archivos puede hacer que hereden permisos del destino, por lo que se deben comprobar sus ACL tras moverlos entre instalaciones.

El servidor valida SMTP y el secreto antes de comprobar las lecturas del modelo EF y los catálogos mínimos; solo después cancela partidas interrumpidas y abre servicios. La comprobación admite tablas de aplicación vacías y exige español e inglés habilitados, las reglas de lenguaje ofensivo y acoso habilitadas y patrones activos no vacíos para cada categoría e idioma. No certifica todos los índices, restricciones o permisos de escritura. Un fallo de configuración termina el arranque con código 1 y un único `Critical` con ajuste y motivo controlado, sin incluir su valor.

## 5.2 Protección de contraseñas y códigos de verificación

`PasswordHasher` deriva y almacena contraseñas con `PBKDF2-SHA256` (`Rfc2898DeriveBytes`) utilizando `100,000` iteraciones (aceptando entre `1` y `1,000,000` al verificar), una sal aleatoria de `16` bytes generada con `RandomNumberGenerator` y un hash de `32` bytes. Antes de derivar o verificar, normaliza la contraseña a Unicode NFC (`NormalizationForm.FormC`) y compara los bytes mediante `FixedTimeEquals` en tiempo constante. El valor se persiste en `dbo.Account.passwordHash` con el formato `PBKDF2-SHA256$100000$<sal_base64>$<hash_base64>`. Adicionalmente, `PasswordPolicy` (en el dominio del servidor y la validación del cliente) exige entre 8 y 128 puntos de código Unicode, con al menos una letra mayúscula, una minúscula, un dígito y un símbolo o puntuación, rechazando caracteres de control, formato o separadores.

`VerificationCodeService` genera códigos numéricos de 6 dígitos mediante `RandomNumberGenerator` con muestreo por rechazo sin sesgo de módulo y una vigencia de 5 minutos (`CodeLifetime`). Los códigos no se almacenan en texto plano: `VerificationCodeProtector` calcula un digest `HMACSHA256` sobre `identityKey + ":" + codigo` usando `REVERSI_VERIFICATION_SECRET` (mínimo 32 bytes), y `VerificationIdentity` acota cada clave al propósito (`login`, `registration` o `password-reset`). `VerificationCodeRepository` persiste y verifica los digests bajo transacciones `IsolationLevel.Serializable` con bloqueo `WITH (UPDLOCK, HOLDLOCK)`. Cada código admite un máximo de 5 intentos fallidos (`MaximumFailedAttempts = 5`, reforzado por la restricción `CK_VerificationCode_FailedAttempts` en SQL Server); al quinto error queda invalidado (`AttemptsExhausted`).

En el inicio de sesión reutilizamos un código vigente sin consumir cuando su correo está pendiente o fue aceptado por el proveedor, conservando la expiración y la referencia del envío original. Si el envío falló o su seguimiento ya no está disponible, solicitamos la emisión de otro código respetando el límite de emisión; si ese límite impide sustituirlo, no se genera un código ni se encola otro correo. Registro y login permiten consultar el seguimiento durante un máximo de doce segundos. Recuperación de contraseña no expone ese seguimiento y devuelve un estado desconocido ante cualquier consulta, para evitar revelar si una cuenta existe o está activa.

`LoginAttemptLimiter` aplica límites en memoria con ventanas de 1 minuto (hasta 1,024 identidades rastreadas): un máximo de 5 comprobaciones de contraseña por minuto, 1 emisión de código de inicio de sesión por minuto y 5 verificaciones de código por minuto. En la recuperación de contraseña (`AccountApplicationService.RequestPasswordResetCode`), el servidor responde con una expiración plausible aun cuando el correo no corresponda a una cuenta activa, evitando la enumeración de cuentas.

Las sesiones se gestionan en memoria mediante `SessionStore`. Al completar la autenticación en dos pasos, `SessionApplicationService` genera un token de `32` bytes aleatorios codificado en Base64 URL-safe sin relleno, con vigencia base de 1 hora. El cliente envía latidos cada 5 segundos (`ClientRuntime.HeartbeatIntervalSeconds`); el servidor marca la sesión como desconectada tras 15 segundos sin respuesta y la revoca tras 3 minutos de inactividad, manteniendo protegidas las sesiones mientras participan en una partida o sala activa. Las operaciones autenticadas validan el token y que el estado de la cuenta sea `ACTIVE`; las sesiones de invitado (`Guest-`) tienen acceso restringido (no pueden consultar o modificar perfil, preferencias, amistades ni chat de partida, ni enviar invitaciones) y las acciones de partida verifican la propiedad del asiento o cuenta. Al desactivar una cuenta o restablecer su contraseña, se revocan sus sesiones activas y se cierran sus canales callback.

## 5.3 Permisos a nivel de base de datos

`DatabaseConnectionFactory` lee `REVERSI_DB_CONNECTION_STRING`, valida la presencia de `DataSource` e `InitialCatalog` mediante `SqlConnectionStringBuilder` y construye la cadena de Entity Framework 6 (`ReversiGameSystemEntities`). Los repositorios utilizan consultas LINQ de Entity Framework 6, que se parametrizan automáticamente, y en las sentencias SQL directas (`VerificationCodeRepository`, `PreferencesRepository`, `FriendRepository`, `MatchDatabase` y `MatchRepository`) emplean parámetros `SqlParameter` sin concatenación de entradas del usuario. Las operaciones críticas de escritura se ejecutan bajo transacciones `IsolationLevel.Serializable` y bloqueos de aplicación (`sys.sp_getapplock`).

El script único de creación define la estructura relacional mediante claves primarias y foráneas, índices únicos, restricciones `CHECK` y valores `DEFAULT`. Incluye los catálogos necesarios para el arranque, sin cuentas ni partidas de prueba. Las migraciones incrementales conservan los cambios aplicables a instalaciones anteriores; el seed de pruebas se ejecuta por separado sobre una base desechable.

El instalador ejecuta ese script con una conexión administrativa y crea `reversi_app_login`, `reversi_app_user` y `reversi_app_role`. El rol concede `SELECT`, `INSERT` y `UPDATE` en cuentas, preferencias, códigos, partidas, participantes y amistades; `SELECT` e `INSERT` en movimientos, mensajes, infracciones y silenciamientos; y solo `SELECT` en los catálogos. No concede `DELETE` ni administración del esquema. La aplicación utiliza la conexión de ese usuario, mientras la creación y las migraciones se reservan para la conexión administrativa. Los permisos efectivos también dependen de otras pertenencias o concesiones existentes, por lo que se comprueban tras la instalación.

## 5.4 Permisos y seguridad a nivel de sistema de archivos

`PlayerImageRepository` almacena las fotos de perfil y los fondos de tablero en `%LocalApplicationData%\ReversiGameSystem.Server` (`profile-images/` y `board-backgrounds/`). `ResolveImageFilePath` valida que la referencia comience con el prefijo correspondiente de la instancia, tenga un identificador hexadecimal de exactamente 32 caracteres y extensión `.png` o `.jpg`, comprobando que `fileName == Path.GetFileName(fileName)` para impedir el recorrido de directorios (path traversal).

`PlayerImagePolicy` y `PlayerImageRepository` restringen la entrada a archivos PNG o JPEG de entre 1 byte y 5 MiB (`5,242,880` bytes), validando la firma binaria (cabecera PNG de 8 bytes o marcadores JPEG `FF D8` y `FF D9`), la decodificación GDI+ y dimensiones máximas de `4096 × 4096` píxeles. El servidor recorta la imagen al centro, la redimensiona sin ampliar imágenes pequeñas (hasta `256 × 256` píxeles en perfiles y `1024 × 1024` en fondos) y la recodifica a JPEG de 24 bpp con calidad 85 bajo un identificador GUID generado por el servidor, eliminando el nombre y los metadatos originales.

La escritura se realiza sobre un archivo temporal (`.tmp`) seguido de `File.Move` hacia la ruta definitiva; si ocurre un error, intenta eliminar el temporal y conserva ambos fallos en `AggregateException` si la limpieza también falla. Al actualizar un fondo personalizado, el archivo anterior se elimina después de confirmar el cambio en la base de datos. Los directorios de imágenes y bitácoras se crean con `Directory.CreateDirectory` bajo `%LocalApplicationData%\ReversiGameSystem.Server`, heredando los permisos NTFS predeterminados de la cuenta que ejecuta el servidor; las excepciones `UnauthorizedAccessException` y `SecurityException` se capturan y clasifican como `ImageFailureReason.AccessDenied`.

## 5.5 Bitácora, sanitización y manejo de excepciones

Cliente y servidor registran eventos mediante `Microsoft.Extensions.Logging`, con cabeceras en hora local del equipo, nombre de zona horaria, nivel y categoría. Los datos persistidos y los cálculos internos conservan UTC. El servidor utiliza `SafeConsoleFormatter` para la consola y Serilog con `SafeFileFormatter` para archivos en `%LocalApplicationData%\ReversiGameSystem.Server\logs\server-YYYYMMDD.log`. Los archivos rotan diariamente y al alcanzar 10 MiB, con retención de siete archivos; esto no equivale necesariamente a siete días. `SafeFileFormatter` prohíbe plantillas con `{Exception` para evitar el volcado crudo de excepciones.

Si el servidor no puede inicializar el archivo de bitácora, escribe un diagnóstico seguro en la salida de error estándar (`stderr`) y termina sin iniciar los servicios. Durante la ejecución, `SelfLog` comunica los fallos internos del destino de archivo mediante `FailureDiagnostics.WriteLoggerFallback`, que también escribe en `stderr`. El servidor continúa atendiendo solicitudes, pero la bitácora puede quedar incompleta: este respaldo informa del fallo y no copia automáticamente cada evento perdido a otro archivo. Si también falla la salida de respaldo, se registra esa condición en memoria y una terminación que normalmente sería exitosa devuelve un código de error.

El cliente integra Serilog mediante `SerilogLoggerProvider`, `ClientLogFile` y `ClientLogFormatter`. Cada ejecución genera un archivo independiente en `%LocalApplicationData%\ReversiGameSystem\logs\client-YYYYMMDD-HHMMSS-<guid>.log`, sin dividirlo por fecha ni tamaño durante esa ejecución. Al abrir el archivo y al cerrar el logger se conservan las siete ejecuciones finalizadas más recientes, según su última escritura, además de los archivos en uso. El registro de cierre actualiza la última escritura antes de liberar el archivo. La retención solo reconoce el nuevo patrón de nombres; los archivos anteriores `client-<guid>.log` permanecen intactos. La cantidad de archivos retenidos no establece un límite total de espacio.

La escritura del cliente utiliza `AuditTo` para propagar los fallos del archivo hacia el manejo de respaldo. Si falla el destino principal, `EmergencyFailureLog` intenta conservar el registro original sanitizado en `%LocalApplicationData%\ReversiGameSystem\emergency-logs` y, como segunda opción, en `%TEMP%\ReversiGameSystem\emergency-logs`. Si tampoco puede escribir en esos destinos, el fallo se propaga al responsable del reporte. Cuando `ClientErrorHandler` agota sus respaldos, marca el diagnóstico como no disponible y añade ese aviso al presentar el error al usuario. La fábrica de logging es dueña del proveedor; al liberarla se cierra el archivo y se ejecuta la retención.

Los fallos de operaciones que permiten continuar atendiendo solicitudes, como una consulta con la base de datos inaccesible, se registran como `Error`. Los errores fatales conservan `Critical`, al igual que los abortos de arranque registrados por el host. El fallo al publicar presencia incluye la operación, el identificador de cuenta, el estado que se intentaba publicar y una correlación.

`LogSanitizer` recorta cadenas (64 caracteres por defecto), reemplaza caracteres de control por espacios para prevenir inyección en bitácoras y enmascara direcciones de correo (`MaskEmail`, `MaskIdentifier`) y actores de partida (`FormatMatchActor`). Por su parte, `FailureDiagnostics` (en servidor y cliente) genera diagnósticos con tipo de excepción, `HResult`, traza de pila y descripciones controladas para códigos SQL, errores de socket, etapas SMTP, motivos de fallo de imagen e identificador de cuenta afectada, omitiendo `Exception.Message` para no filtrar cadenas de conexión, secretos ni datos personales. Las trazas ocultan la raíz local de las rutas y conservan la clase, el método, el nombre del archivo y la línea cuando esa información está disponible.

Las operaciones WCF propagan un identificador de petición (`CorrelationId` en el encabezado SOAP `urn:reversi:diagnostics:v1`). El cliente lo envía y `CorrelationContext` lo conserva en el servidor cuando recibe un identificador válido. En el cliente, `ClientIncidentId` identifica el incidente local y `CorrelationId` la petición remota asociada, cuando está disponible. `RecoveryId` identifica el proceso de recuperación de un canal. Estos identificadores tienen finalidades distintas y no deben confundirse; no todos los eventos exclusivamente locales tienen una correlación remota. `ServiceErrorBehavior` intercepta los errores en los `ServiceHost` del servidor: conserva los `FaultException<T>` declarados en los contratos de negocio (`AccountFault`, `SessionFault`, `ProfileFault`, `PreferencesFault`, `LeaderboardFault`, `FriendshipFault`, `MatchFault`, `ChatFault`) y convierte cualquier excepción inesperada en `FaultException<ServiceFault>` con el `CorrelationId` y un mensaje genérico (`ServiceFaultFactory`).

`ProcessErrorHooks` intenta registrar las excepciones no controladas del dominio de aplicación y las tareas no observadas. Si falla el logger durante ese reporte, recurre a `stderr`. Estos manejadores conservan el diagnóstico que sea posible, pero no garantizan que el proceso pueda continuar después de una excepción no controlada. En el cliente, `ClientErrorHandler` registra los incidentes y presenta los avisos de fallo fatal o de configuración; los fallos recuperables de cada operación se comunican con los mensajes correspondientes a su flujo.

## 5.6 Comunicación remota (WCF)

Todos los servicios WCF (puertos `8090`–`8099`) utilizan `netTcpBinding` (y `mexTcpBinding` para metadatos) con `security mode="None"`, tanto en `App.config` (servidor y cliente) como en el enlace programático de `ServerConnectionFactory.CreateSessionHeartbeatClient`. En consecuencia, el tráfico WCF, incluidas credenciales, códigos de verificación y tokens de sesión, se transmite sin cifrado de transporte ni de mensaje sobre TCP; no utilizar la seguridad de WCF fue un acuerdo académico del proyecto. El canal no aporta cifrado, integridad criptográfica ni autenticación del servidor. La autorización de la aplicación, los tokens, las cuotas y la sanitización no sustituyen esas propiedades. Los endpoints MEX publican metadatos de los contratos a quien pueda alcanzarlos; esta configuración no es adecuada para redes públicas no confiables.

En la comprobación local del 31 de diciembre de 2026, el ejecutable Debug escuchó en los puertos TCP `8090`–`8099` sobre `0.0.0.0` y `::`, es decir, todas las interfaces IPv4 e IPv6. Las URI con `localhost` no restringieron la escucha a loopback. Las reglas existentes de Debug permitían TCP y UDP desde cualquier origen en perfiles Private/Public. La regla del instalador es distinta: apunta al ejecutable Release y permite TCP en esos puertos desde `LocalSubnet` en perfiles Private/Domain; no restringe otras reglas Allow aplicables. Estos datos describen el entorno comprobado, no garantizan conectividad desde otro equipo ni representan una configuración universal de Windows.

Las pruebas de cortes de red, latencia y pérdida de paquetes verifican recuperación y manejo de fallos de conectividad; no demuestran resistencia frente a interceptación, alteración maliciosa o suplantación. El firewall limita acceso según sus reglas, pero no cifra ni autentica los mensajes.

Los enlaces admiten mensajes de hasta `6,291,456` bytes (6 MiB) para la transferencia de imágenes. El servidor desactiva el envío de trazas internas de excepción al cliente.

| Tipo de comunicación | Apertura | Envío | Recepción / inactividad |
| --- | --- | --- | --- |
| Operaciones estándar | 1 min | 30 s | 10 min |
| Preferencias (cliente) | 15 s | 15 s | — |
| Latido de sesión (cliente) | 2 s | 2 s | — |
| Canales en tiempo real (amistades, salas, catálogo) | 5 s | 15 s | 30 min |
| Partida y chat de partida | 5 s | 15 s | 2 h 30 min |

### Detección y recuperación ante cortes de red en partida

El sistema coordina la detección de desconexión y la recuperación mediante los siguientes tiempos de operación:

| Parámetro | Valor | Margen de verificación |
| --- | --- | --- |
| Frecuencia de latido de sesión | 5 s | — |
| Fallos consecutivos para declarar corte en cliente | 2 intentos | ~10–14 s desde el último latido |
| Umbral de desconexión en servidor | 15 s sin latido | 0–2 s (15–17 s efectivos) |
| Ventana de reconexión en partida | 30 s | 0–1 s (30–31 s efectivos) |
| Reintento escalonado del canal en cliente | 1 s, 2 s y tope de 5 s | Acotado a la ventana de 30 s |
| Tiempo total en corte silencioso completo | ~45–48 s | Hasta concluir la partida |

Ante la pérdida de conectividad durante una partida activa, la secuencia es:

1. **Detección:** El cliente detecta el corte tras dos latidos fallidos consecutivos (o fallo directo del canal) sin invalidar la sesión. El servidor lo detecta al cumplirse 15 s sin latido o al cerrarse el canal.
2. **Recuperación:** Se inicia una ventana de 30 s en la que el turno sigue corriendo. El cliente reintenta restablecer la conexión y, si logra volver, sincroniza el estado autoritativo sin reenviar jugadas.
3. **Conclusión inconclusa:** Si vence la ventana de 30 s sin reconexión, el servidor concluye la partida como inconclusa por pérdida de conexión, sin ganador ni impacto en estadísticas.

*Nota:* El diseño y las pruebas realizadas contemplan interrupciones completas de red o del servidor. No se modelan bloqueos silenciosos aplicados únicamente al puerto de partidas mientras el resto de los servicios permanecen accesibles.

Por otro lado, el envío de correos electrónicos mediante MailKit (`SmtpEmailSender`) utiliza TLS (`StartTls` o `SslOnConnect` según `REVERSI_MAIL_SECURITY`) con un límite de `4,000` ms por intento y codificación HTML del contenido. El worker realiza como máximo dos intentos, con un segundo de espera entre ellos cuando el fallo admite reintento; los rechazos permanentes del proveedor o de autenticación no se reintentan.

---

# Conclusiones

## 6.1 Conclusiones del equipo

El desarrollo del Sistema de Juego Reversi permitió aplicar una arquitectura en capas desacoplada sobre .NET Framework 4.7.2, WPF, WCF y Entity Framework 6, priorizando la integridad del juego mediante un servidor autoritativo y un manejo explícito de contratos, fallos y seguridad. La adopción de estándares estrictos de codificación, sanitización de bitácoras y pruebas unitarias contribuyó a mantener el proyecto mantenible por un equipo de dos personas.

## 6.2 Conclusiones individuales

- **César Daniel Ortega Castillejos:**
	- Hasta el momento había trabajo con proyectos de aplicaciones de escritorio (para un solo usuario) con pocas funcionalidades (principalmente CRUD), pasar de este tipo de arquitecturas a un sistema cliente-servidor, mucho más complejo, con concurrencia de usuarios, fue un gran reto para mí; no contaba con la experiencia ni el conocimiento para su desarrollo, por lo que mi desarrollo se baso principalmente en un proceso donde desarrollaba algo, aprendía y mejoraba lo que ya había hecho. Aunque mi proceso fue bastante costoso en tiempo, fue lo que me permitió a aprender más, pude ampliar mi panorama de situaciones y cosas a contemplar para un sistema:
		- Concurrencia de usuarios, que comparten recursos como información
		- Comunicación entre cliente-servidor
		- Posibles fallos de red
		- Arquitectura y toma de decisiones en el diseño del software
		Aunque no me volví un experto, ni aprendí conocimiento avanzado de estos temas, fue de bastante valor ampliar mi panorama.
	- *Lección aprendida sobre el uso de IA:* El uso de la IA fue de los temas que más impacto para mí en el desarrollo del proyecto, al contar con una herramienta tan capaz, al inicio perdí el panorama de la búsqueda de mi aprendizaje, fue gracias a las observaciones del profesor y revisiones del código propias, que comprendí que no tengo control ni del diseño de mi proyecto. Cambié mi proceso de desarrollo, me enfoqué en el diseño de la implementación y en la revisión del código, aunque la escritura de código fue realizada por los agentes de IA, empecé a priorizar mi aprendizaje.

- **Pedro Enrique Sánchez Rodríguez:**
	- Durante la realización del proyecto a lo largo del semestre, numerosas cuestiones se fueron presentando que me permitieron reflexionar fuertemente sobre aspectos de nuestro proceso de desarrollo y que ahora considero lecciones aprendidas, como la correcta organización de los tiempos, la distribución del trabajo, las revisiones frecuentes y cruzadas sobre el trabajo del equipo de desarrollo, el peso real de los plazos de entrega y la necesidad de establecer estándares de codificación. Fue una experiencia novedosa para nosotros ya que nunca habíamos llevado un proceso de desarrollo tan completo ni tan exigente. De manera muy específica, considero esta experiencia como reveladora desde el punto de vista de la ingeniería de software, ya que me abrió los ojos sobre el impacto del uso de la Inteligencia Artificial en el proceso de desarrollo como ningún otro proceso lo había hecho antes, de hecho uno de los aprendizajes más importantes que me llevo de este proyecto es el haber aprendido a usar la IA de manera responsable y eficiente. Considero que el uso de la Inteligencia Artificial, al menos en nuestro proyecto, se debe principalmente a dos factores: primero los tiempos cortos de entregas y segundo el desconocimiento del equipo sobre las tecnologías utilizadas (aprendimos sobre la marcha). En lo personal no me gustaría haber usado tanto la Inteligencia Artificial para el desarrollo del proyecto, ya que programar es algo que me gusta y me resulta muy interesante, pero aún así considero que nuestro equipo hizo el mayor esfuerzo para garantizar la calidad del código mediante las revisiones.

---

# Referencias

- Equipo ReversiGameSystem. (2026a). *C# Video Game Development Standard*. Documentación interna del proyecto.
- Equipo ReversiGameSystem. (2026b). *Documento de Arquitectura de Software (v1.0)*. Documentación interna del proyecto.
- Fayad, M. E., y Schmidt, D. C. (1997). *Object-oriented application frameworks*. Communications of the ACM, 40(10), 32–38. https://doi.org/10.1145/262793.262798
- MailKit Contributors. (s. f.). *MailKit*. GitHub. https://github.com/jstedfast/MailKit
- Markiewicz, M. E., y Lucena, C. J. P. (2001). *Object oriented framework development*. Crossroads, 7(4), 3–9. https://doi.org/10.1145/372765.372771
- Microsoft. (s. f.). *SmtpClient Class*. Microsoft Learn. https://learn.microsoft.com/en-us/dotnet/api/system.net.mail.smtpclient?view=netframework-4.7.2
- Microsoft. (2020, 14 de octubre). *Database First*. Microsoft Learn. https://learn.microsoft.com/en-us/ef/ef6/modeling/designer/workflows/database-first
- Microsoft. (2021a, 15 de septiembre). *Duplex services*. Microsoft Learn. https://learn.microsoft.com/en-us/dotnet/framework/wcf/feature-details/duplex-services
- Microsoft. (2021b, 9 de septiembre). *Lifecycle FAQ: .NET Framework*. Microsoft Learn. https://learn.microsoft.com/en-us/lifecycle/faq/dotnet-framework
- Microsoft. (2021c, 1 de abril). *Working with Transactions*. Microsoft Learn. https://learn.microsoft.com/en-us/ef/ef6/saving/transactions
- Microsoft. (2022, 14 de diciembre). *Compare EF6 and EF Core*. Microsoft Learn. https://learn.microsoft.com/en-us/ef/efcore-and-ef6/
- Microsoft. (2023, 30 de marzo). *Securing services (WCF)*. Microsoft Learn. https://learn.microsoft.com/en-us/dotnet/framework/wcf/securing-services
- Microsoft. (2024, 28 de mayo). *Entity Framework Support Policies*. Microsoft Learn. https://learn.microsoft.com/en-us/ef/efcore-and-ef6/support
- Microsoft. (2025a, 22 de octubre). *Best practices for exceptions*. Microsoft Learn. https://learn.microsoft.com/en-us/dotnet/standard/exceptions/best-practices-for-exceptions
- Microsoft. (2025b, 7 de mayo). *Data binding overview*. Microsoft Learn. https://learn.microsoft.com/en-us/dotnet/desktop/wpf/data/data-binding-overview
- Microsoft. (2026a, 4 de febrero). *C# language versioning*. Microsoft Learn. https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/language-versioning
- Microsoft. (2026b, 2 de diciembre). *JSON serialization and deserialization in .NET: overview*. Microsoft Learn. https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/overview
- Microsoft. (2026c, 4 de febrero). *Logging in C# and .NET*. Microsoft Learn. https://learn.microsoft.com/en-us/dotnet/core/extensions/logging/overview
- Microsoft. (2026d, 1 de octubre). *MSTest overview*. Microsoft Learn. https://learn.microsoft.com/en-us/dotnet/core/testing/unit-testing-mstest-intro
- Microsoft. (2026e, 20 de julio). *Primary and foreign key constraints*. Microsoft Learn. https://learn.microsoft.com/en-us/sql/relational-databases/tables/primary-and-foreign-key-constraints?view=sql-server-ver16
- Microsoft. (2026f, 23 de marzo). *Windows Presentation Foundation overview*. Microsoft Learn. https://learn.microsoft.com/en-us/dotnet/desktop/wpf/overview/
- Microsoft. (2026g, 3 de septiembre). *Write tests with MSTest*. Microsoft Learn. https://learn.microsoft.com/en-us/dotnet/core/testing/unit-testing-mstest-writing-tests
- NuGet. (s. f.-a). *System.Text.Json 10.0.16*. https://www.nuget.org/packages/System.Text.Json/10.0.16
- NuGet. (s. f.-b). *TimeZoneNames 7.0.0*. https://www.nuget.org/packages/TimeZoneNames/7.0.0
- OWASP Foundation. (s. f.-a). *File upload cheat sheet*. OWASP Cheat Sheet Series. https://cheatsheetseries.owasp.org/cheatsheets/File_Upload_Cheat_Sheet.html
- OWASP Foundation. (s. f.-b). *Input validation cheat sheet*. OWASP Cheat Sheet Series. https://cheatsheetseries.owasp.org/cheatsheets/Input_Validation_Cheat_Sheet.html
- OWASP Foundation. (s. f.-c). *Password storage cheat sheet*. OWASP Cheat Sheet Series. https://cheatsheetseries.owasp.org/cheatsheets/Password_Storage_Cheat_Sheet.html
- OWASP Foundation. (s. f.-d). *Secrets management cheat sheet*. OWASP Cheat Sheet Series. https://cheatsheetseries.owasp.org/cheatsheets/Secrets_Management_Cheat_Sheet.html
- Serilog Contributors. (s. f.-a). *Serilog provider for Microsoft.Extensions.Logging*. GitHub. https://github.com/serilog-archive/serilog-extensions-logging
- Serilog Contributors. (s. f.-b). *Serilog.Sinks.File*. GitHub. https://github.com/serilog-archive/serilog-sinks-file
- TimeZoneNames Contributors. (s. f.). *TimeZoneNames*. GitHub. https://github.com/mattjohnsonpint/TimeZoneNames

---

# Uso de Inteligencia Artificial

En el proyecto se utilizaron herramientas de Inteligencia Artificial (Antigravity de Google y Codex de OpenAI) como apoyo técnico y documental bajo supervisión directa de los integrantes del equipo:

- **Codificación dirigida:** planeación e implementación de funcionalidades del proyecto mediante la guía arquitectónica y la validación del equipo de desarrollo.
- **Estándar de codificación y documentación:** Asistencia en redacción, estructuración, verificación de consistencia entre secciones, síntesis de ejemplos y consolidación de este documento a partir de las entregas previas y del código real.
- **Desarrollo y refactorización:** Apoyo en la identificación de código duplicado, cumplimiento de reglas del estándar (guardas, eliminación de comentarios redundantes, separación de capas) y diseño de casos de prueba unitarios.
- **Revisión y brechas:** Apoyo en auditorías de seguridad estática, revisión de sanitización en bitácoras y verificación de trazabilidad entre requisitos, arquitectura y código.

Toda decisión arquitectónica, validación en ejecución y prueba manual del sistema es responsabilidad exclusiva de los integrantes del equipo.

---

# Anexos

## Anexo A: Diagrama de despliegue y vistas arquitectónicas de soporte

El despliegue físico y lógico del sistema (cliente WPF, servidor WCF y servidor SQL Server) se muestra en la **Figura A.1**.

![[Documentación/Reversi despliegue.svg]]
*Figura A.1. Diagrama de despliegue del Sistema de Juego Reversi: cliente WPF, servidor WCF, base de datos SQL Server y servicio externo de correo. Fuente: elaboración propia en PlantUML.*

---
## Anexo B: Documentos anexos independientes

- **Estándar de codificación:** CSharp Video Game Development Standard
- **Catálogo completo de pruebas:** ReversiGameSystemTestCases


## Anexo C: Figuras de diseño e interfaz

Las figuras conservan la numeración utilizada en las secciones de diseño.

### C.1 Diagrama de casos de uso

#### Figura 3.1

![[Documentación/Casos de uso - Sistema de Juego Reversi.svg]]

*Figura 3.1. Diagrama de casos de uso del Sistema de Juego Reversi. Fuente: elaboración propia en PlantUML.*

### C.2 Modelo de dominio y base de datos

#### Figura 3.2

![[Documentación/Dominio.svg]]

*Figura 3.2. Modelo de dominio del Sistema de Juego Reversi. Fuente: elaboración propia en PlantUML.*

#### Figura 3.3

![[Documentación/EntityDesignerDiagram.png]]

*Figura 3.3. Modelo de entidades y relaciones de la base de datos del Sistema de Juego Reversi. Fuente: elaboración propia mediante Entity Framework Designer.*

### C.3 Prototipos de la primera entrega

#### Figura 3.4

![[PRIMERA ENTREGA PROYECTO/ca1b9f9a-34fe-4162-8155-b3c38ed911e4.png]]

*Figura 3.4. Prototipo: crear cuenta. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.5

![[PRIMERA ENTREGA PROYECTO/e092abab-57c9-41e4-970b-40fe77f9648b.png]]

*Figura 3.5. Prototipo: mostrar información de cuenta. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.6

![[PRIMERA ENTREGA PROYECTO/6adde08a-f6ec-41a7-8fd1-0868c564c3cc.png]]

*Figura 3.6. Prototipo: modificar nombre de usuario. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.7

![[PRIMERA ENTREGA PROYECTO/da7bac55-28c9-4ea6-af0e-4213cd8bf8d1.png]]

*Figura 3.7. Prototipo: modificar contraseña. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.8

![[PRIMERA ENTREGA PROYECTO/f30881f8-f7f0-4b3b-9bae-fd525f0ecd76.png]]

*Figura 3.8. Prototipo: reiniciar contraseña. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.9

![[PRIMERA ENTREGA PROYECTO/9be4785b-9626-42d5-8051-9c71dd448499.png]]

*Figura 3.9. Prototipo: desactivar cuenta. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.10

![[PRIMERA ENTREGA PROYECTO/a3444424-da4b-4811-b90a-79241f4a7e3a.png]]

*Figura 3.10. Prototipo: guardar foto de perfil. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.11

![[PRIMERA ENTREGA PROYECTO/ffb57498-13bf-4db2-894c-d3d656797d2c.png]]

*Figura 3.11. Prototipo: mostrar estadísticas del jugador. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.12

![[PRIMERA ENTREGA PROYECTO/367d90a8-36f1-4aa2-8f2f-7424adeed179.png]]

*Figura 3.12. Prototipo: guardar fondo del tablero. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.13

![[PRIMERA ENTREGA PROYECTO/e80dc3cd-25d9-4928-b917-529073c5836e.png]]

*Figura 3.13. Prototipo: crear partida. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.14

![[PRIMERA ENTREGA PROYECTO/13c27cc4-a130-46a7-a848-b1979783bd02.png]]

*Figura 3.14. Prototipo: mostrar información de partida. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.15

![[PRIMERA ENTREGA PROYECTO/3a18b01b-92ee-407c-9eef-37563ec56781.png]]

*Figura 3.15. Prototipo: mostrar partidas disponibles. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.16

![[PRIMERA ENTREGA PROYECTO/1059084b-18f6-425f-82c5-67da408cab08.png]]

*Figura 3.16. Prototipo: modificar partida. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.17

![[PRIMERA ENTREGA PROYECTO/9dd5d8a8-9555-4c6c-8d70-9bbbbb04f727.png]]

*Figura 3.17. Prototipo: unirse a partida. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.18

![[PRIMERA ENTREGA PROYECTO/672b4b4e-b1bf-472a-a84c-d3b7e6f0619a.png]]

*Figura 3.18. Prototipo: abandonar partida. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.19

![[PRIMERA ENTREGA PROYECTO/Crear_movimiento(actualizado).png]]

*Figura 3.19. Prototipo: crear movimiento. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.20

![[PRIMERA ENTREGA PROYECTO/Mostrar_informacin_de_movimiento.png]]

*Figura 3.20. Prototipo: mostrar información de movimiento. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.21

![[PRIMERA ENTREGA PROYECTO/Enviar_solicitud_de_amistad.png]]

*Figura 3.21. Prototipo: enviar solicitud de amistad. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.22

![[PRIMERA ENTREGA PROYECTO/Mostrar_amigos.png]]

*Figura 3.22. Prototipo: mostrar amigos. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.23

![[PRIMERA ENTREGA PROYECTO/Responder_solicitud_de_amistad.png]]

*Figura 3.23. Prototipo: responder solicitud de amistad. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.24

![[PRIMERA ENTREGA PROYECTO/Eliminar_amigo.png]]

*Figura 3.24. Prototipo: eliminar amigo. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.25

![[PRIMERA ENTREGA PROYECTO/Crear_mensaje.png]]

*Figura 3.25. Prototipo: crear mensaje. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.26

![[PRIMERA ENTREGA PROYECTO/Registrar_infraccin_de_chat.png]]

*Figura 3.26. Prototipo: registrar infracción de chat. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.27

![[PRIMERA ENTREGA PROYECTO/Leer_mensaje.png]]

*Figura 3.27. Prototipo: leer mensaje. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.28

![[PRIMERA ENTREGA PROYECTO/Mostrar_solicitudes_de_amistad.png]]

*Figura 3.28. Prototipo: mostrar solicitudes de amistad. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.29

![[PRIMERA ENTREGA PROYECTO/Mostrar_historial_de_partidas.png]]

*Figura 3.29. Prototipo: mostrar historial de partidas. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.30

![[PRIMERA ENTREGA PROYECTO/Abandonar_partida.png]]

*Figura 3.30. Prototipo: finalizar partida / Registrar resultado. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.31

![[PRIMERA ENTREGA PROYECTO/Aplicar_muteo_a_jugador.png]]

*Figura 3.31. Prototipo: aplicar muteo a jugador. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.32

![[PRIMERA ENTREGA PROYECTO/Consultar_estado_de_muteo.png]]

*Figura 3.32. Prototipo: consultar estado de muteo. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.33

![[PRIMERA ENTREGA PROYECTO/Generar_cdigo_de_verificacin.png]]

*Figura 3.33. Prototipo: generar código de verificación. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.34

![[PRIMERA ENTREGA PROYECTO/Validar_cdigo_de_verificacin.png]]

*Figura 3.34. Prototipo: validar código de verificación. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.35

![[PRIMERA ENTREGA PROYECTO/Modificar_idioma_de_interfaz.png]]

*Figura 3.35. Prototipo: modificar idioma de interfaz. Fuente: elaboración propia, primera entrega del proyecto.*

### C.4 Capturas de internacionalización de la segunda entrega

#### Figura 3.36

![[SEGUNDA ENTREGA PROYECTO/Captura_de_pantalla_2026-09-19_164503.png]]

*Figura 3.36. Pantalla de Inicio de Sesión (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.37

![[SEGUNDA ENTREGA PROYECTO/Captura_de_pantalla_2026-09-19_164546.png]]

*Figura 3.37. Pantalla de Inicio de Sesión (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.38

![[SEGUNDA ENTREGA PROYECTO/image.png]]

*Figura 3.38. Pantalla de datos faltantes (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.39

![[SEGUNDA ENTREGA PROYECTO/image 1.png]]

*Figura 3.39. Pantalla de datos faltantes (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.40

![[SEGUNDA ENTREGA PROYECTO/image 2.png]]

*Figura 3.40. Pantalla de correo electrónico no valido (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.41

![[SEGUNDA ENTREGA PROYECTO/image 3.png]]

*Figura 3.41. Pantalla de correo electrónico no valido (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.42

![[SEGUNDA ENTREGA PROYECTO/image 4.png]]

*Figura 3.42. Pantalla de Verificación de inicio de sesión (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.43

![[SEGUNDA ENTREGA PROYECTO/image 5.png]]

*Figura 3.43. Pantalla de Verificación de inicio de sesión (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.44

![[SEGUNDA ENTREGA PROYECTO/image 6.png]]

*Figura 3.44. Pantalla de Registro de Cuenta (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.45

![[SEGUNDA ENTREGA PROYECTO/image 7.png]]

*Figura 3.45. Pantalla de Registro de Cuenta (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.46

![[SEGUNDA ENTREGA PROYECTO/image 8.png]]

*Figura 3.46. Pantalla de Datos Faltantes (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.47

![[SEGUNDA ENTREGA PROYECTO/image 9.png]]

*Figura 3.47. Pantalla de Datos Faltantes (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.48

![[SEGUNDA ENTREGA PROYECTO/image 10.png]]

*Figura 3.48. Ventana de Correo Electrónico no Válido (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.49

![[SEGUNDA ENTREGA PROYECTO/image 11.png]]

*Figura 3.49. Ventana de Correo Electrónico no Válido (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.50

![[SEGUNDA ENTREGA PROYECTO/image 12.png]]

*Figura 3.50. Ventana de Contraseñas Diferentes (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.51

![[SEGUNDA ENTREGA PROYECTO/image 13.png]]

*Figura 3.51. Ventana de Contraseñas Diferentes (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.52

![[SEGUNDA ENTREGA PROYECTO/image 14.png]]

*Figura 3.52. Ventana de Contraseña Menor de 8 Caracteres (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.53

![[SEGUNDA ENTREGA PROYECTO/image 15.png]]

*Figura 3.53. Ventana de Contraseña Menor de 8 Caracteres (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.54

![[SEGUNDA ENTREGA PROYECTO/image 16.png]]

*Figura 3.54. Ventana de Contraseña Sin Letra Mayúscula (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.55

![[SEGUNDA ENTREGA PROYECTO/image 17.png]]

*Figura 3.55. Ventana de Contraseña Sin Letra Mayúscula (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.56

![[SEGUNDA ENTREGA PROYECTO/image 18.png]]

*Figura 3.56. Ventana de Contraseña Sin Números (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.57

![[SEGUNDA ENTREGA PROYECTO/image 19.png]]

*Figura 3.57. Ventana de Contraseña Sin Números (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.58

![[SEGUNDA ENTREGA PROYECTO/image 20.png]]

*Figura 3.58. Ventana de Contraseña Sin Simbolo (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.59

![[SEGUNDA ENTREGA PROYECTO/image 21.png]]

*Figura 3.59. Ventana de Contraseña Sin Simbolo (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.60

![[SEGUNDA ENTREGA PROYECTO/image 22.png]]

*Figura 3.60. Ventana de Contraseña Sin Letra Minúscula (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.61

![[SEGUNDA ENTREGA PROYECTO/image 23.png]]

*Figura 3.61. Ventana de Contraseña Sin Letra Minúscula (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.62

![[SEGUNDA ENTREGA PROYECTO/image 24.png]]

*Figura 3.62. Ventana de Verificación de Email (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.63

![[SEGUNDA ENTREGA PROYECTO/image 25.png]]

*Figura 3.63. Ventana de Verificación de Email (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.64

![[SEGUNDA ENTREGA PROYECTO/image 26.png]]

*Figura 3.64. Ventana de Reinicio de Contraseña (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.65

![[SEGUNDA ENTREGA PROYECTO/image 27.png]]

*Figura 3.65. Ventana de Reinicio de Contraseña (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.66

![[SEGUNDA ENTREGA PROYECTO/image 28.png]]

*Figura 3.66. Ventana de Revisa tu Correo (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.67

![[SEGUNDA ENTREGA PROYECTO/image 29.png]]

*Figura 3.67. Ventana de Revisa tu Correo (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.68

![[SEGUNDA ENTREGA PROYECTO/image 30.png]]

*Figura 3.68. Ventana de Entrar como Invitado (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.69

![[SEGUNDA ENTREGA PROYECTO/Captura_de_pantalla_2026-09-19_164716.png]]

*Figura 3.69. Ventana de Entrar como Invitado (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.70

![[SEGUNDA ENTREGA PROYECTO/image 31.png]]

*Figura 3.70. Pantalla de Menú Principal (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.71

![[SEGUNDA ENTREGA PROYECTO/image 32.png]]

*Figura 3.71. Pantalla de Menú Principal (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.72

![[SEGUNDA ENTREGA PROYECTO/Captura_de_pantalla_2026-09-19_175459.png]]

*Figura 3.72. Pantalla de Menú Principal (Invitado) (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.73

![[SEGUNDA ENTREGA PROYECTO/Captura_de_pantalla_2026-09-19_175422.png]]

*Figura 3.73. Pantalla de Menú Principal (Invitado) (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.74

![[SEGUNDA ENTREGA PROYECTO/Captura_de_pantalla_2026-09-19_175730.png]]

*Figura 3.74. Pantalla de Creación de Partida (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.75

![[SEGUNDA ENTREGA PROYECTO/image 33.png]]

*Figura 3.75. Pantalla de Creación de Partida (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.76

![[SEGUNDA ENTREGA PROYECTO/image 34.png]]

*Figura 3.76. Pantalla de Sala de Espera de Oponente (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.77

![[SEGUNDA ENTREGA PROYECTO/image 35.png]]

*Figura 3.77. Pantalla de Sala de Espera de Oponente (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.78

![[SEGUNDA ENTREGA PROYECTO/Captura_de_pantalla_2026-09-19_231659.png]]

*Figura 3.78. Pantalla de Tablero de Juego (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.79

![[SEGUNDA ENTREGA PROYECTO/Captura_de_pantalla_2026-09-19_231821.png]]

*Figura 3.79. Pantalla de Tablero de Juego (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.80

![[SEGUNDA ENTREGA PROYECTO/image 36.png]]

*Figura 3.80. Pantalla de Tablero de Juego (Invitado) (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.81

![[SEGUNDA ENTREGA PROYECTO/image 37.png]]

*Figura 3.81. Pantalla de Tablero de Juego (Invitado) (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.82

![[SEGUNDA ENTREGA PROYECTO/image 38.png]]

*Figura 3.82. Ventana de Confirmación de Abandono de Partida (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.83

![[SEGUNDA ENTREGA PROYECTO/image 39.png]]

*Figura 3.83. Ventana de Confirmación de Abandono de Partida (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.84

![[SEGUNDA ENTREGA PROYECTO/image 40.png]]

*Figura 3.84. Pantalla de Partidas Disponibles (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.85

![[SEGUNDA ENTREGA PROYECTO/image 41.png]]

*Figura 3.85. Pantalla de Partidas Disponibles (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.86

![[SEGUNDA ENTREGA PROYECTO/image 42.png]]

*Figura 3.86. Pantalla de Ingresar a Partida con Código (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.87

![[SEGUNDA ENTREGA PROYECTO/image 43.png]]

*Figura 3.87. Pantalla de Ingresar a Partida con Código (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.88

![[SEGUNDA ENTREGA PROYECTO/image 44.png]]

*Figura 3.88. Pantalla de Ingresar a Partida (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.89

![[SEGUNDA ENTREGA PROYECTO/image 45.png]]

*Figura 3.89. Pantalla de Ingresar a Partida (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.90

![[SEGUNDA ENTREGA PROYECTO/image 46.png]]

*Figura 3.90. Pantalla de Espectar Partida (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.91

![[SEGUNDA ENTREGA PROYECTO/image 47.png]]

*Figura 3.91. Pantalla de Espectar Partida (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.92

![[SEGUNDA ENTREGA PROYECTO/image 48.png]]

*Figura 3.92. Pantalla de Detalles de Movimientos (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.93

![[SEGUNDA ENTREGA PROYECTO/image 49.png]]

*Figura 3.93. Pantalla de Detalles de Movimientos (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.94

![[SEGUNDA ENTREGA PROYECTO/image 50.png]]

*Figura 3.94. Pantalla de Partidas Anteriores (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.95

![[SEGUNDA ENTREGA PROYECTO/image 51.png]]

*Figura 3.95. Pantalla de Partidas Anteriores (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.96

![[SEGUNDA ENTREGA PROYECTO/image 52.png]]

*Figura 3.96. Pantalla de Partida Anterior (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.97

![[SEGUNDA ENTREGA PROYECTO/image 53.png]]

*Figura 3.97. Pantalla de Partida Anterior (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.98

![[SEGUNDA ENTREGA PROYECTO/image 54.png]]

*Figura 3.98. Pantalla de Perfil de jugador (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.99

![[SEGUNDA ENTREGA PROYECTO/image 55.png]]

*Figura 3.99. Pantalla de Perfil de jugador (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.100

![[SEGUNDA ENTREGA PROYECTO/image 56.png]]

*Figura 3.100. Pantalla de Perfil de Otro Jugador (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.101

![[SEGUNDA ENTREGA PROYECTO/image 57.png]]

*Figura 3.101. Pantalla de Perfil de Otro Jugador (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.102

![[SEGUNDA ENTREGA PROYECTO/image 58.png]]

*Figura 3.102. Pantalla de Cambiar Nombre de Usuario (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.103

![[SEGUNDA ENTREGA PROYECTO/image 59.png]]

*Figura 3.103. Pantalla de Cambiar Nombre de Usuario (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.104

![[SEGUNDA ENTREGA PROYECTO/image 60.png]]

*Figura 3.104. Pantalla de Cambio de Contraseña (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.105

![[SEGUNDA ENTREGA PROYECTO/image 61.png]]

*Figura 3.105. Pantalla de Cambio de Contraseña (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.106

![[SEGUNDA ENTREGA PROYECTO/image 62.png]]

*Figura 3.106. Pantalla de Opciones (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.107

![[SEGUNDA ENTREGA PROYECTO/image 63.png]]

*Figura 3.107. Pantalla de Opciones (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.108

![[SEGUNDA ENTREGA PROYECTO/image 64.png]]

*Figura 3.108. Pantalla de Reglas del juego (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.109

![[SEGUNDA ENTREGA PROYECTO/image 65.png]]

*Figura 3.109. Pantalla de Reglas del juego (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.110

![[SEGUNDA ENTREGA PROYECTO/image 66.png]]

*Figura 3.110. Pantalla de Agregar Amigos (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.111

![[SEGUNDA ENTREGA PROYECTO/image 67.png]]

*Figura 3.111. Pantalla de Agregar Amigos (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.112

![[SEGUNDA ENTREGA PROYECTO/image 68.png]]

*Figura 3.112. Pantalla de Solicitudes de Amistad (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.113

![[SEGUNDA ENTREGA PROYECTO/image 69.png]]

*Figura 3.113. Pantalla de Solicitudes de Amistad (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.114

![[SEGUNDA ENTREGA PROYECTO/image 70.png]]

*Figura 3.114. Pantalla de Responder Solicitud de Amistad (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.115

![[SEGUNDA ENTREGA PROYECTO/image 71.png]]

*Figura 3.115. Pantalla de Responder Solicitud de Amistad (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.116

![[SEGUNDA ENTREGA PROYECTO/image 72.png]]

*Figura 3.116. Pantalla de Solicitud de Amistad Aceptada (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.117

![[SEGUNDA ENTREGA PROYECTO/image 73.png]]

*Figura 3.117. Pantalla de Solicitud de Amistad Aceptada (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.118

![[SEGUNDA ENTREGA PROYECTO/image 74.png]]

*Figura 3.118. Pantalla de Eliminar Amigo (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.119

![[SEGUNDA ENTREGA PROYECTO/image 75.png]]

*Figura 3.119. Pantalla de Eliminar Amigo (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.120

![[SEGUNDA ENTREGA PROYECTO/Captura_de_pantalla_2026-09-19_092958.png]]

*Figura 3.120. Tablero antes de corregir su distribución. Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.121

![[SEGUNDA ENTREGA PROYECTO/Captura_de_pantalla_2026-09-19_204450.png]]

*Figura 3.121. Tablero después de corregir su distribución. Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.122

![[SEGUNDA ENTREGA PROYECTO/Captura_de_pantalla_2026-09-19_093116.png]]

*Figura 3.122. Diálogo de invitado antes de corregir su distribución. Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.123

![[SEGUNDA ENTREGA PROYECTO/Captura_de_pantalla_2026-09-19_204338.png]]

*Figura 3.123. Diálogo de invitado después de corregir su distribución. Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.124

![[SEGUNDA ENTREGA PROYECTO/Captura_de_pantalla_2026-09-19_204515.png]]

*Figura 3.124. Creación de cuenta (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.125

![[SEGUNDA ENTREGA PROYECTO/Captura_de_pantalla_2026-09-19_204537.png]]

*Figura 3.125. Creación de cuenta (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.126

![[SEGUNDA ENTREGA PROYECTO/Captura_de_pantalla_2026-09-19_204622.png]]

*Figura 3.126. Perfil de usuario (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.127

![[SEGUNDA ENTREGA PROYECTO/Captura_de_pantalla_2026-09-19_204637.png]]

*Figura 3.127. Perfil de usuario (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.128

![[SEGUNDA ENTREGA PROYECTO/Captura_de_pantalla_2026-09-19_204702.png]]

*Figura 3.128. Configuración y opciones (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.129

![[SEGUNDA ENTREGA PROYECTO/Captura_de_pantalla_2026-09-19_204713.png]]

*Figura 3.129. Configuración y opciones (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

### C.5 Diagramas de clases de implementación

Las figuras 3.130 a 3.209 corresponden a las vistas de implementación descritas en la [[#3.8 Diagramas de clases de implementación|sección 3.8]]. Los números iniciales de los archivos identifican las vistas editables de PlantUML; los pies de figura mantienen la numeración del documento. Las exportaciones SVG permiten ampliar los diagramas sin perder nitidez.

#### C.5.1 Cuentas

##### Figura 3.130

![[Documentación/01 Cuentas - colaboración de clases.svg]]

*Figura 3.130. Diagrama de clases: Cuentas - colaboración de clases. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.131

![[Documentación/02 Cuentas - modelos de datos.svg]]

*Figura 3.131. Diagrama de clases: Cuentas - modelos de datos. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

#### C.5.2 Sesiones y autenticación

##### Figura 3.132

![[Documentación/03 Sesiones - colaboración de clases.svg]]

*Figura 3.132. Diagrama de clases: Sesiones - colaboración de clases. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.133

![[Documentación/04 Sesiones - modelos de datos.svg]]

*Figura 3.133. Diagrama de clases: Sesiones - modelos de datos. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.134

![[Documentación/05 Sesiones - estado y límites en memoria.svg]]

*Figura 3.134. Diagrama de clases: Sesiones - estado y límites en memoria. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

#### C.5.3 Verificación y correo

##### Figura 3.135

![[Documentación/06 Verificación - colaboración de clases.svg]]

*Figura 3.135. Diagrama de clases: Verificación - colaboración de clases. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.136

![[Documentación/07 Correo - cola y entrega.svg]]

*Figura 3.136. Diagrama de clases: Correo - cola y entrega. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.137

![[Documentación/08 Correo - plantillas y configuración.svg]]

*Figura 3.137. Diagrama de clases: Correo - plantillas y configuración. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.138

![[Documentación/09 Verificación - modelos de códigos.svg]]

*Figura 3.138. Diagrama de clases: Verificación - modelos de códigos. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

#### C.5.4 Perfil y estadísticas

##### Figura 3.139

![[Documentación/10 Perfil - colaboración de clases.svg]]

*Figura 3.139. Diagrama de clases: Perfil - colaboración de clases. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.140

![[Documentación/11 Perfil - modelos y estadísticas.svg]]

*Figura 3.140. Diagrama de clases: Perfil - modelos y estadísticas. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.141

![[Documentación/12 Perfil - consultas de persistencia.svg]]

*Figura 3.141. Diagrama de clases: Perfil - consultas de persistencia. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

#### C.5.5 Preferencias e imágenes

##### Figura 3.142

![[Documentación/13 Preferencias - colaboración de clases.svg]]

*Figura 3.142. Diagrama de clases: Preferencias - colaboración de clases. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.143

![[Documentación/14 Preferencias - modelos y estado local.svg]]

*Figura 3.143. Diagrama de clases: Preferencias - modelos y estado local. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.144

![[Documentación/15 Imágenes - preparación en cliente.svg]]

*Figura 3.144. Diagrama de clases: Imágenes - preparación en cliente. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.145

![[Documentación/16 Imágenes - almacenamiento en servidor.svg]]

*Figura 3.145. Diagrama de clases: Imágenes - almacenamiento en servidor. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

#### C.5.6 Leaderboard

##### Figura 3.146

![[Documentación/17 Leaderboard - colaboración de clases.svg]]

*Figura 3.146. Diagrama de clases: Leaderboard - colaboración de clases. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.147

![[Documentación/18 Leaderboard - modelos y contrato.svg]]

*Figura 3.147. Diagrama de clases: Leaderboard - modelos y contrato. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.148

![[Documentación/19 Leaderboard - consultas de persistencia.svg]]

*Figura 3.148. Diagrama de clases: Leaderboard - consultas de persistencia. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

#### C.5.7 Amistades y presencia

##### Figura 3.149

![[Documentación/20 Amistades - presentación y comunicación.svg]]

*Figura 3.149. Diagrama de clases: Amistades - presentación y comunicación. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.150

![[Documentación/21 Amistades - aplicación y persistencia.svg]]

*Figura 3.150. Diagrama de clases: Amistades - aplicación y persistencia. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.151

![[Documentación/22 Amistades - modelos del cliente.svg]]

*Figura 3.151. Diagrama de clases: Amistades - modelos del cliente. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.152

![[Documentación/23 Amistades - modelos del servidor y contrato.svg]]

*Figura 3.152. Diagrama de clases: Amistades - modelos del servidor y contrato. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.153

![[Documentación/24 Presencia - registro y callbacks.svg]]

*Figura 3.153. Diagrama de clases: Presencia - registro y callbacks. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

#### C.5.8 Lobby e invitaciones

##### Figura 3.154

![[Documentación/25 Lobby - creación y espera en cliente.svg]]

*Figura 3.154. Diagrama de clases: Lobby - creación y espera en cliente. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.155

![[Documentación/26 Lobby - aplicación y persistencia.svg]]

*Figura 3.155. Diagrama de clases: Lobby - aplicación y persistencia. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.156

![[Documentación/27 Lobby - modelos internos del servidor.svg]]

*Figura 3.156. Diagrama de clases: Lobby - modelos internos del servidor. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.157

![[Documentación/28 Lobby - contrato y estados.svg]]

*Figura 3.157. Diagrama de clases: Lobby - contrato y estados. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.158

![[Documentación/29 Lobby - callbacks e invitaciones.svg]]

*Figura 3.158. Diagrama de clases: Lobby - callbacks e invitaciones. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

#### C.5.9 Catálogo, unión y observación

##### Figura 3.159

![[Documentación/30 Catálogo - búsqueda y unión en cliente.svg]]

*Figura 3.159. Diagrama de clases: Catálogo - búsqueda y unión en cliente. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.160

![[Documentación/31 Catálogo - servicios y notificaciones.svg]]

*Figura 3.160. Diagrama de clases: Catálogo - servicios y notificaciones. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.161

![[Documentación/32 Observación - presentación y recuperación.svg]]

*Figura 3.161. Diagrama de clases: Observación - presentación y recuperación. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.162

![[Documentación/33 Catálogo - modelos y contratos.svg]]

*Figura 3.162. Diagrama de clases: Catálogo - modelos y contratos. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.163

![[Documentación/34 Observación - estado confirmado.svg]]

*Figura 3.163. Diagrama de clases: Observación - estado confirmado. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

#### C.5.10 Gameplay y reglas

##### Figura 3.164

![[Documentación/35 Gameplay - presentación y tablero.svg]]

*Figura 3.164. Diagrama de clases: Gameplay - presentación y tablero. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.165

![[Documentación/36 Gameplay - servicios y persistencia.svg]]

*Figura 3.165. Diagrama de clases: Gameplay - servicios y persistencia. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.166

![[Documentación/37 Gameplay - reglas del juego.svg]]

*Figura 3.166. Diagrama de clases: Gameplay - reglas del juego. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.167

![[Documentación/38 Gameplay - presencia y reconexión.svg]]

*Figura 3.167. Diagrama de clases: Gameplay - presencia y reconexión. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.168

![[Documentación/39 Gameplay - contrato de estado y jugadas.svg]]

*Figura 3.168. Diagrama de clases: Gameplay - contrato de estado y jugadas. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

#### C.5.11 Chat y moderación

##### Figura 3.169

![[Documentación/40 Chat - presentación y comunicación.svg]]

*Figura 3.169. Diagrama de clases: Chat - presentación y comunicación. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.170

![[Documentación/41 Chat - servicios y moderación.svg]]

*Figura 3.170. Diagrama de clases: Chat - servicios y moderación. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.171

![[Documentación/42 Chat - modelos internos y estados.svg]]

*Figura 3.171. Diagrama de clases: Chat - modelos internos y estados. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.172

![[Documentación/43 Chat - contrato y callbacks.svg]]

*Figura 3.172. Diagrama de clases: Chat - contrato y callbacks. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

#### C.5.12 Historial y repeticiones

##### Figura 3.173

![[Documentación/44 Historial - consulta y navegación.svg]]

*Figura 3.173. Diagrama de clases: Historial - consulta y navegación. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.174

![[Documentación/45 Repetición - reproducción y presentación.svg]]

*Figura 3.174. Diagrama de clases: Repetición - reproducción y presentación. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.175

![[Documentación/46 Historial - modelos y contratos.svg]]

*Figura 3.175. Diagrama de clases: Historial - modelos y contratos. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

#### C.5.13 Infraestructura de presentación

##### Figura 3.176

![[Documentación/47 Cliente - inicio y servicios compartidos.svg]]

*Figura 3.176. Diagrama de clases: Cliente - inicio y servicios compartidos. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.177

![[Documentación/48 Cliente - diálogos y opciones.svg]]

*Figura 3.177. Diagrama de clases: Cliente - diálogos y opciones. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.178

![[Documentación/49 Cliente - contraseñas y códigos.svg]]

*Figura 3.178. Diagrama de clases: Cliente - contraseñas y códigos. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.179

![[Documentación/50 Cliente - idioma e instrucciones.svg]]

*Figura 3.179. Diagrama de clases: Cliente - idioma e instrucciones. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.180

![[Documentación/51 Cliente - composición de servicios de sesión.svg]]

*Figura 3.180. Diagrama de clases: Cliente - composición de servicios de sesión. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

#### C.5.14 Comunicación y errores del cliente

##### Figura 3.181

![[Documentación/52 Comunicación - canales y recuperación.svg]]

*Figura 3.181. Diagrama de clases: Comunicación - canales y recuperación. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.182

![[Documentación/53 Comunicación - configuración y llamadas WCF.svg]]

*Figura 3.182. Diagrama de clases: Comunicación - configuración y llamadas WCF. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.183

![[Documentación/54 Cliente - errores y registros.svg]]

*Figura 3.183. Diagrama de clases: Cliente - errores y registros. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

#### C.5.15 Infraestructura del servidor

##### Figura 3.184

![[Documentación/55 Servidor - inicio y composición de servicios.svg]]

*Figura 3.184. Diagrama de clases: Servidor - inicio y composición de servicios. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.185

![[Documentación/56 Servidor - trabajo periódico y ciclo de vida.svg]]

*Figura 3.185. Diagrama de clases: Servidor - trabajo periódico y ciclo de vida. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.186

![[Documentación/57 Servidor - errores WCF y correlación.svg]]

*Figura 3.186. Diagrama de clases: Servidor - errores WCF y correlación. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.187

![[Documentación/58 Servidor - registros y diagnósticos.svg]]

*Figura 3.187. Diagrama de clases: Servidor - registros y diagnósticos. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

#### C.5.16 Validaciones y auxiliares

##### Figura 3.188

![[Documentación/59 Validación - cuentas en cliente.svg]]

*Figura 3.188. Diagrama de clases: Validación - cuentas en cliente. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.189

![[Documentación/60 Validación - reglas del servidor.svg]]

*Figura 3.189. Diagrama de clases: Validación - reglas del servidor. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.190

![[Documentación/61 Validación - códigos, partidas e imágenes.svg]]

*Figura 3.190. Diagrama de clases: Validación - códigos, partidas e imágenes. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.191

![[Documentación/62 Auxiliares - contraseñas y configuración.svg]]

*Figura 3.191. Diagrama de clases: Auxiliares - contraseñas y configuración. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

#### C.5.17 Proxies WCF: servicios

##### Figura 3.192

![[Documentación/63 Proxy - cuentas, sesión y perfil.svg]]

*Figura 3.192. Diagrama de clases: Proxy - cuentas, sesión y perfil. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.193

![[Documentación/64 Proxy - preferencias y clasificación.svg]]

*Figura 3.193. Diagrama de clases: Proxy - preferencias y clasificación. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.194

![[Documentación/65 Proxy - Friendship.svg]]

*Figura 3.194. Diagrama de clases: Proxy - Friendship. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.195

![[Documentación/66 Proxy - MatchLobby.svg]]

*Figura 3.195. Diagrama de clases: Proxy - MatchLobby. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.196

![[Documentación/67 Proxy - MatchCatalog.svg]]

*Figura 3.196. Diagrama de clases: Proxy - MatchCatalog. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.197

![[Documentación/68 Proxy - GameplayMatch.svg]]

*Figura 3.197. Diagrama de clases: Proxy - GameplayMatch. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.198

![[Documentación/69 Proxy - MatchChat.svg]]

*Figura 3.198. Diagrama de clases: Proxy - MatchChat. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

#### C.5.18 Proxies WCF: modelos de datos

##### Figura 3.199

![[Documentación/70 Proxy - datos de cuentas y sesión.svg]]

*Figura 3.199. Diagrama de clases: Proxy - datos de cuentas y sesión. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.200

![[Documentación/71 Proxy - datos de perfil, preferencias y clasificación.svg]]

*Figura 3.200. Diagrama de clases: Proxy - datos de perfil, preferencias y clasificación. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.201

![[Documentación/72 Proxy - datos de amistades y chat.svg]]

*Figura 3.201. Diagrama de clases: Proxy - datos de amistades y chat. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.202

![[Documentación/73 Proxy - datos de lobby y catálogo.svg]]

*Figura 3.202. Diagrama de clases: Proxy - datos de lobby y catálogo. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.203

![[Documentación/74 Proxy - estado, jugadas e historial.svg]]

*Figura 3.203. Diagrama de clases: Proxy - estado, jugadas e historial. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

#### C.5.19 Entidades y contexto de Entity Framework

##### Figura 3.204

![[Documentación/75 EF - cuentas, preferencias y verificación.svg]]

*Figura 3.204. Diagrama de clases: EF - cuentas, preferencias y verificación. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.205

![[Documentación/76 EF - partidas y participantes.svg]]

*Figura 3.205. Diagrama de clases: EF - partidas y participantes. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.206

![[Documentación/77 EF - chat y moderación.svg]]

*Figura 3.206. Diagrama de clases: EF - chat y moderación. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

#### C.5.20 Recursos generados del cliente

##### Figura 3.207

![[Documentación/78 Recursos generados del cliente.svg]]

*Figura 3.207. Diagrama de clases: Recursos generados del cliente. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

#### C.5.21 Contratos complementarios

##### Figura 3.208

![[Documentación/79 Contratos - fallos de cuentas, perfil y preferencias.svg]]

*Figura 3.208. Diagrama de clases: Contratos - fallos de cuentas, perfil y preferencias. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*

##### Figura 3.209

![[Documentación/80 Contratos - tipos residuales de registro.svg]]

*Figura 3.209. Diagrama de clases: Contratos - tipos residuales de registro. Fuente: elaboración propia en PlantUML a partir del código del proyecto.*
