using Oculus.Interaction;
using Oculus.Interaction.Input;
using UnityEngine;

public class GestosJugador : MonoBehaviour
{
    public enum TipoGesto
    {
        Ninguno,
        Menu,
        CambiarPalo,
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

    [Header("Tiempos anti-falsos positivos")]
    public float duracionGesto = 0.55f;
    public float duracionRecuperarBola = 1.1f;
    public float enfriamiento = 1.2f;

    [Header("Filtros")]
    public float radioAgarreMano = 0.28f;
    public float minDotPalmaACara = 0.55f;
    public float maxVelocidadMenu = 0.45f;

    IHand _manoIzquierda;
    IHand _manoDerecha;
    float _siguienteBusquedaManos;

    Vector3 _prevMunecaIzq;
    Vector3 _prevMunecaDer;
    bool _tienePrevIzq;
    bool _tienePrevDer;

    TipoGesto _gestoActual;
    float _tiempoMantenido;
    float _proximaActivacion;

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

    void BuscarManos()
    {
        var manos = FindObjectsByType<Oculus.Interaction.Input.Hand>(FindObjectsSortMode.None);
        for (int i = 0; i < manos.Length; i++)
        {
            var m = manos[i];
            if (!m || !m.gameObject.activeInHierarchy || m is SyntheticHand) continue;
            if (m.Handedness == Handedness.Left) _manoIzquierda = m;
            else if (m.Handedness == Handedness.Right) _manoDerecha = m;
        }
    }

    void Update()
    {
#if UNITY_EDITOR
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null)
        {
            if (kb.hKey.wasPressedThisFrame)
                EjecutarAyuda();
            else if (kb.fKey.wasPressedThisFrame && partida && partida.ModoActual == ModoJuego.Infinito && !(menuUI && menuUI.MenuAbierto))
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

        if (Time.time < _proximaActivacion)
        {
            LimpiarProgreso();
            return;
        }

        TipoGesto detectado = EvaluarMano(_manoIzquierda, ref _prevMunecaIzq, ref _tienePrevIzq);
        if (detectado == TipoGesto.Ninguno)
            detectado = EvaluarMano(_manoDerecha, ref _prevMunecaDer, ref _tienePrevDer);

        if (detectado == TipoGesto.Ninguno)
        {
            LimpiarProgreso();
            return;
        }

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
            _gestoActual = TipoGesto.Ninguno;
            _tiempoMantenido = 0f;
            _proximaActivacion = Time.time + enfriamiento;
        }
    }

    void LimpiarProgreso()
    {
        if (_gestoActual == TipoGesto.Ninguno) return;
        _gestoActual = TipoGesto.Ninguno;
        _tiempoMantenido = 0f;
        if (menuUI) menuUI.EstablecerProgresoGesto(null);
    }

    float ObtenerDuracionRequerida(TipoGesto gesto)
    {
        return gesto == TipoGesto.RecuperarBola ? duracionRecuperarBola : duracionGesto;
    }

