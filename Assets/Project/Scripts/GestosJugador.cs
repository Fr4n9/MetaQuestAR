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
        EquiparRaqueta,
        DesequiparRaqueta
    }

    [Header("Referencias")]
    public PlaySpace espacio;
    public Partida partida;
    public SelectorPalo selectorPalo;
    public GuiaVisual guiaVisual;
    public MenuJuegoUI menuUI;
    public TenisManager tenis;
    public BoleraManager bolera;
    public TiroBolosManager tiroBolos;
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

    IHand _manoIzquierda;
    IHand _manoDerecha;
    float _siguienteBusquedaManos;

    TipoGesto _gestoActual;
    Handedness _manoDelGesto = Handedness.Right;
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
        if (!bolera) bolera = GetComponent<BoleraManager>();
        if (!bolera) bolera = FindFirstObjectByType<BoleraManager>();
        if (!tiroBolos) tiroBolos = GetComponent<TiroBolosManager>();
        if (!tiroBolos) tiroBolos = FindFirstObjectByType<TiroBolosManager>();
        if (!boxeo) boxeo = GetComponent<BoxeoManager>();
        if (!boxeo) boxeo = FindFirstObjectByType<BoxeoManager>();
        if (!pvp) pvp = GetComponent<PvpManager>();
        if (!pvp) pvp = FindFirstObjectByType<PvpManager>();
        if (!partida && espacio) partida = espacio.partida;
        if (!partida) partida = FindFirstObjectByType<Partida>();
        if (!selectorPalo && partida) selectorPalo = partida.selectorPalo;
        if (!selectorPalo) selectorPalo = FindFirstObjectByType<SelectorPalo>();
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
        if (kb != null && kb.hKey.wasPressedThisFrame)
            EjecutarAyuda();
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

        TipoGesto detectado = EvaluarMano(_manoIzquierda);
        Handedness manoDetectada = Handedness.Left;
        if (detectado == TipoGesto.Ninguno)
        {
            detectado = EvaluarMano(_manoDerecha);
            manoDetectada = Handedness.Right;
        }

        if (detectado == TipoGesto.Ninguno)
        {
            LimpiarProgreso();
            return;
        }

        if (detectado != _gestoActual || manoDetectada != _manoDelGesto)
        {
            _gestoActual = detectado;
            _manoDelGesto = manoDetectada;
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
        return gesto switch
        {
            TipoGesto.RecuperarBola => duracionRecuperarBola,
            TipoGesto.EquiparRaqueta => 0.45f,
            _ => duracionGesto
        };
    }

    TipoGesto EvaluarMano(IHand mano)
    {
        if (mano == null || !mano.IsConnected || !mano.IsTrackedDataValid)
            return TipoGesto.Ninguno;

        if (EstaSujetandoPalo(mano))
            return TipoGesto.Ninguno;

        bool menuAbierto = menuUI && menuUI.MenuAbierto;
        bool esTenis = partida && partida.ModoActual == ModoJuego.Tenis;
        bool raquetaEnEstaMano = esTenis && tenis && tenis.RaquetaEquipada && mano.Handedness == tenis.ManoEquipada;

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
            return TipoGesto.Ninguno;
        }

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

        // 1. Menú: mano abierta (4 dedos extendidos) con la palma mirando hacia la cabeza (no en la mano con raqueta)
        if (!raquetaEnEstaMano && !pinza && indiceExt && medioExt && anularExt && meniqueExt && espacio && espacio.cabeza)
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

        if (esTenis)
        {
            if (menuAbierto || !tenis) return TipoGesto.Ninguno;

            // En Tenis: puño cerrado equipa la pala en esta mano; señal de 2 dedos la desequipa
            if (!tenis.RaquetaEquipada && !pinza && indiceDob && medioDob && anularDob && meniqueDob)
                return TipoGesto.EquiparRaqueta;

            if (tenis.RaquetaEquipada && indiceExt && medioExt && anularDob && meniqueDob)
                return TipoGesto.DesequiparRaqueta;

            return TipoGesto.Ninguno;
        }

        bool esOtroModo = partida && (partida.ModoActual == ModoJuego.Bolera ||
                                      partida.ModoActual == ModoJuego.TiroBolos ||
                                      partida.ModoActual == ModoJuego.Boxeo ||
                                      partida.ModoActual == ModoJuego.PVP);
        if (esOtroModo) return TipoGesto.Ninguno;

        // 2. Cambiar palo/skin: señal de 2 dedos (índice + medio extendidos, anular + meñique doblados)
        if (indiceExt && medioExt && anularDob && meniqueDob)
            return TipoGesto.CambiarPalo;

        // 3. Ayuda: solo índice extendido (1 dedo) con menú cerrado para no chocar con Poke
        if (!menuAbierto && indiceExt && medioDob && anularDob && meniqueDob)
            return TipoGesto.Ayuda;

        // 4. Recuperar bola (+2 golpes): puño cerrado mantenido con menú cerrado y al menos 1 golpe previo
        if (!menuAbierto && indiceDob && medioDob && anularDob && meniqueDob &&
            partida && partida.PuedeGolpear && partida.Golpes > 0)
        {
            return TipoGesto.RecuperarBola;
        }

        return TipoGesto.Ninguno;
    }

    bool EstaSujetandoPalo(IHand mano)
    {
        if (!agarrePalo && selectorPalo)
            agarrePalo = selectorPalo.GetComponent<Grabbable>();

        if (!mano.GetJointPose(HandJointId.HandWristRoot, out Pose wrist))
            return false;

        float radio2 = radioAgarreMano * radioAgarreMano;
        if (EstaAgarrandoObjeto(agarrePalo, wrist.position, radio2))
            return true;
        if (tenis && EstaAgarrandoObjeto(tenis.AgarreRaqueta, wrist.position, radio2))
            return true;
        if (bolera && EstaAgarrandoObjeto(bolera.AgarreBola, wrist.position, radio2))
            return true;
        if (tiroBolos && EstaAgarrandoObjeto(tiroBolos.AgarreBola, wrist.position, radio2))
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

            case TipoGesto.EquiparRaqueta:
                if (tenis)
                {
                    tenis.EquiparRaqueta(_manoDelGesto);
                    if (menuUI) menuUI.MostrarAvisoGesto("Pala equipada (gesto puño)");
                }
                break;

            case TipoGesto.DesequiparRaqueta:
                if (tenis)
                {
                    tenis.DesequiparRaqueta();
                    if (menuUI) menuUI.MostrarAvisoGesto("Pala guardada (gesto 2 dedos)");
                }
                break;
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
            TipoGesto.EquiparRaqueta => $"Puño cerrado para coger pala: {pct}%",
            TipoGesto.DesequiparRaqueta => $"2 dedos para soltar pala: {pct}%",
            _ => null
        };
    }
}
