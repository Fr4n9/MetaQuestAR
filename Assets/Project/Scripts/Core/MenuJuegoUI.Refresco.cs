using Oculus.Interaction.Input;
using TMPro;
using UnityEngine;

/// <summary>
/// Actualización visual y posicionamiento del menú 3D y del HUD según el deporte activo.
/// </summary>
public partial class MenuJuegoUI
{
    void RefrescarTodo()
    {
        if (!_hudCanvas || !_menuCanvas) return;

        bool historiaActiva = gameManager && gameManager.ExperienciaActual == TipoExperiencia.ModoHistoria && historia && historia.Activo;
        bool historiaVictoria = historia && historia.HistoriaCompletada && _expSeleccionada == TipoExperiencia.ModoHistoria;

        ModoJuego deporteActual = _enMenuInicial
            ? (_expSeleccionada == TipoExperiencia.ModoHistoria ? ModoJuego.Infinito : _modoSeleccionado)
            : (historiaActiva ? historia.DeporteActual : (partida ? partida.ModoActual : _modoSeleccionado));

        RefrescarHud(historiaActiva, deporteActual);

        // Pestañas activas
        if (_vistaJugar) _vistaJugar.SetActive(_pestanaActual == PestanaMenu.Jugar);
        if (_vistaAjustes) _vistaAjustes.SetActive(_pestanaActual == PestanaMenu.Ajustes);
        if (_vistaGestos) _vistaGestos.SetActive(_pestanaActual == PestanaMenu.Gestos);

        ActualizarColorBoton(_btnTabJugar, _pestanaActual == PestanaMenu.Jugar ? ColorTabActiva : ColorTabInactiva);
        ActualizarColorBoton(_btnTabAjustes, _pestanaActual == PestanaMenu.Ajustes ? ColorTabActiva : ColorTabInactiva);
        ActualizarColorBoton(_btnTabGestos, _pestanaActual == PestanaMenu.Gestos ? ColorTabActiva : ColorTabInactiva);

        // Banner rápido de sala MRUK solo si hay problema real
        bool problemaSala = TieneProblemaSala();
        if (_bannerErrorSala)
        {
            bool mostrarBanner = problemaSala && _pestanaActual != PestanaMenu.Ajustes;
            _bannerErrorSala.SetActive(mostrarBanner);
            if (mostrarBanner && _txtBannerErrorSala)
                _txtBannerErrorSala.text = "Sala MRUK no detectada · Pulsa Recargar o abre Ajustes";
        }

        // Subtítulo global
        if (!string.IsNullOrEmpty(_progresoGesto))
            _txtMenuSubtitulo.text = _progresoGesto;
        else if (historiaVictoria)
            _txtMenuSubtitulo.text = "¡MODO HISTORIA COMPLETADO!";
        else if (_enMenuInicial)
            _txtMenuSubtitulo.text = "Elige modo y pulsa Empezar · Palma hacia tu cara abre el menú";
        else if (historiaActiva)
            _txtMenuSubtitulo.text = $"Historia · Reto {historia.IndiceReto}/{ModoHistoriaManager.TotalRetos}: {historia.TituloReto}";
        else
            _txtMenuSubtitulo.text = $"Juego Libre · {NombreDeporte(deporteActual)}";

        RefrescarPestanaJugar(historiaActiva, historiaVictoria, deporteActual);
        RefrescarPestanaAjustes(deporteActual, problemaSala);
        RefrescarPestanaGestos(deporteActual);
    }

