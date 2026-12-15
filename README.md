# MetaQuestAR — Deportes en Realidad Mixta (Meta Quest 3)

Experiencia multi-deporte en **Realidad Mixta (MR)** para **Meta Quest 3**, desarrollada en **Unity 6 (`6000.5.0f1`)** con **OpenXR**, **Meta XR SDK (`209.0.0`)**, **MR Utility Kit (MRUK)**, **Oculus Interaction SDK** y **URP**.

La aplicación utiliza **Passthrough**, **Hand Tracking** y **reconocimiento de escena real (meshes MRUK)** para integrar los 4 deportes en la habitación real del usuario: oclusión real del entorno (`OclusionPassthrough.shader`), pintado directo sobre paredes/techo/suelo (`PintorMeshMRUK.cs`) y **modificación geométrica en tiempo real de la propia `EffectMesh`** (`ModificadorMeshMRUK.cs`), restaurando la sala intacta al cambiar de deporte.

---

## Modos de Juego

Al iniciar en `Assets/Project/Scenes/Juego.unity` se abre el menú 3D interactivo (por toque directo con dedo `Poke` o rayo + pellizco) para elegir entre **Modo Historia** o **Juego Libre**.

### 1. Modo Historia (4 Retos Encadenados)
Recorrido progresivo por los 4 deportes sobre tu habitación real:
1. **Golf**: Mete la bola en el hoyo sumergido en **3 golpes o menos** (si te quedas sin golpes, el reto se reinicia).
2. **Tenis Breakout (2:00)**: Contrarreloj de 2 minutos rompiendo muros y techo reales con la pelota para revelar una pista virtual exterior y acertar dianas normales y **dianas doradas** (+350 pts).
3. **Boxeo**: Da **10 golpes** al saco pesado colgante.
4. **Defensa MR**: Devuelve a puñetazos **10 drones** que emergen desde portales en paredes y muebles reales (si un dron te alcanza, pierdes 1 del contador).

Al superar el reto 4 se muestra la pantalla de **Victoria del Modo Historia**, con opción de repetir la historia o pasar a Juego Libre.

### 2. Juego Libre (4 Deportes)
- **Golf**: Hoyos infinitos adaptados a la sala real con **hoyo físicamente recortado y sumergido bajo el suelo** (`HoyoSumergidoMRUK.cs`), 3 palos (`Azul/Precisión`, `Verde/Medio`, `Rojo/Potencia`) con recomendación automática, guía visual pintada sobre el suelo y modo **Bola Caliente** (atraviesa muebles dejando marcas quemadas).
- **Tenis Breakout**: Lanzapelotas automático con cadencia configurable (`Lenta`, `Normal`, `Rápida`), **3 tamaños de raqueta** (`Pequeña / Difícil`, `Normal / Media`, `Grande / Fácil`) cambiables por **UI o gesto**, elección de mano dominante (`Derecha`/`Izquierda`), dianas pintadas sobre la mesh real y rotura física/visual de triángulos en paredes y techo (`BreakoutEntornoMRUK.cs`).
- **Boxeo**: Saco pesado con física de péndulo ajustado a la altura real del techo y guantes en ambas manos que clasifican `Jab`, `Directo fuerte`, `Gancho` y `Uppercut`.
- **Defensa MR**: Oleadas 360° de drones desde paredes y muebles reales con velocidad máxima configurable (`1.0x`–`3.0x`); al devolverlos a puñetazos chocan contra la sala **deformando cráteres 3D con color de vértice sobre la `EffectMesh`**.

---

## Interacción con la Escena Real (MRUK)

- **Oclusión real (`OclusionPassthrough.shader`)**: los muebles, paredes y suelo escaneados escriben profundidad invisible (`ColorMask 0`, `ZWrite On`) para ocultar correctamente objetos virtuales situados detrás del entorno real.
- **Modificación geométrica en memoria (`ModificadorMeshMRUK.cs`)**: subdivide conforme las mallas de `EffectMesh` (sin alterar el *Space Setup* guardado en Quest) para:
  - Recortar triángulos y actualizar `MeshCollider` en tiempo real en **Tenis Breakout**.
  - Recortar el hueco del hoyo en el suelo en **Golf** para revelar la copa sumergida 3D.
  - Refinar y deformar vértices 3D + `mesh.colors32` para grabar cráteres en **Defensa MR**.
- **Pintado sobre superficies (`PintorMeshMRUK.cs`)**: segunda pasada con `PintadoEntornoMRUK.shader` para dibujar la ruta animada de Golf, el aro del hoyo, las dianas de Tenis y el sombreado de cráteres.

---

## Guía de Gestos y Controles

### Hand Tracking (Sin Mandos)
Los gestos se detectan en `GestosJugador.cs` evaluando falanges completas + pulgar, exigiendo **mano libre levantada frente a tu campo de visión y quieta**, con bloqueo breve tras golpes/swings y rearme obligatorio (*release latch*) para evitar falsos positivos:

| Gesto | Cómo hacerlo | Dónde funciona | Acción |
| :--- | :--- | :--- | :--- |
| **Palma abierta a la cara** (`~0.85 s`) | 5 dedos estirados hacia arriba (incluido pulgar, sin pinza), palma mirando a tu cara, mano alta y quieta | Todos los modos *(mano libre)* | Abre o cierra el **Menú** |
| **Victoria / Paz en V** (`~0.70 s`) | Índice y medio estirados y separados en V; pulgar, anular y meñique cerrados | **Golf** y **Tenis Breakout** *(mano libre, menú cerrado)* | Cambia de **palo** (Golf) o de **tamaño de raqueta** (Tenis: `Pequeña` / `Normal` / `Grande`) |
| **Pulgar arriba** (`~0.70 s`) | Solo pulgar estirado hacia arriba y 4 dedos cerrados | **Golf** *(mano libre, menú cerrado)* | Activa o desactiva la **Guía visual** al hoyo |
| **Rock / Cuernos** (`~0.75 s`) | Índice y meñique estirados; medio y anular cerrados | **Golf** *(mano libre, menú cerrado)* | Activa o desactiva **Bola Caliente** (atraviesa muebles) |
| **Pulgar abajo** (`~1.10 s`) | Solo pulgar estirado hacia abajo y 4 dedos cerrados | **Golf** *(mano libre, golpes > 0)* | Recupera la bola a la salida (**+2 golpes**) |

