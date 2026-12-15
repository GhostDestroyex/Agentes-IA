# 02 · Preparación del entorno

> **Nivel:** Básico · **Requisitos previos:** [01](01-introduccion-ecosistema.md)
> **Última verificación:** 2026-12-15 · **.NET:** 10 / 11 · **Herramientas:** SDK de .NET 10.0, Aspire CLI 17, plantillas de IA (ver sección 6)
> **Labs:** [configuración común de los labs](../labs/README.md)

## Qué vas a aprender

- Qué hay que instalar, y qué es opcional, para seguir la guía.
- Cómo conseguir acceso a un modelo, también gratis y en local.
- Cómo guardar claves y configuración sin que acaben en el repositorio.
- Qué plantillas de proyecto existen para IA en .NET.
- Cómo ejecutar el primer lab para comprobar que todo funciona.

---

## 1. Qué necesitas

| Herramienta | ¿Obligatoria? | Para qué |
|---|---|---|
| **SDK de .NET 10** | Sí | Compilar y ejecutar todo el código de la guía |
| **SDK de .NET 11** | No | Solo para lo que es exclusivo de .NET 11 (componentes de IA de Blazor) |
| **Editor** (Visual Studio 2026, VS Code o Rider) | Sí | Escribir y depurar código |
| **Acceso a un modelo** (en la nube o local) | Sí | Cualquier ejemplo que llame a un modelo |
| **Docker** | No | El emulador de Durable Task Scheduler (lab 11), los contenedores del documento 14 y, si quieres, una base de datos vectorial persistente (documento 07) |
| **Aspire CLI** | No | Orquestar aplicaciones con varios servicios y ver trazas de IA (documentos 14 y 15) |

---

## 2. SDK de .NET

La guía usa **.NET 10** como base: es la versión con soporte a largo plazo (LTS). **.NET 11** salió en noviembre de 2026 con soporte estándar de dos años, y solo se necesita para los apartados que lo indiquen.

En Windows, con `winget`:

```powershell
winget install Microsoft.DotNet.SDK.10
```

```powershell
winget install Microsoft.DotNet.SDK.11
```