    void RefrescarPestanaJugar(bool historiaActiva, bool historiaVictoria, ModoJuego deporteActual)
    {
        bool mostrarOpcionesHistoria = _expSeleccionada == TipoExperiencia.ModoHistoria;
        _grupoHistoria.SetActive(mostrarOpcionesHistoria);
        _grupoLibre.SetActive(!mostrarOpcionesHistoria);

        ActualizarColorBoton(_btnExpHistoria, mostrarOpcionesHistoria ? ColorBotonHistoria : ColorBotonNormal);
        ActualizarColorBoton(_btnExpLibre, !mostrarOpcionesHistoria ? ColorBotonActivo : ColorBotonNormal);

        ActualizarColorBoton(_btnInfinito, deporteActual == ModoJuego.Infinito ? ColorBotonActivo : ColorBotonNormal);
        ActualizarColorBoton(_btnTenis, deporteActual == ModoJuego.Tenis ? ColorBotonActivo : ColorBotonNormal);
        ActualizarColorBoton(_btnBoxeo, deporteActual == ModoJuego.Boxeo ? ColorBotonActivo : ColorBotonNormal);
        ActualizarColorBoton(_btnPvp, deporteActual == ModoJuego.PVP ? ColorBotonActivo : ColorBotonNormal);

        if (historiaVictoria)
        {
            _txtMenuInfo.text = "¡Enhorabuena! Has completado los 4 retos MR.";
            _txtHistoriaRuta.text = "✓ 1. Golf   ✓ 2. Tenis Breakout   ✓ 3. Boxeo   ✓ 4. Defensa MR";
        }
        else if (_enMenuInicial)
        {
            _txtMenuInfo.text = mostrarOpcionesHistoria
                ? "Supera los 4 deportes encadenados sobre tu sala real."
                : "Juega sin límite al deporte que elijas.";
            _txtHistoriaRuta.text = "1. Golf (≤ 3 golpes)   →   2. Tenis Breakout (2:00)\n3. Boxeo (10 golpes)   →   4. Defensa MR (10 drones)";
        }
        else if (historiaActiva)
        {
            _txtMenuInfo.text = $"{historia.ObjetivoReto}  ·  {historia.ProgresoTexto}";
            _txtHistoriaRuta.text = ConstruirRutaHistoriaTexto(historia.IndiceReto);
        }
        else
        {
            _txtMenuInfo.text = ObtenerResumenDeporteLibre(deporteActual);
        }

        // Selector rápido de palo (solo en Golf)
        bool mostrarPalos = !historiaVictoria && deporteActual == ModoJuego.Infinito && !(_enMenuInicial && mostrarOpcionesHistoria);
        if (_bloquePalos) _bloquePalos.SetActive(mostrarPalos);
        if (mostrarPalos && _btnsPalos != null && selectorPalo && selectorPalo.palos != null)
        {
            float dist = partida ? partida.DistanciaBolaHoyo : 0f;
            int idxRec = selectorPalo.ObtenerIndiceRecomendado(dist);
            for (int i = 0; i < _btnsPalos.Length && i < selectorPalo.palos.Length; i++)
            {
                var cfg = selectorPalo.palos[i];
                if (cfg == null) continue;
                bool activo = i == selectorPalo.IndiceActual;
                string tagRec = i == idxRec ? " ★" : "";
                _txtsPalos[i].text = $"{cfg.nombre}{tagRec}\n{cfg.multiplicadorFuerza:0.0#}x";
                ActualizarColorBoton(_btnsPalos[i], activo ? ColorBotonActivo : ColorBotonNormal);
            }
        }

        // Selector rápido de tamaño de raqueta (solo en Tenis)
        bool mostrarRaquetas = !historiaVictoria && deporteActual == ModoJuego.Tenis && !(_enMenuInicial && mostrarOpcionesHistoria);
        if (_bloqueRaquetas) _bloqueRaquetas.SetActive(mostrarRaquetas);
        if (mostrarRaquetas && _btnsRaquetas != null && tenis)
        {
            TamanoRaqueta actual = tenis.TamanoRaquetaActual;
            for (int i = 0; i < _btnsRaquetas.Length; i++)
            {
                bool activo = (TamanoRaqueta)i == actual;
                ActualizarColorBoton(_btnsRaquetas[i], activo ? ColorBotonActivo : ColorBotonNormal);
            }
        }

        // Botón principal y fila de acciones de partida
        if (historiaVictoria)
        {
            _txtPrincipal.text = "REPETIR MODO HISTORIA";
            _filaAccionesPartida.SetActive(true);
            _btnReiniciar.gameObject.SetActive(true);
            _txtReiniciar.text = "IR A JUEGO LIBRE";
            _btnRecuperar.gameObject.SetActive(false);
            _btnSaltarNivel.gameObject.SetActive(false);
            return;
        }

        _txtPrincipal.text = _enMenuInicial
            ? (mostrarOpcionesHistoria ? "EMPEZAR HISTORIA" : "EMPEZAR PARTIDA")
            : "REANUDAR";

        bool mostrarFilaAcciones = !_enMenuInicial;
        _filaAccionesPartida.SetActive(mostrarFilaAcciones);
        if (!mostrarFilaAcciones) return;

        _btnReiniciar.gameObject.SetActive(true);
        _txtReiniciar.text = historiaActiva ? $"REINICIAR RETO {historia.IndiceReto}" : "REINICIAR";

        bool mostrarRecuperar = deporteActual == ModoJuego.Infinito && partida != null;
        _btnRecuperar.gameObject.SetActive(mostrarRecuperar);
        if (mostrarRecuperar)
        {
            int golpes = partida.Golpes;
            int maxDesafio = partida.maxGolpesDesafio;
            bool puedeRecuperar = !partida.EnTransicion && (!partida.ModoDesafioHistoria || golpes < maxDesafio);
            _btnRecuperar.interactable = puedeRecuperar;
            ActualizarColorBoton(_btnRecuperar, puedeRecuperar ? ColorBotonAviso : ColorBotonDeshabilitado);
        }

        bool mostrarSaltarHistoria = historiaActiva && historia && historia.permitirDebugSaltarReto;
        bool mostrarSaltarGolfLibre = !historiaActiva && deporteActual == ModoJuego.Infinito && cargador != null;
        bool mostrarSaltar = mostrarSaltarHistoria || mostrarSaltarGolfLibre;
        _btnSaltarNivel.gameObject.SetActive(mostrarSaltar);
        if (mostrarSaltarHistoria)
            _txtSaltarNivel.text = historia.IndiceReto < ModoHistoriaManager.TotalRetos ? "SALTAR RETO" : "FINALIZAR";
        else if (mostrarSaltarGolfLibre)
            _txtSaltarNivel.text = "SALTAR HOYO";
    }

