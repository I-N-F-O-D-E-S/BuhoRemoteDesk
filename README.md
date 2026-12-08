# BuhoRemoteDesk

Aplicación de escritorio en **C# (.NET 8 WinForms)** con arquitectura en capas para **control remoto de PC** (estilo AnyDesk) y **recolección + envío de inventario completo del equipo hacia un servicio REST**.

---

## Arquitectura del Proyecto

```text
BuhoRemoteDesk/
├── BuhoRemoteDesk.slnx
├── README.md
└── src/
    ├── BuhoRemoteDesk.Core/              # Capa de Dominio y Contratos
    │   ├── Interfaces/
    │   │   └── Contracts.cs              # ISystemInfoCollector, IRestTelemetryService, IScreenCaptureService, etc.
    │   └── Models/
    │       ├── PcSystemInfo.cs           # Modelo completo de hardware, SO, discos, red y monitores
    │       ├── RemoteControlModels.cs    # Frames JPEG, eventos de entrada y handshake
    │       └── RestTelemetryConfig.cs    # Configuración y resultado de envío REST
    │
    ├── BuhoRemoteDesk.Infrastructure/    # Capa de Negocio e Infraestructura
    │   ├── SystemInfo/
    │   │   └── WindowsSystemInfoCollector.cs  # Recolección vía WMI + APIs nativas de Windows
    │   ├── Rest/
    │   │   └── RestTelemetryService.cs        # Cliente HTTP/REST (JSON, API Key, Bearer Token)
    │   └── RemoteControl/
    │       ├── GdiScreenCaptureService.cs     # Captura de pantalla con compresión JPEG
    │       ├── Win32InputInjectorService.cs   # Inyección de mouse y teclado (SendInput / user32.dll)
    │       ├── RemoteProtocol.cs              # Protocolo binario TCP con framing
    │       ├── TcpRemoteHostServer.cs         # Servidor anfitrión (autenticación por ID/PIN)
    │       └── TcpRemoteViewerClient.cs       # Cliente visor remoto
    │
    └── BuhoRemoteDesk.App/               # Capa Vista (Windows Forms)
        ├── Program.cs
        └── Forms/
            ├── MainForm.cs               # Panel principal: Anfitrión, Visor, Info PC y REST
            ├── PinPromptDialog.cs        # Diálogo de verificación de PIN de seguridad
            └── RemoteViewerForm.cs       # Ventana de control remoto en tiempo real

api/                                      # API Python (FastAPI + SQLAlchemy + SQLite/MySQL)
├── main.py                               # Endpoints de Directorio por ID y Telemetría
├── requirements.txt
├── Dockerfile
└── captain-definition                    # Despliegue directo en CapRover
```

---

## Funcionalidades Principales

### 1. Interfaz Organizada por Zonas (Blanco & Naranja)
La aplicación cuenta con navegación lateral dividida en 4 zonas:
1. **Control Remoto:** Acceso entrante (nombre visible, ID de sesión, PIN con opción de mostrar/ocultar, copiar y regenerar) y conexión saliente hacia otra PC.
2. **Equipo y REST:** Resumen del hardware/SO del equipo, configuración de endpoint REST y vista previa JSON.
3. **Configuración:** Identidad visible del equipo, PIN permanente, bloqueo anti-manipulación, bandeja del sistema, inicio automático con Windows e instalación local.
4. **Registro de Actividad:** Auditoría en tiempo real de conexiones, seguridad y envíos REST.

### 2. Control Remoto de PC (estilo AnyDesk)
- **Modo Anfitrión (Host):**
  - ID de Sesión persistente de 9 dígitos y **PIN permanente** (o regenerable).
  - Escucha conexiones TCP en el puerto configurado (por defecto `7070`).
  - Transmite la pantalla en frames JPEG con calidad y FPS configurables.
  - Recibe e inyecta eventos reales de **mouse** y **teclado** mediante `SendInput` (`user32.dll`).
- **Modo Visor (Viewer):**
  - Conecta por IP/Hostname, puerto, ID de sesión (opcional) y PIN.
  - Muestra la pantalla remota en tiempo real con ajuste automático a la ventana, contador de FPS y control interactivo de mouse y teclado.

### 3. Seguridad, Bandeja del Sistema e Inicio con Windows
- **Protección Anti-Manipulación con PIN:** Impide cerrar la aplicación, detener el servidor anfitrión o abrir Configuración sin ingresar el PIN configurado.
- **System Tray:** Minimiza a la bandeja del sistema al cerrar (`--minimized` soportado al iniciar con Windows).
- **Instalación e Inicio Automático:** Registra la aplicación en `HKCU\...\Run` y permite instalarla en `%LocalAppData%\Programs\BuhoRemoteDesk` con acceso directo en el Menú Inicio.

