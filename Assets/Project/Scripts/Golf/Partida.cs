using System;
using System.Collections;
using TMPro;
using UnityEngine;

public enum ModoJuego
{
    Infinito,
    Tenis,
    Boxeo,
    PVP
}

/// <summary>
/// Controla el estado y reglas del modo Golf: colocación de bola y hoyo sumergido en la mesh,
/// conteo de golpes, recuperación (+2), Bola Caliente y rescate automático fuera de límites.
/// </summary>
public class Partida : MonoBehaviour
{
    public Rigidbody bola;
    public TextMeshPro cartel;
    public float pausaEntreNiveles = 2.5f;
    public ModoJuego modoActual = ModoJuego.Infinito;
    public int maxGolpesDesafio = 3;
    public int penalizacionRecuperar = 2;
    public bool autoRescateFueraDeLimites = true;

    Vector3 _salida;
    int _golpes;
    int _golpesTotales;
    int _hoyosCompletados;
    int _nivel = 1;
    bool _reset;
    bool _enTransicion;
    bool _enPausa;
    bool _modoDesafioHistoria;
    float _tiempoLenta;
    float _tiempoDesdeUltimoGolpe;
    string _mensajeEstado;

    public PlaySpace espacio;
    public CargadorNiveles cargador;
    public SelectorPalo selectorPalo;
    public PaloMano paloMano;
    public PintorMeshMRUK pintorMesh;
    public ModificadorMeshMRUK modificadorMesh;
    public RoomColliders roomColliders;
    public HoyoSumergidoMRUK hoyoSumergido;
    public BolaCalienteGolf bolaCaliente;
    public float radioHoyoVisual = 0.12f;

    Vector3 _ultimaPosHoyoSuelo;
    bool _tieneHoyoVisual;

    public bool EnTransicion => _enTransicion;
    public bool EnPausa => _enPausa;
    public bool ModoDesafioHistoria => _modoDesafioHistoria;
    public bool BolaCalienteActiva => bolaCaliente && bolaCaliente.Activa;
    public bool PuedeGolpear => !_enTransicion && !_reset && !_enPausa &&
                                modoActual == ModoJuego.Infinito &&
                                (!_modoDesafioHistoria || _golpes < maxGolpesDesafio);
    public ModoJuego ModoActual => modoActual;
    public int Golpes => _golpes;
    public int GolpesTotales => _golpesTotales;
    public int HoyosCompletados => _hoyosCompletados;
    public int NivelActual => _nivel;
    public string MensajeEstado => _mensajeEstado;
    public float DistanciaBolaHoyo
    {
        get
        {
            if (!bola) return 0f;
            Vector3 a = bola.transform.position;
            Vector3 b = transform.position;
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }
    }

    public event Action OnEstadoCambiado;
    public event Action<int> OnHoyoCompletado;
    public event Action OnHoyoFallado;

    void Awake()
    {
        if (bola) bola.isKinematic = true;
        if (!espacio) espacio = FindFirstObjectByType<PlaySpace>();
        if (!selectorPalo) selectorPalo = FindFirstObjectByType<SelectorPalo>();
        if (!paloMano && selectorPalo) paloMano = selectorPalo.GetComponent<PaloMano>();
        if (!paloMano) paloMano = FindFirstObjectByType<PaloMano>();
        if (!paloMano && selectorPalo) paloMano = selectorPalo.gameObject.AddComponent<PaloMano>();
        if (!pintorMesh) pintorMesh = FindFirstObjectByType<PintorMeshMRUK>();
        if (!modificadorMesh) modificadorMesh = FindFirstObjectByType<ModificadorMeshMRUK>();
        if (!roomColliders) roomColliders = FindFirstObjectByType<RoomColliders>();

        AsegurarHoyoSumergido();
        AsegurarBolaCaliente();

        var mrRaiz = GetComponent<MeshRenderer>();
        if (mrRaiz) mrRaiz.enabled = false;

        // El trigger de gol vive ahora en el fondo interior de la copa sumergida (HoyoSumergidoMRUK)
        var colRaiz = GetComponent<Collider>();
        if (colRaiz) colRaiz.enabled = false;
    }