    void RefrescarPestanaAjustes(ModoJuego deporteActual, bool problemaSala)
    {
        bool esGolf = deporteActual == ModoJuego.Infinito;
        bool esTenis = deporteActual == ModoJuego.Tenis;
        bool esPvp = deporteActual == ModoJuego.PVP;

        if (_txtTituloAjustesDeporte)
            _txtTituloAjustesDeporte.text = $"DEPORTE ACTUAL · {NombreDeporte(deporteActual).ToUpperInvariant()}";

        if (_filaAjustesGolf) _filaAjustesGolf.SetActive(esGolf);
        if (_filaAjustesTenis) _filaAjustesTenis.SetActive(esTenis);
        if (_filaAjustesPvp) _filaAjustesPvp.SetActive(esPvp);
        if (_txtAjustesDeporteInfo) _txtAjustesDeporteInfo.gameObject.SetActive(!esGolf && !esTenis && !esPvp);

        if (esGolf)
        {
            if (!paloMano && partida) paloMano = partida.paloMano;
            if (!paloMano && selectorPalo) paloMano = selectorPalo.GetComponent<PaloMano>();
            string manoPaloTxt = paloMano && paloMano.Lado == Handedness.Left ? "Izquierda" : "Derecha";
            if (_txtManoPalo) _txtManoPalo.text = $"Mano palo: {manoPaloTxt}";

            bool guiaOn = guiaVisual && guiaVisual.enabled;
            if (_txtGuia) _txtGuia.text = guiaOn ? "Guía visual: ON" : "Guía visual: OFF";
            ActualizarColorBoton(_btnGuia, guiaOn ? ColorBotonActivo : ColorBotonNormal);
        }
        else if (esTenis && tenis)
        {
            if (_txtCadenciaTenis) _txtCadenciaTenis.text = $"Cadencia: {tenis.Cadencia}";
            string manoTxt = tenis.ManoRaqueta == Handedness.Left ? "Izq." : "Der.";
            if (_txtManoTenis) _txtManoTenis.text = $"Mano: {manoTxt}";
            if (_txtTamanoRaqueta) _txtTamanoRaqueta.text = $"Raqueta: {RaquetaMano.NombreCortoTamano(tenis.TamanoRaquetaActual)}";
        }
        else if (esPvp && pvp)
        {
            float maxVel = pvp.MultiplicadorVelocidadMax;
            if (_txtVelocidadPvp) _txtVelocidadPvp.text = $"Vel. máx. drones: {maxVel:0.0}x";
            ActualizarColorBoton(_btnVelocidadPvp, maxVel > 1.05f ? ColorBotonActivo : ColorBotonNormal);
        }

        // En Defensa MR (oleadas) se oculta el botón de relanzar oleada; solo queda Recalibrar manos
        if (_btnRecolocar)
        {
            bool mostrarRecolocar = !esPvp;
            _btnRecolocar.gameObject.SetActive(mostrarRecolocar);
            if (mostrarRecolocar)
            {
                if (_txtRecolocar)
                {
                    _txtRecolocar.text = deporteActual switch
                    {
                        ModoJuego.Tenis => "Recolocar lanzapelotas",
                        ModoJuego.Boxeo => "Recolocar saco",
                        _ => "Recolocar hoyo"
                    };
                }
                _btnRecolocar.interactable = cargador != null || gameManager != null;
            }
        }

        bool recargandoSala = gameManager && gameManager.RecargandoSala;
        if (_btnRecargarSala)
        {
            _btnRecargarSala.interactable = gameManager != null && !recargandoSala;
            ActualizarColorBoton(_btnRecargarSala, recargandoSala ? ColorBotonDeshabilitado : (problemaSala ? ColorBotonAviso : ColorBotonSala));
        }
        if (_txtRecargarSala)
            _txtRecargarSala.text = recargandoSala ? "RECARGANDO SALA..." : "RECARGAR SALA MRUK";

        if (_txtEstadoSala)
        {
            _txtEstadoSala.text = gameManager
                ? gameManager.ObtenerResumenDiagnosticoSala()
                : "Sala MRUK: sin GameManager";
            _txtEstadoSala.color = problemaSala ? ColorEstadoError : ColorEstadoOk;
        }
    }

