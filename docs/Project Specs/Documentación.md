# Documentación del Proyecto: Sistema de Juego Reversi (SJR)

**Proyecto:** ReversiGameSystem — Sistema de Juego Reversi (Cliente-Servidor en Línea)  
**Integrantes del equipo:**
- César Daniel Ortega Castillejos
- Pedro Enrique Sánchez Rodríguez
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
	- [[#Anexo A: Diagrama de despliegue y vistas arquitectónicas de soporte]]
	- [[#Anexo B: Documentos anexos independientes]]
	- [[#Anexo C: Figuras de diseño e interfaz]]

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

Véase la [[#Figura 3.1|Figura 3.1]] en el Anexo C.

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

La selección considera el dominio del juego por turnos y los requisitos de comunicación y persistencia. También contempla la posibilidad de ampliar funcionalidades, el esfuerzo de aprendizaje del equipo y la facilidad de integración. La documentación disponible y la madurez de las herramientas reducen la necesidad de resolver problemas de infraestructura desde cero, aunque no eliminan el trabajo de configuración ni el mantenimiento de dependencias.

Las restricciones académicas fijan WPF para el cliente (`RES-TEC-03`), Entity Framework para persistencia (`RES-TEC-01`) y SQL Server como motor de base de datos (`RES-TEC-04`). `RES-TEC-02` exige comunicación remota, pero no determina por sí sola que deba utilizarse WCF. La elección de WCF y de las bibliotecas auxiliares se justifica por su adecuación al sistema y su integración con la plataforma. C# es el lenguaje de programación y SQL Server es el motor de datos; se incluyen por su relación con los frameworks, aunque no sean frameworks.

### .NET Framework 4.7.2 y C# 10.0

La plataforma permite ejecutar el cliente WPF y alojar los servicios WCF con comunicación dúplex en el mismo entorno de Windows. Compartir lenguaje y herramientas entre cliente y servidor reduce el cambio de contexto del equipo y facilita depurar el recorrido completo de una operación. La versión de C# corresponde al compilador configurado en los proyectos; no implica que se utilice un entorno de ejecución .NET 10.

La documentación de Microsoft y la integración con Visual Studio facilitan el aprendizaje y el diagnóstico. El costo de adopción incluye comprender la configuración del entorno y las diferencias entre compilador y plataforma. Como límite, la solución queda ligada a Windows y a la evolución de .NET Framework; su soporte depende del ciclo de vida del sistema operativo. Una futura migración a .NET moderno requeriría evaluar el alojamiento de WCF y la compatibilidad de las dependencias. No se presupone una migración transparente ni un calendario de nuevas funcionalidades.

### Windows Presentation Foundation (WPF)

WPF satisface la restricción de construir una aplicación de escritorio y permite representar el tablero, las listas de jugadores y los formularios mediante controles y estilos reutilizables. El enlace de datos favorece la separación entre la vista y el estado del ViewModel. Los recursos de texto y los diccionarios dinámicos permiten cambiar el idioma sin reconstruir cada pantalla. Estas capacidades facilitan ampliar las vistas y mantener una presentación consistente.

Microsoft proporciona documentación de XAML y ejemplos de controles, junto con herramientas de diseño y depuración en Visual Studio. El aprendizaje exige comprender el enlace de datos, el hilo de interfaz y el ciclo de vida de las vistas; la existencia del framework no demuestra que el equipo domine esos aspectos. Su costo de mantenimiento se concentra en los recursos y la composición visual. Frente a construir controles y mecanismos de presentación propios, reutilizar WPF permite dedicar más esfuerzo a la interacción del juego. La dependencia de Windows es una limitación aceptada para el alcance actual.

### Windows Communication Foundation (WCF)

WCF permite definir operaciones remotas y mensajes tipados para los casos de uso del sistema. Los callbacks dúplex sobre `NetTcpBinding` permiten que el servidor notifique movimientos, mensajes de chat y cambios de presencia. Su integración con .NET Framework permite alojar los servicios en el proceso del servidor y consumirlos desde el cliente WPF sin implementar un protocolo de aplicación propio.

La documentación oficial cubre contratos, canales y tratamiento de errores. La madurez de la tecnología facilita encontrar referencias, pero su configuración introduce un esfuerzo de aprendizaje importante: tiempos de espera, concurrencia y recuperación de canales requieren decisiones explícitas. Las interfaces de la aplicación permiten modificar el transporte en el futuro, aunque cambiar los contratos o sustituir WCF tendría un costo de adaptación del cliente. Desarrollar directamente sobre sockets obligaría a mantener serialización y despacho de operaciones propios. WCF reduce ese trabajo; no resuelve automáticamente la reconexión ni garantiza por sí mismo la seguridad o el rendimiento del sistema.

### Entity Framework 6 (EF6)

EF6 cumple la restricción de persistencia y se integra con SQL Server y .NET Framework. El modelo generado permite consultar y modificar cuentas, partidas y relaciones de amistad usando entidades y consultas LINQ. Los repositorios concentran ese acceso para evitar que las entidades generadas se conviertan en contratos remotos o dependencias de la presentación. Ante nuevas operaciones, esta separación permite ampliar consultas sin trasladar detalles de almacenamiento a las vistas.

La documentación de Microsoft y las herramientas de modelado facilitan su adopción. El equipo debe aprender el seguimiento de entidades y las transacciones, además de comprobar qué consultas se ejecutan realmente. EF6 es una línea madura; el desarrollo de nuevas capacidades de Entity Framework se concentra en EF Core, por lo que no se basa esta elección en futuras mejoras de EF6. El mantenimiento incluye actualizar el modelo y revisar consultas y migraciones. Implementar todo el acceso con ADO.NET aumentaría el código de materialización y seguimiento; EF6 reduce ese esfuerzo, aunque no sustituye la revisión del rendimiento ni evita los fallos de base de datos.

### Microsoft SQL Server

SQL Server satisface la restricción de almacenamiento relacional y permite conservar cuentas, resultados e historial mediante transacciones y restricciones de integridad. Las claves y relaciones permiten rechazar referencias inexistentes y mantener consistencia entre partidas y participantes. Su integración con EF6 facilita mantener un único modelo relacional para las funcionalidades actuales y extenderlo mediante cambios controlados del esquema.

La documentación de Microsoft y las herramientas de administración apoyan el diagnóstico y la gestión de permisos. El equipo necesita aprender a preparar el esquema, aplicar migraciones y utilizar usuarios con permisos limitados. Los costos incluyen administrar la instancia, mantener respaldos y revisar el crecimiento de los datos. El costo de licencia y los límites de capacidad dependen de la edición instalada; no se supone que cualquier edición sea gratuita. Un almacenamiento propio en archivos obligaría a resolver concurrencia y recuperación transaccional fuera del alcance del juego, además de incumplir la restricción tecnológica.

### MSTest

MSTest permite expresar pruebas automatizadas y ejecutar casos individuales desde el Explorador de pruebas de Visual Studio, lo que facilita demostrar una operación durante la revisión académica. Los proyectos utilizan `MSTest.TestFramework` y `MSTest.TestAdapter` 4.5.3, junto con `Microsoft.NET.Test.Sdk` 18.12.0. La misma organización permite ejecutar pruebas del cliente y del servidor y detectar regresiones cuando se amplían las funcionalidades.

Es un framework de código abierto respaldado por Microsoft y dispone de documentación de aserciones y ejecución de pruebas. Su integración con las herramientas ya utilizadas evita mantener un ejecutor propio. El esfuerzo de aprendizaje incluye diseñar pruebas aisladas y controlar sus dependencias; adoptar MSTest no garantiza que las pruebas sean atómicas o suficientes. El mantenimiento exige actualizar paquetes compatibles y revisar los casos cuando cambia el comportamiento. Frente a un programa que invoque manualmente métodos de prueba, aporta descubrimiento y resultados estructurados sin desarrollar esa infraestructura.

### Serilog y Microsoft.Extensions.Logging

`Microsoft.Extensions.Logging` proporciona la interfaz de registro que utilizan los componentes. En el servidor, Serilog y su destino de archivos permiten conservar la bitácora con rotación. Esta separación permite cambiar el destino del registro sin reemplazar todas las llamadas a los loggers. En un sistema distribuido, los registros con identificadores de correlación ayudan a seguir fallos de una operación entre cliente y servidor.

La documentación de Microsoft y la del proyecto Serilog describen su configuración e integración. El aprendizaje requiere seleccionar niveles y eventos útiles, además de definir la retención de archivos. El costo de mantenimiento incluye controlar el espacio ocupado y revisar que ningún registro exponga información sensible. La sanitización y el formato seguro son responsabilidades de la implementación del proyecto; no se atribuyen automáticamente a Serilog. Reutilizar estas bibliotecas evita construir la infraestructura de proveedores y rotación, manteniendo explícitas las decisiones sobre qué registrar.

### MailKit

MailKit es la biblioteca utilizada para enviar por SMTP los códigos de verificación y las invitaciones. Permite integrar el proveedor de correo sin implementar el protocolo SMTP. Al mantener el envío separado de las reglas de cuentas y partidas, un cambio de proveedor puede resolverse mediante configuración y adaptación del componente de envío, conservando los casos de uso.

Su repositorio público proporciona documentación y ejemplos de autenticación y transporte seguro. El equipo debe aprender a distinguir fallos de conexión, autenticación y aceptación del mensaje por el proveedor. El mantenimiento incluye actualizar la dependencia y conservar la compatibilidad con el servicio SMTP. Los costos del proveedor son independientes de la biblioteca. La cola y la política de reintentos pertenecen al servidor; MailKit no garantiza que un correo aceptado llegue al buzón ni evita por sí solo envíos duplicados. Implementar SMTP desde cero añadiría complejidad sin aportar una capacidad específica del juego.

### Validación de la adopción y mantenimiento

Los flujos implementados y sus pruebas permiten comprobar la integración de las tecnologías seleccionadas. Estas evidencias no constituyen una comparación experimental de rendimiento entre frameworks. No se presentan tiempos de desarrollo ahorrados ni mejoras de rendimiento que no hayan sido medidos.

Para una futura sustitución o ampliación, una prueba piloto debe reproducir un flujo representativo con las mismas condiciones: una notificación de jugada para comunicación, una consulta de historial para persistencia o un cambio de idioma para presentación. La comparación debe registrar tiempos de respuesta y consumo de recursos, junto con el esfuerzo de implementación y la claridad del código resultante. El equipo debe revisar también compatibilidad y avisos de seguridad antes de actualizar dependencias. La reutilización se considera conveniente cuando reduce trabajo de infraestructura sin introducir un costo de aprendizaje o mantenimiento desproporcionado para el alcance.

Las fuentes técnicas de esta evaluación son la documentación oficial de Microsoft para .NET Framework, WPF, WCF, Entity Framework y MSTest, junto con la documentación pública de Serilog y MailKit. Las políticas de soporte deben revisarse al actualizar o desplegar la solución; no se asumen compromisos de actualización que los proveedores no hayan anunciado.

---

## 3.7 Documentación del código y estándar de desarrollo

El estándar de codificación se presenta como documento independiente en el Anexo B.

---

# Pruebas

## 4.1 Estrategia de pruebas

Las pruebas comprueban que las reglas del sistema se respeten y que los componentes colaboren correctamente. Se incluyen entradas válidas y casos de rechazo, además de fallos técnicos que pueden afectar una operación. La combinación de pruebas automatizadas y comprobaciones manuales permite detectar regresiones y revisar comportamientos que dependen de la interfaz o de las condiciones reales de ejecución.

### Tipos de pruebas y propósito

| Tipo de prueba | Qué probamos | Por qué lo probamos |
| --- | --- | --- |
| **Unitarias** | Reglas de Reversi, validaciones de entrada, decisiones de los servicios de aplicación y estados de los ViewModels. También se comprueban límites de tiempo y transiciones de presencia mediante dependencias controladas. | Permiten localizar errores en una responsabilidad concreta sin depender de una conexión real ni de servicios externos. Facilitan comprobar límites y rechazos de forma repetible. |
| **Integración** | Colaboración entre componentes: consultas y cambios de los repositorios con SQL Server LocalDB, operaciones de imágenes con archivos temporales y comunicación WCF mediante servicios de prueba. Se incluyen callbacks y recuperación del estado del cliente. | Un componente puede funcionar de forma aislada y fallar al integrarse. Estas pruebas detectan problemas de persistencia y comunicación que los dobles de prueba no reproducen por sí solos. |
| **Sistema** | Flujos que enlazan varias funcionalidades, como registrar e iniciar sesión, crear una partida, incorporar al oponente, intercambiar mensajes, realizar jugadas y consultar los resultados. Existen escenarios para partidas con jugadores registrados y para sistema e invitados. | Comprueban que la combinación de servicios respete el recorrido de un caso de uso y que una operación no deje estados incompatibles entre módulos. |
| **Interfaz automatizada** | Comportamiento de controles y pantallas WPF, validación preventiva y cambios visibles de estado. Se complementan con las pruebas de ViewModels, que comprueban la lógica de presentación sin recorrer toda la interfaz. | Permiten detectar regresiones en la interacción del cliente y solicitudes que deberían bloquearse antes de llegar al servidor. No sustituyen la revisión visual de las pantallas. |
| **Manuales y de aceptación** | Recorridos con clientes reales, sincronización del tablero y reconexión ante interrupciones de red. También se revisan el cambio de idioma, la distribución visual y el comportamiento al minimizar y restaurar las ventanas. | Permiten observar la experiencia de uso y la coordinación entre procesos y equipos en condiciones que una prueba aislada no representa completamente. |

### Comportamientos que se verifican

En las operaciones de cuenta se comprueban las validaciones y los estados de sesión. En las partidas se revisan las jugadas legales, el control de turnos y los resultados, junto con la presencia y la recuperación tras una desconexión. Las funcionalidades sociales incluyen solicitudes de amistad y acceso al chat, además de sus restricciones de envío. Los repositorios y las operaciones de imágenes se prueban para comprobar tanto los cambios aceptados como la conservación del estado ante fallos.

El manejo de errores forma parte de las pruebas: se verifica que un rechazo esperado no se confunda con una desconexión, que los fallos técnicos lleguen al responsable de tratarlos y que los registros conserven información útil sin revelar secretos. Los escenarios de mal uso y de indisponibilidad deben indicar qué dependencia se alteró y cuál fue el resultado observado. No se considera comprobado un escenario únicamente por estar descrito en el plan.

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

Se excluyen del análisis los proxies WCF generados y los archivos `*.Designer.cs`, además de las entidades generadas de Entity Framework indicadas en la configuración. Las implementaciones escritas por el equipo, incluidos los repositorios, permanecen dentro del alcance. Los archivos SQL se configuran como T-SQL. La documentación narrativa y las capturas no se consideran pruebas ejecutables ni aportan cobertura de C#.

### Resultado consultado

La consulta realizada el **4 de diciembre de 2026** recuperó como último análisis disponible el ejecutado el **3 de diciembre de 2026 a las 20:32:25 UTC** (14:32:25, hora de Ciudad de México). Corresponde al proyecto `P3P0ZeroDawn_ReversiGameSystem`, rama `master`, revisión `6d51c906e415fa7f161e2b7f730b7b0dfab9374f`.

| Condición sobre código nuevo | Resultado obtenido | Criterio del Quality Gate | Evaluación |
| --- | --- | --- | --- |
| Cobertura | 74.3 % | Al menos 80 % | No cumple |
| Confiabilidad | A | Calificación A | Cumple |
| Seguridad | A | Calificación A | Cumple |
| Mantenibilidad | A | Calificación A | Cumple |
| Densidad de líneas duplicadas | 0.6 % | Como máximo 3 % | Cumple |
| Puntos sensibles de seguridad revisados | 100 % | 100 % | Cumple |

El **Quality Gate no está aprobado** en esa revisión debido a la cobertura insuficiente del código nuevo. La diferencia respecto del umbral es de 5.7 puntos porcentuales. Estas métricas corresponden al código nuevo según el periodo configurado en SonarQube Cloud; no deben interpretarse como valores globales de todo el proyecto. La calificación A y la revisión de puntos sensibles tampoco demuestran por sí solas la ausencia de vulnerabilidades.

### Interpretación y seguimiento

El resultado permite orientar la incorporación de pruebas a los comportamientos importantes que todavía no están cubiertos. La cobertura debe mejorarse con casos que comprueben reglas y rutas de fallo reales, sin excluir código escrito por el equipo únicamente para aumentar el porcentaje. Los problemas identificados por el analizador deben contrastarse con el contexto antes de corregirlos o justificarlos como falsos positivos.

El análisis citado precede a los cambios actuales del repositorio, por lo que no certifica el estado completo de esta entrega. Al obtener un análisis posterior, deben actualizarse conjuntamente la revisión y las métricas de esta sección. El análisis estático complementa las pruebas automatizadas y los escenarios manuales de mal uso; no sustituye las comprobaciones ante pérdida de red, indisponibilidad de la base de datos o permisos insuficientes.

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

## 5.6 Comunicación remota (WCF)

- Los archivos `App.config` de `Server.Host` y `Client.Presentation`, así como `ServerConnectionFactory.cs`, utilizan `netTcpBinding` con `includeExceptionDetailInFaults="false"` (evitando filtrar trazas internas al cliente) y `<security mode="None" />` para el entorno de red local/académico controlado.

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

En el proyecto se utilizaron herramientas de Inteligencia Artificial (Antigravity de Google y Codex de OpenAI) como apoyo técnico y documental bajo supervisión directa de los integrantes del equipo:

- **Codificación dirigida:** planeación e implementación de funcionalidades del proyecto mediante la guía arquitectónica y la validación del equipo de desarrollo.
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
## Anexo B: Documentos anexos independientes

- **Estándar de codificación:** CSharp Video Game Development Standard
- **Catálogo completo de pruebas:** ReversiGameSystemTestCases


## Anexo C: Figuras de diseño e interfaz

Las figuras conservan la numeración utilizada en las secciones de diseño.

### C.1 Diagrama de casos de uso

#### Figura 3.1

![Casos de uso - Sistema de Juego Reversi](Documentación/Casos%20de%20uso%20-%20Sistema%20de%20Juego%20Reversi.png)

*Figura 3.1. Diagrama de casos de uso del Sistema de Juego Reversi. Fuente: elaboración propia.*

### C.2 Modelo de dominio y base de datos

#### Figura 3.2

![Dominio](Documentación/Dominio.png)

*Figura 3.2. Modelo de dominio del Sistema de Juego Reversi. Fuente: elaboración propia en Enterprise Architect.*

#### Figura 3.3

![EntityDesignerDiagram](Documentación/EntityDesignerDiagram.bmp)

*Figura 3.3. Modelo de entidades y relaciones de la base de datos del Sistema de Juego Reversi. Fuente: elaboración propia mediante Entity Framework Designer.*

### C.3 Prototipos de la primera entrega

#### Figura 3.4

![Crear_cuenta.png](PRIMERA%20ENTREGA%20PROYECTO/ca1b9f9a-34fe-4162-8155-b3c38ed911e4.png)

*Figura 3.4. Prototipo: crear cuenta. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.5

![mostrarinformacioncuenta.png](PRIMERA%20ENTREGA%20PROYECTO/e092abab-57c9-41e4-970b-40fe77f9648b.png)

*Figura 3.5. Prototipo: mostrar información de cuenta. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.6

![modificarnombreusuario.png](PRIMERA%20ENTREGA%20PROYECTO/6adde08a-f6ec-41a7-8fd1-0868c564c3cc.png)

*Figura 3.6. Prototipo: modificar nombre de usuario. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.7

![modificarcontrasena.png](PRIMERA%20ENTREGA%20PROYECTO/da7bac55-28c9-4ea6-af0e-4213cd8bf8d1.png)

*Figura 3.7. Prototipo: modificar contraseña. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.8

![reiniciarcontrasea.png](PRIMERA%20ENTREGA%20PROYECTO/f30881f8-f7f0-4b3b-9bae-fd525f0ecd76.png)

*Figura 3.8. Prototipo: reiniciar contraseña. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.9

![desactivarcuenta.png](PRIMERA%20ENTREGA%20PROYECTO/9be4785b-9626-42d5-8051-9c71dd448499.png)

*Figura 3.9. Prototipo: desactivar cuenta. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.10

![guardarfotoperfil.png](PRIMERA%20ENTREGA%20PROYECTO/a3444424-da4b-4811-b90a-79241f4a7e3a.png)

*Figura 3.10. Prototipo: guardar foto de perfil. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.11

![mostrarestadisticasjugador.png](PRIMERA%20ENTREGA%20PROYECTO/ffb57498-13bf-4db2-894c-d3d656797d2c.png)

*Figura 3.11. Prototipo: mostrar estadísticas del jugador. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.12

![guardarfondotablero.png](PRIMERA%20ENTREGA%20PROYECTO/367d90a8-36f1-4aa2-8f2f-7424adeed179.png)

*Figura 3.12. Prototipo: guardar fondo del tablero. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.13

![crearpartida.png](PRIMERA%20ENTREGA%20PROYECTO/e80dc3cd-25d9-4928-b917-529073c5836e.png)

*Figura 3.13. Prototipo: crear partida. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.14

![mostrarinformacionpartida.png](PRIMERA%20ENTREGA%20PROYECTO/13c27cc4-a130-46a7-a848-b1979783bd02.png)

*Figura 3.14. Prototipo: mostrar información de partida. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.15

![mostrarpartidasdisponibles.png](PRIMERA%20ENTREGA%20PROYECTO/3a18b01b-92ee-407c-9eef-37563ec56781.png)

*Figura 3.15. Prototipo: mostrar partidas disponibles. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.16

![modificarpartida.png](PRIMERA%20ENTREGA%20PROYECTO/1059084b-18f6-425f-82c5-67da408cab08.png)

*Figura 3.16. Prototipo: modificar partida. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.17

![unirseapartida.png](PRIMERA%20ENTREGA%20PROYECTO/9dd5d8a8-9555-4c6c-8d70-9bbbbb04f727.png)

*Figura 3.17. Prototipo: unirse a partida. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.18

![abandonarpartida.png](PRIMERA%20ENTREGA%20PROYECTO/672b4b4e-b1bf-472a-a84c-d3b7e6f0619a.png)

*Figura 3.18. Prototipo: abandonar partida. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.19

![Crear movimiento(actualizado).png](PRIMERA%20ENTREGA%20PROYECTO/Crear_movimiento(actualizado).png)

*Figura 3.19. Prototipo: crear movimiento. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.20

![Mostrar información de movimiento.png](PRIMERA%20ENTREGA%20PROYECTO/Mostrar_informacin_de_movimiento.png)

*Figura 3.20. Prototipo: mostrar información de movimiento. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.21

![Enviar solicitud de amistad.png](PRIMERA%20ENTREGA%20PROYECTO/Enviar_solicitud_de_amistad.png)

*Figura 3.21. Prototipo: enviar solicitud de amistad. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.22

![Mostrar amigos.png](PRIMERA%20ENTREGA%20PROYECTO/Mostrar_amigos.png)

*Figura 3.22. Prototipo: mostrar amigos. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.23

![Responder solicitud de amistad.png](PRIMERA%20ENTREGA%20PROYECTO/Responder_solicitud_de_amistad.png)

*Figura 3.23. Prototipo: responder solicitud de amistad. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.24

![Eliminar amigo.png](PRIMERA%20ENTREGA%20PROYECTO/Eliminar_amigo.png)

*Figura 3.24. Prototipo: eliminar amigo. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.25

![Crear mensaje.png](PRIMERA%20ENTREGA%20PROYECTO/Crear_mensaje.png)

*Figura 3.25. Prototipo: crear mensaje. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.26

![Registrar infracción de chat.png](PRIMERA%20ENTREGA%20PROYECTO/Registrar_infraccin_de_chat.png)

*Figura 3.26. Prototipo: registrar infracción de chat. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.27

![Leer mensaje.png](PRIMERA%20ENTREGA%20PROYECTO/Leer_mensaje.png)

*Figura 3.27. Prototipo: leer mensaje. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.28

![Mostrar solicitudes de amistad.png](PRIMERA%20ENTREGA%20PROYECTO/Mostrar_solicitudes_de_amistad.png)

*Figura 3.28. Prototipo: mostrar solicitudes de amistad. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.29

![Mostrar historial de partidas.png](PRIMERA%20ENTREGA%20PROYECTO/Mostrar_historial_de_partidas.png)

*Figura 3.29. Prototipo: mostrar historial de partidas. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.30

![Abandonar partida.png](PRIMERA%20ENTREGA%20PROYECTO/Abandonar_partida.png)

*Figura 3.30. Prototipo: finalizar partida / Registrar resultado. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.31

![Aplicar muteo a jugador.png](PRIMERA%20ENTREGA%20PROYECTO/Aplicar_muteo_a_jugador.png)

*Figura 3.31. Prototipo: aplicar muteo a jugador. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.32

![Consultar estado de muteo.png](PRIMERA%20ENTREGA%20PROYECTO/Consultar_estado_de_muteo.png)

*Figura 3.32. Prototipo: consultar estado de muteo. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.33

![Generar código de verificación.png](PRIMERA%20ENTREGA%20PROYECTO/Generar_cdigo_de_verificacin.png)

*Figura 3.33. Prototipo: generar código de verificación. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.34

![Validar código de verificación.png](PRIMERA%20ENTREGA%20PROYECTO/Validar_cdigo_de_verificacin.png)

*Figura 3.34. Prototipo: validar código de verificación. Fuente: elaboración propia, primera entrega del proyecto.*

#### Figura 3.35

![Modificar idioma de interfaz.png](PRIMERA%20ENTREGA%20PROYECTO/Modificar_idioma_de_interfaz.png)

*Figura 3.35. Prototipo: modificar idioma de interfaz. Fuente: elaboración propia, primera entrega del proyecto.*

### C.4 Capturas de internacionalización de la segunda entrega

#### Figura 3.36

![Captura de pantalla 2026-09-19 164503.png](SEGUNDA%20ENTREGA%20PROYECTO/Captura_de_pantalla_2026-09-19_164503.png)

*Figura 3.36. Pantalla de Inicio de Sesión (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.37

![Captura de pantalla 2026-09-19 164546.png](SEGUNDA%20ENTREGA%20PROYECTO/Captura_de_pantalla_2026-09-19_164546.png)

*Figura 3.37. Pantalla de Inicio de Sesión (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.38

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image.png)

*Figura 3.38. Pantalla de datos faltantes (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.39

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%201.png)

*Figura 3.39. Pantalla de datos faltantes (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.40

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%202.png)

*Figura 3.40. Pantalla de correo electrónico no valido (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.41

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%203.png)

*Figura 3.41. Pantalla de correo electrónico no valido (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.42

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%204.png)

*Figura 3.42. Pantalla de Verificación de inicio de sesión (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.43

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%205.png)

*Figura 3.43. Pantalla de Verificación de inicio de sesión (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.44

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%206.png)

*Figura 3.44. Pantalla de Registro de Cuenta (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.45

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%207.png)

*Figura 3.45. Pantalla de Registro de Cuenta (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.46

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%208.png)

*Figura 3.46. Pantalla de Datos Faltantes (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.47

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%209.png)

*Figura 3.47. Pantalla de Datos Faltantes (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.48

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2010.png)

*Figura 3.48. Ventana de Correo Electrónico no Válido (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.49

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2011.png)

*Figura 3.49. Ventana de Correo Electrónico no Válido (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.50

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2012.png)

*Figura 3.50. Ventana de Contraseñas Diferentes (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.51

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2013.png)

*Figura 3.51. Ventana de Contraseñas Diferentes (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.52

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2014.png)

*Figura 3.52. Ventana de Contraseña Menor de 8 Caracteres (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.53

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2015.png)

*Figura 3.53. Ventana de Contraseña Menor de 8 Caracteres (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.54

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2016.png)

*Figura 3.54. Ventana de Contraseña Sin Letra Mayúscula (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.55

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2017.png)

*Figura 3.55. Ventana de Contraseña Sin Letra Mayúscula (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.56

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2018.png)

*Figura 3.56. Ventana de Contraseña Sin Números (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.57

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2019.png)

*Figura 3.57. Ventana de Contraseña Sin Números (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.58

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2020.png)

*Figura 3.58. Ventana de Contraseña Sin Simbolo (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.59

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2021.png)

*Figura 3.59. Ventana de Contraseña Sin Simbolo (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.60

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2022.png)

*Figura 3.60. Ventana de Contraseña Sin Letra Minúscula (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.61

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2023.png)

*Figura 3.61. Ventana de Contraseña Sin Letra Minúscula (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.62

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2024.png)

*Figura 3.62. Ventana de Verificación de Email (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.63

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2025.png)

*Figura 3.63. Ventana de Verificación de Email (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.64

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2026.png)

*Figura 3.64. Ventana de Reinicio de Contraseña (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.65

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2027.png)

*Figura 3.65. Ventana de Reinicio de Contraseña (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.66

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2028.png)

*Figura 3.66. Ventana de Revisa tu Correo (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.67

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2029.png)

*Figura 3.67. Ventana de Revisa tu Correo (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.68

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2030.png)

*Figura 3.68. Ventana de Entrar como Invitado (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.69

![Captura de pantalla 2026-09-19 164716.png](SEGUNDA%20ENTREGA%20PROYECTO/Captura_de_pantalla_2026-09-19_164716.png)

*Figura 3.69. Ventana de Entrar como Invitado (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.70

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2031.png)

*Figura 3.70. Pantalla de Menú Principal (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.71

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2032.png)

*Figura 3.71. Pantalla de Menú Principal (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.72

![Captura de pantalla 2026-09-19 175459.png](SEGUNDA%20ENTREGA%20PROYECTO/Captura_de_pantalla_2026-09-19_175459.png)

*Figura 3.72. Pantalla de Menú Principal (Invitado) (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.73

![Captura de pantalla 2026-09-19 175422.png](SEGUNDA%20ENTREGA%20PROYECTO/Captura_de_pantalla_2026-09-19_175422.png)

*Figura 3.73. Pantalla de Menú Principal (Invitado) (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.74

![Captura de pantalla 2026-09-19 175730.png](SEGUNDA%20ENTREGA%20PROYECTO/Captura_de_pantalla_2026-09-19_175730.png)

*Figura 3.74. Pantalla de Creación de Partida (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.75

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2033.png)

*Figura 3.75. Pantalla de Creación de Partida (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.76

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2034.png)

*Figura 3.76. Pantalla de Sala de Espera de Oponente (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.77

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2035.png)

*Figura 3.77. Pantalla de Sala de Espera de Oponente (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.78

![Captura de pantalla 2026-09-19 231659.png](SEGUNDA%20ENTREGA%20PROYECTO/Captura_de_pantalla_2026-09-19_231659.png)

*Figura 3.78. Pantalla de Tablero de Juego (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.79

![Captura de pantalla 2026-09-19 231821.png](SEGUNDA%20ENTREGA%20PROYECTO/Captura_de_pantalla_2026-09-19_231821.png)

*Figura 3.79. Pantalla de Tablero de Juego (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.80

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2036.png)

*Figura 3.80. Pantalla de Tablero de Juego (Invitado) (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.81

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2037.png)

*Figura 3.81. Pantalla de Tablero de Juego (Invitado) (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.82

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2038.png)

*Figura 3.82. Ventana de Confirmación de Abandono de Partida (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.83

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2039.png)

*Figura 3.83. Ventana de Confirmación de Abandono de Partida (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.84

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2040.png)

*Figura 3.84. Pantalla de Partidas Disponibles (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.85

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2041.png)

*Figura 3.85. Pantalla de Partidas Disponibles (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.86

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2042.png)

*Figura 3.86. Pantalla de Ingresar a Partida con Código (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.87

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2043.png)

*Figura 3.87. Pantalla de Ingresar a Partida con Código (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.88

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2044.png)

*Figura 3.88. Pantalla de Ingresar a Partida (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.89

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2045.png)

*Figura 3.89. Pantalla de Ingresar a Partida (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.90

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2046.png)

*Figura 3.90. Pantalla de Espectar Partida (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.91

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2047.png)

*Figura 3.91. Pantalla de Espectar Partida (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.92

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2048.png)

*Figura 3.92. Pantalla de Detalles de Movimientos (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.93

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2049.png)

*Figura 3.93. Pantalla de Detalles de Movimientos (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.94

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2050.png)

*Figura 3.94. Pantalla de Partidas Anteriores (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.95

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2051.png)

*Figura 3.95. Pantalla de Partidas Anteriores (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.96

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2052.png)

*Figura 3.96. Pantalla de Partida Anterior (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.97

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2053.png)

*Figura 3.97. Pantalla de Partida Anterior (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.98

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2054.png)

*Figura 3.98. Pantalla de Perfil de jugador (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.99

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2055.png)

*Figura 3.99. Pantalla de Perfil de jugador (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.100

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2056.png)

*Figura 3.100. Pantalla de Perfil de Otro Jugador (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.101

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2057.png)

*Figura 3.101. Pantalla de Perfil de Otro Jugador (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.102

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2058.png)

*Figura 3.102. Pantalla de Cambiar Nombre de Usuario (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.103

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2059.png)

*Figura 3.103. Pantalla de Cambiar Nombre de Usuario (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.104

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2060.png)

*Figura 3.104. Pantalla de Cambio de Contraseña (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.105

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2061.png)

*Figura 3.105. Pantalla de Cambio de Contraseña (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.106

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2062.png)

*Figura 3.106. Pantalla de Opciones (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.107

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2063.png)

*Figura 3.107. Pantalla de Opciones (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.108

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2064.png)

*Figura 3.108. Pantalla de Reglas del juego (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.109

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2065.png)

*Figura 3.109. Pantalla de Reglas del juego (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.110

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2066.png)

*Figura 3.110. Pantalla de Agregar Amigos (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.111

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2067.png)

*Figura 3.111. Pantalla de Agregar Amigos (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.112

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2068.png)

*Figura 3.112. Pantalla de Solicitudes de Amistad (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.113

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2069.png)

*Figura 3.113. Pantalla de Solicitudes de Amistad (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.114

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2070.png)

*Figura 3.114. Pantalla de Responder Solicitud de Amistad (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.115

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2071.png)

*Figura 3.115. Pantalla de Responder Solicitud de Amistad (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.116

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2072.png)

*Figura 3.116. Pantalla de Solicitud de Amistad Aceptada (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.117

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2073.png)

*Figura 3.117. Pantalla de Solicitud de Amistad Aceptada (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.118

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2074.png)

*Figura 3.118. Pantalla de Eliminar Amigo (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.119

![image.png](SEGUNDA%20ENTREGA%20PROYECTO/image%2075.png)

*Figura 3.119. Pantalla de Eliminar Amigo (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.120

![Captura de pantalla 2026-09-19 092958.png](SEGUNDA%20ENTREGA%20PROYECTO/Captura_de_pantalla_2026-09-19_092958.png)

*Figura 3.120. Tablero antes de corregir su distribución. Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.121

![Captura de pantalla 2026-09-19 204450.png](SEGUNDA%20ENTREGA%20PROYECTO/Captura_de_pantalla_2026-09-19_204450.png)

*Figura 3.121. Tablero después de corregir su distribución. Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.122

![Captura de pantalla 2026-09-19 093116.png](SEGUNDA%20ENTREGA%20PROYECTO/Captura_de_pantalla_2026-09-19_093116.png)

*Figura 3.122. Diálogo de invitado antes de corregir su distribución. Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.123

![Captura de pantalla 2026-09-19 204338.png](SEGUNDA%20ENTREGA%20PROYECTO/Captura_de_pantalla_2026-09-19_204338.png)

*Figura 3.123. Diálogo de invitado después de corregir su distribución. Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.124

![Captura de pantalla 2026-09-19 204515.png](SEGUNDA%20ENTREGA%20PROYECTO/Captura_de_pantalla_2026-09-19_204515.png)

*Figura 3.124. Creación de cuenta (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.125

![Captura de pantalla 2026-09-19 204537.png](SEGUNDA%20ENTREGA%20PROYECTO/Captura_de_pantalla_2026-09-19_204537.png)

*Figura 3.125. Creación de cuenta (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.126

![Captura de pantalla 2026-09-19 204622.png](SEGUNDA%20ENTREGA%20PROYECTO/Captura_de_pantalla_2026-09-19_204622.png)

*Figura 3.126. Perfil de usuario (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.127

![Captura de pantalla 2026-09-19 204637.png](SEGUNDA%20ENTREGA%20PROYECTO/Captura_de_pantalla_2026-09-19_204637.png)

*Figura 3.127. Perfil de usuario (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.128

![Captura de pantalla 2026-09-19 204702.png](SEGUNDA%20ENTREGA%20PROYECTO/Captura_de_pantalla_2026-09-19_204702.png)

*Figura 3.128. Configuración y opciones (es-MX). Fuente: elaboración propia, segunda entrega del proyecto.*

#### Figura 3.129

![Captura de pantalla 2026-09-19 204713.png](SEGUNDA%20ENTREGA%20PROYECTO/Captura_de_pantalla_2026-09-19_204713.png)

*Figura 3.129. Configuración y opciones (en-US). Fuente: elaboración propia, segunda entrega del proyecto.*
