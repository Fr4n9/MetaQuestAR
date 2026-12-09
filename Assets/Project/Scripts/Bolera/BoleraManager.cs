using System;
using System.Collections;
using Oculus.Interaction;
using UnityEngine;
using UnityEngine.InputSystem;

public class BoleraManager : MonoBehaviour
{
    public const int TotalBolos = 10;
    const float GrosorPasillo = 0.014f;
    const float RadioBola = 0.095f;
    const float AlturaSoporte = 0.66f;

    [Header("Referencias")]
    public PlaySpace espacio;
    public Partida partida;
    public GameObject bolaBoleraPrefab;
    public GameObject boloPrefab;
    public GameObject soporteBolaPrefab;

    [Header("Materiales de pista")]
    public Material matMaderaBase;
    public Material matMaderaClara;
    public Material matMaderaOscura;
    public Material matLineaFalta;
    public Material matFlecha;
    public Material matTope;
    public Material matSoporte;
    public PhysicsMaterial matFisicoPasillo;

    [Header("Dimensiones MR")]
    public float distanciaInicioJugador = 0.68f;
    public float largoPasilloIdeal = 2.45f;
    public float largoPasilloMin = 1.45f;
    public float anchoPasillo = 0.58f;

    GameObject _pasilloRaiz;
    GameObject _soporteBola;
    BolaBolera _bola;
    Grabbable _agarreBola;
    readonly BoloBolera[] _bolos = new BoloBolera[TotalBolos];

    Material _matMaderaBase;
    Material _matMaderaClara;
    Material _matMaderaOscura;
    Material _matLineaFalta;
    Material _matFlecha;
    Material _matTope;
    Material _matSoporte;
    PhysicsMaterial _matFisicoPasillo;
    readonly System.Collections.Generic.List<UnityEngine.Object> _recursosPropios = new();

    bool _activo;
    bool _enPausa;
    bool _evaluandoTiro;
    int _ronda = 1;
    int _tiro = 1;
    int _bolosDerribadosRonda;
    int _puntosTotales;
    int _strikes;
    int _spares;
    float _alturaSuelo;
    float _largoActual = 2.2f;
    float _ultimoImpactoTiempo;
    Vector3 _posSoporteMundo;
    Quaternion _rotSoporteMundo = Quaternion.identity;
    string _mensajeEstado = "";

    public bool Activo => _activo;
    public bool ModoHistoriaActivo { get; set; }
    public int Ronda => _ronda;
    public int Tiro => _tiro;
    public int BolosDerribadosRonda => _bolosDerribadosRonda;
    public int BolosEnPie => TotalBolos - _bolosDerribadosRonda;
    public int PuntosTotales => _puntosTotales;
    public int Strikes => _strikes;
    public int Spares => _spares;
    public string MensajeEstado => _mensajeEstado;
    public Grabbable AgarreBola => _agarreBola;

    public event Action OnEstadoBoleraCambiado;
    public event Action<bool, int, bool> OnRondaCompletada;

    void Awake()
    {
        if (!espacio) espacio = GetComponent<PlaySpace>();
        if (!espacio) espacio = FindFirstObjectByType<PlaySpace>();
        if (!partida && espacio) partida = espacio.partida;
        if (!partida) partida = FindFirstObjectByType<Partida>();
    }

    void OnDestroy()
    {
        if (_bola) _bola.OnLanzada -= AlLanzarBola;
        for (int i = 0; i < _bolos.Length; i++)
        {
            if (_bolos[i])
            {
                _bolos[i].OnDerribado -= AlDerribarBolo;
                Destroy(_bolos[i].gameObject);
            }
        }
        if (_bola) Destroy(_bola.gameObject);
        if (_soporteBola) Destroy(_soporteBola);
        if (_pasilloRaiz) Destroy(_pasilloRaiz);

        for (int i = 0; i < _recursosPropios.Count; i++)
        {
            if (_recursosPropios[i]) Destroy(_recursosPropios[i]);
        }
        _recursosPropios.Clear();
    }

    public void Activar()
    {
        StopAllCoroutines();
        _activo = true;
        _evaluandoTiro = false;
        AsegurarObjetos();
        ReiniciarEstadisticas();

        if (_pasilloRaiz) _pasilloRaiz.SetActive(true);
        if (_soporteBola) _soporteBola.SetActive(true);
        if (_bola) _bola.gameObject.SetActive(true);

        ColocarPistaYBolos();
        ColocarBolaEnSoporte();
        _mensajeEstado = "Coge la bola del soporte y lánzala por el pasillo";
        OnEstadoBoleraCambiado?.Invoke();
    }