### Interacción Directa y Menú 3D
- **Menú 3D (`MenuJuegoUI.cs`)**: pestañas **JUGAR**, **AJUSTES** y **GESTOS** interactuables tocando con el dedo (`PokeInteractable`) o apuntando con rayo + pellizco (`RayInteractable`).
- **Herramientas ancladas a la mano (`RastreadorManoXR.cs`)**:
  - **Golf**: palo anclado a la mano elegida (`PaloMano.cs`, cambiable Derecha/Izquierda en Ajustes).
  - **Tenis**: raqueta anclada a la mano elegida (`RaquetaMano.cs`), con 3 tamaños seleccionables desde Menú o gesto Victoria.
  - **Boxeo y Defensa MR**: guantes en ambas manos (`GuanteBoxeo.cs`), con respaldo de mandos Touch si no hay Hand Tracking.

### Mandos Touch y Atajos de Unity Editor
- **Quest Touch**: botón `Start` o `B`/`Y` abre/cierra el menú.
- **Unity Editor** (`#if UNITY_EDITOR`):
  - `Tab`: Abrir / cerrar menú.
  - `Espacio`: Simular golpe en el deporte activo.
  - `C`: Cambiar palo (Golf) o tamaño de raqueta (Tenis).
  - `H` / `F` / `B`: Alternar guía visual / Bola Caliente / recuperar bola en Golf.
  - `T`: Lanzar pelota manualmente en Tenis.
  - `R` / `N` / `M`: Recolocar zona / siguiente hoyo / rotar deporte.
  - `K` (`→`) / `J` (`←`) / `F1`–`F4`: Navegar por los retos del Modo Historia (también disponible el botón **SALTAR RETO** en el menú).

---

## Estructura del Proyecto

```text
Assets/Project/
├── Art/
│   ├── Materials/         # Materiales URP horneados (tenis, 3 raquetas, combate, oclusión y pintado MRUK)
│   ├── Meshes/            # Malla horneada AroRaqueta.asset
│   ├── Physics/           # PhysicsMaterial de suelo, muebles, pelota de tenis y dron
│   └── Shaders/           # HazHoyo.shader, OclusionPassthrough.shader, PintadoEntornoMRUK.shader
├── Audio/
│   └── SFX/               # Carpeta opcional para clips .wav/.ogg (respaldo procedural automático)
├── Externo/               # Modelos 3D FBX (Tennis y kenney_minigolf-kit)
├── Prefabs/
│   ├── Combate/           # GuanteBoxeo, SacoBoxeo, DronCombate, CraterCombate, PortalCombate
│   ├── Golf/              # Ball, Hoyo, Palo
│   └── Tenis/             # LanzapelotasTenis, PelotaTenis, RaquetaMano (3 variantes), DianaTenis, DianaDoradaTenis, SalaEntrenamientoTenis
├── Scenes/
│   └── Juego.unity        # Escena principal (OpenXR + Passthrough + MRUK + 4 deportes)
└── Scripts/
    ├── Audio/             # AudioJuego.cs, SonidoReboteBola.cs
    ├── Combate/           # BoxeoManager.cs, SacoBoxeo.cs, PvpManager.cs, DronCombate.cs, ControladorGuantesCombate.cs, GuanteBoxeo.cs
    ├── Core/              # GameManager.cs, ModoHistoriaManager.cs, GestosJugador.cs, RastreadorManoXR.cs, UtilidadesMR.cs,
    │                      # PlaySpace.cs (+ .ColocacionModos.cs), RoomColliders.cs, PintorMeshMRUK.cs,
    │                      # ModificadorMeshMRUK.cs (+ .Geometria.cs, .Crateres.cs),
    │                      # MenuJuegoUI.cs (+ .Construccion.cs, .Refresco.cs)
    ├── Editor/            # GeneradorPrefabsProyecto.cs (menú Proyecto MR)
    ├── Golf/              # Partida.cs, CargadorNiveles.cs, SelectorPalo.cs, PaloMano.cs, GolpePalo.cs,
    │                      # GuiaVisual.cs, HoyoSumergidoMRUK.cs, BolaCalienteGolf.cs, GolpeTeclado.cs
    └── Tenis/             # TenisManager.cs, RaquetaMano.cs, GolpeRaqueta.cs, LanzapelotasTenis.cs, PelotaTenis.cs,
                           # DianaTenis.cs, DianaDoradaTenis.cs, BreakoutEntornoMRUK.cs, PopupPuntos3D.cs
```

---

## Flujo de Prefabs en Editor (`Proyecto MR`)

`GeneradorPrefabsProyecto.cs` (excluido de builds mediante `#if UNITY_EDITOR`) genera y cablea de forma determinista los materiales, mallas y prefabs:
- Menú **`Proyecto MR → Generar y Actualizar Prefabs`** (también se ejecuta automáticamente al abrir el Editor si cambia `VersionPrefabsActual` o falta algún prefab).
- Menú **`Proyecto MR → Configurar Pintado MRUK en Escena`** para verificar/cablear `EffectMesh`, `PintorMeshMRUK` y `ModificadorMeshMRUK` en `Juego.unity`.
