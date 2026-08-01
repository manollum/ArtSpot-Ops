# Integración ArtSpot (solo lectura)

Este módulo consulta el sistema original sin modificarlo.

## Configuración local

La integración queda deshabilitada por defecto. En desarrollo, ejecutar desde
la carpeta del proyecto:

```powershell
dotnet user-secrets set "ArtSpot:Enabled" "true"
dotnet user-secrets set "ArtSpot:Username" "USUARIO_REAL"
dotnet user-secrets set "ArtSpot:Password" "CONTRASEÑA_REAL"
```

La URL y las rutas no sensibles están en `appsettings.json`. No guardar
credenciales, cookies ni tokens en archivos o commits.

## Diagnóstico

Con `ASPNETCORE_ENVIRONMENT=Development`, abrir:

```text
/Diagnostics/ArtSpot
```

La página permite:

- comprobar si existe configuración sin revelar valores;
- iniciar sesión y consultar el calendario;
- mostrar hasta 20 eventos desde la fecha local de Buenos Aires;
- consultar un único detalle por ID;
- visualizar campos HTML detectados y el DTO interpretado.

La página no se encuentra disponible fuera de Development.

## Contrato confirmado el 30/07/2026

- Calendario: `GET /Reserva/reservafuncion/GetCalendarInfo`, con parámetros
  obligatorios `START` y `END`.
- Detalle: `GET /Reserva/reservafuncion/Cierre/{id}`.
- El login se descubre desde el formulario HTML real. No se fijan en código
  la ruta, los nombres de usuario/contraseña ni el token antiforgery.
- Campos confirmados en el detalle:
  `CAPACIDAD_MAXIMO`, `CAPACIDAD_TOTAL`, `BECAS`, `DOCENTES`,
  `ID_RESERVA_FUNCION`, `ID_COLEGIO`, `ID_SALA`,
  `OBSERVACION_COLEGIO`, `OBSERVACION_SALA`,
  `OBSERVACION_BOLETERIA`, `OBSERVACION_ACOMODACION`,
  `TQ_NORMAL`, `TP_NORMAL`, `TT_NORMAL`, `PE`,
  `TQ_ESPECIAL`, `TP_ESPECIAL`, `TT_ESPECIAL`,
  `TQ_REAL`, `TP_REAL`, `TT_REAL` y `CONFIRMADO`.

Los nombres visibles de colegio y sala todavía no están confirmados como
campos del formulario; por eso el parser no los inventa a partir de los IDs.

## Sincronización y agrupamiento

- La pantalla principal consulta únicamente la fecha seleccionada.
- El calendario aporta el nombre del colegio y la fecha/hora.
- Cada detalle aporta `ID_SALA`, tickets, precios, capacidad y observaciones.
- Las reservas se agrupan por fecha local, hora local e `ID_SALA`.
- Si falta `ID_SALA`, la reserva queda aislada y genera una advertencia.
- Se permiten como máximo tres consultas de detalle simultáneas.
- Los resultados se mantienen cinco minutos en memoria para evitar solicitudes
  repetidas al sistema original.
- Si la integración está deshabilitada o falla, el prototipo conserva sus datos
  de demostración.
- La pantalla de tiempos utiliza fecha y hora completas con UTC−03:00.

La detección inicial de efectivo o transferencia se encapsula en
`PaymentExpectationParser`, conserva el texto fuente y se considera de confianza
media. El encargado siempre puede corregirla antes de guardar.

## Limitación observada en el entorno Codex

La compilación y la página local funcionan. La prueba de `HttpClient` contra
el servidor externo fue bloqueada por Schannel antes de enviar la solicitud
(`SEC_E_NO_CREDENTIALS`). El acceso autenticado desde el navegador sí fue
validado. Esto corresponde al entorno aislado de ejecución, no a una respuesta
de ArtSpot ni a credenciales rechazadas.
