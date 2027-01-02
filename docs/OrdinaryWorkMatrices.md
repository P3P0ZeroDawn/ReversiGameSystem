## ORD-01: Matriz de trazabilidad y no repudio

### 1. Alcance de no repudio

| Operación candidata | ¿Aplica no repudio? | Qué lo demuestra y criterio |
| --- | --- | --- |
| Finalización de partida y guardado de puntaje (`PlacePiece` final, `ForfeitMatch`, cierre por inactividad o desconexión — **C4** / cierre en **C1**) | **Sí** *(confirmado)* | Dato persistido en BD y `MatchConclusion` con `IsPersistencePending = false`. Un log o estado en memoria nunca sustituye la confirmación real de BD. |
| Abandono voluntario (`ForfeitMatch`) vs. desconexión por red (**C2**) | **Sí *(ya implementado dentro de finalización)*** | Regla de negocio en servidor (`Abandonment` vs. `ConnectionLost` / `Inconclusive`), migraciones `20261207`/`20261208` y log de causa real. |
| Cambios críticos de cuenta (`DeactivateAccount`, `ResetPassword`, `ChangePassword`, `ChangeUsername`) | **No (solo trazabilidad / auditoría)** | **Decisión cerrada:** basta con auditoría sanitizada en servidor (quién, cuándo, resultado) y persistencia en BD; no se amplían contratos. |
| Registro sin SMTP (**C5**) y consultas de menú | **No (solo trazabilidad)** | Basta con rastrear el estado de la solicitud, el fallo en logs y que no se cree una cuenta activa sin completar la verificación. |

---

### 2. Tabla índice de escenarios

| ID | Escenario | CU y flujo | Estado hoy | ¿Requiere cambio? | Se atiende en |
| --- | --- | --- | --- | --- | --- |
| **C1** | SQL Server cae durante una partida (2 cuentas registradas) | `CU-16` (`FE-02`; `FE-03` si termina) | **Parcial** | No *(Opción A acordada)* | `ORD-04` / `ORD-05` |
| **C2** | Se interrumpe la red del servidor en partida (invitado + registrada) | `CU-16` (`FE-01`) | **Parcial** | No (por confirmar) | `ORD-03` / `ORD-04` |
| **C3** | El servidor se detiene abruptamente y reinicia (invitado + registrada) | `CU-16` (`FE-01`), `CU-28` | **Parcial** | No *(Opción A acordada)* | `ORD-03` / `ORD-05` |
| **C4** | Se detiene el servidor con la pantalla de resultado abierta | `CU-16` (`FA-04` / `FA-06` / `FE-03`), `CU-18` | **Parcial** | No *(salvo hallazgo en auditoría)* | `ORD-02` / `ORD-03` / `ORD-05` |
| **C5** | Registro de cuenta con SMTP inaccesible | `CU-01` (`FE-02`) | **Por verificar** | Por revisar *(notificación tras reintentos)* | `ORD-03` / `ORD-04` / `ORD-05` |

---

### 3. Fichas de trabajo

#### C1 — SQL Server cae durante una partida (2 cuentas registradas)
**Origen:** `CU-16` — `FE-02` (*Indisponibilidad de persistencia durante la sincronización*) y `FE-03` (*Resultado pendiente de sincronización* si concluye sin BD).

1. **Objetivo (cómo debe comportarse para darlo por cerrado)**
   - **Comportamiento del sistema:** La partida continúa en memoria sin revertir jugadas aceptadas. El servidor conserva los cambios pendientes y reintenta la sincronización con la base de datos cada 5 s hasta que el servicio se restablezca. Si la partida concluye antes de sincronizar, no debe afirmarse que el resultado quedó guardado.
   - **Qué ve el usuario:**
     - *Durante la partida:* no se interrumpe al jugador ni se muestran alertas por los reintentos internos de sincronización (`CU-16 FE-02`); la partida sigue operando normalmente en memoria.
     - *Si termina con SQL caído:* resultado conocido en memoria más advertencia explícita de que el guardado está pendiente (`IsPersistencePending = true`).
   - **Trazabilidad esperada:**
     - *Servidor:* log con la causa exacta de SQL, operación afectada y *stacktrace* sanitizado (sin credenciales ni esquema interno), más registro del reintento exitoso al reconectar.
     - *Correlación:* si el fallo ocurre en el worker en segundo plano, no hay `CorrelationID` compartido con el cliente (solo traza en servidor); si ocurre en una llamada WCF directa, debe coincidir el identificador en cliente y servidor.

