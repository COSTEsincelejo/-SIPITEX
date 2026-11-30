# Informe de pruebas — SIPITEX

**Fecha de ejecución:** 2026-11-11 (UTC)  
**Comando principal:** `dotnet test Sipitex.slnx`  
**Cobertura:** Coverlet collector XPlat (`--collect:"XPlat Code Coverage"`)  
**Artefacto:** [`artifacts/cobertura-resumen.json`](artifacts/cobertura-resumen.json) (XML Cobertura completo ~11 MB no versionado; regenerar con coverlet)

> Cifras de este informe: **medidas en la fecha indicada**. No se inventan totales ni tasas distintas.

> **Actualización 2026-11-30:** después de los PR #164 a #169 (correcciones del flujo, despacho, traslados y dependencias), `dotnet test` en el Codespace con PostgreSQL da **810 / 810 pasando, 0 fallidas, 0 omitidas** (~76 s). La cobertura **no** se volvió a medir; las cifras de cobertura de abajo son del 2026-11-11.

## 1. Resumen ejecutivo

| Ítem | Resultado |
|------|-----------|
| Pruebas automatizadas | **Passed 768 / Failed 0 / Skipped 0 / Total 768** |
| Duración (1.ª corrida sin énfasis en cobertura) | **~19 s** |
| Duración (2.ª corrida con recolección de cobertura) | **~17 s** |
| Cobertura líneas (global) | **87.06 %** (57 202 / 65 702) |
| Cobertura ramas (global) | **48.05 %** |
| Rendimiento / pentest / UAT | **No se hicieron** |

**Veredicto:** la suite automatizada pasa completa. Quedan pendientes pruebas no funcionales de carga, pentest y aceptación de usuario institucional.

## 2. Resultados `dotnet test`

| Métrica | Valor |
|---------|-------|
| Failed | **0** |
| Passed | **768** |
| Skipped | **0** |
| Total | **768** |
| Duration (corrida de regresión) | **~19 s** |
| Duration (corrida con cobertura) | **~17 s** |

Proyecto de pruebas: `tests/Sipitex.Tests` (~118 archivos `*Tests*.cs`).

### Integración destacada (existen en el repo)

- `tests/Sipitex.Tests/Integration/FlujoCompletoCmtcE2ETests.cs`
- `tests/Sipitex.Tests/Integration/SolicitudMaterialFlowTests.cs`

## 3. Cobertura Coverlet XPlat

Fuente del XML: atributo raíz  
`line-rate="0.8706" branch-rate="0.4805" lines-covered="57202" lines-valid="65702"`.

### 3.1 Global

| Indicador | Valor |
|-----------|-------|
| Line-rate | **87.06 %** |
| Branch-rate | **48.05 %** |
| Lines covered / valid | **57 202 / 65 702** |

### 3.2 Por paquete (line-rate del XML)

| Paquete | Line-rate | Nota |
|---------|-----------|------|
| Sipitex.Application | **81.3 %** (0.8134) | |
| Sipitex.Domain | **91.3 %** (0.9135) | |
| Sipitex.Infrastructure | **97.2 %** (0.9718) | |
| Sipitex.Web.Views | **20.9 %** (0.2094) | Razor; baja cobertura esperable |
| Sipitex.Web | **46.1 %** (0.4609) | Controllers / Program / UI host |

## 4. npm audit

| Ámbito | Resultado |
|--------|-----------|
| App web (`src/Sipitex.Web`) | **N/A** — no hay `package.json` de la aplicación (solo librerías vendor en `wwwroot/lib`) |
| `docs/diagramas` (mermaid-cli) | **PENDIENTE** si se decide auditar el árbol de generación de diagramas |

## 5. Vulnerabilidades NuGet

**Estado al 2026-11-30:** sin paquetes vulnerables en Infrastructure, Web, Tests ni DataMigration, después del PR #169. Detalle y tabla de versiones: [`VULNERABILIDADES.md`](VULNERABILIDADES.md).

Hallazgos del escaneo del 2026-11-11 (ya corregidos):

- MailKit 4.14.1 — Moderate — GHSA-9j88-vvj5-vhgr → 4.18.2
- MimeKit 4.14.0 — Moderate — GHSA-g7hc-96xr-gvvx → 4.18.2
- System.Security.Cryptography.Pkcs 8.0.1 / 10.0.9 — High + Moderate → 10.0.15
- System.Security.Cryptography.Xml 10.0.9 — múltiples High → 10.0.15

## 6. Pruebas no ejecutadas (explícito)

| Tipo | Estado |
|------|--------|
| Pruebas de rendimiento / carga | **NO se hicieron** |
| Pruebas de seguridad (pentest) | **NO se hicieron** |
| UAT (aceptación con el centro) | **NO se hicieron** |

El plan funcional manual de cascada permanece en [`docs/04-Pruebas.md`](../04-Pruebas.md); este informe no lo sustituye como acta UAT firmada.

## 7. Evidencias

| Archivo | Descripción |
|---------|-------------|
| `artifacts/cobertura-resumen.json` | Resumen Coverlet (misma corrida; XML completo no versionado) |
| `artifacts/sipitex-vuln-web.txt` | Salida vulnerable — proyecto Web |
| `artifacts/sipitex-vuln-infra.txt` | Salida vulnerable — proyecto Infrastructure (2026-11-11) |
| `artifacts/sipitex-vuln-2026-11-30.txt` | Salida sin vulnerables — todos los proyectos (2026-11-30) |