    public void Desactivar()
    {
        StopAllCoroutines();
        _activo = false;
        _evaluandoTiro = false;

        if (_pasilloRaiz) _pasilloRaiz.SetActive(false);
        if (_soporteBola) _soporteBola.SetActive(false);
        if (_bola) _bola.gameObject.SetActive(false);
        for (int i = 0; i < _bolos.Length; i++)
        {
            if (_bolos[i]) _bolos[i].gameObject.SetActive(false);
        }

        OnEstadoBoleraCambiado?.Invoke();
    }

    public void EstablecerPausa(bool pausado)
    {
        _enPausa = pausado;
        OnEstadoBoleraCambiado?.Invoke();
    }

    public void Reiniciar()
    {
        if (!_activo) return;
        StopAllCoroutines();
        _evaluandoTiro = false;
        ReiniciarEstadisticas();
        ColocarPistaYBolos();
        ColocarBolaEnSoporte();
        _mensajeEstado = "Bolera reiniciada · Ronda 1";
        OnEstadoBoleraCambiado?.Invoke();
    }

    public void RecolocarDelanteJugador()
    {
        if (!_activo) return;
        StopAllCoroutines();
        _evaluandoTiro = false;
        _tiro = 1;
        _bolosDerribadosRonda = 0;
        ColocarPistaYBolos();
        ColocarBolaEnSoporte();
        _mensajeEstado = "Pasillo y bolos recolocados delante de ti";
        OnEstadoBoleraCambiado?.Invoke();
    }

    void ReiniciarEstadisticas()
    {
        _ronda = 1;
        _tiro = 1;
        _bolosDerribadosRonda = 0;
        _puntosTotales = 0;
        _strikes = 0;
        _spares = 0;
    }

    void AsegurarObjetos()
    {
        AsegurarMateriales();

        if (!_soporteBola)
        {
            if (soporteBolaPrefab)
            {
                _soporteBola = Instantiate(soporteBolaPrefab);
                _soporteBola.name = "SoporteBolaBolera";
            }
            else
            {
                CrearSoporteBola();
            }
        }

        if (!_bola && bolaBoleraPrefab)
        {
            var go = Instantiate(bolaBoleraPrefab);
            go.name = "BolaBolera";
            _bola = go.GetComponent<BolaBolera>();
            _agarreBola = go.GetComponent<Grabbable>();
            if (_bola) _bola.OnLanzada += AlLanzarBola;
        }

        for (int i = 0; i < _bolos.Length; i++)
        {
            if (!_bolos[i])
            {
                BoloBolera bolo;
                if (boloPrefab)
                {
                    var go = Instantiate(boloPrefab);
                    go.name = $"Bolo_{i + 1}";
                    bolo = go.GetComponent<BoloBolera>();
                    if (!bolo) bolo = go.AddComponent<BoloBolera>();
                }
                else
                {
                    var go = new GameObject($"Bolo_{i + 1}");
                    bolo = go.AddComponent<BoloBolera>();
                }
                bolo.OnDerribado += AlDerribarBolo;
                _bolos[i] = bolo;
            }
        }
    }

    void AsegurarMateriales()
    {
        if (!_matMaderaBase) _matMaderaBase = matMaderaBase ? matMaderaBase : RegistrarPropio(CrearMaterial(new Color(0.56f, 0.33f, 0.14f, 1f), 0.58f));
        if (!_matMaderaClara) _matMaderaClara = matMaderaClara ? matMaderaClara : RegistrarPropio(CrearMaterial(new Color(0.65f, 0.42f, 0.20f, 1f), 0.62f));
        if (!_matMaderaOscura) _matMaderaOscura = matMaderaOscura ? matMaderaOscura : RegistrarPropio(CrearMaterial(new Color(0.35f, 0.19f, 0.08f, 1f), 0.42f));
        if (!_matLineaFalta) _matLineaFalta = matLineaFalta ? matLineaFalta : RegistrarPropio(CrearMaterial(new Color(0.88f, 0.20f, 0.16f, 1f), 0.3f));
        if (!_matFlecha) _matFlecha = matFlecha ? matFlecha : RegistrarPropio(CrearMaterial(new Color(0.92f, 0.80f, 0.55f, 1f), 0.35f));
        if (!_matTope) _matTope = matTope ? matTope : RegistrarPropio(CrearMaterial(new Color(0.14f, 0.16f, 0.20f, 1f), 0.25f));
        if (!_matSoporte) _matSoporte = matSoporte ? matSoporte : RegistrarPropio(CrearMaterial(new Color(0.22f, 0.25f, 0.30f, 1f), 0.45f));

        if (!_matFisicoPasillo)
        {
            if (matFisicoPasillo)
            {
                _matFisicoPasillo = matFisicoPasillo;
            }
            else
            {
                _matFisicoPasillo = RegistrarPropio(new PhysicsMaterial("FisicaPasilloMadera")
                {
                    bounciness = 0.10f,
                    dynamicFriction = 0.025f,
                    staticFriction = 0.025f,
                    frictionCombine = PhysicsMaterialCombine.Minimum,
                    bounceCombine = PhysicsMaterialCombine.Minimum
                });
            }
        }
    }