    void RefrescarPestanaGestos(ModoJuego deporteActual)
    {
        bool esGolf = deporteActual == ModoJuego.Infinito;
        bool esTenis = deporteActual == ModoJuego.Tenis;
        if (_txtGestosModoActual)
        {
            _txtGestosModoActual.text = esGolf
                ? "Golf · Mantén la mano libre frente a tu vista y quieta"
                : (esTenis
                    ? "Tenis Breakout · Menú y cambio de raqueta con la mano libre"
                    : $"{NombreDeporte(deporteActual)} · Solo gesto de Menú activo");
        }
        if (_bloqueGestosGolf) _bloqueGestosGolf.SetActive(esGolf);
        if (_bloqueGestosTenis) _bloqueGestosTenis.SetActive(esTenis);
        if (_bloqueGestosOtros) _bloqueGestosOtros.SetActive(!esGolf && !esTenis);
    }

    static string NombreDeporte(ModoJuego deporte)
    {
        return deporte switch
        {
            ModoJuego.Tenis => "Tenis Breakout",
            ModoJuego.Boxeo => "Boxeo",
            ModoJuego.PVP => "Defensa MR",
            _ => "Golf"
        };
    }

    string ObtenerResumenDeporteLibre(ModoJuego deporte)
    {
        return deporte switch
        {
            ModoJuego.Tenis => $"Tiempo: {TenisManager.FormatearTiempo(tenis ? tenis.TiempoRestante : 120f)}  ·  Puntos: {(tenis ? tenis.Puntos : 0)}  ·  Récord: {(tenis ? tenis.MejorPuntuacion : 0)}",
            ModoJuego.Boxeo => $"Golpes: {(boxeo ? boxeo.Golpes : 0)}  ·  Combo: {(boxeo ? boxeo.ComboActual : 0)}  ·  Fuerza máx: {(boxeo ? boxeo.FuerzaMaxima : 0f):0.0} m/s",
            ModoJuego.PVP => $"Puntos: {(pvp ? pvp.Puntos : 0)}  ·  Drones: {(pvp ? pvp.Eliminados : 0)}  ·  Impactos sala: {(pvp ? pvp.ImpactosEntorno : 0)}",
            _ => $"Hoyo {(partida ? partida.NivelActual : 1)}  ·  Golpes: {(partida ? partida.Golpes : 0)}  ·  Distancia: {(partida ? partida.DistanciaBolaHoyo : 0f):0.0} m"
        };
    }

    static string ConstruirRutaHistoriaTexto(int retoActual)
    {
        string[] nombres = { "1. Golf", "2. Tenis", "3. Boxeo", "4. Defensa MR" };
        for (int i = 0; i < nombres.Length; i++)
        {
            int n = i + 1;
            if (n < retoActual) nombres[i] = $"✓ {nombres[i]}";
            else if (n == retoActual) nombres[i] = $"▶ [{nombres[i]}]";
        }
        return $"{nombres[0]}   ·   {nombres[1]}\n{nombres[2]}   ·   {nombres[3]}";
    }

