# Guion de exposición — 15 minutos (grupo de hasta 6 integrantes)

> Miércoles 2 de diciembre de 2026. Todos deben dominar **todo** el proyecto: la nota depende de la explicación y las
> decisiones técnicas, y el profesor puede preguntar a cualquiera. Vestimenta formal.

## Distribución de tiempos

| Min | Tema | Quién (ejemplo) | Qué decir / mostrar |
|---|---|---|---|
| 0:00–1:30 | **Problema y solución** | Integrante 1 | Clínica que agenda por teléfono → cruces y cobros manuales. VetCitas: reservas en línea con 3 roles. |
| 1:30–3:30 | **Diseño técnico** | Integrante 2 | Diagrama E-R (`docs/DISENO-TECNICO.md`), 6 tablas + Identity. Borrado lógico y precio copiado en la cita. |
| 3:30–5:30 | **Arquitectura y justificación** | Integrante 3 | Diagrama navegador → App Service → Azure SQL. **Por qué MVC** (1 despliegue, cookie segura, sin CORS). |
| 5:30–11:00 | **Demostración en vivo** | Integrantes 4 y 5 | Ver guion de la demo abajo. |
| 11:00–13:00 | **Seguridad y buenas prácticas** | Integrante 6 | Roles, DTOs + AutoMapper, DataAnnotations, CSRF, variables de entorno (mostrar `.env.example`, **no** los valores). |
| 13:00–14:30 | **Desafíos y soluciones** | Integrante 1 y 3 | Reservas simultáneas (prueba con 8 hilos), UTC vs hora local, reintentos de Azure SQL. |
| 14:30–15:00 | **Cierre** | Integrante 2 | Resumen, 31 pruebas automatizadas, mejoras futuras (correo, pasarela real, app móvil). |

## Guion de la demostración (≈ 5 min)

Antes de empezar: abrir la URL de la nube **un minuto antes** (la base gratuita puede estar en pausa y tarda en despertar)
y tener 3 pestañas con la sesión de cada rol, o cerrar y abrir sesión rápidamente.

1. **Cliente** (`cliente1@vetcitas.test`)
   1. *Mis mascotas* → mostrar las 2 mascotas.
   2. *Reservar*: elegir mascota, veterinario, servicio y fecha → **los horarios libres se cargan solos** (comentar el `fetch` a `/Citas/Horarios`).
   3. Reservar → estado **Pendiente** → *Pagar* con `4111 1111 1111 1111` (aprobada) → pasa a **Confirmada**.
   4. (Opcional) Reservar otra vez el mismo horario con otra pestaña → mostrar el mensaje "ya tiene una cita en ese horario".
   5. Mostrar el pago rechazado con `4000 0000 0000 0002`.
2. **Veterinario** (`vet1@vetcitas.test`)
   1. *Mi agenda*: solo ve sus citas. Abrir una cita **confirmada de ayer** → *Registrar atención* → diagnóstico → **Atendida**.
   2. Abrir el historial de la mascota y ver el diagnóstico.
3. **Administrador** (`admin@vetcitas.test`)
   1. *Panel*: KPIs y los 3 gráficos (citas por estado, ingresos, servicios más pedidos).
   2. *Usuarios*: mostrar roles y desactivar a un usuario.
   3. **Seguridad en vivo:** con la sesión de cliente escribir la URL `/Dashboard` → "Acceso denegado".
4. Enseñar en el código **una** cadena completa: `CitasController.Crear` → `CitaService.CrearAsync` → `MappingProfile`.

## Preguntas probables del profesor (prepararlas)

- **¿Por qué MVC y no API + Angular/React?** Ver tabla en `DISENO-TECNICO.md` §3.
- **¿Qué es un DTO y por qué AutoMapper?** Objeto que solo lleva lo que la vista necesita; evita exponer entidades y el over-posting. AutoMapper evita escribir el copiado campo por campo y `ProjectTo` consulta solo las columnas necesarias.
- **¿Qué hacen los DataAnnotations?** Declaran reglas (`[Required]`, `[StringLength]`, `[Range]`, `[RegularExpression]`, `[Compare]`) en el DTO; se validan en el navegador y de nuevo en el servidor (`ModelState.IsValid`).
- **¿Dónde se guardan las contraseñas y claves?** Contraseñas de usuarios: hash PBKDF2 de Identity. Claves del sistema: variables de entorno, nunca en Git.
- **¿Cómo evitan que dos clientes tomen la misma hora?** Transacción serializable + prueba de concurrencia con SQL Server real.
- **¿Cómo protegen una cita de otro cliente?** Todo acceso pasa por `Visibles(usuario)`; probamos que un cliente no puede ver, cancelar ni pagar la cita de otro.
- **¿Qué pasa si falla la base de datos?** Reintentos automáticos (`EnableRetryOnFailure`) y página de error amable.
- **¿Cómo se despliega?** `dotnet publish` → App Service (variables de entorno) → las migraciones se aplican solas al iniciar.
- **¿Qué es la pasarela simulada?** Valida con Luhn y vencimiento; tarjeta `4000…0002` siempre rechaza; detrás de la interfaz `IPasarelaPago` para cambiarla por una real.

## Checklist del día anterior

- [ ] URL de la nube abre y se puede iniciar sesión con los 3 roles.
- [ ] Datos de demostración cargados (hay citas de ayer "Confirmadas" para atender).
- [ ] Contraseña de demostración **a mano**, pero **no proyectada** en pantalla.
- [ ] Plan B: ejecución local (`dotnet run`) con el mismo SQL Server por si falla internet.
- [ ] Todos probaron explicar su parte en voz alta con cronómetro (15 min máx.).
