using Oculus.Interaction;
using Oculus.Interaction.Input;
using UnityEngine;

/// <summary>
/// Detector de gestos de mano para Meta Quest 3 con filtros anti-falsos positivos:
/// - Evalua falanges completas + pulgar (extension y rectitud real).
/// - Exige zona intencional frente al campo de vision, altura minima y mano quieta.
/// - Bloquea brevemente tras movimientos rapidos (golpes de tenis, golf, boxeo o defensa MR).
/// - Exige soltar la pose (release latch) tras ejecutar un gesto para evitar dobles activaciones.
/// </summary>
public class GestosJugador : MonoBehaviour
{
    public enum TipoGesto
    {
        Ninguno,
        Menu,
        CambiarPalo,
        CambiarRaqueta,
        Ayuda,
        RecuperarBola,
        BolaCaliente
    }

    [Header("Referencias")]
    public PlaySpace espacio;
    public Partida partida;
    public SelectorPalo selectorPalo;
    public PaloMano paloMano;
    public GuiaVisual guiaVisual;
    public MenuJuegoUI menuUI;
    public TenisManager tenis;
    public BoxeoManager boxeo;
    public PvpManager pvp;
    public Grabbable agarrePalo;

    [Header("Duraciones de confirmacion (s)")]
    public float duracionMenu = 0.85f;
    public float duracionGesto = 0.70f;
    public float duracionBolaCaliente = 0.75f;
    public float duracionRecuperarBola = 1.10f;
    public float enfriamiento = 1.10f;

    [Header("Filtros anti-falsos positivos")]
    public float radioAgarreMano = 0.28f;
    public float minDotPalmaACara = 0.74f;
    public float minDotPalmaArribaMenu = 0.50f;
    public float minDotEnFovMenu = 0.58f;
    public float minDotEnFovGesto = 0.45f;
    public float maxVelocidadMenu = 0.20f;
    public float maxVelocidadGesto = 0.26f;
    public float velocidadMovimientoRapido = 0.95f;
    public float bloqueoTrasMovimientoRapido = 0.55f;
    public float toleranciaPerdidaBreve = 0.10f;

    struct EstadoMano
    {
        public Vector3 prevMuneca;
        public float velSuavizada;
        public bool tienePrev;
    }

    IHand _manoIzquierda;
    IHand _manoDerecha;
    float _siguienteBusquedaManos;

    EstadoMano _estadoIzq;
    EstadoMano _estadoDer;

    TipoGesto _gestoActual;
    float _tiempoMantenido;
    float _tiempoSinDetectar;
    float _proximaActivacion;
    float _bloqueoMovimientoHasta;
    bool _esperandoSoltar;
    float _tiempoSuelto;

    void Awake()
    {
        ResolverReferencias();
    }

    void Start()
    {
        ResolverReferencias();
        BuscarManos();
    }

    void ResolverReferencias()
    {
        if (!espacio) espacio = GetComponent<PlaySpace>();
        if (!espacio) espacio = FindFirstObjectByType<PlaySpace>();
        if (!guiaVisual) guiaVisual = GetComponent<GuiaVisual>();
        if (!guiaVisual) guiaVisual = FindFirstObjectByType<GuiaVisual>();
        if (!menuUI) menuUI = GetComponent<MenuJuegoUI>();
        if (!menuUI) menuUI = FindFirstObjectByType<MenuJuegoUI>();
        if (!tenis) tenis = GetComponent<TenisManager>();
        if (!tenis) tenis = FindFirstObjectByType<TenisManager>();
        if (!boxeo) boxeo = GetComponent<BoxeoManager>();
        if (!boxeo) boxeo = FindFirstObjectByType<BoxeoManager>();
        if (!pvp) pvp = GetComponent<PvpManager>();
        if (!pvp) pvp = FindFirstObjectByType<PvpManager>();
        if (!partida && espacio) partida = espacio.partida;
        if (!partida) partida = FindFirstObjectByType<Partida>();
        if (!selectorPalo && partida) selectorPalo = partida.selectorPalo;
        if (!selectorPalo) selectorPalo = FindFirstObjectByType<SelectorPalo>();
        if (!paloMano && partida) paloMano = partida.paloMano;
        if (!paloMano && selectorPalo) paloMano = selectorPalo.GetComponent<PaloMano>();
        if (!paloMano) paloMano = FindFirstObjectByType<PaloMano>();
        if (!agarrePalo && selectorPalo) agarrePalo = selectorPalo.GetComponent<Grabbable>();
        if (!agarrePalo && espacio && espacio.palo) agarrePalo = espacio.palo.GetComponent<Grabbable>();
    }

