# MetaQuestAR — Deportes en Realidad Mixta (Meta Quest 3)

Experiencia multi-deporte en **Realidad Mixta (MR)** para **Meta Quest 3**, desarrollada en **Unity 6 (`6000.5.0f1`)** con **Meta XR SDK (`209.0.0`)**, **MR Utility Kit (MRUK)**, **Oculus Interaction SDK** y **URP**.

La aplicación escanea la habitación real del usuario mediante MRUK (`PlaySpace.cs`) para colocar hoyos, lanzapelotas, dianas sobre paredes/techo/muebles, sacos de boxeo y enemigos evitando obstáculos, con oclusión del entorno real (`OclusionMRUK.mat`).

---

## Modos de Juego

Al iniciar en `Assets/Project/Scenes/Juego.unity` se abre el menú inicial frente al jugador para elegir entre **Modo Historia** o **Juego Libre**.

### 1. Modo Historia (4 Retos Encadenados)
Diseñado como recorrido progresivo por los 4 deportes:
1. **Golf**: Mete la bola en el hoyo en **3 golpes o menos** (si te quedas sin golpes, se reinicia el reto).
2. **Tenis (Dianas MR)**: Se reparten hasta **20 dianas** por paredes, techo y muebles reales de la habitación; golpea pelotas con la mano-raqueta hasta acertar **3 dianas**.
3. **Boxeo**: Da **10 golpes** al saco pesado.
4. **Combate PVP**: Elimina **3 enemigos (dummys)** que aparecen en distintas zonas libres de la sala.

Al completar el reto 4 se muestra la pantalla de **Victoria del Modo Historia**, con opción de repetir la historia o pasar a Juego Libre.

### 2. Juego Libre (4 Deportes Infinitos)
- **Golf Infinito**: Hoyos secuenciales infinitos adaptados al tamaño de la sala, con 3 palos (`Putter`, `Hierro`, `Driver`), recomendación automática de palo y guía visual del camino.
- **Tenis Infinito**: Lanzapelotas automático sin dianas, con cadencia configurable (`Lenta`, `Normal`, `Rapida`) y **raqueta en mano abierta** (`Derecha` por defecto, con botón **Mano raqueta: Derecha/Izquierda** en el menú).
- **Boxeo Infinito**: Saco de boxeo colgante con física de péndulo y guantes en ambas manos que clasifican `Jab`, `Directo fuerte`, `Gancho` y `Uppercut`.
- **Dummys PVP Infinito**: Aparición continua de dummys en zonas libres de la habitación; elimínalos de un puñetazo con los guantes compartidos.

---

## Guía de Gestos y Controles

### Hand Tracking (Sin Mandos)
Los gestos se detectan en `GestosJugador.cs` con filtros anti-falsos positivos (tiempo mantenido, enfriamiento y bloqueo mientras usas el palo o la raqueta):

| Gesto | Cómo hacerlo | Dónde funciona | Acción |
| :--- | :--- | :--- | :--- |
| **Palma a la cara** | Mano abierta (4 dedos extendidos, sin pinza) con la palma mirando a tu cara, manteniendo ~0.55 s y la mano estable | Todos los modos *(en Golf/Tenis activos usar la mano libre para evitar falsos positivos)* | Abre o cierra el **Menú** |
| **2 dedos (Victoria)** | Índice y medio extendidos, anular y meñique doblados (~0.55 s) | Golf | Cambia de palo (`Azul` / `Verde` / `Rojo`) |
| **1 dedo (Índice)** | Solo dedo índice extendido con menú cerrado (~0.55 s) | Golf | Activa o desactiva la **Guía visual** al hoyo |
| **Puño cerrado** | Puño mantenido (~1.1 s) con menú cerrado tras al menos 1 golpe | Golf | Recupera la bola al punto de salida (**+2 golpes**) |

### Interacción con Objetos y Menú
- **Menú UI (`MenuJuegoUI.cs`)**: Toca los botones directamente con el dedo (`PokeInteractable`) o apunta con el rayo de mano/mando + pellizco (`RayInteractable`).
- **Golf**: El palo va acoplado a tu mano abierta (**Derecha** por defecto; botón **Mano palo: Derecha/Izquierda** en el menú), saliendo recto desde la palma igual que la raqueta. El gesto de 2 dedos cambia de palo.
- **Tenis**: Extiende tu mano activa (**Derecha** por defecto; modificable a **Izquierda** en el menú de Tenis) para usar `RaquetaMano.cs`. Al pausar o abrir el menú la raqueta se oculta y desactiva el golpe.
- **Boxeo y PVP**: Cierra o mueve tus manos libremente; los guantes (`GuanteBoxeo.cs`) siguen tus muñecas/nudillos en ambas manos (con respaldo de mandos Touch si no hay Hand Tracking).