2. **Estado actual (qué existe hoy en el código)**
   - **Ya implementado en servidor:** Mantiene la partida en memoria, reintenta cada 5 s y expone `MatchConclusion.IsPersistencePending` (`MatchPersistenceNoticeTests`: `ForfeitMatch_*`, `PlacePiece_FinalLegalMove_*`, `ProcessTurnTimeouts_*`, `SynchronizePendingMatches_*`).
   - **Ya implementado en cliente:** Mapea `IsPersistencePending` (`MatchConclusionPersistenceTests`) y, al concluir con `IsPersistencePending = true`, muestra `Game_PersistencePendingMessage` junto al resultado (`MatchScreenTests.Persistence`).
   - **Brecha actual:** No hay aviso ni indicador en el cliente *durante* la partida en curso cuando falla el worker de sincronización (`FE-02`). Falta validar de extremo a extremo el log real de SQL caído y la recuperación en historial al restablecer SQL.

3. **Qué falta acordar o hacer**
   - **Decisión cerrada (Opción A):** El cliente no se entera de fallos de sincronización en segundo plano durante la partida (`CU-16 FE-02`); solo se advierte al finalizar si `IsPersistencePending = true`. No se modifica el contrato WCF para sincronización en curso.
   - **Pendiente de verificación (`ORD-04` / `ORD-05`):** Validar en pruebas integradas/manuales el log exacto de SQL en servidor, el comportamiento al concluir sin BD y la recuperación del historial tras restablecer SQL.

---

#### C2 — Se interrumpe la red del servidor durante una partida (invitado + registrada)
**Origen:** `CU-16` — `FE-01` (*Pérdida de comunicación durante una jugada*).

1. **Objetivo (cómo debe comportarse para darlo por cerrado)**
   - **Comportamiento del sistema:** El cliente detecta la pérdida de conectividad sin invalidar la sesión por un corte transitorio; si la red vuelve dentro de la ventana de 30 s, recupera el estado autorizado desde el servidor sin reenviar jugadas a ciegas. Si vence la ventana, la partida concluye como `Inconclusive` / `ConnectionLost` sin ganador ni estadísticas.
   - **Qué ve el usuario:** Aviso claro de pérdida de conexión con el servidor (sin culpar al usuario). Al recuperar la red dentro de la ventana, desaparece el aviso y se sincroniza el tablero; si vence la ventana, se informa la conclusión inconclusa.
   - **Trazabilidad esperada:**
     - *Cliente:* traza local del corte de red (al ser previo a la recepción por el servidor, puede carecer de evento remoto).
     - *Servidor:* registro de pérdida de presencia, cierre de ventana de 30 s y motivo de conclusión (`ConnectionLost`), sin canales zombis.

2. **Estado actual (qué existe hoy en el código)**
   - **Ya implementado en servidor:** Ventana de reconexión de 30 s, protección de sesión durante partida y conclusión `Inconclusive` / `ConnectionLost` (`GameplayMatchPresenceTests`, `MatchSessionLifetimeTests`).
   - **Ya implementado en cliente:** Heartbeat de sesión con timeouts de 2 s, evento `NetworkRecovered` al restablecerse y preservación de sesión ante `ServiceUnavailable` (`ClientRuntimeHeartbeatTests`, `SessionInvalidationTests`, `SessionConnectionTests`, `GameViewModelRecoveryIntegrationTests`).
   - **Brecha actual:** Falta confirmar en pruebas integradas/equipos distintos el comportamiento diferenciado de invitado vs. cuenta registrada tanto dentro como fuera de la ventana de 30 s y revisar el texto visible en ambos casos.