    void RefrescarHud(bool historiaActiva, ModoJuego deporte)
    {
        if (espacio && !string.IsNullOrEmpty(espacio.ErrorSala))
        {
            _txtHudTitulo.text = "SALA MRUK NO DETECTADA";
            _txtHudDatos.text = "Abre el menú y pulsa Recargar sala";
            AplicarLineaOpcional(_txtHudDetalle, espacio.ErrorSala);
            AplicarLineaOpcional(_txtHudAviso, null);
            return;
        }

        if (historiaActiva && historia)
        {
            _txtHudTitulo.text = $"HISTORIA {historia.IndiceReto}/{ModoHistoriaManager.TotalRetos} · {historia.TituloReto}";
            _txtHudDatos.text = historia.ProgresoTexto;

            string detalleHist = null;
            if (deporte == ModoJuego.Infinito && selectorPalo && selectorPalo.PaloActual != null)
            {
                float dist = partida ? partida.DistanciaBolaHoyo : 0f;
                var rec = selectorPalo.ObtenerPaloRecomendado(dist);
                string extraCaliente = partida && partida.BolaCalienteActiva ? " · BOLA CALIENTE" : "";
                detalleHist = $"Palo: {selectorPalo.PaloActual.nombre} · Rec ({dist:0.0}m): {(rec != null ? rec.nombre : "-")}{extraCaliente}";
            }
            else if (deporte == ModoJuego.Tenis && tenis)
            {
                string raqTxt = $"Raqueta: {RaquetaMano.NombreCortoTamano(tenis.TamanoRaquetaActual)}";
                detalleHist = !string.IsNullOrEmpty(tenis.AvisoPuntosActivo)
                    ? $"{tenis.AvisoPuntosActivo}  ·  {raqTxt}"
                    : $"{historia.ObjetivoReto}  ·  {raqTxt}";
            }
            else
            {
                detalleHist = historia.ObjetivoReto;
            }
            AplicarLineaOpcional(_txtHudDetalle, detalleHist);

            string avisoHist = !string.IsNullOrEmpty(_progresoGesto)
                ? _progresoGesto
                : (!string.IsNullOrEmpty(historia.MensajeTransicion)
                    ? historia.MensajeTransicion
                    : (!string.IsNullOrEmpty(_avisoGesto)
                        ? _avisoGesto
                        : (partida && deporte == ModoJuego.Infinito ? partida.MensajeEstado : null)));
            AplicarLineaOpcional(_txtHudAviso, avisoHist);
            return;
        }

        switch (deporte)
        {
            case ModoJuego.Tenis:
                RefrescarHudTenis();
                break;
            case ModoJuego.Boxeo:
                RefrescarHudBoxeo();
                break;
            case ModoJuego.PVP:
                RefrescarHudPvp();
                break;
            default:
                RefrescarHudGolf();
                break;
        }
    }

    void RefrescarHudGolf()
    {
        int golpes = partida ? partida.Golpes : 0;
        int hoyoNum = partida ? partida.NivelActual : 1;
        float dist = partida ? partida.DistanciaBolaHoyo : 0f;

        ConfiguracionPalo paloActual = selectorPalo ? selectorPalo.PaloActual : null;
        ConfiguracionPalo paloRec = selectorPalo ? selectorPalo.ObtenerPaloRecomendado(dist) : null;

        _txtHudTitulo.text = $"GOLF · Hoyo {hoyoNum}";
        _txtHudDatos.text = $"Golpes: {golpes}   ·   {dist:0.0} m";

        string nombreActual = paloActual != null ? paloActual.nombre : "-";
        string nombreRec = paloRec != null ? paloRec.nombre : "-";
        string etiquetaCaliente = partida && partida.BolaCalienteActiva ? " · [BOLA CALIENTE]" : "";
        AplicarLineaOpcional(_txtHudDetalle, $"Palo: {nombreActual}  ·  Rec: {nombreRec}{etiquetaCaliente}");

        string aviso = null;
        if (!string.IsNullOrEmpty(_progresoGesto)) aviso = _progresoGesto;
        else if (!string.IsNullOrEmpty(_avisoGesto)) aviso = _avisoGesto;
        else if (partida && !string.IsNullOrEmpty(partida.MensajeEstado)) aviso = partida.MensajeEstado;
        else if (espacio && espacio.JugadorSeHaMovido) aviso = "Te has movido · Abre Ajustes para recolocar el hoyo";
        AplicarLineaOpcional(_txtHudAviso, aviso);
    }