    void OnDestroy()
    {
        if (hoyoSumergido) hoyoSumergido.OnBolaEnFondoCopa -= AlEntrarEnFondoCopa;
        if (bolaCaliente)
        {
            bolaCaliente.OnEstadoCambiado -= AlCambiarBolaCaliente;
            bolaCaliente.EstablecerActiva(false, notificar: false);
            bolaCaliente.LimpiarMarcasPared();
        }
        if (roomColliders) roomColliders.RestaurarSueloIntacto();
        if (modificadorMesh) modificadorMesh.RestaurarHoyoSueloEnMalla();
    }

    void AsegurarHoyoSumergido()
    {
        if (!hoyoSumergido) hoyoSumergido = GetComponent<HoyoSumergidoMRUK>();
        if (!hoyoSumergido) hoyoSumergido = gameObject.AddComponent<HoyoSumergidoMRUK>();
        hoyoSumergido.OnBolaEnFondoCopa -= AlEntrarEnFondoCopa;
        hoyoSumergido.OnBolaEnFondoCopa += AlEntrarEnFondoCopa;
    }

    void AsegurarBolaCaliente()
    {
        if (!bola) return;
        if (!bolaCaliente) bolaCaliente = bola.GetComponent<BolaCalienteGolf>();
        if (!bolaCaliente) bolaCaliente = bola.gameObject.AddComponent<BolaCalienteGolf>();
        if (roomColliders) bolaCaliente.roomColliders = roomColliders;
        bolaCaliente.OnEstadoCambiado -= AlCambiarBolaCaliente;
        bolaCaliente.OnEstadoCambiado += AlCambiarBolaCaliente;
    }

    void AlCambiarBolaCaliente(bool _)
    {
        Refrescar();
    }

    void AlEntrarEnFondoCopa(Collider otro)
    {
        OnTriggerEnter(otro);
    }

    public bool AlternarBolaCaliente()
    {
        AsegurarBolaCaliente();
        if (!bolaCaliente) return false;
        bool activa = bolaCaliente.Alternar();
        _mensajeEstado = activa ? "Bola Caliente ACTIVA (atraviesa muebles)" : "Bola Caliente desactivada";
        Refrescar();
        return activa;
    }

    public void DesactivarBolaCaliente(bool limpiarMarcas = false)
    {
        if (!bolaCaliente) return;
        bolaCaliente.EstablecerActiva(false);
        if (limpiarMarcas)
            bolaCaliente.LimpiarMarcasPared();
    }

    public void ConfigurarDesafioHistoria(bool activo, int maxGolpes = 3)
    {
        _modoDesafioHistoria = activo;
        maxGolpesDesafio = Mathf.Max(1, maxGolpes);
        OnEstadoCambiado?.Invoke();
    }

    public void EstablecerPausa(bool pausada)
    {
        _enPausa = pausada;
        if (!paloMano && selectorPalo) paloMano = selectorPalo.GetComponent<PaloMano>();
        if (paloMano) paloMano.EstablecerVisible(!_enPausa && modoActual == ModoJuego.Infinito);
        OnEstadoCambiado?.Invoke();
    }

