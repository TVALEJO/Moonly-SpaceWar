# Cambios

## [2.4.0] - 2026-12-30

### Nuevo
- **Panel nuevo, como la cabina de tu nave**: los mandos a la izquierda, las pantallas a la derecha y, en medio, la nave volando por la nebulosa. Con el bot parado todo está en calma, en azul y morado; al encenderlo, la nebulosa arde en rojo y la nave abre las alas, esquiva, dispara y derriba enemigos.
- **Nave propia, en 3D**: proa partida en garra con un núcleo de energía en medio y alas de cuchillas con pintura viva, plegadas en calma y abiertas en combate. Se inclina al esquivar y su estela se curva con ella.
- El fondo se para cuando la ventana no está delante y respeta «Efectos de animación» de Windows. Si la tarjeta gráfica no lo admite, queda un fondo fijo.
- Encender y apagar el bot, pausar, capturar y abrir la carpeta están juntos, y cada ajuste tiene su icono.

El bot juega igual que en la 2.3.1 y tus ajustes se conservan.

## [2.3.1] - 2026-12-02

### Corregido
- **Publicación de versiones**: si la Release ya existía (por ejemplo, publicada a mano mientras GitHub Actions estaba caído), el flujo de publicación fallaba con "ya existe". Ahora la actualiza con el `.exe` compilado por GitHub. El bot es el mismo que en la 2.3.0.

## [2.3.0] - 2026-12-02

### Corregido
- **El bot se quedaba parado en el menú sin entrar en Ranked**: al acabar el anuncio de RANKEDS el juego enseña el menú unos 2 s y después el panel de la misión. El bot miraba en ese instante, lo contaba como "rebote" y, con 2, reiniciaba el juego y esperaba 10 min sin hacer nada. Ahora solo decide con el menú quieto 4 s seguidos, y ya no hay esperas de 10 min.
- **RANKEDS sin respuesta no es un fallo del clic**: el botón solo reacciona cuando el juego ya tiene cargado su anuncio (ni un clic real del ratón lo abre mientras tanto). El bot lo vuelve a tocar cada 20 s, sin reiniciar el juego.
- **Anuncios confundidos con la partida**: en algunos anuncios (War Robots, vídeos) algo azul parecía la nave y el bot "jugaba" dentro del anuncio hasta 10 min. Ahora comprueba que se vea el fondo espacial del juego: en partida siempre hay al menos un 42 % de fondo; en esos anuncios, como mucho un 39 %. Sin fondo durante 5 s lo trata como anuncio y busca su X.
- **El anuncio de RANKEDS ya no se cierra antes de tiempo**: si se cierra o se salta mientras el vídeo sigue, el juego no da la misión. El bot espera a que el anuncio quede quieto en su pantalla final y entonces pulsa la X.
- **Tus clics dejaban de funcionar en el juego**: cada toque del bot hace que el juego "agarre" el ratón hasta que el toque termina. Si el bot se cerraba o se actualizaba a mitad de un toque, el juego se quedaba con el ratón agarrado y no respondía a tus clics. Ahora:
  - cada toque se suelta siempre, pase lo que pase;
  - al parar, pausar, cerrar, actualizar o reiniciar el juego, el bot suelta el ratón y las teclas;
  - un vigilante revisa cada segundo (también con el bot parado) si el juego tiene el ratón agarrado sin que nadie pulse y, si es así, lo suelta;
  - si tienes el botón del ratón pulsado sobre el juego, el bot espera a que lo sueltes antes de tocar;
  - si un botón no responde, el bot suelta el ratón del juego antes de volver a tocarlo.
- **DESPEGAR**: cada intento ya no crea un archivo de grabación nuevo (uno por misión).
- El aviso de "la ventana del juego ha cambiado de tamaño" sale una vez, no cada segundo.

### Nuevo
- **Registro en archivo**: `registro.txt` junto al `.exe` (al pasar de 2 MB se guarda como `registro-anterior.txt`). Se queda en tu PC y sirve para ver después qué hizo el bot.

## [2.2.2] - 2026-12-01

### Cambiado
- **Si RANKEDS no entra, el bot reinicia el juego solo**: cuando tras el anuncio vuelve 2 veces al menú sin empezar la misión, cierra el juego, lo abre con su acceso directo y vuelve a intentarlo. Si sigue sin entrar, lo reinicia otra vez cada 10 min hasta que Ranked funcione.

## [2.2.1] - 2026-12-01

### Corregido
- RANKEDS se pulsa en la mitad del botón, sobre las letras, que es donde responde.

## [2.2.0] - 2026-12-01

### Nuevo
- **Actualización automática desde GitHub**: al abrir el panel y cada 30 min mira la última Release. Si hay una versión nueva la descarga, comprueba su huella SHA-256, cambia el `.exe` y se vuelve a abrir solo (si el bot estaba jugando, sigue). Se apaga en Ajustes → Actualizar automáticamente.
- Cada Release incluye `MoonlySpaceWar.exe.sha256`.

### Corregido
- **Anuncios jugables con ▶| casi transparente** encima del logo (Gossip Harbor, War Robots): se reconoce por su forma y se pulsa antes que cualquier X, porque el detector de X confundía letras del logo con una X.
- **La X de los anuncios ya no se bloquea por error**: un banner es solo una tira arriba con un borde recto y el juego (o la moneda del menú) justo debajo. Antes el fondo oscuro de algunos anuncios parecía el juego y la X nunca se pulsaba.
- **RANKEDS**: el botón abre primero un anuncio obligatorio. Si tras el anuncio el juego vuelve al menú sin empezar la misión (pasa igual tocando a mano), el bot lo dice y reintenta cada 10 min en vez de ver anuncios sin parar. Cada intento toca un punto distinto de la parte de arriba del botón.

