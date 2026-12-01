# Moonly SpaceWar

Bot para **Space Shooter** (Google Play Games en PC) con panel de control. Juega solo el modo **Ranked**: esquiva balas y enemigos, ataca, recoge las estrellas azules (escudo), pasa de fase y cierra los anuncios.

## Descargar

Ve a **[Releases](../../releases/latest)** y descarga `MoonlySpaceWar.exe`. No necesita instalación: ábrelo y listo.

Requisitos:
- Windows 10 u 11 (usa .NET Framework 4, que ya viene con Windows).
- Space Shooter abierto en **Google Play Games** con su tamaño de ventana normal.

> Solo funciona en Windows: el juego corre en Google Play Games para PC, que no existe en macOS.

## Cómo usarlo

1. Abre Space Shooter en Google Play Games.
2. Abre `MoonlySpaceWar.exe` y elige el modo:
   - **Automático**: juega Ranked de principio a fin (RANKEDS → oleadas → siguiente fase → menú) y cierra anuncios. Nunca pulsa ¡PLAY!.
   - **Solo jugar**: solo mueve la nave; los menús los manejas tú.
3. Pulsa el interruptor de arriba a la derecha.

Funciona en segundo plano: no usa tu ratón ni tu teclado. El juego puede quedar detrás de otras ventanas, pero **no minimizado**.

- **F8**: pausa / reanuda
- **F9**: para el bot

En **Ajustes del bot** puedes cambiar la agresividad, el margen de seguridad, un límite de tiempo y activar capturas de depuración (se guardan en `capturas/` junto al exe).

## Compilar desde el código

No hace falta instalar nada: Windows ya trae el compilador.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

Estructura:

| Archivo | Qué es |
|---|---|
| `src/SpaceBot.cs` | El bot: lee la pantalla, detecta nave, balas, enemigos y premios, planifica la esquiva y maneja menús y anuncios |
| `src/Panel.cs` | El panel (WinForms dibujado a mano, estilo cristal oscuro) |
| `assets/` | Logo e icono de la app |
| `build.ps1` | Script de compilación |

## Aviso

Proyecto no oficial, sin relación con los creadores de Space Shooter. Usar bots puede ir contra las normas del juego; úsalo bajo tu responsabilidad.
