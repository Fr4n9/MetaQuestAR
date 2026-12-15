using Oculus.Interaction;
using Oculus.Interaction.Surfaces;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Construcción de la jerarquía Canvas WorldSpace (HUD, pestañas del menú, interacción XR
/// Poke/Ray y fábricas de componentes visuales) para MenuJuegoUI.
/// </summary>
public partial class MenuJuegoUI
{
    void CrearHud()
    {
        var go = new GameObject("HUDCanvas");
        _hudCanvas = go.AddComponent<Canvas>();
        _hudCanvas.renderMode = RenderMode.WorldSpace;
        _hudCanvas.worldCamera = ResolverCamara();

        var rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(520f, 150f);
        rt.localScale = Vector3.one * 0.00068f;

        var fondo = CrearPanel(rt, "Fondo", ColorFondoHud, 10f, raycastTarget: false);
        var layout = fondo.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(18, 18, 12, 12);
        layout.spacing = 4f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        _txtHudTitulo = CrearTexto(fondo, "Titulo", "MODO HISTORIA", 19, FontStyles.Bold, ColorSeccion, 24f);
        _txtHudDatos = CrearTexto(fondo, "Datos", "", 25, FontStyles.Bold, Color.white, 34f);
        _txtHudDetalle = CrearTexto(fondo, "Detalle", "", 18, FontStyles.Normal, ColorTextoSecundario, 24f);
        _txtHudAviso = CrearTexto(fondo, "Aviso", "", 18, FontStyles.Bold, new Color(1f, 0.84f, 0.35f, 1f), 26f);
    }

    void CrearMenu()
    {
        const float ancho = 760f;
        const float alto = 820f;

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

        var fondo = CrearPanel(rt, "PanelPrincipal", ColorFondoPanel, 18f);
        var layout = fondo.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(26, 26, 20, 20);
        layout.spacing = 12f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        // Cabecera compacta
        CrearTexto(fondo, "Titulo", "DEPORTES MR · QUEST 3", 28, FontStyles.Bold, Color.white, 34f, TextAlignmentOptions.Center);
        _txtMenuSubtitulo = CrearTexto(fondo, "Subtitulo", "Menú Inicial", 18, FontStyles.Normal, ColorSeccion, 24f, TextAlignmentOptions.Center);

        // Barra de 3 pestañas ordenadas
        var filaTabs = CrearFilaHorizontal(fondo, "BarraPestanas", 50f, 10f);
        _btnTabJugar = CrearBoton(filaTabs, "TabJugar", "JUGAR", 19, () => SeleccionarPestana(PestanaMenu.Jugar), out _, 0f, ColorTabActiva);
        _btnTabAjustes = CrearBoton(filaTabs, "TabAjustes", "AJUSTES", 19, () => SeleccionarPestana(PestanaMenu.Ajustes), out _, 0f, ColorTabInactiva);
        _btnTabGestos = CrearBoton(filaTabs, "TabGestos", "GESTOS", 19, () => SeleccionarPestana(PestanaMenu.Gestos), out _, 0f, ColorTabInactiva);

        // Banner de aviso si falla la sala MRUK (oculto cuando la sala está bien)
        var bannerTarjeta = CrearTarjeta(fondo, "BannerErrorSala", new Color(0.45f, 0.20f, 0.10f, 0.96f), 58f);
        var bannerHl = bannerTarjeta.gameObject.AddComponent<HorizontalLayoutGroup>();
        bannerHl.padding = new RectOffset(12, 12, 8, 8);
        bannerHl.spacing = 10f;
        bannerHl.childControlWidth = true;
        bannerHl.childControlHeight = true;
        bannerHl.childForceExpandWidth = true;
        bannerHl.childForceExpandHeight = true;
        _txtBannerErrorSala = CrearTexto(bannerTarjeta, "TxtBannerSala", "Sala MRUK no detectada", 15, FontStyles.Bold, Color.white, 42f, TextAlignmentOptions.MidlineLeft);
        _txtBannerErrorSala.GetComponent<LayoutElement>().flexibleWidth = 2.4f;
        var btnRecargaRapida = CrearBoton(bannerTarjeta, "BtnRecargaRapida", "RECARGAR", 16, AlPulsarRecargarSala, out _, 0f, ColorBotonAviso);
        btnRecargaRapida.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        _bannerErrorSala = bannerTarjeta.gameObject;
        _bannerErrorSala.SetActive(false);

        CrearVistaJugar(fondo);
        CrearVistaAjustes(fondo);
        CrearVistaGestos(fondo);
    }

    void CrearVistaJugar(RectTransform padre)
    {
        var vistaRt = CrearContenedorVertical(padre, "VistaJugar", 12f);
        _vistaJugar = vistaRt.gameObject;

        // Tarjeta de resumen del estado actual
        var tarjetaInfo = CrearTarjetaVertical(vistaRt, "TarjetaResumen", ColorFondoTarjeta, 14, 10, 4f);
        _txtMenuInfo = CrearTexto(tarjetaInfo, "Info", "", 17, FontStyles.Normal, ColorTextoSecundario, 42f, TextAlignmentOptions.Center);

        // Tarjeta de Modo y Deporte
        var tarjetaModo = CrearTarjetaVertical(vistaRt, "TarjetaModo", ColorFondoTarjeta, 14, 12, 10f);
        CrearTexto(tarjetaModo, "LblExp", "MODO DE PARTIDA", 16, FontStyles.Bold, ColorSeccion, 20f);
        var filaExp = CrearFilaHorizontal(tarjetaModo, "FilaExperiencia", 54f, 10f);
        _btnExpHistoria = CrearBoton(filaExp, "BtnExpHistoria", "MODO HISTORIA\n4 Retos", 18, () => SeleccionarExperiencia(TipoExperiencia.ModoHistoria));
        _btnExpLibre = CrearBoton(filaExp, "BtnExpLibre", "JUEGO LIBRE\n4 Deportes", 18, () => SeleccionarExperiencia(TipoExperiencia.JuegoLibre));

        // Bloque Historia
        var historiaRt = CrearContenedorVertical(tarjetaModo, "GrupoHistoria", 6f);
        _grupoHistoria = historiaRt.gameObject;
        _txtHistoriaRuta = CrearTexto(historiaRt, "RutaHistoria",
            "1. Golf (≤ 3 golpes)   →   2. Tenis Breakout (2:00)\n3. Boxeo (10 golpes)   →   4. Defensa MR (10 drones)",
            17, FontStyles.Normal, new Color(0.96f, 0.92f, 0.78f, 1f), 64f, TextAlignmentOptions.Center);

        // Bloque Juego Libre (2x2 deportes)
        var libreRt = CrearContenedorVertical(tarjetaModo, "GrupoJuegoLibre", 8f);
        _grupoLibre = libreRt.gameObject;
        var filaModos1 = CrearFilaHorizontal(libreRt, "FilaModos1", 56f, 10f);
        _btnInfinito = CrearBoton(filaModos1, "BtnGolfInf", "Golf", 19, () => SeleccionarModoLibre(ModoJuego.Infinito));
        _btnTenis = CrearBoton(filaModos1, "BtnTenisInf", "Tenis Breakout", 19, () => SeleccionarModoLibre(ModoJuego.Tenis));
        var filaModos2 = CrearFilaHorizontal(libreRt, "FilaModos2", 56f, 10f);
        _btnBoxeo = CrearBoton(filaModos2, "BtnBoxeoInf", "Boxeo", 19, () => SeleccionarModoLibre(ModoJuego.Boxeo));
        _btnPvp = CrearBoton(filaModos2, "BtnPvpInf", "Defensa MR", 19, () => SeleccionarModoLibre(ModoJuego.PVP));

        // Selector rápido de palo (solo visible en Golf)
        var tarjetaPalos = CrearTarjetaVertical(vistaRt, "TarjetaPalos", ColorFondoTarjeta, 14, 10, 8f);
        _bloquePalos = tarjetaPalos.gameObject;
        CrearTexto(tarjetaPalos, "LblPalo", "PALO DE GOLF", 16, FontStyles.Bold, ColorSeccion, 20f);
        var filaPalos = CrearFilaHorizontal(tarjetaPalos, "FilaPalos", 64f, 10f);
        int numPalos = selectorPalo && selectorPalo.CantidadPalos > 0 ? selectorPalo.CantidadPalos : 3;
        _btnsPalos = new Button[numPalos];
        _txtsPalos = new TextMeshProUGUI[numPalos];
        for (int i = 0; i < numPalos; i++)
        {
            int idx = i;
            _btnsPalos[i] = CrearBoton(filaPalos, $"BtnPalo{i}", $"Palo {i + 1}", 16, () => SeleccionarPalo(idx), out _txtsPalos[i]);
        }

        // Selector rápido de tamaño de raqueta (solo visible en Tenis)
        var tarjetaRaquetas = CrearTarjetaVertical(vistaRt, "TarjetaRaquetas", ColorFondoTarjeta, 14, 10, 8f);
        _bloqueRaquetas = tarjetaRaquetas.gameObject;
        CrearTexto(tarjetaRaquetas, "LblRaqueta", "TAMAÑO DE RAQUETA (O GESTO VICTORIA EN V)", 16, FontStyles.Bold, ColorSeccion, 20f);
        var filaRaquetas = CrearFilaHorizontal(tarjetaRaquetas, "FilaRaquetas", 64f, 10f);
        _btnsRaquetas = new Button[3];
        string[] etiquetasRaq = { "Pequeña\nDifícil", "Normal\nMedia", "Grande\nFácil" };
        for (int i = 0; i < 3; i++)
        {
            TamanoRaqueta tam = (TamanoRaqueta)i;
            _btnsRaquetas[i] = CrearBoton(filaRaquetas, $"BtnRaqueta{i}", etiquetasRaq[i], 16, () => SeleccionarTamanoRaqueta(tam), out _);
        }
        _bloqueRaquetas.SetActive(false);

        // Botón principal grande
        CrearBoton(vistaRt, "BtnPrincipal", "EMPEZAR PARTIDA", 23, AlPulsarPrincipal, out _txtPrincipal, 62f, ColorBotonPrimario);

        // Acciones rápidas de la partida en curso (1 sola fila limpia)
        var filaAccionesRt = CrearFilaHorizontal(vistaRt, "FilaAccionesPartida", 50f, 10f);
        _filaAccionesPartida = filaAccionesRt.gameObject;
        _btnReiniciar = CrearBoton(filaAccionesRt, "BtnReiniciar", "REINICIAR", 17, AlPulsarReiniciar, out _txtReiniciar, 0f, ColorBotonNormal);
        _btnRecuperar = CrearBoton(filaAccionesRt, "BtnRecuperar", "RECUPERAR (+2)", 17, AlPulsarRecuperar, out _, 0f, ColorBotonAviso);
        _btnSaltarNivel = CrearBoton(filaAccionesRt, "BtnSaltarNivel", "SALTAR", 17, AlPulsarSaltarNivel, out _txtSaltarNivel, 0f, ColorBotonHistoria);
    }

    void CrearVistaAjustes(RectTransform padre)
    {
        var vistaRt = CrearContenedorVertical(padre, "VistaAjustes", 14f);
        _vistaAjustes = vistaRt.gameObject;

        // Tarjeta 1: Ajustes del deporte actual
        var tarjetaDeporte = CrearTarjetaVertical(vistaRt, "TarjetaDeporte", ColorFondoTarjeta, 16, 14, 10f);
        _txtTituloAjustesDeporte = CrearTexto(tarjetaDeporte, "TituloDeporte", "AJUSTES DEL DEPORTE", 16, FontStyles.Bold, ColorSeccion, 22f);

        var filaGolfRt = CrearFilaHorizontal(tarjetaDeporte, "FilaAjustesGolf", 54f, 10f);
        _filaAjustesGolf = filaGolfRt.gameObject;
        CrearBoton(filaGolfRt, "BtnManoPalo", "Mano palo: Derecha", 18, AlPulsarManoPalo, out _txtManoPalo, 0f, ColorBotonNormal);
        _btnGuia = CrearBoton(filaGolfRt, "BtnGuia", "Guía visual: ON", 18, AlPulsarGuia, out _txtGuia, 0f, ColorBotonActivo);

        var filaTenisRt = CrearFilaHorizontal(tarjetaDeporte, "FilaAjustesTenis", 54f, 10f);
        _filaAjustesTenis = filaTenisRt.gameObject;
        CrearBoton(filaTenisRt, "BtnCadenciaTenis", "Cadencia: Normal", 16, AlPulsarCadenciaTenis, out _txtCadenciaTenis, 0f, ColorBotonNormal);
        CrearBoton(filaTenisRt, "BtnManoTenis", "Mano: Derecha", 16, AlPulsarManoTenis, out _txtManoTenis, 0f, ColorBotonNormal);
        CrearBoton(filaTenisRt, "BtnTamanoRaqueta", "Raqueta: Normal", 16, AlPulsarSiguienteRaqueta, out _txtTamanoRaqueta, 0f, ColorBotonNormal);

        var filaPvpRt = CrearFilaHorizontal(tarjetaDeporte, "FilaAjustesPvp", 54f, 10f);
        _filaAjustesPvp = filaPvpRt.gameObject;
        _btnVelocidadPvp = CrearBoton(filaPvpRt, "BtnVelocidadPvp", "Vel. máx. drones: 2.0x", 18, AlPulsarVelocidadPvp, out _txtVelocidadPvp, 0f, ColorBotonNormal);

        _txtAjustesDeporteInfo = CrearTexto(tarjetaDeporte, "InfoDeporteAjustes",
            "Guantes activos en ambas manos automáticamente.",
            16, FontStyles.Normal, ColorTextoSecundario, 34f, TextAlignmentOptions.MidlineLeft);

        // Tarjeta 2: Posición de juego y manos
        var tarjetaZona = CrearTarjetaVertical(vistaRt, "TarjetaZona", ColorFondoTarjeta, 16, 14, 10f);
        CrearTexto(tarjetaZona, "TituloZona", "POSICIÓN Y MANOS", 16, FontStyles.Bold, ColorSeccion, 22f);
        var filaZona = CrearFilaHorizontal(tarjetaZona, "FilaZona", 54f, 10f);
        _btnRecolocar = CrearBoton(filaZona, "BtnRecolocar", "Recolocar zona", 18, AlPulsarRecolocar, out _txtRecolocar);
        CrearBoton(filaZona, "BtnRecalibrarManos", "Recalibrar manos", 18, AlPulsarRecalibrarManos, out _, 0f, ColorBotonNormal);

        // Tarjeta 3: Sala MRUK
        var tarjetaSala = CrearTarjetaVertical(vistaRt, "TarjetaSala", ColorFondoTarjeta, 16, 14, 10f);
        CrearTexto(tarjetaSala, "TituloSala", "SALA ESCANEADA (MRUK)", 16, FontStyles.Bold, ColorSeccion, 22f);
        _btnRecargarSala = CrearBoton(tarjetaSala, "BtnRecargarSala", "RECARGAR SALA MRUK", 18, AlPulsarRecargarSala, out _txtRecargarSala, 52f, ColorBotonSala);
        _txtEstadoSala = CrearTexto(tarjetaSala, "EstadoSalaMRUK", "Sala MRUK: comprobando...", 15, FontStyles.Normal, ColorEstadoOk, 48f, TextAlignmentOptions.Center);

        _vistaAjustes.SetActive(false);
    }

    void CrearVistaGestos(RectTransform padre)
    {
        var vistaRt = CrearContenedorVertical(padre, "VistaGestos", 10f);
        _vistaGestos = vistaRt.gameObject;

        _txtGestosModoActual = CrearTexto(vistaRt, "GestosModoActual", "", 17, FontStyles.Bold, new Color(0.96f, 0.88f, 0.45f, 1f), 36f, TextAlignmentOptions.Center);

        // Gesto universal (siempre activo)
        CrearTarjetaGesto(vistaRt, "GestoMenu",
            "Palma abierta a la cara  (~0.85 s)  ·  [Todos los modos]",
            "5 dedos estirados hacia arriba (sin pinza), mano alta frente a tu cara y quieta  →  Abrir / Cerrar Menú",
            74f);

        // Bloque específico de Golf (los 4 gestos extra)
        var golfRt = CrearContenedorVertical(vistaRt, "BloqueGestosGolf", 8f);
        _bloqueGestosGolf = golfRt.gameObject;

        CrearTarjetaGesto(golfRt, "GestoGuia",
            "Pulgar arriba  (~0.70 s)  ·  [Mano libre · Menú cerrado]",
            "Solo pulgar estirado hacia arriba y puño cerrado frente a ti  →  Alternar Guía Visual",
            64f);

        CrearTarjetaGesto(golfRt, "GestoPalo",
            "Victoria / Paz en V  (~0.70 s)  ·  [Mano libre · Menú cerrado]",
            "Índice y medio abiertos en V; pulgar, anular y meñique cerrados  →  Cambiar palo",
            64f);

        CrearTarjetaGesto(golfRt, "GestoBolaCaliente",
            "Rock / Cuernos  (~0.75 s)  ·  [Mano libre · Menú cerrado]",
            "Índice y meñique estirados; medio y anular cerrados  →  Bola Caliente (atraviesa muebles)",
            64f);

        CrearTarjetaGesto(golfRt, "GestoRecuperar",
            "Pulgar abajo  (~1.10 s)  ·  [Mano libre · Golpes > 0]",
            "Solo pulgar estirado hacia abajo y puño cerrado frente a ti  →  Recuperar bola (+2 golpes)",
            64f);

        // Bloque específico de Tenis Breakout
        var tenisRt = CrearContenedorVertical(vistaRt, "BloqueGestosTenis", 8f);
        _bloqueGestosTenis = tenisRt.gameObject;

        CrearTarjetaGesto(tenisRt, "GestoRaqueta",
            "Victoria / Paz en V  (~0.70 s)  ·  [Mano libre · Menú cerrado]",
            "Índice y medio abiertos en V; pulgar, anular y meñique cerrados  →  Cambiar raqueta (Pequeña / Normal / Grande)",
            76f);

        CrearTarjetaGesto(tenisRt, "InfoTenisGestos",
            "Filtros anti-falsos positivos activos",
            "Haz el gesto con la mano libre (sin raqueta), levantada frente a tu vista y quieta. También puedes cambiar la raqueta desde Jugar o Ajustes.",
            82f);

        // Bloque compacto para Boxeo / Defensa MR (evita abrumar con gestos inactivos)
        var otrosRt = CrearContenedorVertical(vistaRt, "BloqueGestosOtros", 8f);
        _bloqueGestosOtros = otrosRt.gameObject;
        CrearTarjetaGesto(otrosRt, "InfoOtrosModos",
            "Otros gestos desactivados en este deporte",
            "Para evitar falsos positivos al golpear con guantes, solo está activo el gesto de Menú (5 dedos estirados hacia arriba frente a tu cara, mano quieta).",
            92f);

        _vistaGestos.SetActive(false);
    }

    static void CrearTarjetaGesto(RectTransform padre, string nombre, string titulo, string descripcion, float alto = 70f)
    {
        var cardRt = CrearTarjetaVertical(padre, nombre, ColorFondoTarjeta, 14, 8, 2f);
        var le = cardRt.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = alto;

        CrearTexto(cardRt, "Titulo", titulo, 17, FontStyles.Bold, ColorSeccion, 22f);
        CrearTexto(cardRt, "Desc", descripcion, 15, FontStyles.Normal, ColorTextoSecundario, Mathf.Max(24f, alto - 38f));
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

    static RectTransform CrearContenedorVertical(RectTransform padre, string nombre, float espaciado)
    {
        var go = new GameObject(nombre);
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(padre, false);

        var vl = go.AddComponent<VerticalLayoutGroup>();
        vl.spacing = espaciado;
        vl.childControlWidth = true;
        vl.childControlHeight = true;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;
        return rt;
    }

    static RectTransform CrearTarjeta(RectTransform padre, string nombre, Color color, float altoPreferido)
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
        img.color = color;
        img.raycastTarget = false;
        return rt;
    }

    static RectTransform CrearTarjetaVertical(RectTransform padre, string nombre, Color color, int padH, int padV, float espaciado)
    {
        var rt = CrearTarjeta(padre, nombre, color, 0f);
        var vl = rt.gameObject.AddComponent<VerticalLayoutGroup>();
        vl.padding = new RectOffset(padH, padH, padV, padV);
        vl.spacing = espaciado;
        vl.childControlWidth = true;
        vl.childControlHeight = true;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;
        return rt;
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
