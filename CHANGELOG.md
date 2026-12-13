# Changelog

Todos los cambios notables de **Spotlight Cursor** se documentan en este archivo.

## [1.1.0] - 2026-12-13

### Correcciones
- **IPC de instancia única:** se reemplazó `HWND_MESSAGE` por una ventana top-level oculta para que relanzar la aplicación mientras está en la bandeja reciba `HWND_BROADCAST` y traiga `MainWindow` al frente.
- **Perfiles guardados:** alternar Spotlight (`Ctrl+Alt+S`) o descartarlo con `Esc` ya no sobrescribe el perfil visual activo guardado en `SavedProfiles`.
- **Doble `Ctrl`:** pulsar combinaciones como `Ctrl+C` ya no deja estado residual que dispare falsamente el pulso al siguiente toque de `Ctrl`.
- **Cierre limpio en actualizaciones y sesión:** manejo de `WM_QUERYENDSESSION`/`WM_ENDSESSION` en `_ipcSource` (incluso al arrancar minimizado) y en `MainWindow`, además de `ProcessExit` para restaurar el cursor del sistema.
- **Renderizado y Lupa:** renderizado *trailing-edge* en `OverlayCoordinator` para evitar desfase del halo tras movimientos rápidos; posicionamiento de `MagnifierLensService` antes de `ShowWindow`, tolerancia a `ERROR_CLASS_ALREADY_EXISTS` y verificación de retornos de `MagSetWindowTransform`/`MagSetWindowSource`.
- **Inicio con Windows e instalador:** sincronización de `StartupService.IsEnabled()` al arrancar e instalador Inno Setup estrictamente *per-user* (`{localappdata}`, `HKCU`).
- **PreviewCanvas:** detención de `_animTimer` (60 Hz) al ocultar la ventana en la bandeja.

### Mejoras y arquitectura
- **Persistencia resiliente y serializada:** reintentos ante `IOException`, respaldo automático `.corrupt.bak` para JSON corrupto, archivos temporales únicos y cadena serializada de guardados en segundo plano con espera acotada al salir.
- **Rendimiento Win32 / GDI+:** caché de firmas en `GlobalHotkeyService`, `TrayIconManager` y `SystemCursorService` para evitar trabajo redundante durante arrastres de sliders.
- **Aviso de conflictos de atajos:** `InfoBar` condicional en *Atajos y Sistema* cuando otro programa ocupa un atajo global, y etiquetas dinámicas sincronizadas con los atajos configurados.
- **Refactorización:** `AppSettings.ActiveVisual` (`VisualProfile`) como fuente única de verdad visual, constantes centralizadas `PresetFactory.PresetNames`, geometría de flecha compartida (`PointerGeometry`) y `[RelayCommand]` con verificación de igualdad en `MainViewModel`.
- **Empaquetado, licencia y pruebas:** versión unificada desde `SpotlightCursor.csproj`, generación de `SHA256SUMS.txt`, parámetro `-RegenerateIcon` en `build-release.ps1`, licencia **MIT** (`LICENSE`) y ampliación de pruebas unitarias (34 pruebas xUnit en `Release`).

## [1.0.1] - 2026-11-29

- Versión inicial con 4 modos visuales (Halo, Anillo, Spotlight, Láser), lupa circular (`Magnification.dll`), ondas de clic, pulso concéntrico, soporte multimonitor `PerMonitorV2`, Modo Ventana Compartida (cursores ARGB) e instalador Inno Setup 6.
