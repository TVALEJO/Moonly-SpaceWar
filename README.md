<p align="center"><img src="assets/logo.png" width="120" alt="Logo de Moonly SpaceWar"></p>

# Moonly SpaceWar

Bot para **Space Shooter** (Google Play Games en PC) con un panel que es la cabina de tu nave. Juega **Ranked** o **Play** solo: esquiva balas y enemigos, ataca, recoge las estrellas azules (escudo), pasa de fase y cierra los anuncios.

## Descargar

Ve a **[Releases](../../releases/latest)** y descarga `MoonlySpaceWar.exe`. No necesita instalación: ábrelo y listo.

Requisitos:
- Windows 10 u 11 (usa .NET Framework 4, que ya viene con Windows).
- Space Shooter abierto en **Google Play Games** con su tamaño de ventana normal.

> Solo funciona en Windows: el juego corre en Google Play Games para PC, que no existe en macOS.

### Actualizaciones automáticas

Desde la 2.2.0 solo hay que descargarlo una vez. Al abrir el panel, y cada 30 minutos, mira si hay una Release nueva en GitHub. Si la hay, descarga el `.exe`, comprueba su huella SHA-256 con la de la Release, cambia el `.exe` por el nuevo y se vuelve a abrir solo. Si el bot estaba jugando, sigue jugando. Se puede apagar en **Ajustes → Actualizar automáticamente**.

## Cómo usarlo

1. Abre Space Shooter en Google Play Games.
2. Abre `MoonlySpaceWar.exe` y elige el modo bajo los mandos:
   - **Automático**: entra en la partida, juega, pasa de fase, vuelve a empezar y cierra los anuncios.
   - **Solo jugar**: solo mueve la nave; los menús los manejas tú.
3. En **Ajustes** elige:
   - **Modo de juego**: *Ranked* (RANKEDS → todas las fases que pueda → menú) o *Play* (¡PLAY! → nivel más alto desbloqueado).
   - **Estrategia**: *Por sí mismo*, *Automático* (usa el patrón grabado solo si las misiones Ranked se repiten) o *Patrón*.
4. Pulsa **Encender el bot**.

Funciona en segundo plano: no usa tu ratón ni tu teclado. El juego puede quedar detrás de otras ventanas, pero **no minimizado**. Si el juego se queda con el ratón "agarrado" (tus clics no responden), el bot lo suelta solo en un par de segundos, también con el bot parado mientras el panel esté abierto.

- **F8**: pausa / reanuda
- **F9**: para el bot

Otros ajustes: agresividad, margen de seguridad, límite de tiempo, **capturas al recibir daño** (en `capturas/`) y **grabar partidas** (en `partidas/`).

Todo lo que hace el bot queda también en `registro.txt`, junto al `.exe`. Se queda en tu PC.

**RANKEDS** solo reacciona cuando el juego ya tiene cargado su anuncio. Si no responde, el bot lo vuelve a tocar cada 20 s. El anuncio de RANKEDS se deja terminar: si se cierra antes, el juego no da la misión.

### ¿Ranked repite el patrón?

El bot graba cada misión y las compara. En las pruebas, dos misiones Ranked coincidieron solo en un **45 %** de los enemigos (lo que coincidiría por casualidad con la pantalla llena) y ningún desfase de tiempo lo mejora: **las oleadas no se repiten**. Por eso, con la estrategia *Automático*, el bot juega por sí mismo. Si con más grabaciones el parecido superase el 75 %, empezaría a adelantarse a las oleadas solo.

## Compilar desde el código

No hace falta instalar nada: Windows ya trae el compilador.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

Estructura:

| Archivo | Qué es |
|---|---|
| `src/SpaceBot.cs` | El bot: lee la pantalla, detecta nave, balas, enemigos y premios, planifica la esquiva y maneja menús y anuncios |
| `src/Panel.cs` | El panel (WinForms dibujado a mano) |
| `src/Sky.cs` | El fondo vivo: dibuja `assets/orion.frag` con OpenGL detrás de los paneles |
| `src/Pattern.cs` | Compara las misiones grabadas y aprende el patrón si se repite |
| `tools/PatternTool.cs` | Herramienta para estudiar grabaciones (`compare`, `shift`, `build`) |
| `assets/` | Logo, icono y fondo de la app |
| `build.ps1` | Script de compilación |
| `.github/workflows/` | CI: compila en cada push y publica la Release al crear un tag `vX.Y.Z` |

Cambios de cada versión: [CHANGELOG.md](CHANGELOG.md).

## Aviso

Proyecto no oficial, sin relación con los creadores de Space Shooter. Usar bots puede ir contra las normas del juego; úsalo bajo tu responsabilidad.