3. **Qué falta acordar o hacer**
   - **Acuerdo de diseño / UX (`ORD-03`):** **Decisión cerrada.** Durante el corte se usa el mismo aviso para ambos roles (*"Se perdió la conexión con el servidor. Intentando recuperar la partida..."*). Al vencer la ventana de 30 s (`Inconclusive`):
     - *Cuenta registrada:* *"No fue posible restablecer la conexión a tiempo. La partida terminó como inconclusa y no afectará tus estadísticas."*
     - *Invitado:* *"No fue posible restablecer la conexión a tiempo. La partida terminó como inconclusa."*
   - **Acuerdo de arquitectura (`ORD-04 / C2`):** **Decisión cerrada.** Se descarta un monitoreo de actividad independiente para partidas. Ante cortes de red o del servidor, el monitoreo único de sesión notifica a los canales de juego y el propio canal detecta cierres explícitos.

     | Parámetro | Valor |
     | --- | --- |
     | Envío de latido de sesión (cliente) | Cada 5 s (tiempo máximo por intento: 2 s) |
     | Detección de pérdida en cliente | Tras 2 intentos fallidos consecutivos (~10–14 s) |
     | Detección de pérdida en servidor | 15 s sin latido (margen de verificación: 0–2 s) |
     | Ventana de reconexión de partida | 30 s con el turno en curso (margen de cierre: 0–1 s) |
     | Revocación por inactividad | 3 min sin actividad |
     | Vigencia base de sesión | 1 h (protegida durante partida o sala conectada) |

     *Nota:* En un corte silencioso completo, la conclusión inconclusa ocurre entre 45 y 48 s después del último latido válido. El diseño cubre cortes completos de red o servidor, no bloqueos silenciosos aplicados únicamente al puerto de partidas.
   - **Verificación (`ORD-05` / `ORD-09`):** Verificar trazas en ambos extremos durante corte real de red en equipos distintos y documentar la evidencia.

---

#### C3 — El servidor se detiene abruptamente y reinicia (invitado + registrada)
**Origen:** `CU-16` (`FE-01`) y `CU-28` (*Entrar como invitado*).

1. **Objetivo (cómo debe comportarse para darlo por cerrado)**
   - **Comportamiento del sistema:** El cliente distingue la desconexión inicial del rechazo posterior cuando el servidor reiniciado ya no reconoce el token en memoria (`InvalidSession`). Al recibir `InvalidSession`, limpia sesión y canales locales.
   - **Qué ve el usuario:**
     - *Al caer el servidor:* aviso de desconexión temporal.
     - *Al reiniciar y rechazar sesión:* explicación clara de por qué la sesión dejó de ser válida (sin culpar al usuario). Al invitado se le indica que su sesión temporal terminó y debe volver a ingresar; a la cuenta registrada se le devuelve al flujo de acceso.
   - **Trazabilidad esperada:**
     - *Servidor:* log del rechazo de sesión inexistente/inválida tras el reinicio (`SessionAuditLoggingTests`).
     - *Correlación:* corte inicial registrado solo en cliente; rechazo posterior de `SessionFault` / `InvalidSession` con correlación entre servidor y cliente.

2. **Estado actual (qué existe hoy en el código)**
   - **Ya implementado en servidor:** Devuelve `InvalidSession` cuando el token ya no existe tras reinicio y audita rechazos de sesión (`SessionServiceTests`, `SessionAuditLoggingTests`).
   - **Ya implementado en cliente:** Ante rechazo explícito de sesión limpia `CurrentSession`, muestra un único aviso y regresa a `LoginScreenPage` (`SessionInvalidationTests`: `SessionRejection_MainWindow_ReturnsToLogin`, `SessionRejection_MainWindow_DisplaysOneNotice`).
   - **Brecha actual:** Falta verificar que el mensaje diferencie con claridad la indisponibilidad transitoria del rechazo de sesión y que el flujo específico para invitado indique correctamente que debe volver a entrar.

3. **Qué falta acordar o hacer**
   - **Decisión cerrada (Opción A):** Se mantiene `InvalidSession` como un único estado en contrato (sin cambios en WCF). El cliente diferencia el mensaje según el rol sin culpar al usuario ni mencionar pérdida de datos:
     - *Cuenta registrada:* explicar que la sesión ya no está disponible (expiró o el servidor se reinició) y pedir que **inicie sesión nuevamente**.
     - *Invitado:* explicar que su sesión temporal terminó o ya no está disponible y pedir que **vuelva a ingresar como invitado (o inicie sesión)**.
   - **Pendiente (`ORD-03` / `ORD-05`):** Aplicar los textos aprobados en los recursos (`es-MX` / `en-US`) y validar el escenario de reinicio rápido del servidor:
     - *Cuenta registrada:* *"Tu sesión ya no está disponible porque expiró o el servidor se reinició. Por favor, inicia sesión nuevamente para continuar."* / *"Your session is no longer available because it expired or the server restarted. Please sign in again to continue."*
     - *Invitado:* *"Tu sesión temporal ya no está disponible porque expiró o el servidor se reinició. Vuelve a ingresar como invitado o inicia sesión con una cuenta para continuar."* / *"Your guest session is no longer available because it expired or the server restarted. Please enter again as a guest or sign in with an account to continue."*

