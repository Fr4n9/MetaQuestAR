using Oculus.Interaction;
using Oculus.Interaction.Surfaces;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public class MenuJuegoUI : MonoBehaviour
{
    [Header("Referencias")]
    public PlaySpace espacio;
    public Partida partida;
    public CargadorNiveles cargador;
    public SelectorPalo selectorPalo;
    public GuiaVisual guiaVisual;
    public TenisManager tenis;
    public BoleraManager bolera;
    public BoxeoManager boxeo;
    public PvpManager pvp;

    [Header("Configuración MR")]
    public bool mostrarMenuInicial = true;
    public float distanciaMenu = 0.62f;
    public float alturaRelativaMenu = -0.10f;
    public float distanciaHud = 0.95f;
    public float alturaRelativaHud = 0.24f;

    static readonly Color ColorFondoPanel = new Color(0.08f, 0.11f, 0.16f, 0.92f);
    static readonly Color ColorFondoHud = new Color(0.07f, 0.10f, 0.15f, 0.82f);
    static readonly Color ColorSeccion = new Color(0.65f, 0.82f, 0.98f, 1f);
    static readonly Color ColorBotonNormal = new Color(0.19f, 0.25f, 0.35f, 1f);
    static readonly Color ColorBotonActivo = new Color(0.11f, 0.55f, 0.42f, 1f);
    static readonly Color ColorBotonPrimario = new Color(0.14f, 0.62f, 0.38f, 1f);
    static readonly Color ColorBotonAviso = new Color(0.74f, 0.42f, 0.12f, 1f);
    static readonly Color ColorBotonDeshabilitado = new Color(0.16f, 0.18f, 0.22f, 0.7f);

    Canvas _hudCanvas;
    TextMeshProUGUI _txtHudTitulo;
    TextMeshProUGUI _txtHudDatos;
    TextMeshProUGUI _txtHudPalo;
    TextMeshProUGUI _txtHudAviso;
    bool _hudPosInicializada;

    Canvas _menuCanvas;
    TextMeshProUGUI _txtMenuSubtitulo;
    TextMeshProUGUI _txtMenuInfo;
    Button _btnInfinito;
    Button _btnDesafio;
    Button _btnTenis;
    Button _btnBolera;
    Button _btnBoxeo;
    Button _btnPvp;
    GameObject _lblPalo;
    GameObject _filaPalos;
    Button[] _btnsPalos;
    TextMeshProUGUI[] _txtsPalos;
    Button _btnPrincipal;
    TextMeshProUGUI _txtPrincipal;
    Button _btnRecuperar;
    Button _btnCadenciaTenis;
    TextMeshProUGUI _txtCadenciaTenis;
    Button _btnManoTenis;
    TextMeshProUGUI _txtManoTenis;
    Button _btnRecolocar;
    TextMeshProUGUI _txtRecolocar;
    Button _btnGuia;
    TextMeshProUGUI _txtGuia;
    Button _btnReiniciar;
    TextMeshProUGUI _txtReiniciar;

    ModoJuego _modoSeleccionado = ModoJuego.Infinito;
    bool _menuAbierto;
    bool _enMenuInicial;
    bool _inicioCompletado;
    bool _suscrito;
    string _progresoGesto;
    string _avisoGesto;
    float _expiraAvisoGesto;

    public bool MenuAbierto => _menuAbierto;

    public void EstablecerProgresoGesto(string texto)
    {
        if (_progresoGesto == texto) return;
        _progresoGesto = texto;
        RefrescarTodo();
    }

    public void MostrarAvisoGesto(string mensaje, float duracion = 2.2f)
    {
        _progresoGesto = null;
        _avisoGesto = mensaje;
        _expiraAvisoGesto = Time.time + duracion;
        RefrescarTodo();
    }

    void Awake()
    {
        ResolverReferencias();
        AsegurarEventSystem();
        CrearHud();
        CrearMenu();
    }

    void OnEnable()
    {
        SuscribirEventos();
    }

    void Start()
    {
        ResolverReferencias();
        SuscribirEventos();

        if (partida && partida.cartel)
            partida.cartel.gameObject.SetActive(false);

        if (partida)
            _modoSeleccionado = partida.ModoActual;

        _menuCanvas.gameObject.SetActive(false);
        _hudCanvas.gameObject.SetActive(false);
    }

    void OnDisable()
    {
        if (!_suscrito) return;
        if (partida) partida.OnEstadoCambiado -= RefrescarTodo;
        if (selectorPalo) selectorPalo.OnPaloCambiado -= AlCambiarPalo;
        if (espacio) espacio.OnJugadorMovido -= AlMoverseJugador;
        if (tenis) tenis.OnEstadoTenisCambiado -= RefrescarTodo;
        if (bolera) bolera.OnEstadoBoleraCambiado -= RefrescarTodo;
        if (boxeo) boxeo.OnEstadoBoxeoCambiado -= RefrescarTodo;
        if (pvp) pvp.OnEstadoPvpCambiado -= RefrescarTodo;
        _suscrito = false;
    }

    void ResolverReferencias()
    {
        if (!espacio) espacio = GetComponent<PlaySpace>();
        if (!espacio) espacio = FindFirstObjectByType<PlaySpace>();
        if (!guiaVisual) guiaVisual = GetComponent<GuiaVisual>();
        if (!guiaVisual) guiaVisual = FindFirstObjectByType<GuiaVisual>();
        if (!tenis) tenis = GetComponent<TenisManager>();
        if (!tenis) tenis = FindFirstObjectByType<TenisManager>();
        if (!bolera) bolera = GetComponent<BoleraManager>();
        if (!bolera) bolera = FindFirstObjectByType<BoleraManager>();
        if (!boxeo) boxeo = GetComponent<BoxeoManager>();
        if (!boxeo) boxeo = FindFirstObjectByType<BoxeoManager>();
        if (!pvp) pvp = GetComponent<PvpManager>();
        if (!pvp) pvp = FindFirstObjectByType<PvpManager>();
        if (!partida && espacio) partida = espacio.partida;
        if (!partida) partida = FindFirstObjectByType<Partida>();
        if (!cargador && espacio) cargador = espacio.cargador;
        if (!cargador) cargador = FindFirstObjectByType<CargadorNiveles>();
        if (!selectorPalo && partida) selectorPalo = partida.selectorPalo;
        if (!selectorPalo) selectorPalo = FindFirstObjectByType<SelectorPalo>();
    }

    void SuscribirEventos()
    {
        if (_suscrito) return;
        if (partida) partida.OnEstadoCambiado += RefrescarTodo;
        if (selectorPalo) selectorPalo.OnPaloCambiado += AlCambiarPalo;
        if (espacio) espacio.OnJugadorMovido += AlMoverseJugador;
        if (tenis) tenis.OnEstadoTenisCambiado += RefrescarTodo;
        if (bolera) bolera.OnEstadoBoleraCambiado += RefrescarTodo;
        if (boxeo) boxeo.OnEstadoBoxeoCambiado += RefrescarTodo;
        if (pvp) pvp.OnEstadoPvpCambiado += RefrescarTodo;
        _suscrito = true;
    }

    void AlCambiarPalo(int _) => RefrescarTodo();
    void AlMoverseJugador(Vector3 _) => RefrescarTodo();

    void Update()
    {
        if (!_inicioCompletado && espacio && espacio.TieneHoyo)
        {
            _inicioCompletado = true;
            if (mostrarMenuInicial)
                AbrirMenu(esInicio: true);
            else
                RefrescarTodo();
        }

        bool pulsarMenu = false;
#if UNITY_EDITOR
        if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
            pulsarMenu = true;
#endif
        if (OVRInput.GetDown(OVRInput.Button.Start) || OVRInput.GetDown(OVRInput.Button.Two))
            pulsarMenu = true;

        if (pulsarMenu && _inicioCompletado)
        {
            if (_enMenuInicial)
                IniciarDesdeMenu();
            else
                AlternarMenu();
        }

        if (!string.IsNullOrEmpty(_avisoGesto) && Time.time >= _expiraAvisoGesto)
        {
            _avisoGesto = null;
            RefrescarTodo();
        }
    }

    void LateUpdate()
    {
        if (!espacio || !espacio.cabeza) return;

        bool mostrarHud = _inicioCompletado && !_menuAbierto;
        if (_hudCanvas.gameObject.activeSelf != mostrarHud)
            _hudCanvas.gameObject.SetActive(mostrarHud);

        if (mostrarHud)
            ActualizarTransformHud();
    }

    public void AbrirMenu(bool esInicio = false)
    {
        _enMenuInicial = esInicio;
        _menuAbierto = true;
        if (partida)
            _modoSeleccionado = partida.ModoActual;
        EstablecerPausaGlobal(true);

        PosicionarMenuFrenteAJugador();
        _menuCanvas.gameObject.SetActive(true);
        RefrescarTodo();
    }

    public void CerrarMenu()
    {
        if (_enMenuInicial)
        {
            IniciarDesdeMenu();
            return;
        }

        _menuAbierto = false;
        _menuCanvas.gameObject.SetActive(false);
        EstablecerPausaGlobal(false);
        RefrescarTodo();
    }

    public void AlternarMenu()
    {
        if (_menuAbierto) CerrarMenu();
        else AbrirMenu(esInicio: false);
    }

    void IniciarDesdeMenu()
    {
        _enMenuInicial = false;
        _menuAbierto = false;
        _menuCanvas.gameObject.SetActive(false);

        EstablecerPausaGlobal(false);
        if (cargador) cargador.CambiarModo(_modoSeleccionado);
        RefrescarTodo();
    }

    void EstablecerPausaGlobal(bool pausado)
    {
        if (partida) partida.EstablecerPausa(pausado);
        if (tenis) tenis.EstablecerPausa(pausado);
        if (bolera) bolera.EstablecerPausa(pausado);
        if (boxeo) boxeo.EstablecerPausa(pausado);
        if (pvp) pvp.EstablecerPausa(pausado);
    }

    void AsegurarEventSystem()
    {
        var es = FindFirstObjectByType<EventSystem>();
        if (!es)
        {
            var go = new GameObject("EventSystem");
            es = go.AddComponent<EventSystem>();
        }

        var pointableModule = es.GetComponent<PointableCanvasModule>();
        if (!pointableModule)
            pointableModule = es.gameObject.AddComponent<PointableCanvasModule>();
        pointableModule.ExclusiveMode = !Application.isEditor;

        if (!es.GetComponent<InputSystemUIInputModule>())
            es.gameObject.AddComponent<InputSystemUIInputModule>();
    }

    void CrearHud()
    {
        var go = new GameObject("HUDCanvas");
        _hudCanvas = go.AddComponent<Canvas>();
        _hudCanvas.renderMode = RenderMode.WorldSpace;
        _hudCanvas.worldCamera = ResolverCamara();

        var rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(520f, 170f);
        rt.localScale = Vector3.one * 0.0007f;

        var fondo = CrearPanel(rt, "Fondo", ColorFondoHud, 16f, raycastTarget: false);
        var layout = fondo.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(20, 20, 14, 14);
        layout.spacing = 4f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        _txtHudTitulo = CrearTexto(fondo, "Titulo", "MODO INFINITO", 22, FontStyles.Bold, ColorSeccion, 30f);
        _txtHudDatos = CrearTexto(fondo, "Datos", "Golpes: 0", 24, FontStyles.Bold, Color.white, 34f);
        _txtHudPalo = CrearTexto(fondo, "Palo", "Palo: -", 19, FontStyles.Normal, new Color(0.86f, 0.93f, 1f, 1f), 28f);
        _txtHudAviso = CrearTexto(fondo, "Aviso", "", 18, FontStyles.Bold, new Color(1f, 0.82f, 0.35f, 1f), 26f);
    }

    void CrearMenu()
    {
        const float ancho = 760f;
        const float alto = 860f;

        var go = new GameObject("MenuJuegoCanvas");
        _menuCanvas = go.AddComponent<Canvas>();
        _menuCanvas.renderMode = RenderMode.WorldSpace;
        _menuCanvas.worldCamera = ResolverCamara();

        var scaler = go.AddComponent<CanvasScaler>();
        scaler.dynamicPixelsPerUnit = 2f;
        go.AddComponent<GraphicRaycaster>();

        var rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(ancho, alto);
        rt.localScale = Vector3.one * 0.00075f;

        ConfigurarInteraccionXR(go, _menuCanvas, ancho, alto);

        var fondo = CrearPanel(rt, "PanelPrincipal", ColorFondoPanel, 24f);
        var layout = fondo.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(28, 28, 24, 24);
        layout.spacing = 12f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        CrearTexto(fondo, "Titulo", "DEPORTES MR · QUEST 3", 30, FontStyles.Bold, Color.white, 42f, TextAlignmentOptions.Center);
        _txtMenuSubtitulo = CrearTexto(fondo, "Subtitulo", "Menú Inicial", 20, FontStyles.Normal, ColorSeccion, 28f, TextAlignmentOptions.Center);
        _txtMenuInfo = CrearTexto(fondo, "Info", "", 18, FontStyles.Normal, new Color(0.88f, 0.92f, 0.97f, 1f), 50f, TextAlignmentOptions.Center);

        CrearTexto(fondo, "LblModo", "MODO DE JUEGO", 18, FontStyles.Bold, ColorSeccion, 24f);
        var filaModos = CrearFilaHorizontal(fondo, "FilaModos", 60f, 10f);
        _btnInfinito = CrearBoton(filaModos, "BtnInfinito", "Golf Infinito\n(Sin fin)", 17, () => SeleccionarModo(ModoJuego.Infinito));
        _btnDesafio = CrearBoton(filaModos, "BtnDesafio", "Golf Desafío\n(Máx. 3 golpes)", 17, () => SeleccionarModo(ModoJuego.Desafio));
        _btnTenis = CrearBoton(filaModos, "BtnTenis", "Tenis\n(Lanzapelotas)", 17, () => SeleccionarModo(ModoJuego.Tenis));

        var filaModos2 = CrearFilaHorizontal(fondo, "FilaModos2", 60f, 10f);
        _btnBolera = CrearBoton(filaModos2, "BtnBolera", "Bolera\n(10 bolos)", 17, () => SeleccionarModo(ModoJuego.Bolera));
        _btnBoxeo = CrearBoton(filaModos2, "BtnBoxeo", "Boxeo\n(Saco)", 17, () => SeleccionarModo(ModoJuego.Boxeo));
        _btnPvp = CrearBoton(filaModos2, "BtnPvp", "PVP\n(Enemigos)", 17, () => SeleccionarModo(ModoJuego.PVP));

        var txtLblPalo = CrearTexto(fondo, "LblPalo", "SELECCIONAR PALO", 18, FontStyles.Bold, ColorSeccion, 24f);
        _lblPalo = txtLblPalo.gameObject;
        var filaPalos = CrearFilaHorizontal(fondo, "FilaPalos", 78f, 10f);
        _filaPalos = filaPalos.gameObject;
        int numPalos = selectorPalo && selectorPalo.CantidadPalos > 0 ? selectorPalo.CantidadPalos : 3;
        _btnsPalos = new Button[numPalos];
        _txtsPalos = new TextMeshProUGUI[numPalos];
        for (int i = 0; i < numPalos; i++)
        {
            int idx = i;
            _btnsPalos[i] = CrearBoton(filaPalos, $"BtnPalo{i}", $"Palo {i + 1}", 17, () => SeleccionarPalo(idx), out _txtsPalos[i]);
        }

        CrearTexto(fondo, "LblAcciones", "ACCIONES", 18, FontStyles.Bold, ColorSeccion, 24f);
        _btnPrincipal = CrearBoton(fondo, "BtnPrincipal", "EMPEZAR PARTIDA", 24, AlPulsarPrincipal, out _txtPrincipal, 64f, ColorBotonPrimario);
        _btnRecuperar = CrearBoton(fondo, "BtnRecuperar", "RECUPERAR BOLA (+2 golpes)", 20, AlPulsarRecuperar, out _, 56f, ColorBotonAviso);
        var filaTenis = CrearFilaHorizontal(fondo, "FilaTenis", 56f, 12f);
        _btnCadenciaTenis = CrearBoton(filaTenis, "BtnCadenciaTenis", "Cadencia: Normal", 18, AlPulsarCadenciaTenis, out _txtCadenciaTenis, 0f, ColorBotonNormal);
        _btnManoTenis = CrearBoton(filaTenis, "BtnManoTenis", "Mano raqueta: Derecha", 18, AlPulsarManoTenis, out _txtManoTenis, 0f, ColorBotonNormal);

        var filaUtil = CrearFilaHorizontal(fondo, "FilaUtilidades", 56f, 12f);
        _btnRecolocar = CrearBoton(filaUtil, "BtnRecolocar", "Recolocar hoyo aquí", 18, AlPulsarRecolocar, out _txtRecolocar);
        _btnGuia = CrearBoton(filaUtil, "BtnGuia", "Guía visual: ON", 18, AlPulsarGuia, out _txtGuia);

        _btnReiniciar = CrearBoton(fondo, "BtnReiniciar", "REINICIAR PARTIDA", 20, AlPulsarReiniciar, out _txtReiniciar, 54f, ColorBotonNormal);
    }

    void ConfigurarInteraccionXR(GameObject canvasGo, Canvas canvas, float ancho, float alto)
    {
        var planeSurface = canvasGo.AddComponent<PlaneSurface>();
        var clipper = canvasGo.AddComponent<BoundsClipper>();
        clipper.Position = Vector3.zero;
        clipper.Size = new Vector3(ancho, alto, 80f);

        var clipped = canvasGo.AddComponent<ClippedPlaneSurface>();
        clipped.InjectAllClippedPlaneSurface(planeSurface, new IBoundsClipper[] { clipper });

        var pointableCanvas = canvasGo.AddComponent<PointableCanvas>();
        pointableCanvas.InjectAllPointableCanvas(canvas);

        var rayInteractable = canvasGo.AddComponent<RayInteractable>();
        rayInteractable.InjectAllRayInteractable(clipped);
        rayInteractable.InjectOptionalPointableElement(pointableCanvas);

        var pokeInteractable = canvasGo.AddComponent<PokeInteractable>();
        pokeInteractable.InjectAllPokeInteractable(clipped);
        pokeInteractable.InjectOptionalPointableElement(pointableCanvas);
    }

    Camera ResolverCamara()
    {
        if (espacio && espacio.cabeza)
        {
            var cam = espacio.cabeza.GetComponent<Camera>();
            if (cam) return cam;
        }
        return Camera.main;
    }

    void SeleccionarModo(ModoJuego modo)
    {
        _modoSeleccionado = modo;
        if (!_enMenuInicial && cargador)
            cargador.CambiarModo(modo);
        RefrescarTodo();
    }

    void SeleccionarPalo(int indice)
    {
        if (selectorPalo) selectorPalo.SeleccionarPalo(indice);
        RefrescarTodo();
    }

    void AlPulsarPrincipal()
    {
        if (_enMenuInicial)
            IniciarDesdeMenu();
        else
            CerrarMenu();
    }

    void AlPulsarRecuperar()
    {
        if (_enMenuInicial || !partida) return;
        if (partida.RecuperarPosicionInicial())
            CerrarMenu();
    }

    void AlPulsarRecolocar()
    {
        if (!cargador) return;
        if (_enMenuInicial)
        {
            IniciarDesdeMenu();
            return;
        }
        cargador.RecolocarHoyo();
        CerrarMenu();
    }

    void AlPulsarGuia()
    {
        if (!guiaVisual) return;
        guiaVisual.Alternar();
        RefrescarTodo();
    }

    void AlPulsarCadenciaTenis()
    {
        if (!tenis) return;
        tenis.SiguienteCadencia();
        RefrescarTodo();
    }

    void AlPulsarManoTenis()
    {
        if (!tenis) return;
        tenis.CambiarManoRaqueta();
        RefrescarTodo();
    }

    void AlPulsarReiniciar()
    {
        _enMenuInicial = false;
        _menuAbierto = false;
        _menuCanvas.gameObject.SetActive(false);
        EstablecerPausaGlobal(false);
        if (cargador) cargador.CambiarModo(_modoSeleccionado);
        RefrescarTodo();
    }

    void RefrescarTodo()
    {
        if (!_hudCanvas || !_menuCanvas) return;

        ModoJuego modo = _enMenuInicial ? _modoSeleccionado : (partida ? partida.ModoActual : _modoSeleccionado);
        bool esTenis = modo == ModoJuego.Tenis;
        bool esBolera = modo == ModoJuego.Bolera;
        bool esBoxeo = modo == ModoJuego.Boxeo;
        bool esPvp = modo == ModoJuego.PVP;
        bool esGolf = !esTenis && !esBolera && !esBoxeo && !esPvp;
        bool esDesafio = modo == ModoJuego.Desafio;

        if (esTenis)
            RefrescarHudTenis();
        else if (esBolera)
            RefrescarHudBolera();
        else if (esBoxeo)
            RefrescarHudBoxeo();
        else if (esPvp)
            RefrescarHudPvp();
        else
            RefrescarHudGolf(esDesafio);

        _txtMenuSubtitulo.text = !string.IsNullOrEmpty(_progresoGesto)
            ? _progresoGesto
            : (_enMenuInicial
                ? "Menú Inicial · Elige modo de juego"
                : (esTenis ? "Menú de Tenis" : (esBolera ? "Menú de Bolera" : (esBoxeo ? "Menú de Boxeo" : (esPvp ? "Menú de PVP" : "Menú de Golf")))));

        if (_enMenuInicial)
        {
            _txtMenuInfo.text = "Palma abierta hacia tu cara: abrir/cerrar menú.\nToca los botones con el dedo o usa el rayo + pellizco.";
        }
        else if (esTenis)
        {
            int g = tenis ? tenis.Golpeadas : 0;
            int l = tenis ? tenis.Lanzadas : 0;
            int r = tenis ? tenis.RachaActual : 0;
            _txtMenuInfo.text = $"Tenis · Golpeadas: {g}/{l} · Racha: {r}";
        }
        else if (esBolera)
        {
            int ronda = bolera ? bolera.Ronda : 1;
            int tiro = bolera ? bolera.Tiro : 1;
            int caidos = bolera ? bolera.BolosDerribadosRonda : 0;
            int puntos = bolera ? bolera.PuntosTotales : 0;
            _txtMenuInfo.text = $"Bolera · Ronda {ronda} (Tiro {tiro}/2) · Derribados: {caidos}/10 · Puntos: {puntos}";
        }
        else if (esBoxeo)
        {
            int golpesBox = boxeo ? boxeo.Golpes : 0;
            float maxFuerza = boxeo ? boxeo.FuerzaMaxima : 0f;
            int combo = boxeo ? boxeo.ComboActual : 0;
            _txtMenuInfo.text = $"Boxeo · Golpes: {golpesBox} · Fuerza máx: {maxFuerza:0.0} m/s · Combo: {combo}";
        }
        else if (esPvp)
        {
            int elim = pvp ? pvp.Eliminados : 0;
            float distPvp = pvp ? pvp.DistanciaEnemigo : 0f;
            float maxPvp = pvp ? pvp.FuerzaMaxima : 0f;
            _txtMenuInfo.text = $"PVP · Eliminados: {elim} · Dist: {distPvp:0.0} m · Fuerza máx: {maxPvp:0.0} m/s";
        }
        else
        {
            int golpes = partida ? partida.Golpes : 0;
            int maxDesafio = partida ? partida.maxGolpesDesafio : 3;
            int total = partida ? partida.GolpesTotales : 0;
            int hoyoNum = partida ? partida.NivelActual : 1;
            float dist = partida ? partida.DistanciaBolaHoyo : 0f;
            _txtMenuInfo.text = esDesafio
                ? $"Golf Desafío · Golpes: {golpes}/{maxDesafio} · Dist: {dist:0.0} m"
                : $"Golf Infinito · Hoyo {hoyoNum} · Golpes: {golpes} (Total: {total}) · Dist: {dist:0.0} m";
        }

        ActualizarColorBoton(_btnInfinito, modo == ModoJuego.Infinito ? ColorBotonActivo : ColorBotonNormal);
        ActualizarColorBoton(_btnDesafio, modo == ModoJuego.Desafio ? ColorBotonActivo : ColorBotonNormal);
        ActualizarColorBoton(_btnTenis, modo == ModoJuego.Tenis ? ColorBotonActivo : ColorBotonNormal);
        ActualizarColorBoton(_btnBolera, modo == ModoJuego.Bolera ? ColorBotonActivo : ColorBotonNormal);
        ActualizarColorBoton(_btnBoxeo, modo == ModoJuego.Boxeo ? ColorBotonActivo : ColorBotonNormal);
        ActualizarColorBoton(_btnPvp, modo == ModoJuego.PVP ? ColorBotonActivo : ColorBotonNormal);

        if (_lblPalo) _lblPalo.SetActive(esGolf);
        if (_filaPalos) _filaPalos.SetActive(esGolf);
        _btnRecuperar.gameObject.SetActive(esGolf);
        _btnGuia.gameObject.SetActive(esGolf);
        _btnCadenciaTenis.gameObject.SetActive(esTenis && !_enMenuInicial);
        _btnManoTenis.gameObject.SetActive(esTenis);
        if (_btnCadenciaTenis.transform.parent)
            _btnCadenciaTenis.transform.parent.gameObject.SetActive(esTenis);

        if (esGolf && _btnsPalos != null && selectorPalo && selectorPalo.palos != null)
        {
            float dist = partida ? partida.DistanciaBolaHoyo : 0f;
            int idxRec = selectorPalo.ObtenerIndiceRecomendado(dist);
            for (int i = 0; i < _btnsPalos.Length && i < selectorPalo.palos.Length; i++)
            {
                var cfg = selectorPalo.palos[i];
                if (cfg == null) continue;
                bool activo = i == selectorPalo.IndiceActual;
                bool rec = i == idxRec;
                string etiquetaRec = rec ? "\n[RECOMENDADO]" : "";
                _txtsPalos[i].text = $"{cfg.nombre}\n{cfg.multiplicadorFuerza:0.0#}x{etiquetaRec}";
                ActualizarColorBoton(_btnsPalos[i], activo ? ColorBotonActivo : ColorBotonNormal);
            }
        }

        _txtPrincipal.text = _enMenuInicial ? "EMPEZAR PARTIDA" : "REANUDAR";

        if (esGolf)
        {
            int golpes = partida ? partida.Golpes : 0;
            int maxDesafio = partida ? partida.maxGolpesDesafio : 3;
            bool puedeRecuperar = !_enMenuInicial && partida && !partida.EnTransicion &&
                                  (!esDesafio || golpes < maxDesafio);
            _btnRecuperar.interactable = puedeRecuperar;
            ActualizarColorBoton(_btnRecuperar, puedeRecuperar ? ColorBotonAviso : ColorBotonDeshabilitado);

            bool guiaOn = guiaVisual && guiaVisual.enabled;
            _txtGuia.text = guiaOn ? "Guía visual: ON" : "Guía visual: OFF";
            ActualizarColorBoton(_btnGuia, guiaOn ? ColorBotonActivo : ColorBotonNormal);
        }
        else if (esTenis && tenis)
        {
            _txtCadenciaTenis.text = $"Cadencia: {tenis.Cadencia}";
            string manoTxt = tenis.ManoRaqueta == Oculus.Interaction.Input.Handedness.Left ? "Izquierda" : "Derecha";
            _txtManoTenis.text = $"Mano raqueta: {manoTxt}";
        }

        _txtRecolocar.text = esTenis ? "Recolocar lanzapelotas" : (esBolera ? "Recolocar bolera" : (esBoxeo ? "Recolocar saco" : (esPvp ? "Recolocar enemigo" : "Recolocar hoyo aquí")));
        _btnRecolocar.interactable = cargador != null;
        _txtReiniciar.text = esTenis ? "REINICIAR TENIS" : (esBolera ? "REINICIAR BOLERA" : (esBoxeo ? "REINICIAR BOXEO" : (esPvp ? "REINICIAR PVP" : "REINICIAR PARTIDA")));
        _btnReiniciar.gameObject.SetActive(!_enMenuInicial);
    }

    void RefrescarHudGolf(bool esDesafio)
    {
        int golpes = partida ? partida.Golpes : 0;
        int maxDesafio = partida ? partida.maxGolpesDesafio : 3;
        int total = partida ? partida.GolpesTotales : 0;
        int hoyoNum = partida ? partida.NivelActual : 1;
        int completados = partida ? partida.HoyosCompletados : 0;
        float dist = partida ? partida.DistanciaBolaHoyo : 0f;

        ConfiguracionPalo paloActual = selectorPalo ? selectorPalo.PaloActual : null;
        ConfiguracionPalo paloRec = selectorPalo ? selectorPalo.ObtenerPaloRecomendado(dist) : null;

        _txtHudTitulo.text = esDesafio
            ? $"MODO DESAFÍO · Máx. {maxDesafio} golpes"
            : $"MODO INFINITO · Hoyo {hoyoNum} (Completados: {completados})";

        _txtHudDatos.text = esDesafio
            ? $"Golpes: {golpes} / {maxDesafio}   ·   Distancia: {dist:0.0} m"
            : $"Golpes: {golpes} (Total: {total})   ·   Distancia: {dist:0.0} m";

        string nombreActual = paloActual != null ? paloActual.nombre : "-";
        string nombreRec = paloRec != null ? paloRec.nombre : "-";
        _txtHudPalo.text = $"Palo: {nombreActual}   |   Rec: {nombreRec}";

        string aviso = "";
        if (!string.IsNullOrEmpty(_progresoGesto))
            aviso = _progresoGesto;
        else if (!string.IsNullOrEmpty(_avisoGesto))
            aviso = _avisoGesto;
        else if (partida && !string.IsNullOrEmpty(partida.MensajeEstado))
            aviso = partida.MensajeEstado;
        else if (espacio && espacio.JugadorSeHaMovido)
            aviso = "Te has desplazado · Abre el menú para recolocar el hoyo";

        _txtHudAviso.text = aviso;
        _txtHudAviso.gameObject.SetActive(!string.IsNullOrEmpty(aviso));
    }

    void RefrescarHudTenis()
    {
        int golpeadas = tenis ? tenis.Golpeadas : 0;
        int lanzadas = tenis ? tenis.Lanzadas : 0;
        int racha = tenis ? tenis.RachaActual : 0;
        int mejor = tenis ? tenis.MejorRacha : 0;
        string cadencia = tenis ? tenis.Cadencia.ToString() : "Normal";
        float vel = tenis ? tenis.UltimaVelocidadGolpe : 0f;

        string manoTxt = tenis && tenis.ManoRaqueta == Oculus.Interaction.Input.Handedness.Left ? "Izquierda" : "Derecha";
        _txtHudTitulo.text = $"MODO TENIS · Cadencia: {cadencia} · Mano: {manoTxt}";
        _txtHudDatos.text = $"Golpeadas: {golpeadas} / {lanzadas}   ·   Racha: {racha} (Mejor: {mejor})";
        _txtHudPalo.text = vel > 0.1f
            ? $"Último golpe: {vel:0.0} m/s · Raqueta en mano {manoTxt.ToLower()}"
            : $"Usa tu mano {manoTxt.ToLower()} abierta como raqueta y golpea las pelotas";

        string aviso = !string.IsNullOrEmpty(_progresoGesto)
            ? _progresoGesto
            : (!string.IsNullOrEmpty(_avisoGesto) ? _avisoGesto : "");
        _txtHudAviso.text = aviso;
        _txtHudAviso.gameObject.SetActive(!string.IsNullOrEmpty(aviso));
    }

    void RefrescarHudBolera()
    {
        int ronda = bolera ? bolera.Ronda : 1;
        int tiro = bolera ? bolera.Tiro : 1;
        int derribados = bolera ? bolera.BolosDerribadosRonda : 0;
        int puntos = bolera ? bolera.PuntosTotales : 0;
        int strikes = bolera ? bolera.Strikes : 0;
        int spares = bolera ? bolera.Spares : 0;

        _txtHudTitulo.text = $"MODO BOLERA · Ronda {ronda} · Tiro {tiro}/2";
        _txtHudDatos.text = $"Bolos: {derribados}/{BoleraManager.TotalBolos}   ·   Puntos: {puntos}   ·   Strikes: {strikes} (Spares: {spares})";
        _txtHudPalo.text = bolera && !string.IsNullOrEmpty(bolera.MensajeEstado)
            ? bolera.MensajeEstado
            : "Coge la bola del soporte y lánzala por el pasillo de madera";

        string aviso = !string.IsNullOrEmpty(_progresoGesto)
            ? _progresoGesto
            : (!string.IsNullOrEmpty(_avisoGesto) ? _avisoGesto : "");
        _txtHudAviso.text = aviso;
        _txtHudAviso.gameObject.SetActive(!string.IsNullOrEmpty(aviso));
    }

    void RefrescarHudBoxeo()
    {
        int golpes = boxeo ? boxeo.Golpes : 0;
        float fuerzaMax = boxeo ? boxeo.FuerzaMaxima : 0f;
        int combo = boxeo ? boxeo.ComboActual : 0;
        int mejorCombo = boxeo ? boxeo.MejorCombo : 0;

        _txtHudTitulo.text = "MODO BOXEO · Saco pesado";
        _txtHudDatos.text = $"Golpes: {golpes}   ·   Fuerza máx: {fuerzaMax:0.0} m/s   ·   Combo: {combo} (Mejor: {mejorCombo})";
        _txtHudPalo.text = boxeo && !string.IsNullOrEmpty(boxeo.UltimoTipoGolpe)
            ? $"Último golpe: {boxeo.UltimoTipoGolpe}"
            : "Golpea el saco frente a ti con tus guantes de boxeo";

        string aviso = !string.IsNullOrEmpty(_progresoGesto)
            ? _progresoGesto
            : (!string.IsNullOrEmpty(_avisoGesto) ? _avisoGesto : "");
        _txtHudAviso.text = aviso;
        _txtHudAviso.gameObject.SetActive(!string.IsNullOrEmpty(aviso));
    }

    void RefrescarHudPvp()
    {
        int elim = pvp ? pvp.Eliminados : 0;
        float dist = pvp ? pvp.DistanciaEnemigo : 0f;
        float fuerzaMax = pvp ? pvp.FuerzaMaxima : 0f;

        _txtHudTitulo.text = "MODO PVP · Combate en sala";
        _txtHudDatos.text = $"Eliminados: {elim}   ·   Objetivo: {dist:0.0} m   ·   Fuerza máx: {fuerzaMax:0.0} m/s";
        _txtHudPalo.text = pvp && !string.IsNullOrEmpty(pvp.UltimoMensaje)
            ? pvp.UltimoMensaje
            : "Acércate al enemigo y elimínalo de un puñetazo";

        string aviso = !string.IsNullOrEmpty(_progresoGesto)
            ? _progresoGesto
            : (!string.IsNullOrEmpty(_avisoGesto) ? _avisoGesto : "");
        _txtHudAviso.text = aviso;
        _txtHudAviso.gameObject.SetActive(!string.IsNullOrEmpty(aviso));
    }

    void PosicionarMenuFrenteAJugador()
    {
        if (!espacio || !espacio.cabeza) return;
        Transform cam = espacio.cabeza;
        Vector3 frente = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
        if (frente.sqrMagnitude < 0.001f) frente = Vector3.forward;
        frente.Normalize();

        Vector3 pos = cam.position + frente * distanciaMenu + Vector3.up * alturaRelativaMenu;
        _menuCanvas.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(frente, Vector3.up));
    }

    void ActualizarTransformHud()
    {
        Transform cam = espacio.cabeza;
        Vector3 frente = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
        if (frente.sqrMagnitude < 0.001f) frente = Vector3.forward;
        frente.Normalize();

        Vector3 objetivoPos = cam.position + frente * distanciaHud + Vector3.up * alturaRelativaHud;
        Quaternion objetivoRot = Quaternion.LookRotation(objetivoPos - cam.position, Vector3.up);

        if (!_hudPosInicializada)
        {
            _hudCanvas.transform.SetPositionAndRotation(objetivoPos, objetivoRot);
            _hudPosInicializada = true;
            return;
        }

        float t = 1f - Mathf.Exp(-7f * Time.deltaTime);
        _hudCanvas.transform.position = Vector3.Lerp(_hudCanvas.transform.position, objetivoPos, t);
        _hudCanvas.transform.rotation = Quaternion.Slerp(_hudCanvas.transform.rotation, objetivoRot, t);
    }

    static RectTransform CrearPanel(RectTransform padre, string nombre, Color color, float margen = 0f, bool raycastTarget = true)
    {
        var go = new GameObject(nombre);
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(padre, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(margen, margen);
        rt.offsetMax = new Vector2(-margen, -margen);

        var img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = raycastTarget;
        return rt;
    }

    static RectTransform CrearFilaHorizontal(RectTransform padre, string nombre, float alto, float espaciado)
    {
        var go = new GameObject(nombre);
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(padre, false);

        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = alto;

        var hl = go.AddComponent<HorizontalLayoutGroup>();
        hl.spacing = espaciado;
        hl.childControlWidth = true;
        hl.childControlHeight = true;
        hl.childForceExpandWidth = true;
        hl.childForceExpandHeight = true;
        return rt;
    }

    static TextMeshProUGUI CrearTexto(
        RectTransform padre,
        string nombre,
        string contenido,
        float tamano,
        FontStyles estilo,
        Color color,
        float altoPreferido,
        TextAlignmentOptions alineacion = TextAlignmentOptions.MidlineLeft)
    {
        var go = new GameObject(nombre);
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(padre, false);

        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = altoPreferido;

        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = contenido;
        tmp.fontSize = tamano;
        tmp.fontStyle = estilo;
        tmp.color = color;
        tmp.alignment = alineacion;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        return tmp;
    }

    static Button CrearBoton(RectTransform padre, string nombre, string texto, float tamanoTexto, UnityEngine.Events.UnityAction accion)
    {
        return CrearBoton(padre, nombre, texto, tamanoTexto, accion, out _, 0f, ColorBotonNormal);
    }

    static Button CrearBoton(
        RectTransform padre,
        string nombre,
        string texto,
        float tamanoTexto,
        UnityEngine.Events.UnityAction accion,
        out TextMeshProUGUI etiqueta,
        float altoPreferido = 0f,
        Color? colorInicial = null)
    {
        var go = new GameObject(nombre);
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(padre, false);

        if (altoPreferido > 0f)
        {
            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = altoPreferido;
        }

        var img = go.AddComponent<Image>();
        img.color = colorInicial ?? ColorBotonNormal;

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        var colores = btn.colors;
        colores.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
        colores.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        btn.colors = colores;
        btn.onClick.AddListener(() =>
        {
            if (AudioJuego.Instancia)
                AudioJuego.Instancia.ReproducirUIClick();
            accion?.Invoke();
        });

        var txtGo = new GameObject("Texto");
        var txtRt = txtGo.AddComponent<RectTransform>();
        txtRt.SetParent(rt, false);
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = new Vector2(8f, 4f);
        txtRt.offsetMax = new Vector2(-8f, -4f);

        etiqueta = txtGo.AddComponent<TextMeshProUGUI>();
        etiqueta.text = texto;
        etiqueta.fontSize = tamanoTexto;
        etiqueta.fontStyle = FontStyles.Bold;
        etiqueta.color = Color.white;
        etiqueta.alignment = TextAlignmentOptions.Center;
        etiqueta.textWrappingMode = TextWrappingModes.Normal;

        return btn;
    }

    static void ActualizarColorBoton(Button boton, Color color)
    {
        if (!boton) return;
        var img = boton.targetGraphic as Image;
        if (img) img.color = color;
    }
}
