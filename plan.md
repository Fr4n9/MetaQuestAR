Resumen de cambios realizados
Fase 1 — Shader y Gestor de Pintado sobre EffectMesh
OclusionPassthrough.shader y OclusionMRUK.mat: cola ajustada a "Queue" = "Geometry-2" (m_CustomRenderQueue: 1998) para escribir profundidad antes del pintado.
PintadoEntornoMRUK.shader y PintadoMRUK.mat:
"Queue" = "Geometry-1" (1999), Blend SrcAlpha OneMinusSrcAlpha, Cull Off, ZWrite Off, ZTest LEqual, Offset -1, -1.
Macros de Single-Pass Instanced Stereo de URP (#pragma multi_compile_instancing, UNITY_VERTEX_INPUT_INSTANCE_ID, UNITY_VERTEX_OUTPUT_STEREO, UNITY_SETUP_INSTANCE_ID, UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO, UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX).
Dibuja en positionWS / normalWS las 3 capas (camino de golf con flechas animadas, hoyo con gradiente radial y borde, y hasta 24 dianas de tenis con anillos concéntricos o pulso verde al acertar) haciendo clip(outColor.a - 0.001h) fuera de ellas.
PintorMeshMRUK.cs:
Añade materialPintado como segundo material en los MeshRenderer generados por EffectMesh.
Valida que effectMesh.Labels incluya FLOOR y CEILING (avisa con Debug.LogWarning si faltan).
Expone ActualizarCaminoGolf, ActualizarHoyoGolf, ActualizarDianasTenis y LimpiarTodo mediante propiedades globales de shader (Shader.SetGlobal*).
Fase 2 — Modo Golf (Camino + Hoyo)
GuiaVisual.cs: eliminada la creación del GameObject GuiaCaminoFlechas y su malla dinámica; envía _rutaFinal a PintorMeshMRUK.ActualizarCaminoGolf y limpia la ruta en OnDisable, OnDestroy, sin hoyo o en transición. Se mantiene HazLuzHoyo y la API pública (enabled, Alternar()).
Partida.cs y Hoyo.prefab: desactivado el MeshRenderer del cilindro plano raíz (manteniendo activo el CapsuleCollider trigger y la bandera hija flag-blue) y conectado Colocar y EstablecerVisibilidadGolf con PintorMeshMRUK.ActualizarHoyoGolf.
Fase 3 — Modo Tenis (Dianas sobre la Mesh)
PlaySpace.cs: eliminados los desplazamientos de pared (+ normalMundo * 0.05f), techo (+ Vector3.down * 0.06f) y mueble (+ 0.24f arriba y + 0.06f lateral); la diana superior del mueble queda pegada a vol.center + Vector3.up * vol.extents.y mirando hacia arriba, la lateral pegada a la cara con la normal real de la cara, y el fallback en el aire de ObtenerPosesDianasSala solo se ejecuta si la sala no tiene anclas MRUK.
DianaTenis.cs, DianaTenis.prefab y GeneradorPrefabsProyecto.cs: eliminados los 5 cilindros visuales dejando únicamente el SphereCollider trigger (center = (0, 0, 0.08), radius = 0.24), manteniendo la corrutina de 0.35 s y exponiendo Radio, EscalaAnimacion, Acertada, VisibleEnMesh, PosicionSuperficie, NormalSuperficie y OnEstadoVisualCambiado.
TenisManager.cs: sincroniza el buffer de hasta 24 dianas con PintorMeshMRUK al colocar, ocultar/desactivar, limpiar y durante la animación de acierto.
GameManager.cs: añadido dianasEnJuegoLibre = true (opción recomendada en Fase 0) para que las dianas también aparezcan en Tenis Juego Libre; puedes desmarcarlo en el Inspector si solo las quieres en Modo Historia.
Fase 4 — Qué debes hacer ahora en Unity Editor

Nota: al abrir Unity, GeneradorPrefabsProyecto detectará VersionPrefabsActual = 6 y actualizará automáticamente los prefabs y el cableado si Juego.unity está abierta. Aun así, sigue y verifica estos pasos en el Inspector:

Comprobar compilación:
Abre el proyecto con Unity 6000.5.0f1 y abre Juego.unity.
Abre la ventana Console y confirma 0 errores de compilación en C# y en shaders HLSL.
Regenerar prefabs y cablear la escena:
En la barra superior ejecuta Proyecto MR / Generar y Actualizar Prefabs.
Si no tenías Juego.unity abierta antes o quieres forzar el cableado, ejecuta también Proyecto MR / Configurar Pintado MRUK en Escena.
Verificar EffectMesh en el objeto MRUK (Hierarchy):
Selecciona el GameObject con el componente EffectMesh en Juego.unity.
En Labels, verifica que estén marcados FLOOR y CEILING (además de WALL_FACE, INNER_WALL_FACE, TABLE, COUCH, BED, STORAGE, OTHER).
En Mesh Material, verifica que está asignado OclusionMRUK.mat.
Verificar PintorMeshMRUK en PlaySpace (Hierarchy):
Selecciona PlaySpace y comprueba el componente PintorMeshMRUK:
Effect Mesh → el componente EffectMesh de la escena.
Material Oclusion → OclusionMRUK.mat.
Material Pintado → PintadoMRUK.mat.
Comprueba en el mismo PlaySpace que GuiaVisual y TenisManager tienen asignado Pintor Mesh → PlaySpace (PintorMeshMRUK).
(Opcional) En GameManager, revisa el check Dianas En Juego Libre (activado por defecto).
Verificar Hoyo.prefab y DianaTenis.prefab:
En Hoyo (en la escena o en Hoyo.prefab): verifica que el componente MeshRenderer del objeto raíz Hoyo está desmarcado (Enabled = false), mientras CapsuleCollider (Is Trigger = true) y el hijo flag-blue siguen activos. Comprueba también que Partida.Pintor Mesh apunta a PintorMeshMRUK.
En DianaTenis.prefab: verifica que no tiene hijos ni MeshRenderer, solo SphereCollider (Is Trigger, Center = (0, 0, 0.08), Radius = 0.24) y DianaTenis.
Guardar la escena: pulsa Ctrl + S.
Fase 5 — Qué debes verificar en las pruebas
5.1 Prueba en Unity Editor (MRUK Simulator / sala sintética)
Consola limpia: entra en Play Mode y confirma que no hay errores ni warnings de PintorMeshMRUK (en especial que no falta FLOOR ni CEILING).
Golf (camino + hoyo sobre la mesh):
Comprueba que el camino de flechas animadas y el hoyo oscuro con aro claro se ven pintados directamente sobre el suelo de EffectMesh.
Golpea o mueve la bola y verifica que el camino se recalcula y sigue pegado al suelo.
Desactiva la guía visual (tecla H, gesto o menú) y confirma que el camino desaparece de la mesh del suelo.
En Hierarchy durante Play Mode, confirma que no existe GuiaCaminoFlechas.
Tenis (dianas sobre paredes, techo y muebles):
Entra en Tenis (Juego Libre o Modo Historia con tecla F2).
Confirma que las dianas aparecen pintadas sobre paredes, techo y superficies de muebles (recortadas en bordes si llegan al límite de la superficie), y que los DianaTenis_X en Hierarchy no tienen MeshRenderer (solo SphereCollider trigger).
Pulsa Space para golpear una pelota hacia una diana y verifica que al impactar cambia a verde con pulso, hace la animación de escala y desaparece.
5.2 Prueba en Meta Quest 3 (Passthrough + Space Setup)
Compila e instala la APK en Meta Quest 3 y ejecuta en una habitación escaneada con Space Setup.
Verifica:
Oclusión real: coloca una mesa o silla real entre tú y una diana en la pared (o el camino de golf); el mueble real debe tapar lo pintado detrás.
Sin z-fighting: la bola de golf rueda limpia por encima del camino y del hoyo pintados sin parpadeos.
Passthrough limpio: fuera del camino, hoyo y dianas, la imagen real de passthrough se ve totalmente transparente sin tintes ni artefactos.
Estéreo en ambos ojos: comprueba que la proyección del camino, hoyo y dianas coincide exactamente entre ojo izquierdo y ojo derecho sin desfase ni doble imagen.