    public void EstablecerVisibilidadGolf(bool visible)
    {
        if (!visible)
        {
            StopAllCoroutines();
            _enTransicion = false;
            CongelarBola();
        }

        var mrRaiz = GetComponent<MeshRenderer>();
        foreach (var mr in GetComponentsInChildren<MeshRenderer>(true))
        {
            if (mr == mrRaiz)
                mr.enabled = false;
            else
                mr.enabled = visible;
        }

        var col = GetComponent<Collider>();
        if (col) col.enabled = false;

        if (!visible)
            DesactivarBolaCaliente(limpiarMarcas: true);

        if (bola) bola.gameObject.SetActive(visible);

        if (!espacio) espacio = FindFirstObjectByType<PlaySpace>();
        if (espacio && espacio.palo)
            espacio.palo.gameObject.SetActive(visible);
        else if (selectorPalo)
            selectorPalo.gameObject.SetActive(visible);

        if (!paloMano && selectorPalo) paloMano = selectorPalo.GetComponent<PaloMano>();
        if (!paloMano && espacio && espacio.palo) paloMano = espacio.palo.GetComponent<PaloMano>();
        if (paloMano) paloMano.EstablecerVisible(visible && !_enPausa);

        var guia = espacio ? espacio.GetComponent<GuiaVisual>() : FindFirstObjectByType<GuiaVisual>();
        if (guia) guia.enabled = visible;

        AsegurarHoyoSumergido();
        if (!roomColliders) roomColliders = FindFirstObjectByType<RoomColliders>();
        if (!pintorMesh) pintorMesh = FindFirstObjectByType<PintorMeshMRUK>();
        if (!modificadorMesh) modificadorMesh = FindFirstObjectByType<ModificadorMeshMRUK>();

        Vector3 posHoyo = _tieneHoyoVisual
            ? _ultimaPosHoyoSuelo
            : (espacio && espacio.TieneHoyo
                ? espacio.PoseHoyo.position
                : transform.position - Vector3.up * 0.02f);

        bool mostrarHoyo = visible && _tieneHoyoVisual;
        if (hoyoSumergido)
            hoyoSumergido.Configurar(posHoyo, radioHoyoVisual, mostrarHoyo);

        if (roomColliders)
        {
            if (mostrarHoyo)
                roomColliders.ConfigurarHuecoSuelo(posHoyo, radioHoyoVisual);
            else
                roomColliders.RestaurarSueloIntacto();
        }

        if (pintorMesh)
            pintorMesh.ActualizarHoyoGolf(posHoyo, radioHoyoVisual, mostrarHoyo, recorteSuelo: mostrarHoyo);

        if (modificadorMesh)
        {
            if (mostrarHoyo)
                modificadorMesh.RecortarHoyoSueloEnMalla(posHoyo, radioHoyoVisual);
            else
                modificadorMesh.RestaurarHoyoSueloEnMalla();
        }
    }

    public bool RecuperarPosicionInicial()
    {
        if (_enTransicion || _reset || !bola) return false;
        if (_modoDesafioHistoria && _golpes >= maxGolpesDesafio) return false;

        GarantizarSalidaValida();

        _golpes += penalizacionRecuperar;
        _golpesTotales += penalizacionRecuperar;
        _mensajeEstado = $"Bola recuperada (+{penalizacionRecuperar} golpes)";
        ReiniciarBolaEnSalida();
        if (AudioJuego.Instancia) AudioJuego.Instancia.ReproducirPenalizacion();
        Refrescar();
        return true;
    }

    void RescatarBolaFueraDeLimites()
    {
        GarantizarSalidaValida();
        _mensajeEstado = "Bola fuera de límites: recolocada";
        ReiniciarBolaEnSalida();
        Refrescar();
    }

    void GarantizarSalidaValida()
    {
        if (!espacio) return;
        float radio = espacio.RadioBolaPublico();
        if (!espacio.EsPosicionBolaValida(_salida, radio) &&
            espacio.GetSpawnPose(out Pose nuevaSalida, transform.position))
        {
            _salida = nuevaSalida.position;
        }
    }

    void ReiniciarBolaEnSalida()
    {
        if (!bola) return;
        var sonidoRebote = bola.GetComponent<SonidoReboteBola>();
        if (sonidoRebote) sonidoRebote.SilenciarBrevemente();
        if (bolaCaliente) bolaCaliente.LimpiarTrail();
        bola.transform.SetPositionAndRotation(_salida, Quaternion.identity);
        _reset = true;
        _tiempoLenta = 0f;
        _tiempoDesdeUltimoGolpe = 0f;
    }

#if UNITY_EDITOR
    void Update()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.bKey.wasPressedThisFrame)
            RecuperarPosicionInicial();
    }