---

#### C4 — Se detiene el servidor con la pantalla de resultado abierta
**Origen:** `CU-16` (`FA-04` / `FA-06` / `FE-03`) y `CU-18` (*Mostrar historial de partidas*).

1. **Objetivo (cómo debe comportarse para darlo por cerrado)**
   - **Comportamiento del sistema:**
     - *Caso A (resultado ya guardado):* la partida ya quedó persistida en BD antes de mostrarse la conclusión; al pulsar «Continuar» con el servidor apagado, el cliente detecta la desconexión sin afirmar que el resultado se perdió. Al volver a iniciar sesión, el puntaje aparece actualizado.
     - *Caso B (guardado fallido o pendiente):* desde la conclusión se advierte que el resultado podría no haberse guardado; si el servidor se detiene antes de sincronizar, no se afirma persistencia confirmada.
   - **Qué ve el usuario:** Mensajes consistentes con la realidad del guardado: en el Caso A solo aviso de desconexión al intentar continuar (sin decir que falló el guardado); en el Caso B advertencia clara de incertidumbre.
   - **Trazabilidad esperada:**
     - *Servidor:* log de guardado confirmado previo al cierre o de fallo pendiente de sincronización (`MatchAuditLoggingTests`).
     - *Cliente:* traza local si el servidor ya está detenido al pulsar «Continuar».

2. **Estado actual (qué existe hoy en el código)**
   - **Ya implementado en servidor:** En `1dbf7f5` intenta guardar antes de notificar la conclusión y marca `IsPersistencePending = true` únicamente si falla (`MatchPersistenceNoticeTests`).
   - **Ya implementado en cliente:** Mapea `IsPersistencePending` (`MatchConclusionPersistenceTests`) y muestra `Game_PersistencePendingMessage` solo cuando está pendiente (`MatchScreenTests.Persistence`).
   - **Brecha actual:** El alcance de `1dbf7f5` quedó pausado en `ORD-02` porque Pedro indicó que no estaba terminado. Falta validar qué mensaje muestra el cliente al pulsar «Continuar» cuando el servidor ya se detuvo tras una conclusión confirmada y verificar la persistencia del puntaje al reingresar.

3. **Qué falta acordar o hacer**
   - **Decisión cerrada (`ORD-02`):** Se destraba el bloque pausado `1dbf7f5` ejecutando ambos frentes:
     1. **Cliente (`ORD-02` / `ORD-03`):** Revisar el flujo al pulsar «Continuar» con servidor caído para asegurar mensajes descriptivos y consistentes con el estado real (sin insinuar fallo de guardado cuando `IsPersistencePending = false`), y completar/ajustar las pruebas correspondientes.
     2. **Servidor (`ORD-02`):** Auditar todas las rutas de finalización de partida (incluida desconexión / `ConnectionLost`, además de `ForfeitMatch`, `PlacePiece` y `ProcessTurnTimeouts`) para confirmar que todas pasan por el guardado previo y reportan el estado correcto.
   - **Verificación (`ORD-05`):** Completar las pruebas automatizadas de frontera y el recorrido manual separado de pulsar «Continuar» con servidor detenido y verificar el puntaje al volver a iniciar sesión.

---

#### C5 — Registro de cuenta con SMTP inaccesible
**Origen:** `CU-01` (*Crear cuenta*) — paso 11 del FN → `FE-02` (*No se puede preparar el correo de verificación*).

1. **Objetivo (cómo debe comportarse para darlo por cerrado)**
   - **Comportamiento del sistema:** Mientras SMTP esté inaccesible, el usuario **no puede completar** el registro aunque se haya aceptado la solicitud inicial en cola; al restablecer SMTP, puede finalizar el registro.
   - **Qué ve el usuario:** El cliente distingue tres estados sin dar falsas confirmaciones: *solicitud aceptada*, *entrega de código fallida o pendiente* y *registro completado*.
   - **Trazabilidad esperada:**
     - *Servidor:* log del intento de registro y del fallo en el envío/cola SMTP con detalle técnico sanitizado (sin credenciales SMTP, contraseñas ni códigos en texto plano; ver `AccountAuditLoggingTests`), más registro de entrega exitosa al restablecer SMTP.
     - *Correlación:* si el fallo ocurre durante la petición WCF directa, `CorrelationID` coincidente entre servidor y cliente; si ocurre en worker asíncrono de correo, traza en servidor del fallo y reintento.

