# Guía de agentes de IA con .NET

Guía práctica, en español y de código abierto, para diseñar, construir y llevar a producción **agentes de IA con .NET**.

Usa la pila actual de Microsoft para IA en .NET:

- **Microsoft.Extensions.AI** para hablar con cualquier modelo.
- **Model Context Protocol (MCP)** para las herramientas.
- **Microsoft Agent Framework** para los agentes y los workflows.

Todo con **cualquier proveedor de modelos**: OpenAI, Azure OpenAI / Microsoft Foundry, Anthropic, Google Gemini / Vertex AI o modelos locales.

> **Última revisión general:** 15 de diciembre de 2026 · **.NET:** 10 (LTS); lo exclusivo de .NET 11 se indica
>
> El ecosistema cambia muy rápido. Cada documento indica la fecha en que se verificó y el estado (GA, RC, preview o alfa) de lo que explica. Si encuentras algo desfasado, abre una *issue*.

---

## Qué incluye

- **19 documentos** organizados en cuatro bloques, de los fundamentos a la producción.
- **[Labs](labs/README.md):** proyectos pequeños y ejecutables, uno por concepto, para probar cada funcionalidad por separado. Un lanzador los reúne en un menú: `dotnet run --project labs/00-lanzador`.

## Índice

### Bloque A · Fundamentos

| # | Documento | Nivel |
|---|---|---|
| 01 | [Introducción y mapa del ecosistema .NET para IA](docs/01-introduccion-ecosistema.md) | Básico |
| 02 | [Preparación del entorno](docs/02-entorno.md) | Básico |
| 03 | [Microsoft.Extensions.AI a fondo](docs/03-microsoft-extensions-ai.md) | Básico |
| 04 | [Herramientas (*function calling*)](docs/04-herramientas.md) | Básico |

### Bloque B · Construir agentes con Microsoft Agent Framework

| # | Documento | Nivel |
|---|---|---|
| 05 | [Primer agente y sesiones](docs/05-primer-agente-sesiones.md) | Básico |
| 06 | [Ingeniería de contexto y memoria](docs/06-contexto-memoria.md) | Intermedio |
| 07 | [RAG: dar conocimiento al agente](docs/07-rag.md) | Intermedio |
| 08 | [MCP: consumir y publicar herramientas](docs/08-mcp.md) | Intermedio |
| 09 | [Agent Harness y *skills*](docs/09-harness-skills.md) | Intermedio |

### Bloque C · Sistemas multiagente e integración

| # | Documento | Nivel |
|---|---|---|
| 10 | [Workflows y orquestación multiagente](docs/10-workflows-orquestacion.md) | Avanzado |
| 11 | [Agentes duraderos y de larga duración](docs/11-agentes-duraderos.md) | Avanzado |
| 12 | [Interoperabilidad: A2A y otros SDK de agentes](docs/12-a2a-interoperabilidad.md) | Avanzado |
| 13 | [Interfaces de usuario para agentes](docs/13-interfaces-usuario.md) | Intermedio |

### Bloque D · Llevarlo a producción

| # | Documento | Nivel |
|---|---|---|
| 14 | [Hosting y despliegue](docs/14-hosting-despliegue.md) | Intermedio |
| 15 | [Observabilidad](docs/15-observabilidad.md) | Intermedio |
| 16 | [Evaluación y pruebas](docs/16-evaluacion-pruebas.md) | Intermedio |
| 17 | [Seguridad y gobernanza](docs/17-seguridad-gobernanza.md) | Avanzado |
| 18 | [Rendimiento y costes](docs/18-rendimiento-costes.md) | Intermedio |
| 19 | [Migración desde Semantic Kernel y AutoGen](docs/19-migracion-semantic-kernel.md) | Intermedio |

### Anexos

| | Anexo | Para qué |
|---|---|---|
| A | [Paquetes NuGet y estado](anexos/A-paquetes-nuget.md) | Versión y estado (GA, RC, preview, alfa) de cada paquete, avisos experimentales y cómo comprobarlos |
| B | [Glosario](anexos/B-glosario.md) | Los términos de la guía, con el documento donde se explican |
| C | [Recursos oficiales](anexos/C-recursos.md) | Documentación, especificaciones y repositorios oficiales, por tema |

## Por dónde empezar

No hace falta leerlo todo. Elige el itinerario que encaje contigo:

| Si eres… | Lee |
|---|---|
| Desarrollador .NET sin experiencia en IA | 01 → 05, 07 y sus labs |
| Quien va a construir agentes | 03 → 13 |
| Responsable de arquitectura o de llevarlo a producción | 06, 14 → 18 |
| Un equipo que ya usa Semantic Kernel o AutoGen | 01, 03 → 05, 10, 19 |

## Requisitos

- **SDK de .NET 10**: todos los labs usan .NET 10 (`global.json` fija la banda 10.0.x).
- Un editor: Visual Studio 2026, VS Code con C# Dev Kit o JetBrains Rider.
- Acceso a **al menos un modelo**: una clave de OpenAI, Azure OpenAI, Anthropic o Google, o un modelo local con [Ollama](https://ollama.com) o [Foundry Local](https://learn.microsoft.com/azure/foundry-local/).
- Para algunos labs: Docker (el emulador de Durable Task Scheduler del lab 11 y, si quieres, el panel de Aspire para las trazas del lab 15). Para la práctica del documento 14, la CLI de Aspire.

> [!WARNING]
> Llamar a modelos en la nube **cuesta dinero**. Cada lab indica si puede ejecutarse con un modelo local y gratuito.

> [!IMPORTANT]
> **Nunca subas claves al repositorio.** Los labs leen la configuración de `dotnet user-secrets` o de variables de entorno; los ficheros `*.example.json` solo muestran qué valores hacen falta.

## Estructura del repositorio

```
├── docs/          Documentos de la guía (01 a 19)
├── anexos/        Paquetes, glosario y recursos
└── labs/          Proyectos pequeños y ejecutables, uno por concepto (ver labs/README.md)
```

## Contribuir

Las contribuciones son bienvenidas, sobre todo para mantener la guía al día:

- **Contenido desfasado:** una API que ha cambiado, un paquete que ha salido de preview, un enlace roto.
- **Errores:** en el texto o en el código de los labs.
- **Propuestas:** temas nuevos o ejemplos que ayuden a entender mejor algo.

Abre una *issue* antes de cambios grandes. Al proponer un cambio, indica la versión del paquete y la fuente oficial que lo respalda.

## Licencia

- **Documentos:** [Creative Commons Atribución 4.0 Internacional (CC BY 4.0)](LICENSE).
- **Código** (labs y fragmentos): [MIT](LICENSE-CODE).

Esta guía es un proyecto independiente y **no está afiliada** a Microsoft, OpenAI, Anthropic, Google ni a ningún otro fabricante mencionado. Las marcas citadas pertenecen a sus respectivos propietarios. Casa Kilovatio, la empresa de los ejemplos, es ficticia.