    void RefrescarHudTenis()
    {
        string tiempoTxt = TenisManager.FormatearTiempo(tenis ? tenis.TiempoRestante : 120f);
        int puntos = tenis ? tenis.Puntos : 0;
        int record = tenis ? tenis.MejorPuntuacion : 0;
        bool terminada = tenis && tenis.RondaFinalizada;

        _txtHudTitulo.text = $"TENIS BREAKOUT · {tiempoTxt}";
        _txtHudDatos.text = $"Puntos: {puntos}   ·   Récord: {record}";

        string avisoPuntos = tenis ? tenis.AvisoPuntosActivo : null;
        string raquetaTxt = tenis ? $"Raqueta: {RaquetaMano.NombreTamano(tenis.TamanoRaquetaActual)}" : null;
        string detalleTenis = !string.IsNullOrEmpty(avisoPuntos) ? avisoPuntos : raquetaTxt;
        AplicarLineaOpcional(_txtHudDetalle, detalleTenis);

        bool ultimosSegundos = tenis && !terminada && tenis.TiempoRestante > 0f && tenis.TiempoRestante <= 10f;
        string aviso = !string.IsNullOrEmpty(_progresoGesto)
            ? _progresoGesto
            : (!string.IsNullOrEmpty(_avisoGesto)
                ? _avisoGesto
                : (terminada
                    ? $"¡TIEMPO! Final: {puntos} pts · Abre el menú para reiniciar"
                    : (ultimosSegundos ? $"¡ÚLTIMOS {Mathf.CeilToInt(tenis.TiempoRestante)} SEGUNDOS!" : null)));
        AplicarLineaOpcional(_txtHudAviso, aviso);
    }

    void RefrescarHudBoxeo()
    {
        int golpes = boxeo ? boxeo.Golpes : 0;
        float fuerzaMax = boxeo ? boxeo.FuerzaMaxima : 0f;
        int combo = boxeo ? boxeo.ComboActual : 0;

        _txtHudTitulo.text = "BOXEO";
        _txtHudDatos.text = $"Golpes: {golpes}   ·   Combo x{combo}   ·   {fuerzaMax:0.0} m/s";

        string detalle = boxeo && !string.IsNullOrEmpty(boxeo.UltimoTipoGolpe) ? boxeo.UltimoTipoGolpe : null;
        AplicarLineaOpcional(_txtHudDetalle, detalle);

        string aviso = !string.IsNullOrEmpty(_progresoGesto) ? _progresoGesto : _avisoGesto;
        AplicarLineaOpcional(_txtHudAviso, aviso);
    }

    void RefrescarHudPvp()
    {
        int pts = pvp ? pvp.Puntos : 0;
        int elim = pvp ? pvp.Eliminados : 0;
        int racha = pvp ? pvp.Racha : 0;
        float multActual = pvp ? pvp.MultiplicadorVelocidadActual : 1f;
        float multMax = pvp ? pvp.MultiplicadorVelocidadMax : 1f;

        _txtHudTitulo.text = multMax > 1.05f ? $"DEFENSA MR · Vel {multActual:0.0}x" : "DEFENSA MR";
        _txtHudDatos.text = $"Puntos: {pts}   ·   Drones: {elim}   ·   Racha x{racha}";

        string detalle = pvp && !string.IsNullOrEmpty(pvp.UltimoMensaje) ? pvp.UltimoMensaje : null;
        AplicarLineaOpcional(_txtHudDetalle, detalle);

        string aviso = !string.IsNullOrEmpty(_progresoGesto) ? _progresoGesto : _avisoGesto;
        AplicarLineaOpcional(_txtHudAviso, aviso);
    }

    static void AplicarLineaOpcional(TextMeshProUGUI texto, string valor)
    {
        if (!texto) return;
        bool visible = !string.IsNullOrEmpty(valor);
        texto.text = visible ? valor : "";
        if (texto.gameObject.activeSelf != visible)
            texto.gameObject.SetActive(visible);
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
}