    TipoGesto EvaluarMano(IHand mano, ref Vector3 prevMuneca, ref bool tienePrev)
    {
        if (mano == null || !mano.IsConnected || !mano.IsTrackedDataValid)
        {
            tienePrev = false;
            return TipoGesto.Ninguno;
        }

        if (!mano.GetJointPose(HandJointId.HandWristRoot, out Pose wrist) ||
            !mano.GetJointPose(HandJointId.HandIndex1, out Pose index1) ||
            !mano.GetJointPose(HandJointId.HandMiddle1, out Pose middle1) ||
            !mano.GetJointPose(HandJointId.HandRing1, out Pose ring1) ||
            !mano.GetJointPose(HandJointId.HandPinky1, out Pose pinky1) ||
            !mano.GetJointPose(HandJointId.HandIndexTip, out Pose indexTip) ||
            !mano.GetJointPose(HandJointId.HandMiddleTip, out Pose middleTip) ||
            !mano.GetJointPose(HandJointId.HandRingTip, out Pose ringTip) ||
            !mano.GetJointPose(HandJointId.HandPinkyTip, out Pose pinkyTip))
        {
            tienePrev = false;
            return TipoGesto.Ninguno;
        }

        float dt = Mathf.Max(0.0001f, Time.deltaTime);
        float velocidadMuneca = tienePrev ? Vector3.Distance(wrist.position, prevMuneca) / dt : 0f;
        prevMuneca = wrist.position;
        tienePrev = true;

        if (EstaSujetandoObjeto(mano, wrist.position))
            return TipoGesto.Ninguno;

        float tamanoPalma = Vector3.Distance(wrist.position, middle1.position);
        if (tamanoPalma < 0.03f) return TipoGesto.Ninguno;

        bool indiceExt = DedoExtendido(wrist.position, index1.position, indexTip.position, tamanoPalma);
        bool medioExt = DedoExtendido(wrist.position, middle1.position, middleTip.position, tamanoPalma);
        bool anularExt = DedoExtendido(wrist.position, ring1.position, ringTip.position, tamanoPalma);
        bool meniqueExt = DedoExtendido(wrist.position, pinky1.position, pinkyTip.position, tamanoPalma);

        bool indiceDob = DedoDoblado(wrist.position, index1.position, indexTip.position, tamanoPalma);
        bool medioDob = DedoDoblado(wrist.position, middle1.position, middleTip.position, tamanoPalma);
        bool anularDob = DedoDoblado(wrist.position, ring1.position, ringTip.position, tamanoPalma);
        bool meniqueDob = DedoDoblado(wrist.position, pinky1.position, pinkyTip.position, tamanoPalma);

        bool pinza = mano.GetFingerIsPinching(HandFinger.Index);
        bool menuAbierto = menuUI && menuUI.MenuAbierto;

        // En Tenis con menú cerrado, reservar la mano de la raqueta para jugar y usar la mano libre para abrir el menú
        bool bloqueadaPorRaqueta = tenis && tenis.Activo && !menuAbierto && mano.Handedness == tenis.ManoRaqueta;

        // 1. Menú: mano abierta estable (4 dedos extendidos) con la palma mirando hacia la cabeza
        if (!bloqueadaPorRaqueta && velocidadMuneca <= maxVelocidadMenu &&
            !pinza && indiceExt && medioExt && anularExt && meniqueExt && espacio && espacio.cabeza)
        {
            Vector3 palmaArriba = (middle1.position - wrist.position).normalized;
            Vector3 palmaLateral = (index1.position - pinky1.position).normalized;
            Vector3 normalPalma = Vector3.Cross(palmaArriba, palmaLateral);
            if (mano.Handedness == Handedness.Right)
                normalPalma = -normalPalma;

            Vector3 haciaCara = (espacio.cabeza.position - wrist.position).normalized;
            if (Vector3.Dot(normalPalma.normalized, haciaCara) >= minDotPalmaACara &&
                wrist.position.y >= espacio.cabeza.position.y - 0.45f)
            {
                return TipoGesto.Menu;
            }
        }

        bool enGolf = partida && partida.ModoActual == ModoJuego.Infinito;
        if (!enGolf) return TipoGesto.Ninguno;

        // 2. Bola Caliente / Fuerte: 3 dedos extendidos (índice + medio + anular extendidos, meñique doblado)
        if (!menuAbierto && indiceExt && medioExt && anularExt && meniqueDob && partida)
            return TipoGesto.BolaCaliente;

        // 3. Cambiar palo/skin: señal de 2 dedos (índice + medio extendidos, anular + meñique doblados)
        if (indiceExt && medioExt && anularDob && meniqueDob)
            return TipoGesto.CambiarPalo;

        // 4. Ayuda: solo índice extendido (1 dedo) con menú cerrado para no chocar con Poke
        if (!menuAbierto && indiceExt && medioDob && anularDob && meniqueDob)
            return TipoGesto.Ayuda;

        // 5. Recuperar bola (+2 golpes): puño cerrado mantenido con menú cerrado y al menos 1 golpe previo
        if (!menuAbierto && indiceDob && medioDob && anularDob && meniqueDob &&
            partida && partida.PuedeGolpear && partida.Golpes > 0)
        {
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

    static bool DedoExtendido(Vector3 muneca, Vector3 nudillo, Vector3 punta, float palma)
    {
        float distPunta = Vector3.Distance(muneca, punta);
        float distNudillo = Vector3.Distance(muneca, nudillo);
        return distPunta > distNudillo + palma * 0.50f;
    }

    static bool DedoDoblado(Vector3 muneca, Vector3 nudillo, Vector3 punta, float palma)
    {
        float distPunta = Vector3.Distance(muneca, punta);
        float distNudillo = Vector3.Distance(muneca, nudillo);
        return distPunta < distNudillo + palma * 0.42f;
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
            TipoGesto.Ayuda => $"Gesto Ayuda: {pct}%",
            TipoGesto.RecuperarBola => $"Mantén puño para recuperar (+2): {pct}%",
            TipoGesto.BolaCaliente => $"Gesto Bola Caliente: {pct}%",
            _ => null
        };
    }
}