### 4. Inventario Completo de la PC y Capa REST
`WindowsSystemInfoCollector` obtiene mediante WMI y .NET:
- **Equipo y Usuario:** nombre de máquina, dominio/grupo de trabajo, usuario actual, arquitectura 64-bit.
- **Sistema Operativo:** nombre, versión, compilación, arquitectura, fecha de último arranque y tiempo activo (*uptime*).
- **Procesador (CPU):** nombre, fabricante, núcleos físicos, procesadores lógicos, frecuencia máxima (MHz).
- **Memoria (RAM):** total, disponible, usada, porcentaje de uso y módulos físicos instalados.
- **Placa Base y BIOS:** fabricante, producto, número de serie, proveedor y versión de BIOS.
- **Tarjetas Gráficas (GPU):** nombre, versión de driver, VRAM y resolución actual.
- **Discos:** unidad, etiqueta, tipo, sistema de archivos, espacio total, libre, usado y porcentaje.
- **Interfaces de Red:** nombre, descripción, tipo, estado operativo, dirección MAC, IPs IPv4/IPv6 y velocidad (Mbps).
- **Monitores:** nombre de dispositivo, si es principal, resolución y bits por píxel.

### 3. Capa de Servicio REST
`RestTelemetryService` envía el objeto `PcSystemInfo` serializado en JSON (`camelCase`) vía `POST` HTTP/HTTPS a cualquier endpoint REST:
- Soporte para cabecera personalizada de **API Key** (ej. `X-Api-Key`).
- Soporte para autenticación **Bearer Token**.
- Timeout configurable y reporte detallado (`StatusCode`, `DurationMs`, `ResponseBody`, `ErrorMessage`).
- Opción de **auto-envío periódico** en segundos desde la interfaz.

---

## Requisitos y Ejecución

- **Sistema Operativo:** Windows 10 / 11
- **SDK:** .NET 8 SDK (`net8.0-windows`)

### Compilar y ejecutar desde consola
```powershell
dotnet build --configuration Release
dotnet run --project src/BuhoRemoteDesk.App/BuhoRemoteDesk.App.csproj
```

---

## Despliegue de la API Python en CapRover (`api/`)

La carpeta `api/` incluye una API en **FastAPI + SQLAlchemy ORM** lista para desplegar en **CapRover**:

1. **Almacenamiento persistente (SQLite por defecto):**
   - Usa `sqlite:////data/buhoremote.db`.
   - En CapRover, entra a **App Configs → Persistent Directories** y agrega el volumen:
     - **Path in App:** `/data`
   - Si deseas usar **MySQL**, solo agrega la variable de entorno:
     - `DATABASE_URL=mysql+pymysql://usuario:password@host:3306/basededatos`
2. **Seguridad opcional:**
   - Define `API_KEY=tu-clave-secreta` en las variables de entorno de CapRover para exigir el header `X-Api-Key`.
3. **Endpoints principales:**
   - `GET /health` — Estado del servicio
   - `POST /api/peers/register` — Registra/actualiza `sessionId`, `displayName`, `ipAddress` y `port`
   - `GET /api/peers/{session_id}` — Resuelve un ID de sesión a su IP y puerto
   - `GET /api/peers` — Lista todos los equipos registrados
   - `POST /api/telemetry` — Guarda el inventario completo (`PcSystemInfo`) enviado por la app
   - `GET /api/telemetry/{session_id}` — Obtiene la última telemetría de un equipo

---

## Contrato JSON enviado al Servicio REST

El método `IRestTelemetryService.SendSystemInfoAsync(...)` realiza un `HTTP POST` con `Content-Type: application/json` con la estructura de `PcSystemInfo`:

```json
{
  "collectedAtUtc": "2026-12-08T14:30:00Z",
  "sessionId": "482 910 357",
  "machineName": "PC-SOPORTE-01",
  "domainOrWorkgroup": "WORKGROUP",
  "currentUser": "PC-SOPORTE-01\\Usuario",
  "osName": "Microsoft Windows 11 Pro",
  "processor": { "name": "...", "physicalCores": 8, "logicalProcessors": 16 },
  "memory": { "totalPhysicalBytes": 17179869184, "usagePercentage": 45.2 },
  "motherboard": { "manufacturer": "...", "product": "..." },
  "gpus": [],
  "disks": [],
  "networkInterfaces": [],
  "monitors": []
}
```