2. **Estado actual (qué existe hoy en el código)**
   - **Ya implementado en servidor:** Validación de registro, auditoría sanitizada de solicitudes y configuración/envío SMTP (`RequestRegistrationCodeTests`, `CompleteRegistrationTests`, `AccountAuditLoggingTests`, `SmtpEmailSenderIntegrationTests`, `AccountOnboardingSystemTests`).
   - **Ya implementado en cliente:** Flujo de creación de cuenta con pruebas unitarias/UI (`AccountCreationScreenTests`, `AccountCreationViewModelTests`, `RegistrationTransportTests`).
   - **Brecha actual:** Falta evidencia integrada/manual de ambas fases con SMTP caído y luego restablecido (qué persiste exactamente, qué registra el worker al fallar/reintentar y qué mensaje exacto ve el usuario en cliente).

3. **Qué falta acordar o hacer**
   - **Decisión cerrada (`CU-01`):** Prevalece `CU-01` sobre la nota histórica de `Observaciones.md` (L374): **no se crea cuenta activa sin verificar el código** y se mantiene la cola de envío.
   - **Acuerdo técnico (`ORD-03` / revisión con César):** Después de agotar los intentos máximos de envío sin respuesta de SMTP, el cliente debe enterarse de que **no se logró enviar el correo**. Revisar cómo recibe el cliente ese resultado desde la cola asíncrona (p. ej. si el worker agota reintentos mientras el usuario espera el código, o si se requiere estado/consulta o tiempo de espera acotado).
   - **Nota técnica de trabajo (Fase 3 — por implementar y validar, no definitiva):**
     - *Enfoque elegido:* **polling genérico con `CorrelationId`** sobre un almacén en memoria (`EmailDeliveryStore`), reutilizando el `EmailMessage.CorrelationId` que ya generan `TemplatedEmailSender` / `CorrelationContext` y registran los logs de `EmailDeliveryWorker`. Cubre internamente las 4 operaciones SMTP (`VerificationRegistration`, `VerificationPasswordReset`, `VerificationLogin`, `MatchInvitation`) con una sola operación de consulta WCF (`GetEmailDeliveryStatus(string correlationId)`) y estados `Unknown` / `Pending` / `Sent` / `Failed`.
     - *Parámetros propuestos y referencia:*

       | Parámetro | Valor propuesto | Referencia |
       | --- | --- | --- |
       | Timeout por intento (`SmtpEmailSender`) | `4000 ms` (4 s) | NN/g (límite de 10 s en flujos interactivos) frente a RFC 5321 §4.5.3.2 (MTAs). |
       | Reintentos en `5xx` / Auth | `0` *(ya implementado)* | RFC 5321 §4.2 y códigos SMTP `535`/`550` de Gmail. |
       | Intentos en red / `4xx` (`EmailDeliveryWorker`) | `2` (1 inicial + 1 reintento) | Azure Retry Pattern y AWS Builders' Library (evitar *retry storms* y límites `421`/`454`). |
       | Espera entre intentos (`RetryDelay`) | `1 s` | Peor caso total: `4 + 1 + 4 = 9 s` (< 10 s NN/g). |
       | Retención en memoria (TTL) | `expiresAtUtc` del mensaje | Acota memoria sin tablas nuevas en BD (5 min en códigos). |
       | Polling en cliente | Cada `1.5–2 s`, máx. `12 s` | Cubre peor caso del servidor (`9 s`) + `3 s` de margen WCF. |

   - **Mensajes aprobados (`ORD-03`):**
     - *Solicitud aceptada en cola:* *"Tu solicitud fue recibida. Estamos enviando el código de verificación a tu correo."*
     - *Fallo tras agotar reintentos:* *"No se pudo enviar el correo de verificación en este momento. Verifica tu dirección o inténtalo nuevamente más tarde."*
   - **Verificación (`ORD-04` / `ORD-05`):** Probar ambas fases (SMTP caído y SMTP restablecido), verificar qué persiste en BD, qué registra el worker al fallar/reintentar (sin datos sensibles) y el mensaje final en cliente.
