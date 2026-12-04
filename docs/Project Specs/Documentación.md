# Documentación del Proyecto: Sistema de Juego Reversi (SJR)

**Proyecto:** ReversiGameSystem — Sistema de Juego Reversi (Cliente-Servidor en Línea)  
**Integrantes del equipo:**
- César Daniel Ortega Castillejos
- Pedro Enrique Sánchez Rodríguez

**Repositorio:** `ReversiGameSystem` (243 commits registrados entre el 16 de septiembre de 2026 y el 3 de diciembre de 2026)  
**Fecha de actualización:** 3 de diciembre de 2026

---

# Índice

1. [[#Introducción a la problemática]]
2. [[#Reglas del juego]]
3. [[#Diseño]]
	- [[#3.1 Frontera del sistema y actores]]
	- [[#3.2 Especificación de requisitos]]
	- [[#3.3 Casos de uso]]
	- [[#3.4 Modelo de dominio y base de datos]]
	- [[#3.5 Prototipos de interfaz e internacionalización]]
	- [[#3.6 Arquitectura y justificación de frameworks y tecnologías]]
	- [[#3.7 Documentación del código y estándar de desarrollo]]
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

---

# Introducción a la problemática

**Reversi** es un juego de estrategia para dos jugadores que se juega sobre un tablero cuadriculado de 8×8 casillas con fichas de dos colores, normalmente negro y blanco. Cada jugador, por turnos, coloca una ficha de su color de modo que atrape, en línea recta (horizontal, vertical o diagonal), una o más fichas del oponente entre la ficha nueva y otra ficha propia; las fichas atrapadas se voltean y pasan a ser del jugador que movió. La partida termina cuando ningún jugador puede mover y gana quien tenga más fichas de su color en el tablero. Sus reglas son sencillas, pero la estrategia es profunda, lo que lo hace adecuado para partidas breves, competitivas y fáciles de aprender. El detalle de las reglas se describe en la sección siguiente.

El proyecto consiste en el desarrollo de un **Sistema de Juego de Reversi (SJR)** con arquitectura cliente-servidor, orientado a permitir que los usuarios jueguen partidas de Reversi contra otros jugadores, invitados o un oponente controlado por el sistema. La aplicación contempla la creación y administración de cuentas, personalización de preferencias, creación y unión a partidas mediante códigos, registro de movimientos, historial y estadísticas, gestión de amistades y comunicación mediante chat con mecanismos de moderación y sanciones temporales.

El sistema también considera aspectos de **internacionalización y localización**, permitiendo manejar distintos idiomas y configuraciones regionales sin depender de textos específicos almacenados en la base de datos. La persistencia de la información se implementa en **SQL Server**, utilizando un modelo relacional normalizado, restricciones de integridad y mecanismos de seguridad basados en autenticación y permisos específicos para el acceso a la base de datos.

La problemática central es que un juego por turnos en línea exige reglas justas, un estado de partida consistente entre los participantes y persistencia confiable de cuentas, estadísticas e historial. Si el cliente tuviera autoridad sobre las reglas, un jugador podría manipular jugadas, provocar desincronización del tablero o alterar resultados. Por ello, el servidor mantiene la autoridad sobre las reglas, los turnos y temporizadores, la moderación del chat y la persistencia, mientras que el cliente de escritorio se encarga de la presentación y de validaciones ligeras que mejoran la experiencia del jugador.

---

# Reglas del juego

- **Tablero:** Se juega en un tablero de 8 × 8 casillas, identificadas con letras de la A a la H en horizontal y números del 1 al 8 en vertical.
- **Fichas y turno inicial:** Cada jugador utiliza un color asignado (por defecto, blanco o negro). Inicia el jugador con las fichas negras.
- **Posición inicial:** La partida comienza con 4 fichas en el centro del tablero: fichas blancas en D4 y E5, y fichas negras en D5 y E4.
- **Movimientos:** Un movimiento solo es válido si flanquea (atrapa) una o más fichas continuas del oponente.
	- Un flanqueo ocurre cuando se forma una línea recta (horizontal, vertical o diagonal) de fichas enemigas situadas entre la ficha recién colocada y otra ficha del mismo color que ya estaba en el tablero.
	- Si un solo movimiento forma líneas de flanqueo en varias direcciones al mismo tiempo se deben atrapar y voltear todas las fichas enemigas involucradas en cada una de esas direcciones.
	- **Cambio de color:** Al realizar un flanqueo válido, todas las fichas enemigas atrapadas en las líneas formadas cambian inmediatamente al color del jugador en turno.
	 - **Pasar turno por falta de movimientos:** Si un jugador en su turno no tiene ningún movimiento válido disponible (no puede flanquear fichas del oponente), su turno se omite automáticamente y pasa al oponente. Si el oponente sí tiene movimientos válidos, continuará jugando.
- **Tiempo por turno:** Cada jugador dispone por defecto de 40 segundos para realizar un movimiento en su turno, aunque puede modificar este tiempo al crear la partida.
- **Penalización por inactividad (AFK):** Si el contador definido se agota sin que el jugador realice una jugada válida, el sistema determinará las posiciones donde se puede jugar, y a partir de un número aleatorio colocará la ficha en una de las posiciones posibles.
- **Derrota por inactividad:** Si un jugador acumula 3 turnos agotados por inactividad consecutivos, será clasificado como inactivo y perderá la partida automáticamente.
- **Código de conducta en el chat**
	- **Respeto:** Se exige mantener una convivencia sana. Queda estrictamente prohibido el uso de lenguaje vulgar, insultos, acoso, discriminación o conductas ofensivas hacia el oponente.
	- **Sanciones:** El incumplimiento del código de conducta en el chat puede derivar en el silencio del chat (muteo) o en la suspensión temporal o definitiva de la cuenta de usuario.
- **Finalización de la partida:** La partida concluye únicamente cuando se cumple una de las siguientes condiciones:
	 - Ninguno de los dos jugadores puede realizar un movimiento válido.
	- El tablero se llena completamente de fichas.
	- Uno de los jugadores pierde por acumulación de inactividad o por abandono.
- **Condición de victoria:** Al finalizar la partida por falta de movimientos o tablero lleno, gana el jugador que posea la mayor cantidad de fichas de su color en el tablero. En caso de que ambos posean exactamente el mismo número de fichas (32 a 32), la partida finalizará en Empate (Tablas).
- **Arte del juego**
	- **Fichas:** Los colores de las fichas serán por defecto blancas y negras, pero si el usuario desea podrá cambiarlo para que se muestren las fotos de perfil de cada jugador en lugar del color por defecto, esto solo aplica a la propia vista del jugador.
	- **Tablero:** El tema del tablero podrá ser personalizable por el jugador mediante una imagen de fondo subida por él o ella, la cual solo será visible en su propia vista de la partida.

---

# Diseño

## 3.1 Frontera del sistema y actores

La frontera del Sistema de Juego Reversi (SJR) delimita las capacidades bajo responsabilidad directa del software desarrollado (cliente WPF, servidor WCF y esquema de persistencia en SQL Server) frente a los servicios externos de los que depende.

### Dentro de la frontera del sistema

1. **Gestión de cuentas, acceso e identidad:**
	- Registro de nuevas cuentas de jugador con generación, envío y validación de códigos de verificación temporales por correo electrónico.
	- Autenticación segura de credenciales, soporte para autenticación de dos factores (2FA), control de presencia/sesión activa y restablecimiento o cambio de contraseña.
	- Acceso en **modo invitado** sin necesidad de cuenta registrada, permitiendo jugar partidas sin persistir perfil, historial ni relaciones sociales.
2. **Perfil, personalización e internacionalización:**
	- Consulta de perfil propio y perfil público de otros jugadores.
	- Edición de datos de perfil (como nombre de usuario), carga y almacenamiento seguro de imagen de perfil y personalización del fondo del tablero.
	- Selección y persistencia de preferencias de idioma (`es-MX` / `en-US`) para cuentas registradas y cambio dinámico en la interfaz para invitados.
3. **Administración de partidas y motor autoritativo de Reversi:**
	- Creación de salas de partida (públicas o por código), configuración de tiempo límite por turno, listado de salas disponibles, unión por código, sala de espera en tiempo real y modo espectador.
	- Alternativa de partida contra un oponente controlado por el sistema ante ausencia de otro jugador.
	- Validación autoritativa en el servidor de cada jugada conforme a las reglas de Reversi, cálculo de flanqueo y volteo, control de turnos y temporizadores, jugada automática al agotarse el tiempo, derrota por tres turnos consecutivos de inactividad, abandono, ventana de reincorporación ante desconexión temporal (30 segundos) y difusión del estado del tablero en tiempo real.
	- Consulta de las reglas de Reversi durante una partida en curso.
4. **Historial, estadísticas y clasificación:**
	- Persistencia de partidas finalizadas y su secuencia de movimientos.
	- Consulta de historial de partidas pasadas (incluyendo detalle/repetición de jugadas), estadísticas acumuladas del jugador y tabla de clasificación (*leaderboard*).
5. **Interacción social y moderación:**
	- Búsqueda de jugadores y gestión de relaciones de amistad (envío, aceptación, rechazo y eliminación de solicitudes/amigos).
	- Chat en tiempo real dentro de partidas activas, con detección automática de violaciones al código de conducta, persistencia del historial e incidencias, aplicación de sanciones (muteo temporal o suspensión de cuenta) y consulta de muteo activo.
6. **Bitácora y auditoría operativa:**
	- Registro estructurado y sanitizado de eventos relevantes y fallos técnicos para trazabilidad y diagnóstico sin exponer datos confidenciales ni detalles internos al cliente.

### Fuera de la frontera del sistema

- **`DEP-01` — Servicio externo de correo electrónico (SMTP):** El sistema delega en un proveedor SMTP externo la entrega física de los correos con códigos de verificación, restablecimiento de contraseña y 2FA. 
- **Entorno de ejecución e infraestructura de red:** La conectividad de red entre cliente y servidor, así como la administración del sistema operativo anfitrión y de la instancia de SQL Server como servicio base, pertenecen al entorno de despliegue y no forman parte de la lógica construida.

### Stakeholders

Los actores que interactúan con el sistema o establecen restricciones sobre él son los siguientes:

| ID         | Actor / Stakeholder          | Relación e interés principal                                                                                                                                                                  |
| ---------- | ---------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **STK-01** | **Jugador**                  | Usuario principal de los servicios de partida, comunicación y consulta. Busca jugar de forma sencilla, justa y confiable, conservar su progreso y recuperarse ante interrupciones temporales. |
| **STK-02** | **Equipo de desarrollo**     | Responsable de diseñar, implementar, probar, desplegar y mantener el sistema. Requiere cambios localizados, módulos probables de forma independiente y control de dependencias.               |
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
- **RF-JUG-09:** El sistema debe enviar un código de verificación temporal por correo electrónico para validar el inicio de sesión mediante autenticación de dos factores.

#### Módulo Partida y reglas de juego (`PAR`)
- **RF-PAR-01:** El sistema debe controlar el tiempo límite asignado a cada turno de juego.
- **RF-PAR-02:** El sistema debe ejecutar una jugada automática válida cuando se agote el tiempo del turno.
- **RF-PAR-03:** El sistema debe declarar la derrota por inactividad tras acumular tres turnos consecutivos sin jugada directa.
- **RF-PAR-04:** El sistema debe validar jugadas conforme a las reglas de Reversi.
- **RF-PAR-05:** El sistema debe calcular el resultado de una jugada.
- **RF-PAR-06:** El sistema debe compartir el nuevo estado del tablero al realizarse una nueva jugada.
- **RF-PAR-07:** El sistema debe permitir la creación de partidas.
- **RF-PAR-08:** El sistema debe permitir a un jugador unirse a una partida cuando la partida aún no inicia y hay un cupo disponible.
- **RF-PAR-09:** El sistema debe permitir configurar el tiempo por turno de una partida antes de que inicie la partida.
- **RF-PAR-10:** El sistema debe permitir una alternativa de juego contra el sistema ante la ausencia de oponente.
- **RF-PAR-11:** El sistema debe permitir la consulta de las reglas de Reversi durante una partida en curso.

#### Módulo Social y Moderación (`SOC`)
- **RF-SOC-01:** El sistema debe transmitir mensajes de texto entre los jugadores de una partida activa.
- **RF-SOC-02:** El sistema debe registrar las violaciones al código de conducta detectadas en el chat.
- **RF-SOC-03:** El sistema debe aplicar las sanciones de suspensión o silenciamiento determinadas para una cuenta.
- **RF-SOC-04:** El sistema debe permitir relaciones de amistad entre los jugadores.
- **RF-SOC-05:** El sistema debe permitirle al jugador consultar si cuenta con un muteo activo.

#### Módulo Historial (`HIS`)
- **RF-HIS-01:** El sistema debe registrar el resultado de una partida.
- **RF-HIS-02:** El sistema debe permitir la consulta de partidas pasadas.
- **RF-HIS-03:** El sistema debe permitir la consulta de estadísticas acumuladas del jugador.

### Restricciones tecnológicas, supuestos y condiciones organizacionales

- **RES-TEC-01:** La persistencia deberá implementarse utilizando Entity Framework.
- **RES-TEC-02:** Necesidad de comunicación remota.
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

---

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

El **Jugador** selecciona la opción Crear cuenta en la GUI-LoginScreen.

#### Flujo normal

1. El **SJR** muestra la GUI-AccountCreation con los campos para el nombre de usuario, correo electrónico, contraseña y confirmación de contraseña.
2. El **Jugador** ingresa su nombre de usuario, correo electrónico, contraseña y confirmación de contraseña.
3. Opcionalmente, el **Jugador** selecciona una foto de perfil.
4. El **SJR** comprueba que la foto de perfil seleccionada sea válida. (**FA-07**)
5. El **Jugador** selecciona la opción de continuar con el registro.
6. El **SJR** verifica que todos los datos obligatorios hayan sido proporcionados. (FA-09)
7. El **SJR** valida el formato del correo electrónico. (FA-08)
8. El **SJR** verifica que el nombre de usuario no se encuentre registrado. (**FA-05**)
9. El **SJR** verifica que el correo electrónico no se encuentre asociado a otra cuenta. (**FA-06)**
10. El **SJR** comprueba que ambas contraseñas coincidan y cumplan la política establecida. (**FA-01) (FA-02)**
11. El **SJR** genera un código de verificación temporal y lo envía al correo electrónico indicado. (**FE-02)**
12. El **SJR** muestra la GUI-ConfirmationCodeRequired con el campo para ingresar el código recibido.
13. El **Jugador** introduce el código en el campo.
14. El **Jugador** selecciona la opción para validar el código recibido.
15. El **SJR** comprueba que el código corresponda al proceso de registro, se encuentre vigente y no haya sido utilizado. (**FA-03) (FA-04)**
16. El **SJR** cierra la GUI-ConfirmationCodeRequired
17. El **SJR** almacena de forma segura la contraseña.
18. El **SJR** crea una **Cuenta** con estado activo en la base de datos a partir de los datos proporcionados e invalida el código de verificación utilizado. (**FE-03)**
19. El **SJR** muestra la GUI-AccountCreationSuccessful informando que la cuenta fue creada correctamente con la opción para cerrar.
20. El **Jugador** selecciona la opción para cerrar la GUI-AccountCreationSuccessful
21. El **SJR** cierra la GUI-AccountCreationSuccessful y muestra la GUI-MainMenu

#### Flujos alternos

**FA-01. Contraseñas diferentes**

1. El **SJR** muestra la **GUI-PasswordMismatch** informando al jugador que las contraseñas no coinciden y con la opción para cerrarla.
2. El **Jugador** selecciona la opción para cerrar la **GUI-PasswordMismatch**
3. El **SJR** cierra la **GUI-PasswordMismatch**
4. El flujo continúa en el paso 2 del FN.

**FA-02. Contraseña no cumple la política**

1. El **SJR** muestra la **GUI-InvalidPasswordFormat** informando qué requisitos no se cumplen y con la opción para cerrarla.
2. El **Jugador** selecciona la opción para cerrar la **GUI-InvalidPasswordFormat.**
3. El **SJR** cierra la **GUI-InvalidPasswordFormat.**
4. El flujo continúa en el paso 2 del FN.

**FA-03. Código incorrecto**

1. El **SJR** muestra la **GUI-InvalidConfirmationCode** indicando que se rechazó el código porque es incorrecto y con la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-InvalidConfirmationCode**.
3. El **SJR** cierra la **GUI-InvalidConfirmationCode**.
4. El flujo continúa en paso 13 del FN.

**FA-04. Código expirado**

1. El **SJR** muestra la **GUI-ExpiredConfirmationCode** indicando que el código perdió vigencia con la opción para enviar uno nuevo.
2. El jugador solicita la opción para enviar un nuevo código.
3. El **SJR** cierra la **GUI-ExpiredConfirmationCode.**
4. El flujo continúa en el paso 11 del FN.

**FA-05. Nombre de usuario ocupado**

1. El **SJR** muestra la **GUI-UsernameAlreadyTaken** indicando que el nombre ya pertenece a otra cuenta y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-UsernameAlreadyTaken.**
3. El **SJR** cierra la **GUI-UsernameAlreadyTaken.**
4. El flujo continúa en el paso 2 del FN.

**FA-06. Correo electrónico ya registrado**

1. El **SJR** muestra la **GUI-EmailAlreadyTaken** indicando que el correo pertenece a otra cuenta y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-EmailAlreadyTaken**.
3. El **SJR** cierra la **GUI-EmailAlreadyTaken.**
4. El flujo continúa en el paso 2 del FN.

**FA-07. Imagen de perfil inválida o no procesable**

1. El **SJR** muestra la **GUI-ImageNotSupported** indicando que la imagen seleccionada de perfil no es válida y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-ImageNotSupported.**
3. El **SJR** cierra la **GUI-ImageNotSupported.**
4. El flujo continúa en el paso 3 del FN.

**FA-08. Formato de correo inválido**

1. El **SJR** muestra la **GUI-InvalidEmailFormat** indicando que el formato del correo no es válido y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-InvalidEmailFormat.**
3. El **SJR** cierra la **GUI-InvalidEmailFormat.**
4. El flujo continúa en el paso 2 del FN.

**FA-09. Datos faltantes**

1. El **SJR** muestra la **GUI-MissingRequiredInformation** indicando que los datos requeridos no están completos y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-MissingRequiredInformation.**
3. El **SJR** cierra la **GUI-MissingRequiredInformation.**
4. El flujo continúa en el paso 2 del FN.

#### Flujos de excepción

**FE-01. No se puede conectar con el servidor**

1. El **SJR** muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer conexión con el servidor y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-ServerConnectionFailed.**
3. El **SJR** cierra la **GUI-ServerConnectionFailed.**
4. Termina el caso de uso.

**FE-02. No es posible enviar el correo de verificación**

- El **SJR** muestra la **GUI-CannotSendEmail** indicando que no se pudo enviar el correo de verificación y la opción para cerrar.
- El **Jugador** selecciona la opción para cerrar la **GUI-CannotSendEmail.**
- El **SJR** cierra la **GUI-CannotSendEmail.**
- Termina el caso de uso.

**FE-03. Error al almacenar la cuenta**

- El **SJR** muestra la **GUI-AccountCreationPersistenceError** indicando que no se pudo almacenar la cuenta en la base de datos y la opción para cerrar.
- El **Jugador** selecciona la opción para cerrar la **GUI-AccountCreationPersistenceError.**
- El **SJR** cierra la **GUI-AccountCreationPersistenceError**
- Termina el caso de uso.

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

El **Jugador** selecciona la opción Reiniciar contraseña en la GUI-LoginScreen.

#### Flujo normal

1. El **SJR** muestra la **GUI-PasswordReset** con el campo para ingresar el correo electrónico asociado a la **Cuenta**.
2. El **Jugador** ingresa su correo electrónico.
3. El **Jugador** selecciona la opción para continuar.
4. El **SJR** verifica que el correo electrónico haya sido proporcionado. (**FA-01**)
5. El **SJR** valida el formato del correo electrónico. (**FA-02**)
6. El **SJR** verifica que el correo electrónico corresponda a una **Cuenta** registrada y activa. (**FA-03**)
7. El **SJR** genera un código de verificación temporal asociado al proceso de reinicio de contraseña y lo envía al correo electrónico registrado. (**FE-02**)
8. El **SJR** muestra la **GUI-ConfirmationCodeRequired** con el campo para ingresar el código recibido.
9. El **Jugador** introduce el código en el campo.
10. El **Jugador** selecciona la opción para validar el código recibido.
11. El **SJR** comprueba que el código corresponda al correo y al proceso de reinicio, se encuentre vigente y no haya sido utilizado. (**FA-04**) (**FA-05**) (**FA-06**)
12. El **SJR** cierra la **GUI-ConfirmationCodeRequired.**
13. El **SJR** muestra la **GUI-NewPasswordRequired** con los campos para la nueva contraseña y confirmación de contraseña.
14. El **Jugador** ingresa la nueva contraseña y su confirmación.
15. El **Jugador** selecciona la opción para confirmar el cambio.
16. El **SJR** comprueba que ambas contraseñas coincidan. (**FA-07**)
17. El **SJR** comprueba que la nueva contraseña cumpla la política establecida. (**FA-08**)
18. El **SJR** almacena de forma segura la nueva contraseña sustituyendo la contraseña anterior e invalida el código de verificación utilizado. (**FE-03**)
19. El **SJR** cierra la **GUI-NewPasswordRequired.**
20. El **SJR** muestra la **GUI-PasswordResetSuccessful** informando que la contraseña fue actualizada correctamente con la opción para cerrar.
21. El **Jugador** selecciona la opción para cerrar la **GUI-PasswordResetSuccessful.**
22. El **SJR** cierra la **GUI-PasswordResetSuccessful** y muestra la **GUI-LoginScreen.**

#### Flujos alternos

**FA-01. Correo electrónico no proporcionado**

1. El **SJR** muestra la **GUI-MissingRequiredInformation** indicando que debe proporcionarse el correo electrónico y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-MissingRequiredInformation**.
3. El **SJR** cierra la **GUI-MissingRequiredInformation.**
4. El flujo continúa en el paso 2 del FN.

**FA-02. Formato de correo inválido**

1. El **SJR** muestra la **GUI-InvalidEmailFormat** indicando que el formato del correo no es válido y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-InvalidEmailFormat**.
3. El **SJR** cierra la **GUI-InvalidEmailFormat**.
4. El flujo continúa en el paso 2 del FN.

**FA-03. Correo electrónico no asociado a una cuenta activa**

1. El **SJR** muestra la **GUI-AccountNotFound** indicando que no existe una **Cuenta** activa asociada al correo proporcionado y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-AccountNotFound**.
3. El **SJR** cierra la **GUI-AccountNotFound**.
4. El flujo continúa en el paso 2 del FN.

**FA-04. Código incorrecto**

1. El **SJR** muestra la **GUI-InvalidConfirmationCode** indicando que el código ingresado es incorrecto y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-InvalidConfirmationCode**.
3. El **SJR** cierra la **GUI-InvalidConfirmationCode**.
4. El flujo continúa en el paso 9 del FN.

**FA-05. Código expirado**

1. El **SJR** muestra la **GUI-ExpiredConfirmationCode** indicando que el código perdió vigencia y la opción para solicitar uno nuevo.
2. El **Jugador** selecciona la opción para solicitar un nuevo código.
3. El **SJR** cierra la **GUI-ExpiredConfirmationCode**.
4. El flujo continúa en el paso 7 del FN.

**FA-06. Código utilizado previamente**

1. El **SJR** muestra la **GUI-ConfirmationCodeAlreadyUsed** indicando que el código ya fue utilizado y la opción para solicitar uno nuevo.
2. El **Jugador** selecciona la opción para solicitar un nuevo código.
3. El **SJR** cierra la **GUI-ConfirmationCodeAlreadyUsed**.
4. El flujo continúa en el paso 7 del FN.

**FA-07. Contraseñas diferentes**

1. El **SJR** muestra la **GUI-PasswordMismatch** indicando que las contraseñas no coinciden y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-PasswordMismatch**.
3. El **SJR** cierra la **GUI-PasswordMismatch**.
4. El flujo continúa en el paso 14 del FN.

**FA-08. Contraseña no cumple la política**

1. El **SJR** muestra la **GUI-InvalidPasswordFormat** informando qué requisitos no se cumplen y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-InvalidPasswordFormat**.
3. El **SJR** cierra la **GUI-InvalidPasswordFormat**.
4. El flujo continúa en el paso 14 del FN.

#### Flujos de excepción

**FE-01. No se puede conectar con el servidor**

1. El **SJR** muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-ServerConnectionFailed**.
3. El **SJR** cierra la **GUI-ServerConnectionFailed**.
4. Termina el caso de uso.

**FE-02. No es posible enviar el correo de verificación**

1. El **SJR** muestra la **GUI-CannotSendEmail** indicando que no fue posible enviar el código de verificación y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-CannotSendEmail**.
3. El **SJR** cierra la **GUI-CannotSendEmail.**
4. Termina el caso de uso.

**FE-03. Error al almacenar la nueva contraseña**

1. El **SJR** conserva la contraseña anterior.
2. El **SJR** muestra la **GUI-PasswordResetPersistenceError** indicando que no fue posible actualizar la contraseña y la opción para cerrar.
3. El **Jugador** selecciona la opción para cerrar la **GUI-PasswordResetPersistenceError**.
4. El **SJR** cierra la **GUI-PasswordResetPersistenceError.**
5. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- La contraseña anterior ha sido sustituida por la nueva contraseña.
- La nueva contraseña queda almacenada de forma segura.
- El código de verificación utilizado queda invalidado.

**En caso de fallo:**

- La contraseña anterior permanece sin modificaciones.
- No queda ningún cambio parcial utilizable en la **Cuenta**.

### CU-03 Mostrar información de cuenta

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** consulte la información autorizada de su propia **Cuenta** o la información pública de la **Cuenta** de otro **Jugador**.

#### Precondiciones

- El **Jugador** debe tener una sesión iniciada.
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
9. El **Jugador** selecciona la opción para cerrar la **GUI-AccountInformation.**
10. El **SJR** cierra la **GUI-AccountInformation** y muestra la GUI desde la cual se realizó la consulta.

#### Flujos alternos

**FA-01. Cuenta inexistente o desactivada**

1. El **SJR** muestra la **GUI-AccountNotAvailable** indicando que la **Cuenta** solicitada no se encuentra disponible y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-AccountNotAvailable**.
3. El **SJR** cierra la **GUI-AccountNotAvailable.**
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
2. El **Jugador** selecciona la opción para cerrar la **GUI-ServerConnectionFailed.**
3. El **SJR** cierra la **GUI-ServerConnectionFailed.**
4. Termina el caso de uso.

**FE-02. Error al consultar la información de la cuenta**

1. El **SJR** muestra la **GUI-AccountInformationRetrievalError** indicando que no fue posible obtener la información con la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-AccountInformationRetrievalError.**
3. El **SJR** cierra la **GUI-AccountInformationRetrievalError.**
4. Termina el caso de uso.

#### Postcondiciones

En caso de éxito:

- El Jugador visualiza únicamente la información de la **Cuenta** para la cual posee autorización.

En caso de fallo:

- No se muestra información de ninguna **Cuenta**.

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
5. El **SJR** verifica que el nombre cumpla las reglas de formato establecidas. (FA-02)
6. El **SJR** comprueba que el nuevo nombre no se encuentre utilizado por otra **Cuenta**. (FA-03)
7. El **SJR** sustituye el nombre de usuario anterior por el nuevo. (FE-02)
8. El **SJR** cierra la **GUI-UsernameModification.**
9. El **SJR** muestra la **GUI-UsernameModificationSuccessful** indicando que el cambio se realizó efectivamente y con la opción parar cerrar.
10. El **Jugador** selecciona la opción para cerrar la **GUI-UsernameModificationSuccessful.**
11. El **SJR** cierra la **GUI-UsernameModificationSuccessful** y muestra la **GUI-AccountInformation** actualizada.

#### Flujos alternos

FA-01. Nombre de usuario no proporcionado

1. El SJR muestra la **GUI-MissingRequiredInformation** indicando que faltan datos requeridos y con la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-MissingRequiredInformation**.
3. El SJR cierra la **GUI-MissingRequiredInformation**.
4. El flujo continúa en el paso 2 del FN.

FA-02. Nombre de usuario con formato inválido

1. El SJR muestra la **GUI-InvalidUsernameFormat** indicando que el nombre no sigue el formato permitido y con la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-InvalidUsernameFormat.**
3. El SJR cierra la **GUI-InvalidUsernameFormat**.
4. El flujo continúa en el paso 2 del FN.

FA-03. Nombre de usuario ocupado

1. El SJR muestra la **GUI-UsernameAlreadyTaken** indicando que el nombre ya fue usado en otra cuenta y con la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-UsernameAlreadyTaken.**
3. El SJR cierra la **GUI-UsernameAlreadyTaken.**
4. El flujo continúa en el paso 2 del FN.

FA-04. El jugador cancela la modificación

1. El Jugador selecciona la opción para cancelar.
2. El SJR cierra la **GUI-UsernameModification.**
3. El SJR muestra la **GUI-AccountInformation** sin realizar cambios.
4. Termina el caso de uso.

#### Flujos de excepción

FE-01. No se puede conectar con el servidor

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed.**
3. El SJR cierra la **GUI-ServerConnectionFailed.**
4. Termina el caso de uso.

FE-02. Error al actualizar la cuenta

1. El SJR conserva el nombre de usuario anterior.
2. El SJR muestra la **GUI-UsernameModificationPersistenceError** indicando que ocurrió un error al guardar el cambio y con la opción para cerrar.
3. El Jugador selecciona la opción parar cerrar la **GUI-UsernameModificationPersistenceError**.
4. El SJR cierra la **GUI-UsernameModificationPersistenceError.**
5. Termina el caso de uso.

#### Postcondiciones

En caso de éxito:

- La **Cuenta** conserva el nuevo nombre de usuario.
- El nuevo nombre continúa siendo único dentro del sistema.

En caso de fallo:

- El nombre de usuario anterior permanece sin modificaciones.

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
5. El SJR verifica que la contraseña actual sea correcta. (FA-02)
6. El SJR comprueba que la nueva contraseña y su confirmación coincidan. (FA-03)
7. El SJR comprueba que la nueva contraseña cumpla la política establecida. (FA-04)
8. El SJR almacena de forma segura la nueva contraseña sustituyendo la anterior. (FE-02)
9. El SJR cierra la GUI-PasswordModification.
10. El SJR muestra la GUI-PasswordModificationSuccessful indicando que la modificación de la contraseña se realizó correctamente y la opción para cerrar.
11. El Jugador selecciona la opción para cerrar la GUI-PasswordModificationSuccessful.
12. El SJR cierra la GUI-PasswordModificationSuccessful y muestra la GUI-AccountInformation.

#### Flujos alternos

FA-01. Datos faltantes

1. El SJR muestra la **GUI-MissingRequiredInformation** indicando que faltan datos requeridos y con la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-MissingRequiredInformation**.
3. El SJR cierra la **GUI-MissingRequiredInformation**.
4. El flujo continúa en el paso 2 del FN.

FA-02. Contraseña actual incorrecta

1. El SJR muestra la **GUI-CurrentPasswordIncorrect** indicando que la contraseña actual ingresada no es correcta y con la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-CurrentPasswordIncorrect.**
3. El SJR cierra la **GUI-CurrentPasswordIncorrect.**
4. El flujo continúa en el paso 2 del FN.

FA-03. Nuevas contraseñas diferentes

1. El SJR muestra la **GUI-PasswordMismatch** indicando que las contraseñas no coinciden y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-PasswordMismatch.**
3. El SJR cierra la **GUI-PasswordMismatch.**
4. El flujo continúa en el paso 2 del FN.

FA-04. Nueva contraseña no cumple la política

1. El **SJR** muestra la **GUI-InvalidPasswordFormat** informando qué requisitos no se cumplen y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-InvalidPasswordFormat**.
3. El **SJR** cierra la **GUI-InvalidPasswordFormat**.
4. El flujo continúa en el paso 2 del FN.

FA-05. El jugador cancela la modificación

1. El **Jugador** selecciona la opción para cancelar.
2. El **SJR** cierra la GUI-PasswordModification.
3. Termina el caso de uso.

#### Flujos de excepción

FE-01. No se puede conectar con el servidor

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed.**
3. El SJR cierra la **GUI-ServerConnectionFailed.**
4. Termina el caso de uso.

FE-02. Error al almacenar la nueva contraseña

1. El SJR conserva la contraseña anterior.
2. El **SJR** muestra la **GUI-PasswordModificationPersistenceError** indicando que no fue posible actualizar la contraseña y la opción para cerrar.
3. El **Jugador** selecciona la opción para cerrar la **GUI-PasswordModificationPersistenceError**.
4. El **SJR** cierra la **GUI-PasswordModificationPersistenceError.**
5. Termina el caso de uso.

#### Postcondiciones

En caso de éxito:

- La contraseña anterior ha sido sustituida.
- La nueva contraseña queda almacenada de forma segura.

En caso de fallo:

- La contraseña anterior permanece válida y sin modificaciones.

### CU-06 Guardar foto de perfil

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** seleccione una imagen para utilizarla como foto de perfil asociada a su **Cuenta**.

#### Precondiciones

-

#### Disparador

El **Jugador** selecciona la opción para cambiar su foto de perfil en la GUI-AccountInformation o GUI-AccountCreation.

#### Flujo normal

1. El **SJR** muestra la GUI-ProfileImageModification.
2. El **Jugador** selecciona la opción para buscar una imagen.
3. El **Jugador** selecciona una imagen almacenada en su equipo. (**FA-02**)
4. El **SJR** comprueba que la imagen posea un formato permitido y pueda ser procesada. (**FA-01**)
5. El **SJR** muestra la **GUI-ProfileImageModificationConfirmation** solicitando confirmación del usuario para utilizar la imagen seleccionada.
6. El **Jugador** confirma que desea utilizar la imagen seleccionada. (**FA-03**)
7. El **SJR** cierra la **GUI-ProfileImageModificationConfirmation.**
8. El **SJR** almacena la imagen en el servidor y la asocia a la **Cuenta** del **Jugador**. (**FE-02**) (**FE-01**)
9. El **SJR** sustituye la foto anterior (si existía una) asociada a la **Cuenta** del **Jugador**.
10. El **SJR** muestra la **GUI-ProfileImageModificationSuccessful** indicando que la modificación se realizó correctamente y la opción para cerrar.
11. El **Jugador** selecciona la opción para cerrar la **GUI-ProfileImageModificationSuccessful**.
12. El **SJR** cierra la **GUI-ProfileImageModificationSuccessful**.
13. El **SJR** muestra la **GUI-AccountInformation** o  **GUI-AccountCreation** con la nueva imagen.

#### Flujos alternos

**FA-01. Imagen inválida o no procesable**

1. El **SJR** muestra la **GUI-ImageNotSupported** indicando que la imagen seleccionada no es válida y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-ImageNotSupported**.
3. El **SJR** cierra la **GUI-ImageNotSupported.**
4. El flujo continúa en el paso 2 del FN.

**FA-02. El jugador cancela la selección del archivo**

1. El **Jugador** cierra el selector sin escoger una imagen.
2. El **SJR** conserva la foto anterior.
3. El flujo continúa en el paso 1 del FN.

**FA-03. El jugador cancela antes de guardar**

1. El **Jugador** selecciona cancelar.
2. El **SJR** cierra la **GUI-ProfileImageModificationConfirmation**.
3. El **SJR** conserva la foto anterior.
4. Termina el caso de uso.

#### Flujos de excepción

**FE-01. No se puede conectar con el servidor**

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed.**
3. El SJR cierra la **GUI-ServerConnectionFailed.**
4. Termina el caso de uso.

**FE-02. Error al almacenar la imagen**

1. El **SJR** conserva la fotografía anterior.
2. El **SJR** muestra la **GUI-ProfileImagePersistenceError** indicando que no fue posible actualizar la foto de perfil y la opción para cerrar.
3. El **Jugador** selecciona la opción para cerrar la **GUI-ProfileImagePersistenceError**.
4. El **SJR** cierra la **GUI-ProfileImagePersistenceError.**
5. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- La nueva fotografía queda asociada a la **Cuenta**.

**En caso de fallo:**

- La fotografía anterior permanece asociada a la **Cuenta**.

### CU-07 Mostrar estadísticas del jugador

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** consulte las estadísticas obtenidas a partir de las partidas finalizadas de un jugador.

#### Precondiciones

- El **Jugador** debe tener una sesión iniciada.
- Debe existir comunicación entre el cliente y el servidor.

#### Disparador

El **Jugador** selecciona la opción para consultar las estadísticas de un perfil.

#### Flujo normal

1. El **SJR** identifica al **Jugador** cuyas estadísticas serán consultadas.
2. El **SJR** consulta las partidas finalizadas en las que participó. (**FA-01**)
3. El **SJR** determina el resultado obtenido en cada partida.
4. El **SJR** calcula el total de partidas jugadas, victorias, derrotas y empates.
5. El **SJR** calcula el porcentaje de victorias cuando corresponda.
6. El **SJR** muestra la **GUI-PlayerStatistics** con los valores calculados.
7. El **Jugador** consulta las estadísticas.
8. El **Jugador** selecciona la opción para cerrar.
9. El **SJR** cierra la **GUI-PlayerStatistics**.

#### Flujos alternos

**FA-01. Jugador sin partidas finalizadas**

1. El **SJR** determina que no existen partidas contabilizables.
2. El **SJR** muestra las estadísticas con valores iniciales en cero.
3. El flujo continúa en el paso 7 del FN.

#### Flujos de excepción

**FE-01. No se puede conectar con el servidor**

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed.**
3. El SJR cierra la **GUI-ServerConnectionFailed.**
4. Termina el caso de uso.

**FE-02. Error al consultar las partidas**

1. El **SJR** muestra la **GUI-StatisticsRetrievalError** indicando que no fue posible recuperar las estadísticas del jugador y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-StatisticsRetrievalError.**
3. El **SJR** cierra la **GUI-StatisticsRetrievalError.**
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

- El **Jugador** debe tener una sesión iniciada.

#### Disparador

El **Jugador** selecciona la opción para personalizar el fondo del tablero en la **GUI-Settings**.

#### Flujo normal

1. El **SJR** muestra la **GUI-BackgroundImageConfiguration** con una selección de archivos del dispositivo del **Jugador**.
2. El **Jugador** selecciona una imagen. (**FA-02)**
3. El **SJR** comprueba que la imagen sea válida. (**FA-01**)
4. El **SJR** cierra la **GUI-BackgroundImageConfiguration.**
5. El **SJR** muestra la **GUI-BackgroundImageConfigurationConfirmation** solicitando la confirmación del **Jugador** para usar la imagen.
6. El **Jugador** confirma el cambio. (**FA-03)**
7. El **SJR** cierra la **GUI-BackgroundImageConfigurationConfirmation.**
8. El **SJR** almacena la imagen seleccionada en el servidor y la asocia a la **Cuenta** del **Jugador**. (**FE-02**)
9. El **SJR** muestra la **GUI-BackgroundImageConfigurationSuccessful** indicando que la imagen se configuró correctamente y la opción para cerrar.
10. El **Jugador** selecciona la opción parar cerrar la **GUI-BackgroundImageConfigurationSuccessful**
11. El **SJR** cierra la **GUI-BackgroundImageConfigurationSuccessful** y muestra la **GUI-Settings**.

#### Flujos alternos

**FA-01. Imagen inválida**

1. El **SJR** muestra la **GUI-ImageNotSupported** indicando que la imagen seleccionada no es válida y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-ImageNotSupported**.
3. El **SJR** cierra la **GUI-ImageNotSupported.**
4. El flujo continúa en el paso 2 del FN.

**FA-02. Cancelación de selección**

1. El **Jugador** cancela el selector.
2. El **SJR** cierra la **GUI-BackgroundImageConfiguration.**
3. Termina el caso de uso.

**FA-03. El jugador decide conservar el fondo actual**

1. El **Jugador** cancela la modificación.
2. El **SJR** cierra la **GUI-BackgroundImageConfigurationConfirmation.**
3. Termina el caso de uso.

#### Flujos de excepción

**FE-01. No se puede conectar con el servidor**

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed.**
3. El SJR cierra la **GUI-ServerConnectionFailed.**
4. Termina el caso de uso.

**FE-02. Error al guardar la configuración**

1. El **SJR** muestra la **GUI-BackgroundImageConfigurationPersistenceError** indicando que no se pudo guardar la imagen y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-BackgroundImageConfigurationPersistenceError.**
3. El **SJR** cierra la **GUI-BackgroundImageConfigurationPersistenceError.**
4. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- El fondo queda almacenado como preferencia del **Jugador**.
- El fondo personalizado únicamente afecta la vista del **Jugador** que lo configuró.

**En caso de fallo:**

- Se conserva la configuración anterior.

### CU-09 Modificar idioma de interfaz

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** seleccione uno de los idiomas soportados por el **SJR** para visualizar la interfaz.

#### Precondiciones

-

#### Disparador

El **Jugador** selecciona la opción para modificar el idioma en la **GUI-LoginScreen** o **GUI-MainMenu**.

#### Flujo normal

1. El **SJR** muestra la **GUI-LanguageSettings** con los idiomas soportados.
2. El **Jugador** selecciona un idioma. (**FA-03) (FA-02)**
3. El **SJR** muestra la **GUI-LanguageChangeConfirmation** solicitando confirmación al **Jugador** sobre el cambio de idioma.
4. El **Jugador** confirma el cambio. (**FA-04)**
5. El **SJR** comprueba que el idioma continúe disponible entre los idiomas soportados. (**FA-01**)
6. El **SJR** cierra la **GUI-LanguageChangeConfirmation.**
7. El **SJR** cierra la **GUI-LanguageSettings.**
8. El **SJR** guarda el idioma como preferencia del **Jugador**. (**FE-01**)
9. El **SJR** carga los recursos correspondientes al idioma seleccionado. (**FE-02**)
10. El **SJR** actualiza los textos de la interfaz.

#### Flujos alternos

**FA-01. Idioma no disponible**

1. El **SJR** muestra la **GUI-LanguageNotAvailable** indicando que el idioma seleccionado no está disponible y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-LanguageNotAvailable.**
3. El **SJR** cierra la **GUI-LanguageNotAvailable.**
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
2. El **SJR** cierra la **GUI-LanguageChangeConfirmation.**
3. El **SJR** cierra la **GUI-LanguageSettings.**
4. Termina el caso de uso.

#### Flujos de excepción

**FE-01. Error al almacenar la preferencia**

1. El **SJR** conserva el idioma configurado anteriormente.
2. El **SJR** muestra la **GUI-LanguageSettingsPersistenceError** indicando que ocurrió un error al guardar las preferencias del **Jugador** y la opción cerrar.
3. El **Jugador** selecciona la opción **Cerrar.**
4. El **SJR** cierra la **GUI-LanguageSettingsPersistenceError.**
5. Termina el caso de uso.

**FE-02. Error al cargar los recursos del idioma**

1. El **SJR** conserva el idioma anterior.
2. El **SJR** muestra la **GUI-LanguageResourcesError** indicando que ocurrió un error al cargar los recursos del idioma seleccionado y la opción cerrar.
3. El **Jugador** selecciona la opción cerrar.
4. El **SJR** cierra la **GUI-LanguageResourcesError.**
5. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- El idioma queda asociado a la configuración del **Jugador**.
- Los textos propios del sistema se muestran utilizando el idioma seleccionado.

**En caso de fallo:**

- El idioma previamente configurado permanece activo.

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
2. El **Jugador** selecciona la opción para desactivar la **Cuenta**.
3. El **SJR** comprueba que el **Jugador** no participe en una partida activa. (**FA-01**)
4. El **SJR** modifica el estado de la **Cuenta** a desactivada sin eliminarla físicamente. (**FE-01)** (**FE-02**)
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
3. El **SJR** cierra la **GUI-ActiveMatchPreventsAccountDeactivation.**
4. La **Cuenta** permanece activa.
5. Termina el caso de uso.

**FA-02. El jugador cancela la desactivación**

1. El **Jugador** selecciona cancelar.
2. El **SJR** cierra la GUI-AccountDeactivationConfirmation.
3. La **Cuenta** permanece activa.
4. Termina el caso de uso.

#### Flujos de excepción

**FE-01. No se puede conectar con el servidor**

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed.**
3. El SJR cierra la **GUI-ServerConnectionFailed.**
4. Termina el caso de uso.

**FE-02. Error al modificar el estado de la cuenta**

1. El **SJR** mantiene la **Cuenta** activa.
2. El **SJR** muestra la **GUI-AccountDeactivationPersistenceError** indicando que ocurrió un error al modificar el estado de la cuenta y la opción cerrar.
3. El **Jugador** selecciona la opción para cerrar la **GUI-AccountDeactivationPersistenceError.**
4. El **SJR** cierra la **GUI-AccountDeactivationPersistenceError**.
5. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- La **Cuenta** queda desactivada.
- El **Jugador** deja de poder utilizarla.
- La información histórica permanece almacenada.

**En caso de fallo:**

- La **Cuenta** permanece activa.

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
2. El **Jugador** establece el tiempo por turno.
3. El **Jugador** selecciona la opción para crear la **Partida**. (**FA-04)**
4. El **SJR** comprueba que la configuración proporcionada sea válida. (**FA-02**)
5. El **SJR** crea una nueva **Partida**. (**FE-01**) (**FE-02**)
6. El **SJR** registra al **Jugador** creador como primer participante.
7. El **SJR** genera un **Código de partida** que identifica de forma única a la **Partida** mientras se encuentre disponible.
8. El **SJR** asocia el **Código de partida** con la **Partida** creada.
9. El **SJR** establece la distribución inicial válida del tablero de Reversi.
10. El **SJR** establece la **Partida** en estado Esperando.
11. El **SJR** cierra la **GUI-MatchCreation**.
12. El **SJR** muestra la **GUI-WaitingForOpponent** mostrando el **Código de partida** y la opción para jugar contra el sistema
13. Después de cierta cantidad de tiempo, otro **Jugador** se conecta a la partida. (**FA-03)**
14. El **SJR** asigna la configuración inicial del tablero y el turno inicial.
15. El **SJR** establece la **Partida** en estado En curso.
16. El **SJR** deja de aceptar nuevas conexiones mediante el **Código de partida**.
17. El **SJR** muestra la GUI-Game.

#### Flujos alternos

**FA-01. Utilizar tiempo predeterminado**

1. El **Jugador** no modifica el tiempo por turno.
2. El **SJR** asigna 40 segundos por turno.
3. El flujo continúa en el paso 4 del FN.

**FA-02. Configuración de tiempo inválida**

1. El **SJR** muestra la **GUI-InvalidTurnTime** indicando que la configuración ingresada de tiempo no es válida y la opción cerrar.
2. El **Jugador** selecciona la opción para cerra la **GUI-InvalidTurnTime**.
3. El **SJR** cierra la **GUI-InvalidTurnTime.**
4. El flujo continúa en el paso 2 del FN.

**FA-03. Crear partida contra el SJR**

1. El **Jugador** selecciona jugar contra un oponente controlado por el **SJR**.
2. El **SJR** crea la **Partida** con ambos participantes.
3. El **SJR** asigna la configuración inicial del tablero y el turno inicial.
4. El **SJR** establece la **Partida** en estado En curso.
5. El **SJR** deja de aceptar conexiones mediante el **Código de partida.**
6. El **SJR** muestra la **GUI-Game**.
7. Termina el caso de uso.

**FA-04. El jugador cancela la creación**

1. El **Jugador** selecciona cancelar.
2. El **SJR** cierra la **GUI-MatchCreation.**
3. El **SJR** muestra la **GUI-MainMenu.**
4. Termina el caso de uso.

**FA-05. Jugador cancela búsqueda de oponente**

1. El **Jugador** selecciona cancelar.
2. El **SJR** invalida el **Código de partida**.
3. El **SJR** cierra la **GUI-WaitingForOpponent**.
4. El **SJR** muestra la **GUI-MainMenu**.
5. Termina el caso de uso.

#### Flujos de excepción

**FE-01. No se puede conectar con el servidor**

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed.**
3. El SJR cierra la **GUI-ServerConnectionFailed.**
4. Termina el caso de uso.

**FE-02. Error al crear la partida**

1. El **SJR** evita dejar una **Partida** parcialmente registrada.
2. El **SJR** muestra la **GUI-MatchCreationPersistenceError** indicando que no se pudo crear la partida y la opción cerrar.
3. El **Jugador** selecciona la opción para cerrar la **GUI-MatchCreationPersistenceError.**
4. El **SJR** cierra la **GUI-MatchCreationPersistenceError.**
5. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- Existe una nueva **Partida**.
- El tablero posee la configuración inicial válida.
- El **Jugador** creador se encuentra registrado como participante.
- La **Partida** queda Esperando o En curso según el tipo de oponente.
- La **Partida** posee un **Código de partida** válido que permite a otro participante localizarla directamente.

**En caso de fallo:**

- No queda una **Partida** parcialmente creada.

### CU-12 Mostrar información de partida

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** consulte la información y el estado correspondiente a una **Partida**.

#### Precondiciones

- El **Jugador** debe tener una sesión iniciada.
- Debe existir comunicación con el servidor.

#### Disparador

El **Jugador** selecciona una **Partida** para consultar su información.

#### Flujo normal

1. El **SJR** obtiene el identificador de la **Partida** seleccionada. (**FE-02)**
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
3. El **SJR** cierra la **GUI-MatchNotFound.**
4. Termina el caso de uso.

**FA-02. Partida aún no finalizada**

1. El **SJR** determina que todavía no existe un resultado definitivo.
2. El **SJR** muestra el estado actual sin resultado final.
3. El flujo continúa en el paso 10 del FN.

#### Flujos de excepción

**FE-01. No se puede conectar con el servidor**

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed.**
3. El SJR cierra la **GUI-ServerConnectionFailed.**
4. Termina el caso de uso.

**FE-02. Error al obtener la partida**

1. El **SJR** muestra la **GUI-MatchInformationRetrievalError** indicando que los datos de la partida seleccionada no pudieron ser recuperados y la opción cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-MatchInformationRetrievalError.**
3. El **SJR** cierra la **GUI-MatchInformationRetrievalError.**
4. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- El **Jugador** visualiza la información vigente o histórica de la **Partida**.

**En caso de fallo:**

- No se muestra el estado de la **Partida**.

### CU-13 Mostrar partidas disponibles

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** consulte las **Partidas** creadas por otros jugadores que aún se encuentran disponibles para unirse.

#### Precondiciones

- El **Jugador** debe tener una sesión iniciada.

#### Disparador

El **Jugador** selecciona la opción Unirse a una partida desde la GUI-MainMenu.

#### Flujo normal

1. El **SJR** consulta las **Partidas** en estado Esperando.
2. El **SJR** excluye aquellas que ya poseen dos participantes.
3. El **SJR** excluye las partidas contra un oponente controlado por el **SJR**.
4. El **SJR** muestra la GUI-AvailableMatches con las partidas disponibles. (**FA-01**)
5. El **Jugador** consulta la lista (la cual se actualiza automáticamente en tiempo real mediante notificaciones del servidor mientras permanezca abierta).
6. El **Jugador** puede seleccionar una **Partida** para iniciar CU-15 Unirse a partida.

#### Flujos alternos

**FA-01. No existen partidas disponibles**

1. El **SJR** muestra la GUI-AvailableMatches sin partidas y un mensaje indicando que actualmente no existen partidas disponibles con la opción para cerrar.
2. El **Jugador** puede esperar a que aparezcan nuevas partidas o cerrar la GUI.

**FA-02. El jugador cierra la lista**

1. El **Jugador** selecciona la opción para volver.
2. El **SJR** cierra la **GUI-AvailableMatches**.
3. El **SJR** muestra la **GUI-MainMenu**.
4. Termina el caso de uso.

#### Flujos de excepción

**FE-01. No se puede conectar con el servidor**

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed.**
3. El SJR cierra la **GUI-ServerConnectionFailed.**
4. Termina el caso de uso.

**FE-02. Error al consultar las partidas**

1. El **SJR** muestra la **GUI-AvailableMatchesRetrievalError** indicando que no pudo consultar las partidas disponibles y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-AvailableMatchesRetrievalError.**
3. El **SJR** cierra la **GUI-AvailableMatchesRetrievalError.**
4. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- El **Jugador** dispone de una lista actualizada de partidas a las que puede unirse.

**En caso de fallo:**

- No se muestra la lista de partidas.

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
3. El **Jugador creador** selecciona la opción para guardar. (**FA-04)**
4. El **SJR** verifica que la **Partida** continúe en estado Esperando. (**FA-01**)
5. El **SJR** verifica que el **Jugador** continúe siendo el creador. (**FA-02**)
6. El **SJR** valida la nueva configuración. (**FA-03**)
7. El **SJR** actualiza la configuración de la **Partida**. (**FE-02**)
8. El **SJR** muestra la **GUI-MatchSettingsModificationSuccessful** indicando que la configuración fue modificada exitosamente y la opción para cerrar.
9. El **Jugador** selecciona la opción para cerrar la **GUI-MatchSettingsModificationSuccessful**.
10. El **SJR** cierra la **GUI-MatchSettingsModificationSuccessful.**
11. El **SJR** muestra la **GUI-WaitingForOpponent**.

#### Flujos alternos

**FA-01. La partida ya comenzó**

1. El **SJR** muestra la **GUI-MatchAlreadyStarted** indicando que la partida ya comenzó y por tanto no puede editarse y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-MatchAlreadyStarted**
3. El **SJR** cierra la **GUI-MatchAlreadyStarted**.
4. Termina el caso de uso.

**FA-02. El jugador no es el creador**

1. El **SJR** muestra la **GUI-UnauthorizedMatchModification** indicando que no tiene autorización para modificar los ajustes de esta partida y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-UnauthorizedMatchModification.**
3. El **SJR** cierra la **GUI-UnauthorizedMatchModification.**
4. Termina el caso de uso.

**FA-03. Configuración inválida**

1. El **SJR** muestra la **GUI-InvalidTurnTime** indicando que el valor introducido para el tiempo no es válido y la opción cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-InvalidTurnTime**.
3. El **SJR** cierra la **GUI-InvalidTurnTime.**
4. El flujo continúa en el paso 2 del FN.

**FA-04. El jugador cancela**

1. El **Jugador** selecciona cancelar.
2. El **SJR** cierra la **GUI-MatchSettings**.
3. No se realizan cambios.
4. Termina el caso de uso.

#### Flujos de excepción

**FE-01. No se puede conectar con el servidor**

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed.**
3. El SJR cierra la **GUI-ServerConnectionFailed.**
4. Termina el caso de uso.

**FE-02. Error al actualizar la partida**

1. El **SJR** conserva la configuración anterior.
2. El **SJR** muestra la **GUI-MatchSettingsPersistenceError** indicando que no fue posible modificar la configuración de la partida y la opción para cerrar.
3. El **Jugador** selecciona la opción para cerrar la **GUI-MatchSettingsPersistenceError**.
4. El **SJR** cierra la **GUI-MatchSettingsPersistenceError**.
5. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- La **Partida** conserva la nueva configuración.
- Su estado y tablero permanecen sin modificaciones.

**En caso de fallo:**

- Se conserva la configuración anterior.

### CU-15 Unirse a partida

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** se incorpore como segundo participante de una **Partida** disponible.

#### Precondiciones

- El **Jugador** debe tener una sesión iniciada.
- Debe existir una **Partida** disponible a la cual se desea unir.

#### Disparador

El **Jugador** selecciona una **Partida** en la **GUI-AvailableMatches** o selecciona la opción Unirse mediante código.

#### Flujo normal

1. El jugador no selecciona Unirse mediante código (**FA-04)**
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
3. El **SJR** cierra la **GUI-MatchNoLongerAvailable.**
4. El flujo continúa en CU-13 Mostrar partidas disponibles.

**FA-02. El jugador intenta unirse a su propia partida**

1. El **SJR** muestra la **GUI-CannotJoinOwnMatch** indicando que no un jugador no puede unirse a su propia partida y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-CannotJoinOwnMatch.**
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
6. El **SJR** busca una **Partida** disponible asociada al código proporcionado. (**FA-06**)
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

#### Flujos de excepción

**FE-01. No se puede conectar con el servidor**

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed.**
3. El SJR cierra la **GUI-ServerConnectionFailed.**
4. Termina el caso de uso.

**FE-02. Error al registrar al segundo participante**

1. El **SJR** evita modificar parcialmente la **Partida**.
2. El **SJR** muestra la **GUI-JoinMatchPersistenceError** indicando que no fue posible unirse a la partida y la opción cerrar.
3. El **Jugador** selecciona la opción para cerrar la **GUI-JoinMatchPersistenceError.**
4. El **SJR** cierra la **GUI-JoinMatchPersistenceError.**
5. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- La **Partida** posee exactamente dos participantes.
- La **Partida** se encuentra En curso.
- Existe un turno inicial definido.
- El **Código de partida** deja de permitir el ingreso de nuevos participantes.
- Si participa un **Invitado**, este conserva las restricciones propias de su sesión temporal.

**En caso de fallo:**

- El **Jugador** no queda parcialmente asociado a la **Partida**.
- La disponibilidad del código no cambia como consecuencia de un intento fallido.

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

Comienza el turno del **Jugador** en la GUI-Game.

#### Flujo normal

1. El **SJR** determina las posiciones válidas disponibles para el **Jugador**. (**FA-02**)
2. El **SJR** identifica visualmente las posiciones válidas en el tablero.
3. El **SJR** inicia el temporizador del turno utilizando el tiempo configurado para la **Partida**. (**FA-03**) (**FA-04**)
4. El **Jugador** selecciona una posición del tablero.
5. El **SJR** comprueba que la posición continúe siendo válida. (**FA-01**)
6. El **SJR** determina las fichas que deben cambiar conforme a las reglas de Reversi.
7. El **SJR** crea el registro del **Movimiento**, indicando que fue realizado por el **Jugador**. (**FE-02**)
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
5. El **SJR** actualiza la GUI-Game.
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
10. El **SJR** actualiza la GUI-Game.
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
6. El **SJR** muestra la GUI-MatchResult con el resultado definitivo.
7. Termina el caso de uso.

#### Flujos de excepción

**FE-01. Se pierde la conexión con el servidor antes de registrar el movimiento**

1. El **SJR** no considera confirmado el movimiento.
2. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
3. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed.**
4. El SJR cierra la **GUI-ServerConnectionFailed.**
5. El estado persistido de la **Partida** permanece en el último movimiento confirmado.
6. Termina el caso de uso.

**FE-02. Error al registrar el movimiento o actualizar el tablero**

1. El **SJR** evita almacenar un **Movimiento** sin su correspondiente actualización de estado.
2. El **SJR** conserva el último estado válido de la **Partida**.
3. El **SJR** muestra la **GUI-MovementPersistenceError** indicando que no se pudo registrar el movimiento ni actualizar el tablero y la opción cerrar.
4. El **Jugador** selecciona la opción para cerrar la **GUI-MovementPersistenceError.**
5. El **SJR** cierra la **GUI-MovementPersistenceError.**
6. Termina el caso de uso.

**FE-03. Error al registrar el resultado de una partida finalizada**

1. El **SJR** muestra la **GUI-MatchResultPersistenceError** indicando que no se pudo guardar el resultado de la partida y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-MatchResultPersistenceError.**
3. El **SJR** cierra la **GUI-MatchResultPersistenceError.**
4. El **SJR** evita aceptar nuevos movimientos hasta resolver el estado persistente de la **Partida**.
5. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito con continuación de la partida:**

- Existe un nuevo **Movimiento** válido registrado.
- El tablero corresponde al movimiento realizado.
- La cantidad de fichas se encuentra actualizada.
- El turno siguiente ha sido determinado correctamente.

**En caso de éxito con finalización:**

- La **Partida** se encuentra Finalizada.
- Existe un resultado definitivo y un motivo de finalización.
- No se permiten movimientos posteriores.

**En caso de fallo:**

- El estado persistente de la **Partida** permanece en el último estado válido confirmado.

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
9. El **SJR** muestra la **GUI-MatchResult** indicando el ganador de la partida y la opción para cerrar.
10. El **Jugador** selecciona la opción para cerrar la **GUI-MatchResult.**
11. El **SJR** cierra la **GUI-MatchResult.**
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

#### Flujos de excepción

**FE-01. No se puede conectar con el servidor**

1. El **SJR** no confirma el abandono.
2. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
3. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed.**
4. El SJR cierra la **GUI-ServerConnectionFailed.**
5. Termina el caso de uso.

**FE-02. Error al registrar la finalización**

1. El **SJR** muestra la **GUI-MatchResultPersistenceError** indicando que ocurrió un error al registrar la finalización de la **Partida** y con la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-MatchResultPersistenceError.**
3. El **SJR** cierra la **GUI-MatchResultPersistenceError.**
4. El **SJR** evita registrar un resultado parcial.
5. Termina el caso de uso.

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

- El **Jugador** debe tener una sesión iniciada.

#### Disparador

El **Jugador** selecciona la opción para el historial de partidas en la **GUI-MainMenu**.

#### Flujo normal

1. El **SJR** consulta las **Partidas** asociadas al **Jugador**. (**FE-01) (FE-02)**
2. El **SJR** obtiene para cada partida el oponente, fecha, estado, resultado, puntaje final y motivo de finalización cuando corresponda.
3. El **SJR** ordena las partidas de la más reciente a la más antigua.
4. El **SJR** muestra la **GUI-MatchHistory**. (**FA-01**)
5. El **Jugador** consulta el historial.
6. El **Jugador** puede seleccionar una partida para iniciar CU-12 Mostrar información de partida.
7. El **Jugador** cierra la **GUI-MatchHistory**.

#### Flujos alternos

**FA-01. El jugador no posee partidas**

1. El **SJR** muestra la **GUI-MatchHistory** sin registros y un mensaje informativo indicando que no se tienen partidas registradas y con la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-MatchHistory**.
3. El **SJR** cierra la **GUI-MatchHistory.**
4. Termina el caso de uso.

#### Flujos de excepción

**FE-01. Error de conexión**

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed.**
3. El SJR cierra la **GUI-ServerConnectionFailed.**
4. Termina el caso de uso.

**FE-02. Error al consultar el historial**

1. El **SJR** muestra la **GUI-MatchHistoryRetrievalError** indicando que no fue posible consultar los datos del historial de partidas y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-MatchHistoryRetrievalError.**
3. El **SJR** cierra la **GUI-MatchHistoryRetrievalError**.
4. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- El **Jugador** visualiza las partidas registradas en su historial.

**En caso de fallo:**

- No se muestra ninguna **Partida**.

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
4. El **SJR** obtiene para cada movimiento el jugador, posición, fecha y hora, fichas afectadas y origen manual o automático (agrupando en *automático* tanto movimientos por vencimiento de turno como los realizados por el sistema, sin distinción en la vista).
5. El **SJR** muestra la **GUI-MovementHistory** con la información de los **Movimientos** y la opción para cerrar. (**FA-01**)
6. El **Jugador** consulta la información.
7. El **Jugador** selecciona la opción para cerrar la **GUI-MovementHistory**.
8. El **SJR** cierra la **GUI-MovementHistory.**

#### Flujos alternos

-

#### Flujos de excepción

**FE-01. Error de conexión**

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed.**
3. El SJR cierra la **GUI-ServerConnectionFailed.**
4. Termina el caso de uso.

**FE-02. Error al recuperar los movimientos**

1. El **SJR** muestra la **GUI-MovementHistoryRetrievalError** indicando que ocurrió un error al recuperar el historial de **Movimientos** de la **Partida** y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-MovementHistoryRetrievalError.**
3. El **SJR** cierra la **GUI-MovementHistoryRetrievalError**.
4. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- El **Jugador** visualiza el historial ordenado de movimientos.

**En caso de fallo:**

- Ningún **Movimiento** es mostrado.

### CU-20 Consultar instrucciones

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** consulte las instrucciones y reglas de Reversi disponibles en el idioma configurado.

#### Precondiciones

- El **SJR** debe disponer de los recursos de instrucciones correspondientes.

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

1. El **Jugador** selecciona el botón de instrucciones desde la GUI-Game.
2. El **SJR** muestra la GUI-Instructions sobre el contexto de la partida.
3. Después de cerrarla, el **SJR** vuelve a mostrar la GUI-Game.

**FA-02. Consulta desde una pantalla distinta**

1. El **SJR** conserva la pantalla desde la cual fueron abiertas las instrucciones.
2. Al cerrar la GUI-Instructions, vuelve a mostrarla.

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

- El **Jugador** debe tener una sesión iniciada.
- La **Cuenta** destinataria debe encontrarse activa.

#### Disparador

El **Jugador** selecciona la opción para agregar amigo desde el perfil de otro **Jugador, GUI-AccountInformation**.

El **Jugador** selecciona la opción para enviar solicitud desde la **GUI-AddFriends.**

#### Flujo normal

1. El **SJR** identifica al **Jugador** solicitante y al destinatario.
2. El **SJR** verifica que no correspondan a la misma **Cuenta**. (**FA-01**)
3. El **SJR** comprueba que no exista una relación de amistad aceptada entre ambos. (**FA-02**)
4. El **SJR** comprueba que no exista una solicitud pendiente equivalente. (**FA-03**)
5. El **SJR** crea una **Solicitud de amistad** en estado Pendiente. (**FE-02**)
6. El **SJR** muestra la **GUI-FriendRequestSent** indicando que se envió la solicitud de amistad al jugador con la opción para cerrar.
7. El **Jugador** selecciona la opción para cerrar la **GUI-FriendRequestSent.**
8. El **SJR** cierra la **GUI-FriendRequestSent**.

#### Flujos alternos

**FA-01. El jugador intenta agregarse a sí mismo**

1. El **SJR** muestra la **GUI-CannotAddYourself** indicando que no puedes enviarte una solicitud de amistad a tí mismo y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-CannotAddYourself.**
3. El **SJR** cierra la **GUI-CannotAddYourself.**
4. Termina el caso de uso.

**FA-02. Los jugadores ya son amigos**

1. El **SJR** muestra la **GUI-FriendshipAlreadyExists** indicando que los jugadores ya son amigos y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-FriendshipAlreadyExists.**
3. El **SJR** cierra la **GUI-FriendshipAlreadyExists.**
4. Termina el caso de uso.

**FA-03. Ya existe una solicitud pendiente**

1. El **SJR** muestra la **GUI-FriendRequestAlreadyPending** indicando que ya existe una solicitud pendiente y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-FriendshipAlreadyExists.**
3. El **SJR** cierra la **GUI-FriendshipAlreadyExists.**
4. Termina el caso de uso.

**FA-04. La cuenta destinataria dejó de estar disponible**

1. El **SJR** muestra la **GUI-AccountNotAvailable** indicando que la cuenta seleccionada ya no está disponible y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-FriendshipAlreadyExists.**
3. El **SJR** cierra la **GUI-FriendshipAlreadyExists.**
4. Termina el caso de uso.

#### Flujos de excepción

**FE-01. Error de conexión**

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed.**
3. El SJR cierra la **GUI-ServerConnectionFailed.**
4. Termina el caso de uso.

**FE-02. Error al registrar la solicitud**

1. El **SJR** muestra la **GUI-FriendRequestPersistenceError** indicando que no se pudo registrar la solicitud de amistad y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar **GUI-FriendRequestPersistenceError.**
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

- El **Jugador** debe tener una sesión iniciada.

#### Disparador

El **Jugador** selecciona la opción para ver solicitudes de amistad en la **GUI-MainMenu**.

#### Flujo normal

1. El **SJR** consulta las solicitudes dirigidas al **Jugador**.
2. El **SJR** selecciona únicamente aquellas en estado Pendiente.
3. El **SJR** obtiene el jugador solicitante y la fecha de cada solicitud.
4. El **SJR** muestra la **GUI-FriendRequests.** (**FA-01**)
5. El **Jugador** consulta las solicitudes.
6. El **Jugador** puede seleccionar una para iniciar CU-23 Responder solicitud de amistad.

#### Flujos alternos

**FA-01. No existen solicitudes pendientes**

1. El **SJR** muestra la GUI-FriendRequests indicando que no existen solicitudes pendientes.
2. El **Jugador** cierra la GUI.
3. Termina el caso de uso.

#### Flujos de excepción

**FE-01. Error de conexión**

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed.**
3. El SJR cierra la **GUI-ServerConnectionFailed.**
4. Termina el caso de uso.

**FE-02. Error al consultar las solicitudes**

1. El **SJR** muestra la **GUI-FriendRequestsRetrievalError** indicando que ocurrió un error al consultar las solicitudes y con la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-FriendRequestsRetrievalError.**
3. El **SJR** cierra la **GUI-FriendRequestsRetrievalError**.
4. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- El **Jugador** visualiza sus solicitudes Pendientes.

**En caso de fallo:**

- Ninguna solicitud es mostrada.

### CU-23 Responder solicitud de amistad

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que el **Jugador** destinatario acepte o rechace una solicitud de amistad pendiente.

#### Precondiciones

- El **Jugador** debe tener una sesión iniciada.
- Debe existir una solicitud Pendiente dirigida al **Jugador**.

#### Disparador

El **Jugador** selecciona una solicitud desde la **GUI-FriendRequests**.

#### Flujo normal

1. El **SJR** muestra la información de la solicitud y las opciones Aceptar y Rechazar.
2. El **Jugador** selecciona Aceptar. (**FA-01**)
3. El **SJR** verifica que la solicitud continúe en estado Pendiente. (**FA-02**)
4. El **SJR** verifica que el **Jugador** sea su destinatario. (**FA-03**)
5. El **SJR** cambia el estado de la solicitud a Aceptada. (**FE-02**)
6. El **SJR** establece la relación de amistad entre ambos jugadores.
7. El **SJR** muestra la **GUI-FriendRequestAccepted** indicando que la solicitud de amistad fue aceptada de manera exitosa y la opción para cerrar.
8. El **Jugador** selecciona la opción parar cerrar la **GUI-FriendRequestAccepted**.
9. El **SJR** cierra la **GUI-FriendRequestAccepted.**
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
2. El **Jugador** selecciona la opción para cerrar la **GUI-FriendRequestAlreadyProcessed.**
3. El **SJR** cierra la **GUI-FriendRequestAlreadyProcessed.**
4. El **SJR** actualiza la lista de solicitudes.
5. Termina el caso de uso.

**FA-03. El jugador no es el destinatario**

1. El **SJR** rechaza la operación.
2. El **SJR** muestra la **GUI-UnauthorizedFriendRequestModification** indicando que la solicitud no está asociada al **Jugador** y la opción para cerrar.
3. El **Jugador** selecciona la opción para cerrar la **GUI-UnauthorizedFriendRequestModification.**
4. Termina el caso de uso.

**FA-04. El jugador cancela**

1. El **Jugador** cierra la información de la solicitud.
2. No se modifica su estado.
3. Termina el caso de uso.

#### Flujos de excepción

**FE-01. Error de conexión**

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed.**
3. El SJR cierra la **GUI-ServerConnectionFailed.**
4. Termina el caso de uso.

**FE-02. Error al actualizar la solicitud**

1. El **SJR** conserva su estado anterior.
2. El **SJR** muestra la **GUI-FriendRequestPersistenceError** indicando que ocurrió un error al actualizar el estado de la solicitud y la opción cerrar.
3. El **Jugador** selecciona la opción para cerrar la **GUI-FriendRequestPersistenceError.**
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

- La solicitud conserva su estado anterior.

### CU-24 Mostrar amigos

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** consulte la lista de jugadores con los que mantiene una relación de amistad aceptada.

#### Precondiciones

- El **Jugador** debe tener una sesión iniciada.

#### Disparador

El **Jugador** selecciona la opción Amigos en la **GUI-MainMenu**.

#### Flujo normal

1. El **SJR** consulta las relaciones de amistad del **Jugador**. (**FE-01)** (**FE-02)**
2. El **SJR** selecciona únicamente las relaciones aceptadas y válidas.
3. El **SJR** obtiene el nombre de usuario, foto de perfil e información pública necesaria de cada amigo.
4. El **SJR** muestra la **GUI-Friends** con la lista de amigos. (**FA-01**)
5. El **Jugador** consulta su lista de amigos.
6. El **Jugador** puede seleccionar un amigo para consultar su perfil o iniciar CU-25 Eliminar amigo.

#### Flujos alternos

**FA-01. El jugador no tiene amigos**

1. El **SJR** muestra la **GUI-Friends** sin registros y un mensaje informativo indicando que no hay amigos aún y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-Friends.**
3. El **SJR** cierra la **GUI-Friends.**
4. Termina el caso de uso.

#### Flujos de excepción

**FE-01. Error de conexión**

1. El SJR muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El Jugador selecciona la opción para cerrar la **GUI-ServerConnectionFailed.**
3. El SJR cierra la **GUI-ServerConnectionFailed.**
4. Termina el caso de uso.

**FE-02. Error al consultar las amistades**

1. El **SJR** muestra la **GUI-FriendsRetrievalError** indicando que ocurrió un error al consultar las amistades del **Jugador** y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-FriendsRetrievalError.**
3. El **SJR** cierra la **GUI-FriendsRetrievalError**.
4. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- El **Jugador** visualiza sus amistades válidas.

**En caso de fallo:**

- No se muestra ninguna relación.

### CU-25 Eliminar amigo

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** termine una relación de amistad existente con otro **Jugador**.

#### Precondiciones

- El **Jugador** debe tener una sesión iniciada.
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
8. El **Jugador** selecciona la opción para cerrar la **GUI-FriendRemoved.**
9. El **SJR** cierra la **GUI-FriendRemoved.**
10. El **SJR** actualiza la **GUI-Friends.**

#### Flujos alternos

**FA-01. El jugador cancela**

1. El **Jugador** selecciona cancelar.
2. El **SJR** cierra la **GUI-RemoveFriendConfirmation.**
3. La relación permanece activa.
4. Termina el caso de uso.

**FA-02. La relación ya no existe**

1. El **SJR** muestra la **GUI-FriendshipNotFound** con un mensaje informativo indicando que no se encontró la relación de amistad y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-FiendshipNotFound**.
3. El **SJR** cierra la **GUI-FriendshipNotFound**.
4. El **SJR** actualiza la lista de amigos.
5. Termina el caso de uso.

#### Flujos de excepción

**FE-01. Error de conexión**

1. El **SJR** muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-ServerConnectionFailed.**
3. El **SJR** cierra la **GUI-ServerConnectionFailed.**
4. Termina el caso de uso.

**FE-02. Error al eliminar la relación**

1. El **SJR** conserva la amistad.
2. El **SJR** muestra la **GUI-FriendRemovalPersistenceError** indicando que ocurrió un error al eliminar la amistad y la opción cerrar.
3. El **Jugador** selecciona la opción para cerrar la **GUI-FriendRemovalPersistenceError.**
4. El **SJR** cierra la **GUI-FriendRemovalPersistenceError**.
5. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- Los jugadores dejan de mantener una relación de amistad activa.
- El historial de partidas y mensajes no es eliminado.

**En caso de fallo:**

- La relación permanece sin modificaciones.

### CU-26 Enviar mensaje

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** envíe un mensaje dentro de una conversación autorizada, aplicando las reglas de moderación definidas por el **SJR**.

#### Precondiciones

- El **Jugador** debe tener una sesión iniciada.
- El **Jugador** debe tener autorización para participar en la conversación.
- Debe existir comunicación entre el cliente y el servidor.

#### Disparador

El **Jugador** escribe un mensaje en la **GUI-Chat** y selecciona la opción para enviarlo.

#### Flujo normal

1. El **SJR** obtiene el contenido escrito por el **Jugador**.
2. El **SJR** verifica que el contenido no se encuentre vacío. (**FA-01**)
3. El **SJR** verifica que el **Jugador** continúe autorizado para participar en la conversación. (**FA-02**)
4. El **SJR** consulta si el **Jugador** posee un **Muteo** vigente. (**FA-03**)
5. El **SJR** analiza el contenido utilizando las reglas de moderación correspondientes a los idiomas soportados. (**FA-04**)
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
4. El **SJR** cierra la **GUI-EmptyMessageNotAllowed.**
5. Termina el caso de uso.

**FA-02. Jugador no autorizado para la conversación**

1. El **SJR** rechaza el envío.
2. El **SJR** muestra la **GUI-UnauthorizedChatAccess** indicando que el **Jugador** no está autorizado para hablar en la conversación y la opción cerrar.
3. El **Jugador** selecciona la opción para cerrar la **GUI-UnauthorizedChatAccess.**
4. El **SJR** cierra la **GUI-UnauthorizedChatAccess.**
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
5. El **SJR** determina la medida aplicable conforme a la política de moderación. (**FA-05**)
6. El **SJR** muestra la **GUI-MessageBlocked** indicando que el contenido no puede enviarse por contener contenido prohibido y la opción cerrar.
7. El **Jugador** selecciona la opción para cerrar la **GUI-MessageBlocked.**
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

#### Flujos de excepción

**FE-01. No se puede conectar con el servidor**

1. El **SJR** no considera enviado el **Mensaje**.
2. El **SJR** muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
3. El **Jugador** selecciona la opción para cerrar la **GUI-ServerConnectionFailed.**
4. El **SJR** cierra la **GUI-ServerConnectionFailed.**
5. Termina el caso de uso.

**FE-02. Error al almacenar el mensaje**

1. El **SJR** no muestra el mensaje como enviado.
2. El **SJR** muestra la **GUI-MessagePersistenceError** indicando que ocurrió un error al almacenar el mensaje y la opción cerrar.
3. El **Jugador** selecciona la opción para cerrar la **GUI-MessagePersistenceError.**
4. El **SJR** cierra la **GUI-MessagePersistenceError.**
5. Termina el caso de uso.

**FE-03. Error al registrar la infracción**

1. El **SJR** no permite enviar el contenido detectado como prohibido.
2. El **SJR** muestra la **GUI-ModerationPersistenceError** indicando que ocurrió un error al registrar la infracción y la opción cerrar.
3. El **Jugador** selecciona la opción para cerrar la **GUI-ModerationPersistenceError.**
4. El **SJR** cierra la **GUI-ModerationPersistenceError**.
5. Termina el caso de uso.

**FE-04. Error al registrar el muteo**

1. El **SJR** conserva la infracción registrada cuando corresponda.
2. El **SJR** no informa que el muteo fue aplicado si no pudo persistirse correctamente.
3. El **SJR** muestra la **GUI-MutePersistenceError** indicando que ocurrió un error al registrar el muteo del **Jugador** y la opción cerrar**.**
4. El **Jugador** selecciona la opción para cerrar la **GUI-ModerationPersistenceError.**
5. El **SJR** cierra la **GUI-ModerationPersistenceError.**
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

- No se muestra como enviado un **Mensaje** que no haya sido almacenado correctamente.
- No se considera aplicado un **Muteo** que no haya sido persistido.

### CU-27 Leer mensajes

#### Actor principal

**Jugador**.

#### Objetivo

Permitir que un **Jugador** autorizado consulte los mensajes pertenecientes a una conversación.

#### Precondiciones

- El **Jugador** debe tener una sesión iniciada.
- El **Jugador** debe estar autorizado para consultar la conversación.

#### Disparador

El **Jugador** abre la **GUI-Chat** correspondiente a una conversación.

#### Flujo normal

1. El **SJR** identifica la conversación solicitada.
2. El **SJR** verifica que el **Jugador** tenga autorización para consultarla. (**FA-01**)
3. El **SJR** consulta los **Mensajes** pertenecientes a la conversación.
4. El **SJR** obtiene el emisor, contenido, fecha y hora de cada mensaje.
5. El **SJR** ordena los mensajes cronológicamente.
6. El **SJR** muestra los mensajes en la GUI-Chat. (**FA-02**)
7. El **Jugador** consulta los mensajes.
8. Mientras la GUI-Chat permanezca abierta, el **SJR** incorpora los nuevos mensajes autorizados que sean recibidos. (**FA-03**)

#### Flujos alternos

**FA-01. Jugador no autorizado**

1. El **SJR** rechaza la consulta.
2. El **SJR** muestra la **GUI-UnauthorizedChatAccess** indicando que el **Jugador** no está autorizado para leer la conversación y la opción cerrar.
3. El **Jugador** selecciona la opción para cerrar la **GUI-UnauthorizedChatAccess.**
4. El **SJR** cierra la **GUI-UnauthorizedChatAccess.**
5. Termina el caso de uso.

**FA-02. Conversación sin mensajes**

1. El **SJR** muestra la **GUI-Chat** sin mensajes históricos.
2. El **Jugador** puede permanecer en la conversación o cerrarla.

**FA-03. Se recibe un nuevo mensaje mientras el chat está abierto**

1. El **SJR** recibe el nuevo **Mensaje**.
2. El **SJR** lo agrega respetando el orden cronológico.
3. El flujo continúa en el paso 7 del FN.

#### Flujos de excepción

**FE-01. No se puede conectar con el servidor**

1. El **SJR** muestra la **GUI-ServerConnectionFailed** indicando que no se pudo establecer comunicación con el servidor y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-ServerConnectionFailed.**
3. El **SJR** cierra la **GUI-ServerConnectionFailed.**
4. Termina el caso de uso.

**FE-02. Error al obtener los mensajes**

1. El **SJR** muestra la **GUI-MessageRetrievalError** indicando que ocurrió un error al obtener los mensajes de la conversación y la opción para cerrar.
2. El **Jugador** selecciona la opción para cerrar la **GUI-MessageRetrievalError.**
3. El **SJR** cierra la **GUI-MessageRetrievalError**.
4. El **SJR** no presenta información incompleta como si correspondiera al historial completo.
5. Termina el caso de uso.

#### Postcondiciones

**En caso de éxito:**

- El **Jugador** visualiza los mensajes autorizados en orden cronológico.

**En caso de fallo:**

- Ningún **Mensaje** es mostrado.

### CU-28 Entrar como invitado

#### Actor principal

**Invitado**.

#### Objetivo

Permitir que un **Invitado** acceda a las funcionalidades de juego sin crear una **Cuenta**, utilizando un nombre temporal identificado mediante un prefijo reservado y aceptando las restricciones correspondientes al modo invitado.

#### Precondiciones

- El **Invitado** no debe tener una sesión de **Cuenta** iniciada.
- El **SJR** debe encontrarse en la **GUI-MainMenu**.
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
10. El **SJR** configura la sesión para impedir el acceso a las funcionalidades de estadísticas persistentes, chat y amistades.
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
3. El **SJR** muestra la **GUI-MainMenu** sin iniciar una sesión de invitado.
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
- El nombre visible del **Invitado** contiene el prefijo reservado `Guest-`.
- No se crea una **Cuenta** en la base de datos.
- No se almacenan estadísticas asociadas al **Invitado**.
- Las funcionalidades de chat y amistades permanecen deshabilitadas para el **Invitado**.
- El **Invitado** puede acceder a las funcionalidades de juego permitidas.

**En caso de fallo o cancelación:**

- No existe una sesión temporal de **Invitado** activa.
- No se crea ningún registro de **Cuenta**.

---

## 3.4 Modelo de dominio y base de datos
![Dominio](Documentación/Dominio.png)

![EntityDesignerDiagram](Documentación/EntityDesignerDiagram.bmp)

---

## 3.5 Prototipos de interfaz e internacionalización

Los 32 prototipos de análisis CRUD iniciales se encuentran en [PRIMERA ENTREGA PROYECTO.md](PRIMERA%20ENTREGA%20PROYECTO.md#L10-L1100). Las evidencias de interfaz final implementada en WPF, comparando `es-MX` y `en-US` en 18 vistas (inicio de sesión, verificación, registro, restablecimiento, invitado, menú principal, creación y sala de espera, tablero, confirmación de abandono, partidas disponibles, espectador, historial/repetición, perfil, cambio de usuario/contraseña, opciones, reglas y amigos) junto con las pruebas de internacionalización `CP-INT-01` a `CP-INT-06`, se documentan en [SEGUNDA ENTREGA PROYECTO.md](SEGUNDA%20ENTREGA%20PROYECTO.md).

---

## 3.6 Arquitectura y justificación de frameworks y tecnologías

El sistema sigue una arquitectura en capas con inversión de dependencias para persistencia y adaptadores de frontera (ver [ServerStructure.md](../ServerStructure.md) y [Documento de Arquitectura de Software.md](../Design%20Project/Documento%20de%20Arquitectura%20de%20Software.md)), separando `Host`, `ServiceApi`, `Contracts`, `Application`, `Domain` y `Persistence` en el servidor, y `Presentation`, `Communication` y utilidades de validación ligera en el cliente (véase el diagrama de despliegue en la **Figura A.1**).

### Justificación de frameworks y restricciones tecnológicas

| Tecnología / Framework | Restricción | Justificación en el proyecto |
| --- | --- | --- |
| **.NET Framework 4.7.2 / C# 10.0** | `RES-TEC-03` | Plataforma estable en Windows con soporte nativo y maduro tanto para WPF como para WCF completo (incluyendo `NetTcpBinding` dúplex), evitando incompatibilidades de migración hacia WCF en .NET Core. |
| **Windows Presentation Foundation (WPF)** | `RES-TEC-03` | Permite interfaces de escritorio ricas con enlace de datos, patrón MVVM (`ADR-009`), estilos reutilizables y cambio dinámico de diccionarios de recursos (`DynamicResource`) para internacionalización en tiempo real (`es-MX` / `en-US`). |
| **Windows Communication Foundation (WCF)** | `RES-TEC-02` | Cumple la restricción de comunicación remota mediante contratos explícitos (`ServiceContract`, `DataContract`, `FaultContract` en 9 servicios descritos en [WcfIntegrationContracts.md](../WcfIntegrationContracts.md)) y soporte nativo de callbacks dúplex sobre `NetTcpBinding` (`ADR-003`) para notificar jugadas, cambios en sala y chat en tiempo real. |
| **Entity Framework 6 (EF6)** | `RES-TEC-01` | ORM maduro sobre .NET Framework 4.7.2 que encapsula el acceso relacional dentro de `ReversiGameSystem.Server.Persistence` sin filtrar entidades de BD hacia `Domain` ni `Application`, manteniendo repositorios desacoplados mediante interfaces. |
| **Microsoft SQL Server** | `RES-TEC-04` | Motor relacional transaccional adecuado para garantizar integridad referencial (3FN), concurrencia y persistencia durable de cuentas, partidas, historial y registros de moderación. |
| **MSTest (`4.5.3`)** | Estándar de pruebas | Framework integrado con Visual Studio y `dotnet test` / `Microsoft.NET.Test.Sdk` (`18.12.0`), utilizado de forma uniforme en `Client.Tests` y `Server.Tests` con soporte de `[DataTestMethod]` y `[TestCategory]`. |
| **Serilog + `Microsoft.Extensions.Logging`** | Observabilidad | Permite bitácora estructurada rotativa en archivo (`server-.log`) y consola con formateadores personalizados (`SafeFileFormatter`, `SafeConsoleFormatter`) que sanitizan datos sensibles antes de escribirlos. |

---

## 3.7 Documentación del código y estándar de desarrollo

El estándar de codificación vigente se encuentra en [CSharp Video Game Development Standard.md](../Coding%20Standard/CSharp%20Video%20Game%20Development%20Standard.md) y su protocolo de modificación en [StandardChangeProtocol.md](../Coding%20Standard/StandardChangeProtocol.md). Entre las reglas principales verificadas en el proyecto destacan:

- **Guardas, validación en constructores con `ArgumentException` y principio DRY (Secciones 4.3, 4.10, 5.4, 5.6, 5.11 y 6.2):** Los constructores y puntos de entrada públicos validan precondiciones mediante cláusulas de guarda de retorno temprano (`ArgumentNullException` para `null`, `ArgumentException` para valores inválidos no nulos y `ArgumentOutOfRangeException` para límites numéricos), usando siempre `nameof(parámetro)`. Los umbrales y prefijos de dominio (por ejemplo, `MinimumKeyLengthBytes = 32` en `VerificationCodeProtector` o `DefaultReferencePrefix` en `PlayerImageRepository`) se definen mediante constantes nombradas para evitar literales mágicos y respetar DRY. La incorporación explícita de una regla dedicada a guardas con `ArgumentException` y constantes asociadas en el estándar queda pendiente de aprobación por el equipo.
- **Documentación solo en API pública (Secciones 7.3 y 7.4):** Los comentarios XML (`///`) se reservan para contratos, interfaces y miembros públicos de API; se evitan comentarios redundantes o de relleno (`// Arrange`, `// Act`, `// Assert`).
- **Agrupamiento semántico de parámetros (Sección 5.8):** Se limita a un máximo de 3 parámetros primitivos; grupos cohesivos de datos se encapsulan en objetos/contratos semánticos.
- **No enmascaramiento de excepciones (Secciones 6.1, 6.2 y 6.6):** Se prohíben los bloques `catch (Exception) {}` vacíos. El cliente recibe mensajes comprensibles y seguros (`FaultContract` / estados explícitos), mientras que la bitácora registra el detalle técnico sanitizado sin revelar secretos ni credenciales.

---

# Pruebas

## 4.1 Estrategia de pruebas

Las directrices de prueba se definen en [TestingGuidelines.md](../TestingGuidelines.md) y en la Sección 9 del estándar. Ambas soluciones de prueba (`ReversiGameSystem.Client.Tests` y `ReversiGameSystem.Server.Tests`) apuntan a `net472` con `MSTest 4.5.3` y dobles manuales (`Stub`/`Fake`).

**Inventario observado en el repositorio:**
- `ReversiGameSystem.Client.Tests`: 70 archivos `.cs`, **434** métodos `[TestMethod]`/`[DataTestMethod]` (80 `[DataRow]`).
- `ReversiGameSystem.Server.Tests`: 208 archivos `.cs`, **1,045** métodos `[TestMethod]`/`[DataTestMethod]` (362 `[DataRow]`).
- **Total:** **1,479** casos de prueba automatizados registrados en código.

---

## 4.2 Casos de prueba principales

A continuación se documentan los casos de prueba principales que cubren flujos normales, al menos tres flujos alternos por caso y los flujos de excepción. El catálogo completo de pruebas se integrará en el anexo independiente correspondiente.

### `CP-01`: Registro y verificación de cuenta (`CU-01` / `RF-JUG-03`, `RF-JUG-07`)

| Campo | Detalle |
| --- | --- |
| **Precondiciones** | Servidor y SQL Server activos; servicio de correo accesible (o stub en pruebas); no existe una cuenta previa con el correo/usuario ingresado. |
| **Flujo normal** | 1. El jugador ingresa nombre de usuario, correo válido y contraseña robusta.<br>2. El servidor valida formato, genera código temporal protegido con HMAC-SHA256 y envía el correo.<br>3. El jugador ingresa el código recibido.<br>4. El servidor verifica el digest en tiempo constante, genera hash PBKDF2-SHA256 de la contraseña y persiste la cuenta. |
| **Flujos alternos** | **FA-1:** El jugador solicita reenvío del código tras expirar el anterior.<br>**FA-2:** El jugador cambia el idioma de la interfaz (`es-MX` ↔ `en-US`) durante el flujo de registro.<br>**FA-3:** El jugador cancela la verificación antes de completar el registro (la cuenta no queda activada). |
| **Flujos de excepción** | **FE-1:** Contraseña débil o fuera de política → rechazo explícito de validación antes de persistir.<br>**FE-2:** Correo o nombre de usuario duplicado → estado de conflicto sin sobrescribir la cuenta existente.<br>**FE-3:** Datos con longitud excesiva / truncos → validación de longitud máxima antes de llegar a SQL Server.<br>**FE-4:** Servicio SMTP caído o timeout (>5 s) → fallo controlado sin bloquear el servidor (`ADR-014`).<br>**FE-5:** Código de verificación incorrecto o expirado → rechazo explícito sin activar cuenta. |
| **Postcondiciones** | Cuenta persistida con hash PBKDF2-SHA256 y preferencias iniciales (`SupportedLocale`). |
| **Resultado esperado** | Cuenta creada y lista para autenticación; cualquier entrada inválida o fallo externo se informa de manera segura. |
| **Resultado obtenido** | `[Pendiente de registro de corrida manual final; cubierto parcialmente por pruebas unitarias en Server.Tests]` |

### `CP-02`: Inicio de sesión y modo invitado (`CU-02`, `CU-28` / `RF-JUG-01`, `RF-JUG-04`)

| Campo | Detalle |
| --- | --- |
| **Precondiciones** | Servidor activo; cliente conectado mediante WCF `NetTcpBinding`. |
| **Flujo normal** | 1. El jugador ingresa credenciales válidas.<br>2. El servidor verifica el hash con comparación en tiempo constante (`FixedTimeEquals`) y emite `AuthenticatedSession`.<br>3. El cliente navega al menú principal. |
| **Flujos alternos** | **FA-1:** Acceso como invitado (`GuestSession`) sin credenciales.<br>**FA-2:** Autenticación de dos factores cuando está habilitada (`RF-JUG-09`).<br>**FA-3:** Inicio de sesión con cuenta que tiene una sesión previa activa (manejo de presencia en `AccountPresenceRegistry`). |
| **Flujos de excepción** | **FE-1:** Credenciales incorrectas → mensaje genérico al cliente (sin revelar si falló usuario o contraseña); correo enmascarado en bitácora.<br>**FE-2:** Cuenta suspendida → denegación de acceso informando el estado.<br>**FE-3:** Caída de red / servidor WCF no disponible → `ServerConnectionFactory` / manejador de comunicación informa al usuario sin colgar la UI.<br>**FE-4:** Intento de inyección en campos de usuario/correo → parametrización de EF6 y validación de entrada rechazan caracteres/formatos inválidos. |
| **Postcondiciones** | Sesión válida establecida en memoria del servidor o rechazo limpio sin fugas de información. |
| **Resultado esperado** | Solo credenciales válidas o flujo de invitado autorizado obtienen sesión. |
| **Resultado obtenido** | `[Pendiente de registro de corrida manual final]` |

### `CP-03`: Creación de partida, jugada válida e integridad autoritativa (`CU-11`, `CU-16` / `RF-PAR-01` a `RF-PAR-07`)

| Campo | Detalle |
| --- | --- |
| **Precondiciones** | Dos jugadores autenticados (o un jugador vs sistema) en una partida iniciada. |
| **Flujo normal** | 1. El jugador en turno selecciona una casilla válida.<br>2. El validador ligero del cliente permite el envío.<br>3. El servidor valida turno, versión de estado (`ADR-011`) y flanqueo en `ReversiEngine`.<br>4. Actualiza el tablero, cambia turno, reinicia temporizador y difunde `MatchStateSnapshot` por callback. |
| **Flujos alternos** | **FA-1:** Partida contra oponente controlado por el sistema (`ESC-02`).<br>**FA-2:** Se agota el tiempo del turno → el servidor ejecuta jugada automática válida (`RF-PAR-02`).<br>**FA-3:** Un jugador se desconecta brevemente y se reincorpora dentro de 30 segundos (`ASR-02`). |
| **Flujos de excepción** | **FE-1:** Cliente modificado envía jugada ilegal (sin flanqueo o casilla ocupada) → servidor la rechaza y conserva estado válido (`ESC-03`).<br>**FE-2:** Jugada fuera de turno o con versión de estado obsoleta → rechazo por concurrencia optimista.<br>**FE-3:** Tres inactividades consecutivas → derrota automática por inactividad (`RF-PAR-03`).<br>**FE-4:** Pérdida de canal WCF durante la partida → limpieza de callback y registro en bitácora sin tumbar otras partidas. |
| **Postcondiciones** | Estado del tablero consistente entre ambos clientes y resultado persistido al finalizar. |
| **Resultado esperado** | Ningún cliente puede alterar unilateralmente el estado del juego; la partida concluye correctamente. |
| **Resultado obtenido** | `[Pendiente de registro de corrida manual final; motor validado por ReversiEngineTests en Server.Tests]` |

### `CP-04`: Chat en partida, moderación y carga de imagen de perfil (`CU-26`, `CU-27`, `CU-04` / `RF-SOC-01` a `RF-SOC-03`)

| Campo | Detalle |
| --- | --- |
| **Precondiciones** | Jugadores activos en partida o jugador editando su perfil. |
| **Flujo normal** | 1. Un jugador envía un mensaje de texto limpio en el chat de partida.<br>2. El servidor valida que no tenga muteo activo ni viole `ModerationRule`/`ModerationPattern` y lo retransmite a los participantes. |
| **Flujos alternos** | **FA-1:** El jugador consulta su estado de muteo activo (`RF-SOC-05`).<br>**FA-2:** Un jugador actualiza su foto de perfil con una imagen `.png` o `.jpg` válida (`PlayerImageRepository`).<br>**FA-3:** El jugador envía mensajes válidos de longitud límite permitida. |
| **Flujos de excepción** | **FE-1:** Mensaje coincide con patrón prohibido → se registra `ChatViolation`, se aplica sanción (muteo/suspensión) y no se retransmite.<br>**FE-2:** Jugador muteado intenta enviar mensaje → rechazo explícito.<br>**FE-3:** Intento de *path traversal* (`../../etc/passwd` o rutas arbitrarias) en referencia de imagen → `PlayerImageRepository` valida prefijo `_referencePrefix`, formato GUID hex de 32 caracteres y extensión `.png`/`.jpg`, rechazando la operación.<br>**FE-4:** Archivo corrupto o no-imagen en subida de perfil → captura controlada en repositorio sin escribir archivos residuales (escritura atómica `.tmp` + `File.Move`). |
| **Postcondiciones** | Mensajes autorizados entregados; violaciones auditadas; sistema de archivos íntegro. |
| **Resultado esperado** | Moderación y almacenamiento de imágenes operan sin comprometer seguridad ni estabilidad. |
| **Resultado obtenido** | `[Pendiente de registro de corrida manual final]` |

---

## 4.3 Análisis estático de código (SonarQube)

El flujo de análisis estático está configurado en `.github/workflows/sonarqube-cloud.yml` utilizando:
- `dotnet-sonarscanner` versión `11.2.0`
- `dotnet-coverage` versión `18.12.0`
- Exclusiones configuradas para modelos autogenerados de Entity Framework 6, `*.Designer.cs` y `Reference.cs`.

**Estado del informe:** No existe un archivo de reporte de SonarQube exportado dentro del repositorio al 3 de diciembre de 2026. Antes de la entrega final, se debe adjuntar aquí (o en Anexos) la captura/resumen de métricas obtenidas en SonarCloud (bugs, vulnerabilidades, *code smells*, cobertura y *duplications*).

---

# Manejo seguro de la información

## 5.1 Protección de secretos y configuración

- **Control de versiones:** El archivo `.gitignore` excluye explícitamente `.env` para evitar la exposición de secretos en Git, manteniendo `.env.example` únicamente con marcadores de posición.
- **Lectura obligatoria en servidor:** `EnvironmentSettings.ReadRequired` (`src/ReversiGameSystem.Server.Persistence/Configuration/EnvironmentSettings.cs`) lee variables de entorno críticas (como `REVERSI_DB_CONNECTION_STRING` y `REVERSI_VERIFICATION_SECRET`) y lanza `InvalidOperationException` si están ausentes, sin usar valores predeterminados inseguros.
- **Configuración en cliente:** `ClientEnvironmentSettings.ReadOptional` (`src/ReversiGameSystem.Client.Communication/Configuration/ClientEnvironmentSettings.cs`) lee `REVERSI_SERVER_HOST` con valor por defecto `"localhost"`.

## 5.2 Protección de contraseñas y códigos de verificación

- **Contraseñas (`PasswordHasher`):** Se almacenan mediante `PBKDF2-SHA256` (`Rfc2898DeriveBytes`) con **100,000 iteraciones**, *salt* aleatorio de **16 bytes**, *hash* de **32 bytes**, normalización Unicode NFC y comparación en tiempo constante (`FixedTimeEquals`) para mitigar ataques de temporización.
- **Códigos de verificación (`VerificationCodeProtector`):** Protegidos mediante `HMACSHA256` utilizando una clave secreta de al menos **32 bytes** (`MinimumKeyLengthBytes = 32`), validada en constructor mediante guarda con `ArgumentException` asociada a la constante.

## 5.3 Permisos a nivel de base de datos

- `DatabaseConnectionFactory` obtiene la cadena de conexión desde `REVERSI_DB_CONNECTION_STRING`.
- **Principio de mínimo privilegio y brecha identificada:** Al 3 de diciembre de 2026, los scripts en `database/migrations/` y `database/test-data/` no incluyen sentencias explícitas `CREATE LOGIN`, `CREATE USER`, `GRANT` o `DENY`. Para el despliegue en revisión, el usuario SQL utilizado en la cadena de conexión debe declararse explícitamente con permisos restringidos únicamente a lectura/escritura (`SELECT`, `INSERT`, `UPDATE`, `DELETE`) sobre las tablas de la base de datos del proyecto, sin privilegios administrativos (`db_owner`/`sysadmin`).

## 5.4 Permisos y seguridad a nivel de sistema de archivos

- **Almacenamiento de imágenes (`PlayerImageRepository`):** Previene ataques de *path traversal* exigiendo el prefijo controlado `_referencePrefix` (`profile-images/`), nombres de archivo estrictos compuestos por un GUID hexadecimal de 32 caracteres y extensión `.png` o `.jpg`, combinación segura con `Path.Combine(_directory, fileName)` y escritura atómica mediante archivo temporal `.tmp` seguido de `File.Move`.
- **Directorio de ejecución:** Los datos locales del servidor (`board-backgrounds/`, `profile-images/`, `logs/`) residen en `%LocalAppData%\ReversiGameSystem.Server`. No existen llamadas programáticas de ACL en C#; en despliegue se debe verificar que la carpeta tenga permisos NTFS restringidos al usuario del sistema que ejecuta el proceso servidor.

## 5.5 Bitácora, sanitización y manejo de excepciones

- **Bitácora del servidor (`Program.cs`):** Configurada con `Serilog` en archivos rotativos diarios (`server-.log`, máximo 10 MiB por archivo, retención de 7 archivos) y consola mediante `SafeFileFormatter` y `SafeConsoleFormatter` (los cuales rechazan el token crudo `{Exception` y formatean vía `FailureDiagnostics.Describe`).
- **Sanitización de datos confidenciales (`LogSanitizer`):** Elimina caracteres de control (prevención de *log injection*), acota longitud y enmascara direcciones de correo electrónico (`a***@domain`) para evitar revelar datos confidenciales en la bitácora.
- **Bitácora del cliente (`ClientFileLoggerProvider` y `EmergencyFailureLog`):** Escribe registros sanitizados mediante `FailureDiagnostics.ForLogging`, con respaldo hacia `%LocalAppData%\ReversiGameSystem\emergency-logs` o `%TEMP%`.
- **Respaldo al Visor de Eventos del SO (`EventLog`):** Actualmente **no está implementado** en el código fuente; queda registrado como mejora pendiente en caso de fallo total de escritura en archivo.

## 5.6 Comunicación remota (WCF)

- Los archivos `App.config` de `Server.Host` y `Client.Presentation`, así como `ServerConnectionFactory.cs`, utilizan `netTcpBinding` con `includeExceptionDetailInFaults="false"` (evitando filtrar trazas internas al cliente) y `<security mode="None" />` para el entorno de red local/académico controlado.

---

# Conclusiones

## 6.1 Conclusiones del equipo

El desarrollo del Sistema de Juego Reversi permitió aplicar una arquitectura en capas desacoplada sobre .NET Framework 4.7.2, WPF, WCF y Entity Framework 6, priorizando la integridad del juego mediante un servidor autoritativo y un manejo explícito de contratos, fallos y seguridad. La adopción de estándares estrictos de codificación, sanitización de bitácoras y pruebas unitarias contribuyó a mantener el proyecto mantenible por un equipo de dos personas.

## 6.2 Conclusiones individuales

> [!NOTE]
> Completar antes de la entrega final con las reflexiones personales de cada integrante, incluyendo explícitamente la lección aprendida sobre el uso de Inteligencia Artificial.

- **César Daniel Ortega Castillejos:**
	- *Lecciones aprendidas (técnicas y de proceso):* `[Pendiente de redacción personal]`
	- *Lección aprendida sobre el uso de IA:* `[Pendiente de redacción personal]`

- **Pedro Enrique Sánchez Rodríguez:**
	- *Lecciones aprendidas (técnicas y de proceso):* `[Pendiente de redacción personal]`
	- *Lección aprendida sobre el uso de IA:* `[Pendiente de redacción personal]`

---

# Referencias

- Microsoft. (2025b, October 22). *Best practices for exceptions*. Microsoft Learn. https://learn.microsoft.com/en-us/dotnet/standard/exceptions/best-practices-for-exceptions
- Microsoft. (2023j, March 30). *Securing services (WCF)*. Microsoft Learn. https://learn.microsoft.com/en-us/dotnet/framework/wcf/securing-services
- Microsoft. (2026g, February 4). *Logging in C# and .NET*. Microsoft Learn. https://learn.microsoft.com/en-us/dotnet/core/extensions/logging/overview
- Microsoft. (2026o, June 24). *Write tests with MSTest*. Microsoft Learn. https://learn.microsoft.com/en-us/dotnet/core/testing/unit-testing-mstest-writing-tests
- OWASP Foundation. (n.d.-a). *File upload cheat sheet*. OWASP Cheat Sheet Series. https://cheatsheetseries.owasp.org/cheatsheets/File_Upload_Cheat_Sheet.html
- OWASP Foundation. (n.d.-b). *Input validation cheat sheet*. OWASP Cheat Sheet Series. https://cheatsheetseries.owasp.org/cheatsheets/Input_Validation_Cheat_Sheet.html
- OWASP Foundation. (n.d.-c). *Password storage cheat sheet*. OWASP Cheat Sheet Series. https://cheatsheetseries.owasp.org/cheatsheets/Password_Storage_Cheat_Sheet.html
- OWASP Foundation. (n.d.-d). *Secrets management cheat sheet*. OWASP Cheat Sheet Series. https://cheatsheetseries.owasp.org/cheatsheets/Secrets_Management_Cheat_Sheet.html
- Equipo ReversiGameSystem. (2026). *C# Video Game Development Standard*. Documentación interna del proyecto.
- Equipo ReversiGameSystem. (2026). *Documento de Arquitectura de Software (v1.0)*. Documentación interna del proyecto.

---

# Uso de Inteligencia Artificial

En el proyecto se utilizaron herramientas de Inteligencia Artificial como apoyo técnico y documental bajo supervisión directa de los integrantes del equipo:

- **Estándar de codificación y documentación:** Asistencia en redacción, estructuración, verificación de consistencia entre secciones, síntesis de ejemplos y consolidación de este documento a partir de las entregas previas y del código real.
- **Desarrollo y refactorización:** Apoyo en la identificación de código duplicado, cumplimiento de reglas del estándar (guardas, eliminación de comentarios redundantes, separación de capas) y diseño de casos de prueba unitarios.
- **Revisión y brechas:** Apoyo en auditorías de seguridad estática, revisión de sanitización en bitácoras y verificación de trazabilidad entre requisitos, arquitectura y código.

Toda decisión arquitectónica, validación en ejecución, prueba manual y defensa técnica del sistema es responsabilidad exclusiva de los integrantes del equipo, quienes deben dominar la solución sin asistencia de IA durante la revisión.

---

# Anexos

## Anexo A: Diagrama de despliegue y vistas arquitectónicas de soporte

El despliegue físico y lógico del sistema (cliente WPF, servidor WCF y servidor SQL Server) se muestra en la **Figura A.1**.

![Diagrama de despliegue del Sistema de Juego Reversi](../Design%20Project/Documento-Entrega/Reversi%20despliegue.png)  
*Figura A.1. Diagrama de despliegue del Sistema de Juego Reversi en dos nodos principales con separación lógica en tres niveles (Fuente: Documento de Arquitectura de Software, Vista V-03).*

---

El modelo conceptual de dominio y el esquema relacional normalizado de la base de datos se muestran en la **Figura A.2** y la **Figura A.3**.

![Modelo de dominio del sistema Reversi](../Design%20Project/Segunda%20iteraci%C3%B3n/Dominio.png)  
*Figura A.2. Modelo de dominio de ReversiGameSystem (Fuente: Segunda iteración de diseño).*

![Diagrama relacional de la base de datos](PRIMERA%20ENTREGA%20PROYECTO/Relacional.png)  
*Figura A.3. Diagrama relacional en tercera forma normal (3FN) de la base de datos en SQL Server (Fuente: Primera entrega del proyecto).*

## Anexo B: Documentos anexos independientes

- **Estándar de codificación:** [CSharp Video Game Development Standard.md](../Coding%20Standard/CSharp%20Video%20Game%20Development%20Standard.md)
- **Catálogo completo de pruebas:** *(Documento independiente por construir)*