## [2.1.5] - 2026-12-01

### Corregido
- **Se atascaba en todos los anuncios**: las X que una vez no se podían pulsar (límite de clics, banner) quedaban prohibidas para toda la sesión. Ahora las prohibiciones caducan (1 a 10 min); solo el sitio que abrió el navegador queda prohibido para siempre.
- El bloqueo de banners solo actúa si es un banner de verdad (una tira de anuncio con el juego visible debajo). En los anuncios de pantalla completa (barra gris "Ad 1 of 2") la X vuelve a pulsarse.
- Anuncio jugable de War Robots: se detecta el círculo pequeño ▶| arriba a la izquierda y se pulsa; después sale la X.
- El contador de avisos del título del navegador ("(14) YouTube") ya no da falsas alarmas.
- Capturas de impactos: 6 fotos por impacto y como mucho 50 impactos y 100 pantallas desconocidas por sesión (una sesión larga llegaba a 4 GB).

## [2.1.4] - 2026-12-01

### Corregido
- La X de los anuncios con pastilla blanca **"Reward granted ✕"** arriba a la derecha no se pulsaba: la pastilla blanca parecía un banner y el clic se bloqueaba. El bot se quedaba pulsando Esc sin salir.
- Banners grises (como el de Bre-B) y la barra "Ad 1 of 2": el detector tomaba una letra del texto por una X y podía abrir la página del anunciante. Ahora cualquier banner (claro, gris o de color) en la mitad izquierda de la franja de arriba bloquea todos los clics ahí.
- El vigilante del navegador mira las ventanas y pestañas abiertas (su título), no el número de procesos: Firefox y Chrome crean procesos solos y daban falsas alarmas.

## [2.1.3] - 2026-12-01

### Corregido
- **Ya no abre páginas de anuncios en el navegador.** Se quitan todos los toques a ciegas (esquinas, centro del vídeo): caían sobre botones como INSTALL y abrían decenas de pestañas. Ahora solo se pulsa una X, el botón gris de saltar (▶▶), la pastilla ▶| o play cuando se ven de verdad y sobre fondo neutro (nunca sobre botones de color).
- Si un clic hace aparecer el navegador, ese sitio queda prohibido y no se tocan anuncios durante 10 min; tras 3 veces, no se tocan más en la sesión. Máximo 5 clics en anuncios cada 3 min. Sin salida, solo Esc o reiniciar el juego.
- RANKEDS se pulsa en la parte de arriba del botón (en el centro no respondía).

## [2.1.2] - 2026-12-01

### Corregido
- Anuncio obligatorio colgado (el vídeo deja de cargar y no avanza ni con play, ni sin el bot, ni con el juego en primer plano): si la barra de progreso no avanza en 4 minutos, el bot cierra el juego y lo vuelve a abrir con su acceso directo del menú Inicio, y sigue jugando Ranked. Antes cada atasco así costaba unos 50 minutos.
- Cualquier pantalla desconocida más de 10 minutos también reinicia el juego.

## [2.1.1] - 2026-12-01

### Corregido
- Anuncios con botón gris de saltar (▶▶) en lugar de X: el bot lo detecta en cualquier parte de la pantalla y lo pulsa. Después espera la X sin tocar el vídeo ni pulsar Esc durante 20 s, para que no se pause ni se congele; si se pausa, solo le da a play.

## [2.1.0] - 2026-12-01

### Nuevo
- **Interfaz con el estilo de Moonly Stream**: riel de cristal rosa, píldora activa con halo, superficies planas `#111111` con línea fina `#262626`, tinta blanca y barra de título integrada.
- **Modo de juego Ranked o Play** en Ajustes: el Automático juega misiones Ranked (todas las fases que pueda) o partidas normales de ¡PLAY! (nivel más alto desbloqueado).
- **Estrategia**: *Por sí mismo*, *Automático* (usa el patrón grabado solo si las misiones se repiten) o *Patrón* (siempre).
- **Grabador de partidas**: cada misión se guarda en `partidas/` con la posición de la nave, enemigos y balas.
- **Aprendizaje del patrón**: el bot compara las misiones grabadas y decide solo si Ranked repite las oleadas. Con las misiones medidas el parecido es del 45 %, así que Ranked no repite el patrón y el bot juega por sí mismo.
- **Capturas al recibir daño**: sustituyen a la foto cada 4 s; se guardan solo cuando tocan la nave.
- **Contador de impactos** en el panel (en Ranked cada golpe resta 10 puntos).

### Mejorado
- Esquiva: choque rectangular con el tamaño real de cada enemigo (dos naves apiladas ya no bloquean media pantalla), y cuando todo choca elige la opción con más holgura.
- Cazas aparcados abajo: zona prohibida encima de ellos (salen disparados hacia arriba).
- No se arrincona contra las paredes ni se pega al fondo con enemigos cerca.
- Velocidad real de las balas desde la segunda captura (las bolas rápidas se medían tarde).
- Escudo: la nave con burbuja ya no se pierde ni provoca falsos impactos.

### Corregido
- Nunca pulsa sobre el banner de publicidad de arriba ni sobre RANKEDS cuando un anuncio lo tapa (abría páginas de anuncios).
- Un vídeo claro de anuncio ya no se confunde con el mapa de niveles.
- Botones que ignoraban toques cortos (RANKEDS, JUGAR FASE 2): toques largos y reintentos en otros puntos del botón.
- Vídeos de anuncio en pausa, en negro o congelados.

## [2.0.0] - 2026-11-30
- Primera versión publicada: bot en segundo plano, panel de control, esquiva con planificador de trayectorias, cierre de anuncios y Ranked automático.