    T RegistrarPropio<T>(T recurso) where T : UnityEngine.Object
    {
        if (recurso) _recursosPropios.Add(recurso);
        return recurso;
    }

    void ColocarPistaYBolos()
    {
        Pose inicio = CalcularPoseInicio(out float largo);
        _largoActual = largo;
        _alturaSuelo = inicio.position.y;

        ConstruirPasilloMadera(inicio, largo);
        PosicionarSoporte(inicio);
        ColocarBolosEnTriangulo();
    }

    Pose CalcularPoseInicio(out float largo)
    {
        if (espacio && espacio.GetPosePasilloDelanteJugador(
            distanciaInicioJugador, largoPasilloIdeal, largoPasilloMin, anchoPasillo,
            out Pose inicio, out float largoElegido))
        {
            largo = largoElegido;
            return inicio;
        }

        Vector3 basePos = Vector3.zero;
        Vector3 dir = Vector3.forward;
        if (espacio && espacio.cabeza)
        {
            dir = Vector3.ProjectOnPlane(espacio.cabeza.forward, Vector3.up);
            if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
            dir.Normalize();
            basePos = espacio.cabeza.position + dir * distanciaInicioJugador;
            basePos.y -= 1.4f;
        }

        largo = 2.0f;
        return new Pose(basePos, Quaternion.LookRotation(dir, Vector3.up));
    }