#endif

    void OnEnable()
    {
        if (selectorPalo) selectorPalo.OnPaloCambiado += AlCambiarPalo;
    }

    void OnDisable()
    {
        if (selectorPalo) selectorPalo.OnPaloCambiado -= AlCambiarPalo;
    }

    void AlCambiarPalo(int _)
    {
        if (!_enTransicion) Refrescar();
    }

    public void ReiniciarEstadisticas()
    {
        _golpesTotales = 0;
        _hoyosCompletados = 0;
        OnEstadoCambiado?.Invoke();
    }

    public void Colocar(Vector3 salida, Pose hoyo, int nivel)
    {
        StopAllCoroutines();
        _enTransicion = false;
        _mensajeEstado = null;
        _salida = salida;
        _nivel = nivel;
        _golpes = 0;
        transform.SetPositionAndRotation(hoyo.position + Vector3.up * 0.02f, hoyo.rotation);
        _ultimaPosHoyoSuelo = hoyo.position;
        _tieneHoyoVisual = true;

        DesactivarBolaCaliente(limpiarMarcas: true);
        AsegurarHoyoSumergido();
        if (!roomColliders) roomColliders = FindFirstObjectByType<RoomColliders>();
        if (!pintorMesh) pintorMesh = FindFirstObjectByType<PintorMeshMRUK>();
        if (!modificadorMesh) modificadorMesh = FindFirstObjectByType<ModificadorMeshMRUK>();

        if (hoyoSumergido) hoyoSumergido.Configurar(hoyo.position, radioHoyoVisual, visible: true);
        if (roomColliders) roomColliders.ConfigurarHuecoSuelo(hoyo.position, radioHoyoVisual);
        if (pintorMesh) pintorMesh.ActualizarHoyoGolf(hoyo.position, radioHoyoVisual, true, recorteSuelo: true);
        if (modificadorMesh) modificadorMesh.RecortarHoyoSueloEnMalla(hoyo.position, radioHoyoVisual);

        ReiniciarBolaEnSalida();
        Refrescar();
    }

    public void SumarGolpe()
    {
        if (_enTransicion) return;
        _golpes++;
        _golpesTotales++;
        _mensajeEstado = null;
        _tiempoLenta = 0f;
        _tiempoDesdeUltimoGolpe = 0f;
        Refrescar();
    }

    void OnTriggerEnter(Collider otro)
    {
        if (_enTransicion || _reset) return;
        if (!otro.CompareTag("Ball")) return;

        DesactivarBolaCaliente(limpiarMarcas: false);

        if (_modoDesafioHistoria)
        {
            _enTransicion = true;
            _hoyosCompletados++;
            CongelarBola();
            if (AudioJuego.Instancia) AudioJuego.Instancia.ReproducirVictoria();
            _mensajeEstado = $"¡Hoyo completado en {_golpes}/{maxGolpesDesafio} golpes!";
            OnEstadoCambiado?.Invoke();
            OnHoyoCompletado?.Invoke(_golpes);
            return;
        }

        _enTransicion = true;
        _hoyosCompletados++;
        CongelarBola();
        if (AudioJuego.Instancia) AudioJuego.Instancia.ReproducirHoyo(transform.position);
        _mensajeEstado = $"¡Hoyo {_nivel}! ({_golpes} golpes)";

        if (cartel)
            cartel.text = $"¡Hoyo {_nivel}!\nGolpes: {_golpes}\nSiguiente hoyo...";

        OnEstadoCambiado?.Invoke();
        OnHoyoCompletado?.Invoke(_golpes);
        StartCoroutine(PasarAlSiguienteHoyo());
    }

    void FinalizarDesafioHistoriaFallido()
    {
        _enTransicion = true;
        CongelarBola();
        if (AudioJuego.Instancia) AudioJuego.Instancia.ReproducirDerrota();
        _mensajeEstado = $"Sin golpes ({_golpes}/{maxGolpesDesafio}) · Reintentando hoyo...";
        OnEstadoCambiado?.Invoke();
        OnHoyoFallado?.Invoke();
    }

    void CongelarBola()
    {
        if (!bola) return;
        bola.linearVelocity = Vector3.zero;
        bola.angularVelocity = Vector3.zero;
        bola.isKinematic = true;
    }

    IEnumerator PasarAlSiguienteHoyo()
    {
        yield return new WaitForSeconds(pausaEntreNiveles);
        if (cargador)
            cargador.Siguiente();
        else
            _enTransicion = false;
    }

    void FixedUpdate()
    {
        if (!bola) return;

        if (_reset)
        {
            _reset = false;
            var interp = bola.interpolation;
            bola.interpolation = RigidbodyInterpolation.None;
            bola.isKinematic = false;
            bola.transform.SetPositionAndRotation(_salida, Quaternion.identity);
            bola.position = _salida;
            bola.rotation = Quaternion.identity;
            bola.linearVelocity = Vector3.zero;
            bola.angularVelocity = Vector3.zero;
            Physics.SyncTransforms();
            bola.Sleep();
            bola.interpolation = interp;
            return;
        }

        _tiempoDesdeUltimoGolpe += Time.fixedDeltaTime;

        bool enRadioHoyo = _tieneHoyoVisual &&
                           UtilidadesMR.DistanciaXZ(bola.position, _ultimaPosHoyoSuelo) <= radioHoyoVisual + 0.09f;

        if (autoRescateFueraDeLimites && espacio && !bola.isKinematic &&
            !enRadioHoyo &&
            _tiempoDesdeUltimoGolpe >= 0.1f &&
            ((bola.position - _salida).sqrMagnitude > 0.12f || bola.position.y < _salida.y - 0.35f) &&
            !espacio.EstaEnEspacioJugable(bola.position))
        {
            RescatarBolaFueraDeLimites();
            return;
        }

        if (!bola.isKinematic && !bola.IsSleeping())
        {
            Vector3 vel = bola.linearVelocity;
            if (Mathf.Abs(vel.y) < 0.02f && vel.sqrMagnitude < 0.0009f && bola.angularVelocity.sqrMagnitude < 0.09f)
            {
                _tiempoLenta += Time.fixedDeltaTime;
                if (_tiempoLenta >= 0.25f)
                {
                    bola.linearVelocity = Vector3.zero;
                    bola.angularVelocity = Vector3.zero;
                    bola.Sleep();
                    _tiempoLenta = 0f;
                    Refrescar();
                }
            }
            else
            {
                _tiempoLenta = 0f;
            }
        }

        if (_modoDesafioHistoria && !_enTransicion && _golpes >= maxGolpesDesafio &&
            bola.IsSleeping() && _tiempoDesdeUltimoGolpe >= 0.3f)
        {
            FinalizarDesafioHistoriaFallido();
        }
    }

    void Refrescar()
    {
        if (cartel)
        {
            string texto = _modoDesafioHistoria
                ? $"Reto Golf\nGolpes: {_golpes} / {maxGolpesDesafio}"
                : $"Golf Infinito\nHoyo: {_nivel}\nGolpes: {_golpes} (Total: {_golpesTotales})";

            if (selectorPalo && selectorPalo.PaloActual != null)
            {
                float dist = DistanciaBolaHoyo;
                var rec = selectorPalo.ObtenerPaloRecomendado(dist);
                string nombreRec = rec != null ? rec.nombre : "-";
                texto += $"\nPalo: {selectorPalo.PaloActual.nombre}\nRec ({dist:0.0}m): {nombreRec}";
            }

            cartel.text = texto;
        }
        OnEstadoCambiado?.Invoke();
    }
}