En macOS y Linux, sigue las [instrucciones oficiales de descarga](https://dotnet.microsoft.com/download).

Comprueba qué SDK tienes:

```powershell
dotnet --list-sdks
```

El repositorio incluye un `global.json` que pide el SDK 10.0 o una versión posterior dentro de la serie 10. Si tienes instalados el SDK 10 y el 11, el repositorio usará el 10 para compilar los labs; con solo el SDK 11, `dotnet` dará un error.

---

## 3. Editor

Cualquiera de estos sirve:

- **Visual Studio 2026** con la carga de trabajo *ASP.NET y desarrollo web*.
- **Visual Studio Code** con la extensión **C# Dev Kit**.
- **JetBrains Rider**.

Las extensiones de Aspire para Visual Studio y VS Code permiten arrancar y depurar aplicaciones con varios servicios desde el editor (documento 14).

---

## 4. Acceso a un modelo

Todo el código de la guía usa `IChatClient` (documento 03), así que **puedes usar el proveedor que prefieras** y cambiarlo después sin tocar el código.

| Proveedor | Cómo conseguir acceso | Coste |
|---|---|---|
| **OpenAI** | Crea una clave en la [plataforma de OpenAI](https://platform.openai.com) | Pago por uso |
| **Azure OpenAI / Microsoft Foundry** | Crea un recurso y un despliegue de modelo en el [portal de Microsoft Foundry](https://ai.azure.com) | Pago por uso, dentro de tu suscripción de Azure |
| **Anthropic** | Crea una clave en la [consola de Claude](https://platform.claude.com) | Pago por uso |
| **Google Gemini** | Crea una clave en [Google AI Studio](https://aistudio.google.com) | Tiene un nivel gratuito con límites |
| **Google Vertex AI** | Activa Vertex AI en un proyecto de [Google Cloud](https://console.cloud.google.com) | Pago por uso, dentro de tu proyecto |
| **GitHub Models** | Usa un token de GitHub con acceso a [GitHub Models](https://docs.github.com/github-models) | Gratis con límites; útil para probar |
| **Ollama** (local) | Instala [Ollama](https://ollama.com) y descarga un modelo | Gratis; usa tu equipo |
| **Foundry Local** (local) | Instala [Foundry Local](https://learn.microsoft.com/azure/foundry-local/) | Gratis; usa tu equipo |

### ¿Cuál elegir para aprender?

- **Para empezar sin gastar:** Ollama, Foundry Local o el nivel gratuito de Gemini o GitHub Models.
- **Para probar herramientas y agentes en serio:** un modelo grande en la nube. Con los modelos locales pequeños se aprende el mecanismo, pero fallan más al elegir y rellenar herramientas.
- **Para empresas en Azure:** Azure OpenAI / Microsoft Foundry, con autenticación de Microsoft Entra ID en lugar de claves.

> [!WARNING]
> Pon un **límite de gasto** en la consola del proveedor antes de empezar. Un bucle mal programado que llama al modelo sin parar puede consumir mucho en poco tiempo.

### Modelos locales

**Ollama:**

```powershell
winget install Ollama.Ollama
```

```powershell
ollama pull llama3.2
```

Elige un modelo que admita *tool calling* (herramientas); la [biblioteca de modelos de Ollama](https://ollama.com/search?c=tools) permite filtrarlos. Ollama expone su API en `http://localhost:11434`.

**Foundry Local** descarga y ejecuta modelos optimizados para tu hardware y ofrece una API compatible con OpenAI. Sigue su [guía de inicio](https://learn.microsoft.com/azure/foundry-local/get-started). Desde .NET se puede usar con su SDK (`Microsoft.AI.Foundry.Local`) o, como cualquier servicio compatible con OpenAI, indicando su dirección.

---

## 5. Claves y configuración: nunca en el código

Una clave de API es como una contraseña con tarjeta de crédito asociada. Las reglas de la guía son:

1. **Nunca** en el código fuente ni en ficheros del repositorio (`appsettings.json` incluido).
2. **En desarrollo:** `dotnet user-secrets` o variables de entorno.
3. **En producción:** identidad administrada (*managed identity*) cuando el proveedor lo permite, y si no, un almacén de secretos como Azure Key Vault.

### user-secrets

`dotnet user-secrets` guarda los valores en tu perfil de usuario, fuera de la carpeta del proyecto. .NET los lee como cualquier otra configuración. En un proyecto tuyo:

```powershell
dotnet user-secrets init
```

```powershell
dotnet user-secrets set "Modelo:ApiKey" "tu-clave"
```

Los labs no necesitan `init`: comparten un mismo identificador de secretos (`agentes-ia-dotnet-labs`, que se indica con `--id`), así que configuras el modelo **una sola vez** y sirve para todos. Las instrucciones están en el [README de los labs](../labs/README.md).

### Variables de entorno

Útiles en contenedores y en CI. La jerarquía de configuración se escribe con doble guion bajo:

```powershell
$env:Modelo__Proveedor = "Ollama"
```

### Sin claves: Microsoft Entra ID y Google Cloud

- **Azure OpenAI / Foundry:** si inicias sesión con `az login` o desde Visual Studio, `DefaultAzureCredential` obtiene un token sin que tengas que manejar claves. En producción, la misma clase usa la identidad administrada de la aplicación.
- **Vertex AI:** `gcloud auth application-default login` deja unas credenciales locales que el SDK de Google usa automáticamente.

### Un único punto que conoce al proveedor

Separa **qué proveedor se usa** (configuración) del **resto del código** (que solo ve `IChatClient`). En los labs, ese punto es [`FabricaChatClient`](../labs/shared/Labs.Shared/FabricaChatClient.cs): lee la sección `Modelo` y devuelve el cliente adecuado. En tu aplicación puede ser una clase similar o el registro en inyección de dependencias (documento 03).

> [!IMPORTANT]
> Antes de hacer `git commit`, revisa que no hay claves en los cambios. El `.gitignore` del repositorio excluye los ficheros de secretos más habituales, pero no puede detectar una clave pegada dentro de un fichero de código.

---

## 6. Plantillas de proyecto

Microsoft publica plantillas de `dotnet new` para proyectos de IA. Cada una se instala desde su propio paquete:

| Plantilla | Nombre corto | Paquete | Estado | Qué crea |
|---|---|---|---|---|
| AI Chat Web App | `aichatweb` | `Microsoft.Extensions.AI.Templates` | Preview | Aplicación Blazor de chat con RAG sobre tus documentos |
| AI Agent Web API | `aiagent-webapi` | `Microsoft.Agents.AI.ProjectTemplates` | Preview | API web con un agente de Agent Framework |
| MCP Server App | `mcpserver` | `Microsoft.McpServer.ProjectTemplates` | GA | Servidor MCP local (stdio) o remoto (HTTP) |

Instalación:

```powershell
dotnet new install Microsoft.Extensions.AI.Templates
```

```powershell
dotnet new install Microsoft.Agents.AI.ProjectTemplates
```

```powershell
dotnet new install Microsoft.McpServer.ProjectTemplates
```

Ejemplos de uso:

```powershell
dotnet new aichatweb -n ChatTienda --provider ollama --vector-store local -F net10.0
```

```powershell
dotnet new aiagent-webapi -n AgenteTienda --provider openai -f net10.0
```

```powershell
dotnet new mcpserver -n HerramientasTienda --transport remote
```

> [!NOTE]
> Las plantillas `aichatweb` y `aiagent-webapi` crean proyectos para **.NET 11 por defecto**. Para .NET 10, añade `-F net10.0` (en `aichatweb`) o `-f net10.0` (en `aiagent-webapi`). Las opciones admitidas, incluidos los proveedores, se ven con `dotnet new <plantilla> --help`.

Las plantillas solo ofrecen algunos proveedores. Para otros, sustituye la creación del cliente como se explica en el documento 03.

---

## 7. Aspire

**Aspire** orquesta en local una aplicación con varios servicios (API, base de datos vectorial, servidor MCP…), y su panel muestra las trazas de cada llamada al modelo. La versión actual es la **17**, que requiere .NET 10.

Instala la CLI:

```powershell
winget install Microsoft.Aspire
```

En macOS y Linux, o con otros gestores, sigue la [guía de instalación de la CLI](https://aspire.dev/get-started/install-cli/). Comprueba la instalación con:

```powershell
aspire --version
```

Aspire 17 cambió la forma de añadir proyectos .NET al *AppHost*: ahora se hace con `AddDotnetProject` (paquete `Aspire.Hosting.Dotnet`), y `AddProject<T>` queda obsoleto. Si sigues tutoriales antiguos, ten en cuenta este cambio. Lo veremos en el documento 14.

---

## 8. Docker

El lab 11 necesita Docker para el emulador de Durable Task Scheduler, y la práctica del documento 14 genera contenedores. En el documento 07 puedes usar, si quieres, una base de datos vectorial en un contenedor (Qdrant o PostgreSQL con pgvector). Instala [Docker Desktop](https://www.docker.com/products/docker-desktop/) u otro motor compatible, como Podman, que Aspire también admite.

---

## 9. Comprobar que todo funciona

1. Clona el repositorio y compila los labs:

   ```powershell
   dotnet build labs/Labs.slnx
   ```

2. Configura tu modelo siguiendo el [README de los labs](../labs/README.md).
3. Ejecuta el primer lab:

   ```powershell
   dotnet run --project labs/03-proveedores
   ```

   También puedes abrir el menú con todos los labs y elegirlo allí ([lanzador](../labs/README.md#ejecutar-los-labs-desde-un-solo-proyecto)):

   ```powershell
   dotnet run --project labs/00-lanzador
   ```

Si ves una respuesta del modelo, el uso de tokens y un objeto extraído de un correo, el entorno está listo.

---

## 10. Problemas frecuentes

| Síntoma | Causa probable | Solución |
|---|---|---|
| `NU1507: Hay 2 orígenes de paquetes definidos` | Tienes orígenes NuGet privados además de nuget.org | El `nuget.config` del repositorio ya lo resuelve. En tus proyectos, usa un solo origen o configura la [asignación de orígenes](https://learn.microsoft.com/nuget/consume-packages/package-source-mapping) |
| `401 Unauthorized` | Clave incorrecta o caducada, o del proveedor equivocado | Revisa `Modelo:Proveedor` y `Modelo:ApiKey` con `dotnet user-secrets list --id agentes-ia-dotnet-labs` |
| `404` o «deployment not found» en Azure | En Azure, `Modelo:Modelo` es el nombre del **despliegue**, no el del modelo | Usa el nombre del despliegue y el endpoint `https://<recurso>.openai.azure.com/openai/v1/` |
| `Connection refused` con Ollama | Ollama no está en marcha | Arráncalo, o ejecuta `ollama serve` |
| El modelo ignora las herramientas | El modelo no admite *tool calling* | Elige un modelo que lo admita |
| `OPENAI001`, `MEAI001`… como error | Usas una API marcada como experimental, y los labs tratan los avisos como errores | Es intencionado: desactiva el aviso solo en esa línea (`#pragma warning disable`) y sé consciente de que la API puede cambiar |
| Una plantilla crea un proyecto `net11.0` | Las plantillas de IA usan .NET 11 por defecto | Añade la opción de framework (`-F net10.0` o `-f net10.0`) |

> **Verificación:** los labs compilan con el SDK 10 y la configuración de este documento (`dotnet build labs/Labs.slnx`, sin avisos). No se usaron claves reales.

---

## Resumen

- Solo necesitas el **SDK de .NET 10**, un editor y **acceso a un modelo**. Lo demás (Docker, Aspire, .NET 11) se añade cuando haga falta.
- Puedes aprender **gratis** con Ollama, Foundry Local o los niveles gratuitos de algunos proveedores.
- Las claves van en **user-secrets** o variables de entorno en desarrollo, y en **identidad administrada** o un almacén de secretos en producción. Nunca en el repositorio.
- Hay plantillas oficiales para un chat con RAG, una API con un agente y un servidor MCP.

**Anterior:** [01 · Introducción y mapa del ecosistema](01-introduccion-ecosistema.md) · **Siguiente:** [03 · Microsoft.Extensions.AI a fondo](03-microsoft-extensions-ai.md)

## Para saber más

- [Descargas de .NET](https://dotnet.microsoft.com/download)
- [Almacenamiento seguro de secretos en desarrollo (user-secrets)](https://learn.microsoft.com/aspnet/core/security/app-secrets)
- [Plantillas de IA para .NET](https://learn.microsoft.com/dotnet/ai/quickstarts/ai-templates)
- [Instalar la CLI de Aspire](https://aspire.dev/get-started/install-cli/)
- [Foundry Local](https://learn.microsoft.com/azure/foundry-local/)
- [Ollama](https://ollama.com)