    void ConstruirPasilloMadera(Pose inicio, float largo)
    {
        if (_pasilloRaiz) Destroy(_pasilloRaiz);

        _pasilloRaiz = new GameObject("PasilloBoleraMadera");
        _pasilloRaiz.transform.SetPositionAndRotation(inicio.position, inicio.rotation);

        float largoTotal = largo + 0.52f;
        float centroZ = largoTotal * 0.5f;

        // Tablero principal marrón de madera con collider de baja fricción
        var tabla = CrearParte(_pasilloRaiz.transform, PrimitiveType.Cube, "TableroMadera",
            new Vector3(0f, GrosorPasillo * 0.5f, centroZ), Quaternion.identity,
            new Vector3(anchoPasillo, GrosorPasillo, largoTotal), _matMaderaBase, conCollider: true);
        var colTabla = tabla.GetComponent<Collider>();
        if (colTabla) colTabla.sharedMaterial = _matFisicoPasillo;

        // Listones visuales para simular tablones de madera en la dirección del tiro
        float anchoListon = anchoPasillo / 5f;
        for (int i = -2; i <= 2; i += 2)
        {
            CrearParte(_pasilloRaiz.transform, PrimitiveType.Cube, $"TablonClaro_{i}",
                new Vector3(i * anchoListon, GrosorPasillo + 0.0006f, centroZ), Quaternion.identity,
                new Vector3(anchoListon * 0.88f, 0.001f, largoTotal - 0.02f), _matMaderaClara, conCollider: false);
        }

        // Juntas oscuras entre tablones
        for (int i = -2; i <= 1; i++)
        {
            float xJunta = (i + 0.5f) * anchoListon;
            CrearParte(_pasilloRaiz.transform, PrimitiveType.Cube, $"JuntaMadera_{i}",
                new Vector3(xJunta, GrosorPasillo + 0.0012f, centroZ), Quaternion.identity,
                new Vector3(0.006f, 0.001f, largoTotal - 0.02f), _matMaderaOscura, conCollider: false);
        }

        // Línea de falta al principio del pasillo
        CrearParte(_pasilloRaiz.transform, PrimitiveType.Cube, "LineaFalta",
            new Vector3(0f, GrosorPasillo + 0.0016f, 0.16f), Quaternion.identity,
            new Vector3(anchoPasillo, 0.001f, 0.026f), _matLineaFalta, conCollider: false);

        // Flechas direccionales apuntando hacia los bolos
        for (int f = 0; f < 3; f++)
        {
            float zFlecha = Mathf.Lerp(0.45f, Mathf.Max(0.75f, largo - 0.35f), f / 2f);
            CrearFlechaDireccional(_pasilloRaiz.transform, $"FlechaDir_{f}", zFlecha);
        }

        // Bordes laterales de madera oscura (guías bajas con collider para encauzar el tiro)
        float anchoBorde = 0.032f;
        float altoBorde = 0.055f;
        float offsetX = anchoPasillo * 0.5f + anchoBorde * 0.5f;

        var bordeIzq = CrearParte(_pasilloRaiz.transform, PrimitiveType.Cube, "BordeMaderaIzq",
            new Vector3(-offsetX, altoBorde * 0.5f, centroZ), Quaternion.identity,
            new Vector3(anchoBorde, altoBorde, largoTotal + 0.04f), _matMaderaOscura, conCollider: true);
        var bordeDer = CrearParte(_pasilloRaiz.transform, PrimitiveType.Cube, "BordeMaderaDer",
            new Vector3(offsetX, altoBorde * 0.5f, centroZ), Quaternion.identity,
            new Vector3(anchoBorde, altoBorde, largoTotal + 0.04f), _matMaderaOscura, conCollider: true);
        if (bordeIzq.TryGetComponent<Collider>(out var cIzq)) cIzq.sharedMaterial = _matFisicoPasillo;
        if (bordeDer.TryGetComponent<Collider>(out var cDer)) cDer.sharedMaterial = _matFisicoPasillo;

        // Tope trasero al final de la pista para frenar los bolos y la bola
        CrearParte(_pasilloRaiz.transform, PrimitiveType.Cube, "TopeTrasero",
            new Vector3(0f, 0.09f, largoTotal + 0.02f), Quaternion.identity,
            new Vector3(anchoPasillo + anchoBorde * 2f, 0.18f, 0.045f), _matTope, conCollider: true);
    }

    void CrearFlechaDireccional(Transform padre, string nombre, float zCentro)
    {
        var grupo = new GameObject(nombre);
        grupo.transform.SetParent(padre, false);
        grupo.transform.localPosition = new Vector3(0f, GrosorPasillo + 0.0018f, zCentro);

        CrearParte(grupo.transform, PrimitiveType.Cube, "BrazoIzq",
            new Vector3(-0.026f, 0f, -0.02f), Quaternion.Euler(0f, 38f, 0f),
            new Vector3(0.016f, 0.001f, 0.085f), _matFlecha, conCollider: false);
        CrearParte(grupo.transform, PrimitiveType.Cube, "BrazoDer",
            new Vector3(0.026f, 0f, -0.02f), Quaternion.Euler(0f, -38f, 0f),
            new Vector3(0.016f, 0.001f, 0.085f), _matFlecha, conCollider: false);
    }

    void CrearSoporteBola()
    {
        _soporteBola = new GameObject("SoporteBolaBolera");
        CrearParte(_soporteBola.transform, PrimitiveType.Cylinder, "BaseSoporte",
            new Vector3(0f, 0.015f, 0f), Quaternion.identity,
            new Vector3(0.24f, 0.015f, 0.24f), _matSoporte, conCollider: false);
        CrearParte(_soporteBola.transform, PrimitiveType.Cylinder, "MastilSoporte",
            new Vector3(0f, AlturaSoporte * 0.5f, 0f), Quaternion.identity,
            new Vector3(0.055f, AlturaSoporte * 0.5f, 0.055f), _matSoporte, conCollider: false);
        CrearParte(_soporteBola.transform, PrimitiveType.Cylinder, "CunaSoporte",
            new Vector3(0f, AlturaSoporte - 0.015f, 0f), Quaternion.identity,
            new Vector3(0.15f, 0.015f, 0.15f), _matMaderaOscura, conCollider: false);
    }