    static bool EsProbableManoDeMando(Component comp)
    {
        Transform t = comp ? comp.transform : null;
        while (t)
        {
            string n = t.name;
            if (n.IndexOf("Controller", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Synthetic", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
            t = t.parent;
        }
        return false;
    }

    void BuscarManos()
    {
        var manos = FindObjectsByType<Hand>(FindObjectsSortMode.None);
        IHand izqReal = null, derReal = null;
        IHand izqFallback = null, derFallback = null;

        for (int i = 0; i < manos.Length; i++)
        {
            var m = manos[i];
            if (!m || !m.gameObject.activeInHierarchy || m is SyntheticHand) continue;

            bool esMando = EsProbableManoDeMando(m);
            if (m.Handedness == Handedness.Left)
            {
                if (!esMando && izqReal == null) izqReal = m;
                else if (izqFallback == null) izqFallback = m;
            }
            else if (m.Handedness == Handedness.Right)
            {
                if (!esMando && derReal == null) derReal = m;
                else if (derFallback == null) derFallback = m;
            }
        }

        _manoIzquierda = izqReal ?? izqFallback;
        _manoDerecha = derReal ?? derFallback;
    }

    void Update()
    {
#if UNITY_EDITOR
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null)
        {
            bool menuAbiertoEditor = menuUI && menuUI.MenuAbierto;
            if (kb.hKey.wasPressedThisFrame && partida && partida.ModoActual == ModoJuego.Infinito)
                EjecutarAyuda();
            else if (kb.fKey.wasPressedThisFrame && partida && partida.ModoActual == ModoJuego.Infinito && !menuAbiertoEditor)
                EjecutarBolaCaliente();
        }
#endif

        if (_manoIzquierda == null || _manoDerecha == null)
        {
            if (Time.time >= _siguienteBusquedaManos)
            {
                _siguienteBusquedaManos = Time.time + 0.5f;
                BuscarManos();
            }
        }

        // Evaluar ambas manos en cada frame para mantener actualizada la velocidad y el bloqueo por golpe/swing
        TipoGesto detIzq = EvaluarMano(_manoIzquierda, ref _estadoIzq);
        TipoGesto detDer = EvaluarMano(_manoDerecha, ref _estadoDer);
        TipoGesto detectado = detIzq != TipoGesto.Ninguno ? detIzq : detDer;

        // Release latch: obligar a deshacer el gesto tras dispararlo antes de permitir el siguiente
        if (_esperandoSoltar)
        {
            LimpiarProgreso();
            if (detectado == TipoGesto.Ninguno)
            {
                _tiempoSuelto += Time.deltaTime;
                if (_tiempoSuelto >= 0.18f)
                {
                    _esperandoSoltar = false;
                    _tiempoSuelto = 0f;
                }
            }
            else
            {
                _tiempoSuelto = 0f;
            }
            return;
        }

        if (Time.time < _proximaActivacion || Time.time < _bloqueoMovimientoHasta)
        {
            LimpiarProgreso();
            return;
        }

        if (detectado == TipoGesto.Ninguno)
        {
            if (_gestoActual != TipoGesto.Ninguno)
            {
                _tiempoSinDetectar += Time.deltaTime;
                if (_tiempoSinDetectar >= toleranciaPerdidaBreve)
                    LimpiarProgreso();
            }
            return;
        }

        _tiempoSinDetectar = 0f;

        if (detectado != _gestoActual)
        {
            _gestoActual = detectado;
            _tiempoMantenido = 0f;
        }

        _tiempoMantenido += Time.deltaTime;
        float requerido = ObtenerDuracionRequerida(detectado);
        float progreso = Mathf.Clamp01(_tiempoMantenido / requerido);

        if (menuUI)
            menuUI.EstablecerProgresoGesto(EtiquetaProgreso(detectado, progreso));

        if (_tiempoMantenido >= requerido)
        {
            EjecutarGesto(detectado);
            LimpiarProgreso();
            _proximaActivacion = Time.time + enfriamiento;
            _esperandoSoltar = true;
            _tiempoSuelto = 0f;
        }
    }

    void LimpiarProgreso()
    {
        if (_gestoActual == TipoGesto.Ninguno && _tiempoMantenido <= 0f) return;
        _gestoActual = TipoGesto.Ninguno;
        _tiempoMantenido = 0f;
        _tiempoSinDetectar = 0f;
        if (menuUI) menuUI.EstablecerProgresoGesto(null);
    }

    float ObtenerDuracionRequerida(TipoGesto gesto)
    {
        return gesto switch
        {
            TipoGesto.Menu => duracionMenu,
            TipoGesto.RecuperarBola => duracionRecuperarBola,
            TipoGesto.BolaCaliente => duracionBolaCaliente,
            _ => duracionGesto
        };
    }

    TipoGesto EvaluarMano(IHand mano, ref EstadoMano estado)
    {
        if (mano == null || !mano.IsConnected || !mano.IsTrackedDataValid)
        {
            estado.tienePrev = false;
            estado.velSuavizada = 0f;
            return TipoGesto.Ninguno;
        }

        if (!mano.GetJointPose(HandJointId.HandWristRoot, out Pose wrist))
        {
            estado.tienePrev = false;
            estado.velSuavizada = 0f;
            return TipoGesto.Ninguno;
        }

        float dt = Mathf.Max(0.0001f, Time.deltaTime);
        float velInstantanea = estado.tienePrev ? Vector3.Distance(wrist.position, estado.prevMuneca) / dt : 0f;
        estado.prevMuneca = wrist.position;
        estado.tienePrev = true;
        estado.velSuavizada = Mathf.Lerp(estado.velSuavizada, velInstantanea, 0.35f);

        // Si cualquier mano realiza un movimiento rapido (swing, raquetazo o punetazo), bloquear gestos brevemente
        if (velInstantanea >= velocidadMovimientoRapido)
        {
            _bloqueoMovimientoHasta = Mathf.Max(_bloqueoMovimientoHasta, Time.time + bloqueoTrasMovimientoRapido);
            return TipoGesto.Ninguno;
        }

        if (EstaSujetandoObjeto(mano, wrist.position))
            return TipoGesto.Ninguno;

        if (!espacio || !espacio.cabeza)
            return TipoGesto.Ninguno;

        // Filtro espacial comun: mano levantada, a distancia comoda y dentro del campo de vision frontal
        Transform cam = espacio.cabeza;
        Vector3 desdeCam = wrist.position - cam.position;
        float distACara = desdeCam.magnitude;
        if (distACara < 0.16f || distACara > 0.80f)
            return TipoGesto.Ninguno;

        Vector3 dirACamMano = desdeCam / distACara;
        float dotFov = Vector3.Dot(cam.forward, dirACamMano);
        if (dotFov < minDotEnFovGesto)
            return TipoGesto.Ninguno;

        float deltaY = wrist.position.y - cam.position.y;
        if (deltaY < -0.42f || deltaY > 0.32f)
            return TipoGesto.Ninguno;

        // Leer articulaciones completas (incluyendo pulgar y falanges intermedias para medir curvatura real)
        if (!mano.GetJointPose(HandJointId.HandThumb1, out Pose thumb1) ||
            !mano.GetJointPose(HandJointId.HandThumb2, out Pose thumb2) ||
            !mano.GetJointPose(HandJointId.HandThumbTip, out Pose thumbTip) ||
            !mano.GetJointPose(HandJointId.HandIndex1, out Pose index1) ||
            !mano.GetJointPose(HandJointId.HandIndex2, out Pose index2) ||
            !mano.GetJointPose(HandJointId.HandIndexTip, out Pose indexTip) ||
            !mano.GetJointPose(HandJointId.HandMiddle1, out Pose middle1) ||
            !mano.GetJointPose(HandJointId.HandMiddle2, out Pose middle2) ||
            !mano.GetJointPose(HandJointId.HandMiddleTip, out Pose middleTip) ||
            !mano.GetJointPose(HandJointId.HandRing1, out Pose ring1) ||
            !mano.GetJointPose(HandJointId.HandRing2, out Pose ring2) ||
            !mano.GetJointPose(HandJointId.HandRingTip, out Pose ringTip) ||
            !mano.GetJointPose(HandJointId.HandPinky1, out Pose pinky1) ||
            !mano.GetJointPose(HandJointId.HandPinky2, out Pose pinky2) ||
            !mano.GetJointPose(HandJointId.HandPinkyTip, out Pose pinkyTip))
        {
            return TipoGesto.Ninguno;
        }

        float palma = Vector3.Distance(wrist.position, middle1.position);
        if (palma < 0.03f) return TipoGesto.Ninguno;

        bool indiceExt = DedoExtendido(wrist.position, index1.position, index2.position, indexTip.position, palma, esMenique: false);
        bool medioExt = DedoExtendido(wrist.position, middle1.position, middle2.position, middleTip.position, palma, esMenique: false);
        bool anularExt = DedoExtendido(wrist.position, ring1.position, ring2.position, ringTip.position, palma, esMenique: false);
        bool meniqueExt = DedoExtendido(wrist.position, pinky1.position, pinky2.position, pinkyTip.position, palma, esMenique: true);

        bool indiceDob = DedoDoblado(wrist.position, index1.position, index2.position, indexTip.position, palma, esMenique: false);
        bool medioDob = DedoDoblado(wrist.position, middle1.position, middle2.position, middleTip.position, palma, esMenique: false);
        bool anularDob = DedoDoblado(wrist.position, ring1.position, ring2.position, ringTip.position, palma, esMenique: false);
        bool meniqueDob = DedoDoblado(wrist.position, pinky1.position, pinky2.position, pinkyTip.position, palma, esMenique: true);

        bool pulgarExt = PulgarExtendido(thumb1.position, thumb2.position, thumbTip.position, index1.position, palma);
        bool pulgarRecogido = PulgarRecogido(thumb1.position, thumb2.position, thumbTip.position, index1.position, middle1.position, palma);

        bool pinza = mano.GetFingerIsPinching(HandFinger.Index);
        bool menuAbierto = menuUI && menuUI.MenuAbierto;

        // En Tenis con menu cerrado, bloquear la mano que lleva la raqueta
        bool bloqueadaPorRaqueta = tenis && tenis.Activo && !menuAbierto && mano.Handedness == tenis.ManoRaqueta;
        if (bloqueadaPorRaqueta)
            return TipoGesto.Ninguno;

        // 1. MENU (Todos los modos): Palma abierta estricta (5 dedos estirados incl. pulgar, sin pinza),
        //    erguida hacia arriba, mirando a la cara, alta y muy quieta.
        if (estado.velSuavizada <= maxVelocidadMenu &&
            dotFov >= minDotEnFovMenu &&
            distACara <= 0.68f &&
            deltaY >= -0.30f &&
            !pinza &&
            pulgarExt && indiceExt && medioExt && anularExt && meniqueExt)
        {
            Vector3 palmaArriba = (middle1.position - wrist.position).normalized;
            Vector3 palmaLateral = (index1.position - pinky1.position).normalized;
            Vector3 normalPalma = Vector3.Cross(palmaArriba, palmaLateral);
            if (mano.Handedness == Handedness.Right)
                normalPalma = -normalPalma;

            Vector3 haciaCara = -dirACamMano;
            if (palmaArriba.y >= minDotPalmaArribaMenu &&
                Vector3.Dot(normalPalma.normalized, haciaCara) >= minDotPalmaACara)
            {
                return TipoGesto.Menu;
            }
        }

        // Resto de gestos de deporte: solo con menu cerrado y mano estable
        if (menuAbierto || estado.velSuavizada > maxVelocidadGesto)
            return TipoGesto.Ninguno;

        bool enTenis = tenis && tenis.Activo;
        bool enGolf = !enTenis && partida && partida.ModoActual == ModoJuego.Infinito;

        // 2. VICTORIA / PAZ (V abierta: indice + medio estirados y separados; pulgar, anular y menique doblados)
        //    -> En Golf: Cambiar palo | En Tenis: Cambiar tamano de raqueta (Pequena / Normal / Grande)
        if ((enGolf || enTenis) &&
            !pinza &&
            indiceExt && medioExt && anularDob && meniqueDob && pulgarRecogido &&
            Vector3.Distance(indexTip.position, middleTip.position) >= palma * 0.28f)
        {
            return enTenis ? TipoGesto.CambiarRaqueta : TipoGesto.CambiarPalo;
        }

        if (!enGolf)
            return TipoGesto.Ninguno;

        // 3. ROCK / CUERNOS (indice + menique estirados; medio + anular doblados) -> Bola Caliente
        if (!pinza && indiceExt && medioDob && anularDob && meniqueExt)
            return TipoGesto.BolaCaliente;

        // 4 y 5. PULGAR ARRIBA (Guia visual) y PULGAR ABAJO (Recuperar bola +2)
        if (pulgarExt && indiceDob && medioDob && anularDob && meniqueDob)
        {
            Vector3 dirPulgar = (thumbTip.position - thumb1.position).normalized;

            if (dirPulgar.y >= 0.62f)
                return TipoGesto.Ayuda;

            if (dirPulgar.y <= -0.62f && partida && partida.PuedeGolpear && partida.Golpes > 0)
                return TipoGesto.RecuperarBola;
        }

        return TipoGesto.Ninguno;
    }

    bool EstaSujetandoObjeto(IHand mano, Vector3 munecaPos)
    {
        bool menuAbierto = menuUI && menuUI.MenuAbierto;
        bool enGolf = partida && partida.ModoActual == ModoJuego.Infinito;
        if (enGolf && !menuAbierto && paloMano && paloMano.isActiveAndEnabled &&
            paloMano.gameObject.activeInHierarchy && mano.Handedness == paloMano.Lado)
        {
            return true;
        }

        if (!agarrePalo && selectorPalo)
            agarrePalo = selectorPalo.GetComponent<Grabbable>();

        float radio2 = radioAgarreMano * radioAgarreMano;
        if (EstaAgarrandoObjeto(agarrePalo, munecaPos, radio2))
            return true;

        return false;
    }

    static bool EstaAgarrandoObjeto(Grabbable objeto, Vector3 munecaPos, float radio2)
    {
        if (!objeto || objeto.SelectingPointsCount == 0) return false;
        foreach (Pose punto in objeto.SelectingPoints)
        {
            if ((punto.position - munecaPos).sqrMagnitude <= radio2)
                return true;
        }
        return false;
    }

    static bool DedoExtendido(Vector3 muneca, Vector3 j1, Vector3 j2, Vector3 punta, float palma, bool esMenique)
    {
        float distPunta = Vector3.Distance(muneca, punta);
        float distNudillo = Vector3.Distance(muneca, j1);
        float margen = esMenique ? 0.44f : 0.55f;
        if (distPunta <= distNudillo + palma * margen)
            return false;

        Vector3 seg1 = j2 - j1;
        Vector3 seg2 = punta - j2;
        if (seg1.sqrMagnitude < 1e-6f || seg2.sqrMagnitude < 1e-6f)
            return false;

        return Vector3.Dot(seg1.normalized, seg2.normalized) >= 0.68f;
    }

    static bool DedoDoblado(Vector3 muneca, Vector3 j1, Vector3 j2, Vector3 punta, float palma, bool esMenique)
    {
        float distPunta = Vector3.Distance(muneca, punta);
        float distNudillo = Vector3.Distance(muneca, j1);
        float umbralDist = esMenique ? 0.36f : 0.44f;
        if (distPunta < distNudillo + palma * umbralDist)
            return true;

        Vector3 seg1 = j2 - j1;
        Vector3 seg2 = punta - j2;
        if (seg1.sqrMagnitude < 1e-6f || seg2.sqrMagnitude < 1e-6f)
            return false;

        return Vector3.Dot(seg1.normalized, seg2.normalized) <= 0.25f;
    }

    static bool PulgarExtendido(Vector3 thumb1, Vector3 thumb2, Vector3 thumbTip, Vector3 index1, float palma)
    {
        if (Vector3.Distance(thumbTip, index1) < palma * 0.42f)
            return false;

        Vector3 seg1 = thumb2 - thumb1;
        Vector3 seg2 = thumbTip - thumb2;
        if (seg1.sqrMagnitude < 1e-6f || seg2.sqrMagnitude < 1e-6f)
            return false;

        return Vector3.Dot(seg1.normalized, seg2.normalized) >= 0.60f;
    }

    static bool PulgarRecogido(Vector3 thumb1, Vector3 thumb2, Vector3 thumbTip, Vector3 index1, Vector3 middle1, float palma)
    {
        if (Vector3.Distance(thumbTip, index1) < palma * 0.60f ||
            Vector3.Distance(thumbTip, middle1) < palma * 0.68f)
        {
            return true;
        }

        Vector3 seg1 = thumb2 - thumb1;
        Vector3 seg2 = thumbTip - thumb2;
        if (seg1.sqrMagnitude < 1e-6f || seg2.sqrMagnitude < 1e-6f)
            return true;

        return Vector3.Dot(seg1.normalized, seg2.normalized) < 0.72f;
    }

    void EjecutarGesto(TipoGesto gesto)
    {
        if (AudioJuego.Instancia)
            AudioJuego.Instancia.ReproducirGesto();

        switch (gesto)
        {
            case TipoGesto.Menu:
                if (menuUI)
                {
                    menuUI.AlternarMenu();
                    menuUI.MostrarAvisoGesto(menuUI.MenuAbierto ? "Menú abierto (gesto)" : "Menú cerrado (gesto)");
                }
                break;

            case TipoGesto.CambiarPalo:
                if (selectorPalo)
                {
                    selectorPalo.SiguientePalo();
                    string nombre = selectorPalo.PaloActual != null ? selectorPalo.PaloActual.nombre : "-";
                    if (menuUI) menuUI.MostrarAvisoGesto($"Palo cambiado a {nombre}");
                }
                break;

            case TipoGesto.CambiarRaqueta:
                if (tenis)
                {
                    tenis.SiguienteTamanoRaqueta();
                    string nombre = RaquetaMano.NombreTamano(tenis.TamanoRaquetaActual);
                    if (menuUI) menuUI.MostrarAvisoGesto($"Raqueta cambiada a {nombre}");
                }
                break;

            case TipoGesto.Ayuda:
                EjecutarAyuda();
                break;

            case TipoGesto.RecuperarBola:
                if (partida && partida.RecuperarPosicionInicial())
                {
                    if (menuUI) menuUI.MostrarAvisoGesto("Bola recuperada por gesto (+2 golpes)");
                }
                break;

            case TipoGesto.BolaCaliente:
                EjecutarBolaCaliente();
                break;
        }
    }

    void EjecutarBolaCaliente()
    {
        if (!partida) return;
        bool activa = partida.AlternarBolaCaliente();
        if (menuUI)
        {
            menuUI.MostrarAvisoGesto(
                activa ? "¡MODO BOLA CALIENTE ACTIVADO! Atraviesa muebles" : "Modo Bola Caliente DESACTIVADO",
                2.4f);
        }
    }

    void EjecutarAyuda()
    {
        if (!guiaVisual) return;
        guiaVisual.Alternar();

        string estado = guiaVisual.enabled ? "Guía visual ACTIVADA" : "Guía visual OCULTA";
        if (guiaVisual.enabled && partida && selectorPalo)
        {
            float dist = partida.DistanciaBolaHoyo;
            var rec = selectorPalo.ObtenerPaloRecomendado(dist);
            if (rec != null)
                estado = $"Ayuda ON · Rec ({dist:0.0}m): {rec.nombre}";
        }

        if (menuUI) menuUI.MostrarAvisoGesto(estado);
    }

    static string EtiquetaProgreso(TipoGesto gesto, float progreso)
    {
        int pct = Mathf.RoundToInt(progreso * 100f);
        return gesto switch
        {
            TipoGesto.Menu => $"Gesto Menú: {pct}%",
            TipoGesto.CambiarPalo => $"Gesto Cambiar palo: {pct}%",
            TipoGesto.CambiarRaqueta => $"Gesto Cambiar raqueta: {pct}%",
            TipoGesto.Ayuda => $"Gesto Guía visual: {pct}%",
            TipoGesto.RecuperarBola => $"Mantén pulgar abajo para recuperar (+2): {pct}%",
            TipoGesto.BolaCaliente => $"Gesto Bola Caliente: {pct}%",
            _ => null
        };
    }
}
