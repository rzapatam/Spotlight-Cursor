# Spotlight Cursor

Utilidad para **Windows 10 / 11 (x64)** diseñada para resaltar el puntero del ratón durante presentaciones, clases en vivo y reuniones en **Microsoft Teams, Google Meet o Zoom**.

Descarga la última versión desde [Releases](https://github.com/rzapatam/Spotlight-Cursor/releases).

---

## Instalación en Windows 10 / 11 (x64)

No requiere instalar `.NET` ni dependencias previas (empaquetado *self-contained* `win-x64`):

1. **Instalador clásico (`SpotlightCursor_Setup_<version>.exe`):**
   * No requiere permisos de administrador (instalación por usuario).
   * Crea accesos directos en el Menú Inicio (y opcionalmente en Escritorio / inicio con Windows) e incluye desinstalador estándar.
2. **Versión portable (`SpotlightCursor_<version>_Portable_win-x64.zip`):**
   * Descomprime en cualquier carpeta y ejecuta `SpotlightCursor.exe`.

---

## Características principales

* **4 modos visuales:**
  * **Halo (Resaltador):** círculo, cápsula o cuadrado semitransparente con borde configurable.
  * **Anillo (Contorno):** solo borde exterior, sin cubrir el contenido interior (como celdas o código).
  * **Spotlight (Foco oscuro):** oscurece todos los monitores dejando iluminada el área alrededor del puntero.
  * **Láser:** punto central intenso con halo radial suave.
* **Formas y guía:** Círculo, Cápsula/Rectángulo redondeado, Cuadrado y **Cruz/Mira** opcional.
* **Perfiles rápidos:** *Presentación*, *Anillo Excel / Código*, *Spotlight Oscuro*, *Láser* y *Ventana Compartida*. Cada perfil recuerda automáticamente tus cambios de color, tamaño, opacidad y forma entre sesiones.
* **Selector de color:** elige un color de forma visual o escribe el código `#RRGGBB` en vivo.
* **Llamados de atención:** ondas expansivas diferenciadas para clic izquierdo y derecho + **pulso concéntrico** por atajo o doble toque rápido de `Ctrl`.
* **Lupa circular en vivo:** basada en `Magnification.dll` nativa con zoom `1.5x–4.0x` sin bloquear clics.
* **Soporte multimonitor y DPI mixto:** escalado independiente por pantalla (`PerMonitorV2`) y detección automática de proyectores o pantallas conectadas.
* **Modo Ventana Compartida:**
  * Cuando compartes **pantalla completa**, todos los modos y overlays se ven completos.
  * Cuando compartes **una sola ventana**, Windows recorta capas externas; este modo reemplaza temporalmente los cursores del sistema (flecha, mano e I-Beam) por cursores **ARGB de 32 bits con halo integrado** (`48 / 64 / 80 / 96 px`) para destacar también dentro de la ventana compartida si la app de videollamada captura el cursor. El cursor original se restaura automáticamente al desactivar el modo, cerrar la aplicación o volver a abrirla tras un cierre inesperado.

---

## Atajos globales predeterminados

Todos los atajos se pueden personalizar desde la pestaña **Atajos y Sistema**:

| Atajo | Acción |
| :--- | :--- |
| `Ctrl + Alt + H` | Activar / pausar resaltador |
| `Ctrl + Alt + S` | Alternar modo Spotlight (sin perder tu modo normal previo) |
| `Ctrl + Alt + Z` | Activar / pausar Lupa circular |
| `Ctrl + Alt + P` o **doble `Ctrl`** | Lanzar pulso de llamado de atención |
| `Ctrl + Alt + W` | Activar / desactivar Modo Ventana Compartida |
| `Ctrl + Alt + C` | Cambiar al siguiente perfil rápido |
| `Esc` | Apagar Spotlight y Lupa (no bloquea `Esc` en otras aplicaciones) |

---

## Configuración y recuperación

* La configuración y los perfiles personalizados se guardan automáticamente en `%AppData%\SpotlightCursor\settings.json`.
* Desde **Atajos y Sistema → Restablecer valores por defecto** puedes restaurar todos los perfiles, atajos, ajustes de lupa/ondas y la opción de inicio con Windows a su estado inicial (conservando únicamente el tema visual de la ventana).
* Desde **Ventana Compartida → Restaurar cursor original** (o desde el menú de la bandeja del sistema) puedes restaurar el puntero de Windows en cualquier momento.

---

## Estructura del proyecto

```text
SpotlightCursor.sln
├── src/SpotlightCursor/
│   ├── Native/       # P/Invoke Win32, monitores/DPI y estilos click-through
│   ├── Models/       # AppSettings, VisualProfile, PresetFactory, HotkeyBinding
│   ├── Services/     # Hooks globales, SettingsService, Magnification.dll, SystemCursorService
│   ├── Overlay/      # Motor único OverlayRenderer, ventanas por monitor y coordinador
│   └── UI/           # Interfaz Fluent (WPF-UI), PreviewCanvas, ColorHexBox, HotkeyBox, Bandeja
├── tests/SpotlightCursor.Tests/   # Pruebas unitarias xUnit
├── installer/SpotlightCursor.iss  # Script de instalador Inno Setup 6
└── scripts/                       # Generación de icono y empaquetado Release
```

---

## Compilar, probar y empaquetar

Requisitos: **.NET 8 SDK** (`net8.0-windows`) e **Inno Setup 6** (para generar el `.exe`).

```powershell
# 1. Ejecutar pruebas unitarias
dotnet test SpotlightCursor.sln -c Release

# 2. Ejecutar localmente en desarrollo
dotnet run --project src/SpotlightCursor/SpotlightCursor.csproj

# 3. Flujo completo de release: pruebas + publish en .\publish\win-x64\ + self-test + ZIP portable, instalador .exe y SHA256SUMS.txt en .\dist\
.\scripts\build-release.ps1

# 4. (Opcional) Ejecutar autodiagnóstico tras publicar (settings, monitores, render offscreen, cursor ARGB y Magnification.dll)
.\publish\win-x64\SpotlightCursor.exe --self-test
```

---

## Licencia

Este proyecto se distribuye bajo la licencia **MIT**. Consulta el archivo [LICENSE](LICENSE) para más detalles.