    void PosicionarSoporte(Pose inicioPasillo)
    {
        if (!_soporteBola) return;

        Vector3 derecha = inicioPasillo.rotation * Vector3.right;
        Vector3 frente = inicioPasillo.rotation * Vector3.forward;
        Vector3 posSuelo = inicioPasillo.position + derecha * 0.42f - frente * 0.12f;
        if (espacio) posSuelo = espacio.ProyectarAlSueloPublico(posSuelo);

        _soporteBola.transform.SetPositionAndRotation(posSuelo, inicioPasillo.rotation);
        _posSoporteMundo = posSuelo + Vector3.up * (AlturaSoporte + RadioBola);
        _rotSoporteMundo = inicioPasillo.rotation;

        if (_bola) _bola.EstablecerDireccionPasillo(frente);
    }

    void ColocarBolosEnTriangulo()
    {
        if (!_pasilloRaiz) return;

        // Formación triangular 1-2-3-4 (10 bolos) al fondo del pasillo
        float zInicioBolos = _largoActual - 0.02f;
        float pasoFila = 0.105f;
        float pasoColumna = 0.12f;
        int idx = 0;

        for (int fila = 0; fila < 4; fila++)
        {
            float z = zInicioBolos + fila * pasoFila;
            float xInicial = -fila * pasoColumna * 0.5f;

            for (int col = 0; col <= fila && idx < _bolos.Length; col++)
            {
                float x = xInicial + col * pasoColumna;
                Vector3 localPos = new Vector3(x, GrosorPasillo + 0.002f, z);
                Vector3 mundoPos = _pasilloRaiz.transform.TransformPoint(localPos);
                _bolos[idx].ColocarEnPie(mundoPos, _pasilloRaiz.transform.rotation, _alturaSuelo + GrosorPasillo);
                idx++;
            }
        }
    }

    void ColocarBolaEnSoporte()
    {
        if (!_bola) return;
        _bola.ColocarEnSoporte(_posSoporteMundo, _rotSoporteMundo);
    }

    void AlDerribarBolo(BoloBolera _)
    {
        _ultimoImpactoTiempo = Time.time;
    }

    void AlLanzarBola()
    {
        if (!_activo || _evaluandoTiro) return;
        StartCoroutine(EvaluarTiroCoroutine());
    }

    IEnumerator EvaluarTiroCoroutine()
    {
        _evaluandoTiro = true;
        _ultimoImpactoTiempo = Time.time;
        _mensajeEstado = $"Tiro {_tiro}/2 en curso...";
        OnEstadoBoleraCambiado?.Invoke();

        // Tiempo mínimo de vuelo/rodaje inicial
        yield return EsperarSinPausa(0.95f);

        float tiempoRestante = 3.4f;
        while (tiempoRestante > 0f)
        {
            if (_enPausa)
            {
                yield return null;
                continue;
            }

            tiempoRestante -= Time.deltaTime;

            int caidosAhora = ContarBolosDerribados();
            bool todosCaidos = caidosAhora >= TotalBolos;
            bool bolaParadaOFuera = !_bola || !_bola.Cuerpo ||
                                    _bola.transform.position.y < _alturaSuelo - 0.25f ||
                                    _bola.Cuerpo.linearVelocity.magnitude < 0.20f;

            if ((todosCaidos || bolaParadaOFuera) && Time.time - _ultimoImpactoTiempo >= 0.7f)
                break;

            yield return null;
        }

        int totalDerribados = ContarBolosDerribados();
        int derribadosEsteTiro = Mathf.Max(0, totalDerribados - _bolosDerribadosRonda);
        _bolosDerribadosRonda = totalDerribados;
        _puntosTotales += derribadosEsteTiro;

        if (_bolosDerribadosRonda >= TotalBolos)
        {
            bool esStrike = _tiro == 1;
            if (esStrike) _strikes++;
            else _spares++;

            _mensajeEstado = esStrike ? "¡STRIKE! 10/10 bolos" : "¡SPARE! 10/10 bolos";
            if (AudioJuego.Instancia) AudioJuego.Instancia.ReproducirVictoria();
            OnEstadoBoleraCambiado?.Invoke();
            OnRondaCompletada?.Invoke(true, _bolosDerribadosRonda, esStrike);

            if (ModoHistoriaActivo)
            {
                _evaluandoTiro = false;
                yield break;
            }

            yield return EsperarSinPausa(1.8f);
            IniciarNuevaRonda();
        }
        else if (_tiro == 1)
        {
            _mensajeEstado = $"Tiro 1: {derribadosEsteTiro} {(derribadosEsteTiro == 1 ? "bolo" : "bolos")} · Tiro 2";
            _tiro = 2;
            OnEstadoBoleraCambiado?.Invoke();

            yield return EsperarSinPausa(0.85f);
            for (int i = 0; i < _bolos.Length; i++)
            {
                if (_bolos[i]) _bolos[i].OcultarSiDerribado();
            }
            ColocarBolaEnSoporte();
        }
        else
        {
            _mensajeEstado = $"Ronda {_ronda} completada: {_bolosDerribadosRonda}/10 bolos";
            OnEstadoBoleraCambiado?.Invoke();
            OnRondaCompletada?.Invoke(false, _bolosDerribadosRonda, false);

            yield return EsperarSinPausa(1.8f);
            IniciarNuevaRonda();
        }

        _evaluandoTiro = false;
        OnEstadoBoleraCambiado?.Invoke();
    }