### Mandos Touch y Teclas en Unity Editor
- **Quest Touch**: Botón `Start` o `B`/`Y` abre/cierra el menú. En Tenis/Boxeo/PVP vibrará únicamente el mando activo correspondiente.
- **Editor Unity** (solo `#if UNITY_EDITOR`):
  - `Tab`: Abrir / cerrar menú.
  - `Espacio`: Simular golpe en Golf / Tenis / Boxeo / PVP.
  - `R`: Recolocar hoyo o zona del deporte actual delante del jugador.
  - `N`: Siguiente nivel / reiniciar actividad.
  - `M`: Rotar entre los 4 deportes (en Juego Libre o saltando de reto en Modo Historia).
  - `B`: Recuperar bola de Golf (+2 golpes).
  - `H`: Alternar guía visual de Golf.
  - `T`: Disparar pelota de Tenis manualmente.
  - `K` / `Flecha Derecha`: Saltar al siguiente reto del Modo Historia al instante (y en el reto 4, completar la historia).
  - `J` / `Flecha Izquierda`: Volver al reto anterior del Modo Historia.
  - `F1` – `F4`: Saltar directamente a cualquier reto del Modo Historia (`F1` Golf, `F2` Tenis Dianas, `F3` Boxeo, `F4` PVP).
  - **Botón en el Menú (`SALTAR NIVEL`)**: disponible tanto en Unity Editor como en Meta Quest 3 (se puede activar o desactivar desde `ModoHistoriaManager.permitirDebugSaltarReto`).

---

## Estructura del Proyecto

```text
Assets/Project/
├── Art/
│   ├── Materials/         # Materiales URP horneados (tenis, dianas, combate, guía y oclusión)
│   ├── Meshes/            # Mallas generadas (ej. AroRaqueta.asset)
│   ├── Physics/           # PhysicsMaterial de suelo, muebles y pelota de tenis
│   └── Shaders/           # Shaders URP personalizados (GuiaCamino, HazHoyo, OclusionPassthrough)
├── Audio/
│   └── SFX/               # Carpeta preparada para efectos reales .wav / .ogg
├── Externo/               # Modelos 3D FBX usados (Tennis y kenney_minigolf-kit)
├── Prefabs/
│   ├── Combate/           # GuanteBoxeo.prefab, SacoBoxeo.prefab, DummyPvp.prefab
│   ├── Golf/              # Ball.prefab, Hoyo.prefab, Palo.prefab
│   └── Tenis/             # LanzapelotasTenis.prefab, PelotaTenis.prefab, RaquetaMano.prefab, DianaTenis.prefab
├── Scenes/
│   └── Juego.unity        # Escena principal (--- XR ---, --- CORE ---, --- MODOS ---)
└── Scripts/
    ├── Audio/             # AudioJuego.cs, SonidoReboteBola.cs
    ├── Combate/           # ControladorGuantesCombate.cs, GuanteBoxeo.cs, BoxeoManager.cs, SacoBoxeo.cs, PvpManager.cs, DummyPvp.cs
    ├── Core/              # GameManager.cs, ModoHistoriaManager.cs, MenuJuegoUI.cs, GestosJugador.cs, PlaySpace.cs, RoomColliders.cs
    ├── Editor/            # GeneradorPrefabsProyecto.cs (menú Proyecto MR)
    ├── Golf/              # Partida.cs, CargadorNiveles.cs, SelectorPalo.cs, PaloMano.cs, GolpePalo.cs, GuiaVisual.cs, GolpeTeclado.cs
    └── Tenis/             # TenisManager.cs, RaquetaMano.cs, GolpeRaqueta.cs, LanzapelotasTenis.cs, PelotaTenis.cs, DianaTenis.cs
```

---

## Flujo de Prefabs en Editor (`Proyecto MR`)

El proyecto incluye `GeneradorPrefabsProyecto.cs` para generar/actualizar de forma determinista los materiales, mallas, materiales físicos y prefabs sólidos:

- En el Editor de Unity, abre el menú **`Proyecto MR → Generar y Actualizar Prefabs`** (también se ejecuta automáticamente si cambia la versión o falta algún prefab).
- Conecta automáticamente los prefabs en `TenisManager`, `BoxeoManager`, `PvpManager`, `ControladorGuantesCombate` y `Partida` dentro de `Assets/Project/Scenes/Juego.unity`.

---

## Cómo Sustituir los Sonidos Procedurales por Clips Reales

`AudioJuego.cs` genera audio procedural automáticamente si algún `AudioClip` queda vacío. Para usar efectos de sonido reales:
1. Copia tus archivos `.wav` u `.ogg` en `Assets/Project/Audio/SFX/`.
2. Selecciona `PlaySpace` en `Assets/Project/Scenes/Juego.unity`, ve al componente **`AudioJuego`** y asigna los campos deseados (`clipGolpeGolf`, `clipHoyo`, `clipVictoria`, `clipDerrota`, `clipUiClick`, `clipCambioPalo`, `clipGesto`, `clipPenalizacion`, `clipReboteGolf`, `clipReboteTenis`, `clipGolpeRaqueta`, `clipDisparoTenis`, `clipAciertoDiana`, `clipGolpeSaco`, `clipKnockoutPvp`).
3. Cualquier campo que permanezca vacío seguirá usando su sonido procedural de respaldo.