    void IniciarNuevaRonda()
    {
        _ronda++;
        _tiro = 1;
        _bolosDerribadosRonda = 0;
        ColocarBolosEnTriangulo();
        ColocarBolaEnSoporte();
        _mensajeEstado = $"Ronda {_ronda} · ¡Lanza la bola!";
    }

    int ContarBolosDerribados()
    {
        int cuenta = 0;
        for (int i = 0; i < _bolos.Length; i++)
        {
            if (_bolos[i] && _bolos[i].Derribado) cuenta++;
        }
        return cuenta;
    }

    IEnumerator EsperarSinPausa(float segundos)
    {
        float acumulado = 0f;
        while (acumulado < segundos)
        {
            if (!_enPausa)
                acumulado += Time.deltaTime;
            yield return null;
        }
    }

    void Update()
    {
        if (!_activo || _enPausa) return;

        // Si el jugador soltó la bola sin impulso, devolverla al soporte automáticamente
        if (!_evaluandoTiro && _bola)
        {
            if ((_bola.Estado == BolaBolera.EstadoBola.Caida && _bola.TiempoEnEstado >= 1.1f) ||
                (_bola.Estado != BolaBolera.EstadoBola.EnSoporte &&
                 _bola.Estado != BolaBolera.EstadoBola.Agarrada &&
                 _bola.transform.position.y < _alturaSuelo - 0.3f))
            {
                ColocarBolaEnSoporte();
                _mensajeEstado = "Bola devuelta al soporte · Lanza hacia el pasillo";
                OnEstadoBoleraCambiado?.Invoke();
            }
        }

#if UNITY_EDITOR
        var kb = Keyboard.current;
        if (kb != null && kb.spaceKey.wasPressedThisFrame && !_evaluandoTiro)
            LanzarBolaEditor();
#endif
    }

#if UNITY_EDITOR
    void LanzarBolaEditor()
    {
        if (!_bola || !_pasilloRaiz) return;

        Vector3 inicioLanzamiento = _pasilloRaiz.transform.TransformPoint(new Vector3(0f, GrosorPasillo + RadioBola + 0.06f, 0.08f));
        _bola.ColocarEnSoporte(inicioLanzamiento, _pasilloRaiz.transform.rotation);

        Vector3 dir = _pasilloRaiz.transform.forward;
        if (espacio && espacio.cabeza)
        {
            Vector3 frenteCam = Vector3.ProjectOnPlane(espacio.cabeza.forward, Vector3.up);
            if (frenteCam.sqrMagnitude > 0.01f && Vector3.Dot(frenteCam.normalized, dir) > 0.65f)
                dir = Vector3.Slerp(dir, frenteCam.normalized, 0.35f);
        }

        _bola.ImpulsarDesdeCodigo(dir.normalized * 4.8f);
    }
#endif

    static GameObject CrearParte(
        Transform padre,
        PrimitiveType tipo,
        string nombre,
        Vector3 posLocal,
        Quaternion rotLocal,
        Vector3 escalaLocal,
        Material mat,
        bool conCollider)
    {
        var go = GameObject.CreatePrimitive(tipo);
        go.name = nombre;
        go.transform.SetParent(padre, false);
        go.transform.localPosition = posLocal;
        go.transform.localRotation = rotLocal;
        go.transform.localScale = escalaLocal;

        if (!conCollider)
        {
            var col = go.GetComponent<Collider>();
            if (col) Destroy(col);
        }

        var mr = go.GetComponent<MeshRenderer>();
        if (mr) mr.sharedMaterial = mat;
        return go;
    }

    static Material CrearMaterial(Color color, float smoothness)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) shader = Shader.Find("Standard");
        var mat = new Material(shader);
        mat.color = color;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        return mat;
    }
}
