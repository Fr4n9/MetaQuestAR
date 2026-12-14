using System;
using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using UnityEngine;

public class PlaySpace : MonoBehaviour
{
    public Transform cabeza;
    public float distanciaMinima = 2f;
    public float pasoRejilla = 0.25f;
    public float margen = 0.15f;
    public Vector3 tamanoHoyo = new Vector3(0.4f, 0.05f, 0.4f);
    public float umbralMovimientoJugador = 0.8f;
    public float intervaloComprobacionMovimiento = 0.25f;
    public float distanciaMaximaPalo = 1.6f;
    public Partida partida;
    public CargadorNiveles cargador;
    public Transform palo;

    MRUKRoom _sala;
    bool _hayHoyo;
    Vector3 _hoyo;
    Quaternion _rotacionHoyo = Quaternion.identity;
    Vector3 _referenciaJugador;
    bool _tieneReferenciaJugador;
    bool _jugadorSeHaMovido;
    bool _cambioSala;
    float _siguienteComprobacion;
    readonly List<Vector3> _libres = new();
    readonly List<Vector3> _ocupados = new();

    public MRUKRoom SalaActual
    {
        get
        {
            var salaActual = ObtenerSalaActualSegura();
            if (salaActual != null) _sala = salaActual;
            return _sala;
        }
    }
    public bool TieneHoyo => _hayHoyo;
    public Pose PoseHoyo => new Pose(_hoyo, _rotacionHoyo);
    public string ErrorSala { get; private set; }
    public bool JugadorSeHaMovido => _jugadorSeHaMovido;
    public float DistanciaMovimientoJugador =>
        _tieneReferenciaJugador && cabeza ? DistanciaHorizontal(_referenciaJugador, cabeza.position) : 0f;

    public event Action<Vector3> OnJugadorMovido;
    public event Action<string> OnErrorSala;

    static readonly MRUKAnchor.SceneLabels Muebles =
        MRUKAnchor.SceneLabels.TABLE | MRUKAnchor.SceneLabels.COUCH |
        MRUKAnchor.SceneLabels.BED | MRUKAnchor.SceneLabels.STORAGE |
        MRUKAnchor.SceneLabels.OTHER;

    static readonly MRUKAnchor.SceneLabels Planos =
        MRUKAnchor.SceneLabels.WALL_FACE | MRUKAnchor.SceneLabels.INNER_WALL_FACE |
        MRUKAnchor.SceneLabels.INVISIBLE_WALL_FACE | MRUKAnchor.SceneLabels.DOOR_FRAME |
        MRUKAnchor.SceneLabels.WINDOW_FRAME;

    void Start()
    {
        if (MRUK.Instance)
            MRUK.Instance.RegisterSceneLoadedCallback(AlCargar);
    }

    /// <summary>
    /// Refresca la sala activa tras recargar MRUK en caliente.
    /// Si reiniciarCargador es true, vuelve a inicializar la partida/hoyo sobre la nueva sala.
    /// </summary>
    public bool RecargarDesdeMRUK(bool reiniciarCargador = false)
    {
        _sala = null;
        _hayHoyo = false;
        _cambioSala = false;
        _jugadorSeHaMovido = false;
        _tieneReferenciaJugador = false;
        _libres.Clear();
        _ocupados.Clear();

        if (!cabeza)
        {
            var ojo = GameObject.Find("CenterEyeAnchor");
            if (ojo) cabeza = ojo.transform;
        }

        _sala = ObtenerSalaActualSegura();
        if (_sala == null && MRUK.Instance && MRUK.Instance.Rooms.Count > 0)
            _sala = MRUK.Instance.Rooms[0];

        if (_sala == null)
        {
            ErrorSala = "Sin sala MRUK\nPulsa Recargar sala o haz Space Setup";
            if (partida && partida.cartel)
                partida.cartel.text = ErrorSala;
            OnErrorSala?.Invoke(ErrorSala);
            return false;
        }

        ErrorSala = null;
        if (reiniciarCargador)
            AlCargar();

        return true;
    }

    static MRUKRoom ObtenerSalaActualSegura()
    {
        var mruk = MRUK.Instance;
        if (!mruk || !mruk.isActiveAndEnabled) return null;
        try
        {
            return mruk.GetCurrentRoom();
        }
        catch (NullReferenceException)
        {
            return mruk.Rooms != null && mruk.Rooms.Count > 0 ? mruk.Rooms[0] : null;
        }
    }

    void AlCargar()
    {
        if (!cabeza)
        {
            var ojo = GameObject.Find("CenterEyeAnchor");
            if (ojo) cabeza = ojo.transform;
        }
        _sala = ObtenerSalaActualSegura();
        if (_sala == null && MRUK.Instance && MRUK.Instance.Rooms.Count > 0)
            _sala = MRUK.Instance.Rooms[0];

        if (_sala == null)
        {
            Debug.LogWarning("[PlaySpace] MRUK no cargó ninguna sala (Rooms=0). Revisa Space Setup y permisos en Quest 3.");
            ErrorSala = "Sin sala MRUK\nHaz Space Setup";
            if (partida && partida.cartel)
                partida.cartel.text = ErrorSala;
            OnErrorSala?.Invoke(ErrorSala);
            return;
        }

        if (cargador)
        {
            ColocarPaloCerca();
            cargador.Empezar();
        }
        else if (cabeza)
        {
            GetHolePose(distanciaMinima, out _, cabeza.position);
            ColocarPaloCerca();
        }

        Debug.Log($"[PlaySpace] Sala '{_sala.name}' ({_sala.Anchors.Count} anclas): {_libres.Count} libres, {_ocupados.Count} ocupados.");

        if (_libres.Count == 0)
        {
            ErrorSala = $"Sin espacio libre\n(0 / {_ocupados.Count})";
            if (partida && partida.cartel)
                partida.cartel.text = ErrorSala;
            OnErrorSala?.Invoke(ErrorSala);
        }
        else
        {
            ErrorSala = null;
        }
    }

    void Update()
    {
        if (!cabeza || _sala == null || !_tieneReferenciaJugador) return;
        if (Time.time < _siguienteComprobacion) return;
        _siguienteComprobacion = Time.time + intervaloComprobacionMovimiento;

        var salaActual = ObtenerSalaActualSegura();
        if (salaActual != null && salaActual != _sala)
        {
            _sala = salaActual;
            _cambioSala = true;
            if (!_jugadorSeHaMovido)
            {
                _jugadorSeHaMovido = true;
                Debug.Log($"[PlaySpace] Cambio de sala detectado ('{_sala.name}').");
                OnJugadorMovido?.Invoke(cabeza.position);
            }
            return;
        }

        float desplazamiento = DistanciaHorizontal(_referenciaJugador, cabeza.position);
        bool movido = _cambioSala || desplazamiento >= umbralMovimientoJugador;
        if (movido && !_jugadorSeHaMovido)
        {
            _jugadorSeHaMovido = true;
            Debug.Log($"[PlaySpace] Jugador desplazado {desplazamiento:0.2f} m desde la referencia inicial.");
            OnJugadorMovido?.Invoke(cabeza.position);
        }
        else
        {
            _jugadorSeHaMovido = movido;
        }
    }

    public void ActualizarReferenciaJugador()
    {
        if (!cabeza) return;
        _referenciaJugador = cabeza.position;
        _tieneReferenciaJugador = true;
        _jugadorSeHaMovido = false;
        _cambioSala = false;
    }

    public void ColocarPaloCerca(bool soloSiLejos = false)
    {
        if (!palo)
        {
            var golpe = FindFirstObjectByType<GolpePalo>();
            if (golpe && golpe.transform.parent)
                palo = golpe.transform.parent;
        }
        if (!palo || !cabeza || _sala == null) return;
        var paloMano = palo.GetComponent<PaloMano>();
        if (paloMano && paloMano.enabled) return;
        if (soloSiLejos && DistanciaHorizontal(palo.position, cabeza.position) <= distanciaMaximaPalo) return;

        Vector3 frente = FrenteHorizontal();
        Vector3 derecha = Vector3.Cross(Vector3.up, frente).normalized;
        Vector3 destino = cabeza.position + frente * 0.55f + derecha * 0.35f;
        float sueloY = _sala.FloorAnchors.Count > 0 ? ProyectarAlSuelo(destino).y : AlturaSuelo(0f);

        Vector3 offsetXZ = Vector3.zero;
        var caja = palo.GetComponent<BoxCollider>();
        if (caja) offsetXZ = new Vector3(caja.center.x, 0f, caja.center.z);

        palo.rotation = Quaternion.identity;
        palo.position = new Vector3(destino.x, sueloY + 0.05f, destino.z) - palo.TransformVector(offsetXZ);
    }

    public bool IsFree(Bounds volumen)
    {
        if (_sala == null) return false;
        if (volumen.max.y > AlturaTecho() - 0.05f) return false;

        var puntos = PuntosBajos(volumen);
        foreach (var punto in puntos)
        {
            if (!EnAlgunSuelo(punto)) return false;
        }

        float sueloY = AlturaSuelo(volumen.min.y);

        foreach (var ancla in _sala.Anchors)
        {
            if (ancla.HasAnyLabel(Muebles))
            {
                foreach (var punto in puntos)
                {
                    if (ProyectaEnMueble(ancla, punto, sueloY, margen))
                        return false;
                }
            }

            if (!ancla.HasAnyLabel(Planos) || ancla.PlaneBoundary2D.Count == 0)
                continue;

            foreach (var punto in puntos)
            {
                Vector3 local = ancla.transform.InverseTransformPoint(punto);
                if (Mathf.Abs(local.z) <= margen &&
                    ancla.IsPositionInBoundary(new Vector2(local.x, local.y)))
                    return false;
            }
        }

        return true;
    }

    public bool GetHolePose(float distanciaMinimaHoyo, out Pose pose, Vector3 lejosDe = default, bool priorizarFrente = true)
    {
        pose = default;
        var salaActual = ObtenerSalaActualSegura();
        if (salaActual != null) _sala = salaActual;
        if (_sala == null || !cabeza) return false;

        EscanearLibres(tamanoHoyo);
        if (_libres.Count == 0) return false;

        var mancha = CalcularManchaAccesible(cabeza.position);
        Vector3 frente = FrenteHorizontal();

        float mejorLejosDelante = -1f;
        float mejorLejos360 = -1f;
        float mejorCabezaDelante = -1f;
        float mejorCabeza360 = -1f;
        Vector3 elegidoLejosDelante = Vector3.zero;
        Vector3 elegidoLejos360 = Vector3.zero;
        Vector3 elegidoCabezaDelante = Vector3.zero;
        Vector3 elegidoCabeza360 = Vector3.zero;
        bool hayLejosDelante = false;
        bool hayLejos360 = false;
        bool hayCabezaDelante = false;

        for (int i = 0; i < _libres.Count; i++)
        {
            if (!mancha[i]) continue;

            Vector3 mundo = _libres[i];
            Vector3 delta = mundo - cabeza.position;
            delta.y = 0f;
            float desdeCabeza = delta.magnitude;
            bool delante = desdeCabeza > 0.001f && Vector3.Dot(frente, delta / desdeCabeza) > 0.25f;

            if (desdeCabeza > mejorCabeza360)
            {
                mejorCabeza360 = desdeCabeza;
                elegidoCabeza360 = mundo;
            }
            if (delante && desdeCabeza > mejorCabezaDelante)
            {
                mejorCabezaDelante = desdeCabeza;
                elegidoCabezaDelante = mundo;
                hayCabezaDelante = true;
            }

            if (desdeCabeza < distanciaMinimaHoyo) continue;

            float desdeReferencia = DistanciaHorizontal(lejosDe, mundo);
            if (delante && desdeReferencia > mejorLejosDelante)
            {
                mejorLejosDelante = desdeReferencia;
                elegidoLejosDelante = mundo;
                hayLejosDelante = true;
            }
            if (desdeReferencia > mejorLejos360)
            {
                mejorLejos360 = desdeReferencia;
                elegidoLejos360 = mundo;
                hayLejos360 = true;
            }
        }

        Vector3 mejor = priorizarFrente
            ? (hayLejosDelante ? elegidoLejosDelante
                : hayLejos360 ? elegidoLejos360
                : hayCabezaDelante ? elegidoCabezaDelante
                : elegidoCabeza360)
            : (hayLejos360 ? elegidoLejos360 : elegidoCabeza360);
        float distanciaFinal = DistanciaHorizontal(cabeza.position, mejor);
        if (distanciaFinal < distanciaMinimaHoyo)
            Debug.LogWarning($"Hoyo a {distanciaFinal:0.00} m, por debajo de {distanciaMinimaHoyo:0.00} m.");

        _hoyo = mejor;
        _rotacionHoyo = MirarEnPlanta(mejor, cabeza.position);
        _hayHoyo = true;
        ActualizarReferenciaJugador();
        pose = new Pose(_hoyo, _rotacionHoyo);
        return true;
    }

    void EscanearLibres(Vector3 tamano)
    {
        _libres.Clear();
        _ocupados.Clear();
        if (_sala == null) return;

        foreach (var suelo in _sala.FloorAnchors)
        {
            if (!suelo.PlaneRect.HasValue) continue;
            var rect = suelo.PlaneRect.Value;
            float alturaNivelada = suelo.transform.TransformPoint(new Vector3(rect.center.x, rect.center.y, 0f)).y;

            for (float x = rect.xMin; x <= rect.xMax; x += pasoRejilla)
            {
                for (float y = rect.yMin; y <= rect.yMax; y += pasoRejilla)
                {
                    if (!suelo.IsPositionInBoundary(new Vector2(x, y))) continue;

                    Vector3 mundo = suelo.transform.TransformPoint(new Vector3(x, y, 0f));
                    mundo.y = alturaNivelada;
                    var caja = new Bounds(mundo + Vector3.up * (tamano.y * 0.5f), tamano);
                    if (IsFree(caja))
                        _libres.Add(mundo);
                    else
                        _ocupados.Add(mundo);
                }
            }
        }
    }

    public bool GetPoseDelanteJugador(float distanciaIdeal, float distanciaMin, float distanciaMax, Vector3 tamanoObjeto, out Pose pose)
    {
        pose = default;
        var salaActual = ObtenerSalaActualSegura();
        if (salaActual != null) _sala = salaActual;
        if (_sala == null || !cabeza) return false;

        if (_libres.Count == 0)
            EscanearLibres(tamanoObjeto);

        if (_libres.Count == 0) return false;

        var mancha = CalcularManchaAccesible(cabeza.position);
        Vector3 frente = FrenteHorizontal();

        float mejorDifDelante = float.MaxValue;
        float mejorDif360 = float.MaxValue;
        Vector3 elegidoDelante = Vector3.zero;
        Vector3 elegido360 = Vector3.zero;
        bool hayDelante = false;
        bool hay360 = false;

        for (int i = 0; i < _libres.Count; i++)
        {
            if (!mancha[i]) continue;

            Vector3 mundo = _libres[i];
            Vector3 delta = mundo - cabeza.position;
            delta.y = 0f;
            float dist = delta.magnitude;
            if (dist < distanciaMin || dist > distanciaMax) continue;

            var caja = new Bounds(mundo + Vector3.up * (tamanoObjeto.y * 0.5f), tamanoObjeto);
            if (!IsFree(caja)) continue;

            float dif = Mathf.Abs(dist - distanciaIdeal);
            bool delante = Vector3.Dot(frente, delta / dist) > 0.45f;

            if (delante && dif < mejorDifDelante)
            {
                mejorDifDelante = dif;
                elegidoDelante = mundo;
                hayDelante = true;
            }
            if (dif < mejorDif360)
            {
                mejorDif360 = dif;
                elegido360 = mundo;
                hay360 = true;
            }
        }

        if (!hayDelante && !hay360) return false;

        Vector3 elegido = hayDelante ? elegidoDelante : elegido360;
        pose = new Pose(elegido, MirarEnPlanta(elegido, cabeza.position));
        return true;
    }

    public Vector3 ProyectarAlSueloPublico(Vector3 mundo) => _sala != null ? ProyectarAlSuelo(mundo) : mundo;

    public float AlturaSueloEn(Vector3 mundo)
    {
        var salaActual = ObtenerSalaActualSegura();
        if (salaActual != null) _sala = salaActual;

        if (_sala != null && _sala.FloorAnchors.Count > 0)
            return ProyectarAlSuelo(mundo).y;

        if (cabeza) return cabeza.position.y - 1.35f;
        return mundo.y;
    }

    public Vector3 ColocarSobreSuelo(Vector3 mundo)
    {
        mundo.y = AlturaSueloEn(mundo);
        return mundo;
    }

    bool[] CalcularManchaAccesible(Vector3 desde)
    {
        var mancha = Mancha(IndiceCercano(desde));
        int cantidad = ContarMarcados(mancha);
        if (cantidad >= 4 || _libres.Count < 4)
            return mancha;

        var globalVisto = new bool[_libres.Count];
        for (int i = 0; i < _libres.Count; i++)
            globalVisto[i] = mancha[i];

        bool[] mejorMancha = mancha;
        int mejorCantidad = cantidad;

        for (int i = 0; i < _libres.Count; i++)
        {
            if (globalVisto[i]) continue;
            var componente = Mancha(i);
            int cuenta = 0;
            for (int j = 0; j < _libres.Count; j++)
            {
                if (!componente[j]) continue;
                globalVisto[j] = true;
                cuenta++;
            }
            if (cuenta > mejorCantidad)
            {
                mejorCantidad = cuenta;
                mejorMancha = componente;
            }
        }

        return mejorMancha;
    }

    static int ContarMarcados(bool[] marcados)
    {
        int total = 0;
        for (int i = 0; i < marcados.Length; i++)
            if (marcados[i]) total++;
        return total;
    }

    Vector3 FrenteHorizontal()
    {
        Vector3 frente = Vector3.ProjectOnPlane(cabeza.forward, Vector3.up);
        return frente.sqrMagnitude > 0.001f ? frente.normalized : Vector3.forward;
    }

    bool[] Mancha(int origen)
    {
        var visto = new bool[_libres.Count];
        var cola = new Queue<int>();
        visto[origen] = true;
        cola.Enqueue(origen);

        float alcance2 = pasoRejilla * 1.6f;
        alcance2 *= alcance2;

        while (cola.Count > 0)
        {
            int actual = cola.Dequeue();
            for (int i = 0; i < _libres.Count; i++)
            {
                if (visto[i]) continue;
                if ((_libres[i] - _libres[actual]).sqrMagnitude > alcance2) continue;
                visto[i] = true;
                cola.Enqueue(i);
            }
        }

        return visto;
    }

    public bool GetSpawnPose(out Pose pose, Vector3? haciaObjetivo = null)
    {
        pose = default;
        if (!cabeza || _sala == null) return false;

        Vector3 dirPreferida = FrenteHorizontal();
        if (haciaObjetivo.HasValue)
        {
            Vector3 hacia = Vector3.ProjectOnPlane(haciaObjetivo.Value - cabeza.position, Vector3.up);
            if (hacia.sqrMagnitude > 0.01f)
                dirPreferida = hacia.normalized;
        }

        float radioBola = RadioBola();
        Vector3 tamanoBola = new Vector3(radioBola * 2.2f, radioBola * 2f, radioBola * 2.2f);

        float[] distancias = { 0.65f, 0.55f, 0.75f, 0.45f, 0.85f };
        float[] angulos = { 0f, 15f, -15f, 30f, -30f, 45f, -45f, 60f, -60f, 90f, -90f };

        foreach (float angulo in angulos)
        {
            Vector3 dir = Quaternion.Euler(0f, angulo, 0f) * dirPreferida;
            foreach (float dist in distancias)
            {
                Vector3 candidato = ProyectarAlSuelo(cabeza.position + dir * dist);
                if (haciaObjetivo.HasValue && DistanciaHorizontal(candidato, haciaObjetivo.Value) < 0.45f)
                    continue;
                var caja = new Bounds(candidato + Vector3.up * radioBola, tamanoBola);
                if (IsFree(caja))
                {
                    pose = new Pose(candidato + Vector3.up * (radioBola + 0.005f), Quaternion.identity);
                    return true;
                }
            }
        }

        if (_libres.Count == 0)
        {
            Vector3 fallback = ProyectarAlSuelo(cabeza.position + dirPreferida * 0.6f);
            pose = new Pose(fallback + Vector3.up * (radioBola + 0.005f), Quaternion.identity);
            return true;
        }

        var mancha = CalcularManchaAccesible(cabeza.position);
        Vector3 objetivo = cabeza.position + dirPreferida * 0.65f;

        float mejorDelante = float.MaxValue;
        float mejor360 = float.MaxValue;
        Vector3 elegidoDelante = _libres[0];
        Vector3 elegido360 = _libres[0];
        bool hayDelante = false;

        for (int i = 0; i < _libres.Count; i++)
        {
            Vector3 punto = _libres[i];
            Vector3 delta = punto - cabeza.position;
            delta.y = 0f;
            float distancia = delta.magnitude;
            if (distancia < 0.35f) continue;

            if (distancia < mejor360)
            {
                mejor360 = distancia;
                elegido360 = punto;
            }

            if (!mancha[i]) continue;
            if (haciaObjetivo.HasValue && DistanciaHorizontal(punto, haciaObjetivo.Value) < 0.45f) continue;

            float dot = Vector3.Dot(dirPreferida, delta / distancia);
            float distObjetivo = DistanciaHorizontal(objetivo, punto);

            if (dot > 0.25f && distObjetivo < mejorDelante)
            {
                mejorDelante = distObjetivo;
                elegidoDelante = punto;
                hayDelante = true;
            }
        }

        Vector3 elegido = hayDelante ? elegidoDelante : elegido360;
        pose = new Pose(elegido + Vector3.up * (radioBola + 0.005f), Quaternion.identity);
        return true;
    }

    public float RadioBolaPublico() => RadioBola();

    public bool EsPosicionBolaValida(Vector3 posBola, float radio)
    {
        if (_sala == null || _sala.FloorAnchors.Count == 0) return true;
        Vector3 enSuelo = ProyectarAlSuelo(posBola);
        if (Mathf.Abs(posBola.y - enSuelo.y) > 0.25f) return false;
        var caja = new Bounds(enSuelo + Vector3.up * radio, new Vector3(radio * 2.2f, radio * 2f, radio * 2.2f));
        return IsFree(caja);
    }

    public bool EstaEnEspacioJugable(Vector3 posBola)
    {
        if (_sala == null || _sala.FloorAnchors.Count == 0) return true;
        float sueloY = ProyectarAlSuelo(posBola).y;
        if (posBola.y < sueloY - 0.3f || posBola.y > AlturaTecho() + 0.5f)
            return false;

        Vector3 enSuelo = new Vector3(posBola.x, sueloY, posBola.z);
        if (EnAlgunSuelo(enSuelo)) return true;

        const float margenBorde = 0.3f;
        return EnAlgunSuelo(enSuelo + Vector3.right * margenBorde) ||
               EnAlgunSuelo(enSuelo - Vector3.right * margenBorde) ||
               EnAlgunSuelo(enSuelo + Vector3.forward * margenBorde) ||
               EnAlgunSuelo(enSuelo - Vector3.forward * margenBorde);
    }

    float RadioBola()
    {
        if (partida && partida.bola)
        {
            var esfera = partida.bola.GetComponent<SphereCollider>();
            if (esfera)
            {
                Vector3 escala = partida.bola.transform.lossyScale;
                float maxEscala = Mathf.Max(Mathf.Abs(escala.x), Mathf.Abs(escala.y), Mathf.Abs(escala.z));
                return esfera.radius * maxEscala;
            }
        }
        return 0.05f;
    }

    int IndiceCercano(Vector3 punto)
    {
        int mejor = 0;
        float dist = float.MaxValue;
        for (int i = 0; i < _libres.Count; i++)
        {
            float d = DistanciaHorizontal(punto, _libres[i]);
            if (d < dist)
            {
                dist = d;
                mejor = i;
            }
        }
        return mejor;
    }

    public void CalcularCamino(Vector3 desde, Vector3 hasta, List<Vector3> destino)
    {
        destino.Clear();
        if (_sala == null) return;

        Vector3 inicio = ProyectarAlSuelo(desde);
        Vector3 fin = ProyectarAlSuelo(hasta);

        if (LineaLibre(inicio, fin))
        {
            destino.Add(inicio);
            destino.Add(fin);
            return;
        }

        if (_libres.Count == 0)
        {
            destino.Add(inicio);
            destino.Add(fin);
            return;
        }

        int origen = IndiceCercano(inicio);
        int meta = IndiceCercano(fin);
        var previo = new int[_libres.Count];
        var visto = new bool[_libres.Count];
        var cola = new Queue<int>();

        for (int i = 0; i < previo.Length; i++) previo[i] = -1;
        cola.Enqueue(origen);
        visto[origen] = true;
        previo[origen] = origen;

        float alcance = pasoRejilla * 1.6f;
        float alcance2 = alcance * alcance;

        while (cola.Count > 0)
        {
            int actual = cola.Dequeue();
            if (actual == meta) break;

            for (int i = 0; i < _libres.Count; i++)
            {
                if (visto[i]) continue;
                if ((_libres[i] - _libres[actual]).sqrMagnitude > alcance2) continue;
                visto[i] = true;
                previo[i] = actual;
                cola.Enqueue(i);
            }
        }

        if (!visto[meta])
        {
            destino.Add(inicio);
            destino.Add(fin);
            return;
        }

        var crudo = new List<Vector3>();
        var pila = new Stack<Vector3>();
        for (int i = meta; i != origen; i = previo[i])
            pila.Push(_libres[i]);
        pila.Push(_libres[origen]);
        while (pila.Count > 0)
            crudo.Add(pila.Pop());

        crudo[0] = inicio;
        crudo[crudo.Count - 1] = fin;

        destino.Add(crudo[0]);
        int cursor = 0;
        while (cursor < crudo.Count - 1)
        {
            int siguiente = cursor + 1;
            for (int j = crudo.Count - 1; j > cursor + 1; j--)
            {
                if (LineaLibre(crudo[cursor], crudo[j]))
                {
                    siguiente = j;
                    break;
                }
            }
            destino.Add(crudo[siguiente]);
            cursor = siguiente;
        }
    }

    bool LineaLibre(Vector3 a, Vector3 b)
    {
        float dist = DistanciaHorizontal(a, b);
        if (dist < 0.05f) return true;

        int pasos = Mathf.Max(2, Mathf.CeilToInt(dist / 0.15f));
        Vector3 tamano = new Vector3(0.16f, 0.08f, 0.16f);
        for (int i = 1; i < pasos; i++)
        {
            float t = (float)i / pasos;
            Vector3 p = Vector3.Lerp(a, b, t);
            if (!IsFree(new Bounds(p + Vector3.up * 0.05f, tamano)))
                return false;
        }
        return true;
    }

    public float AlturaTechoPublica() => AlturaTecho();

    public void ObtenerPosesDianasSala(int cantidadDeseada, float separacionMinima, List<Pose> resultado)
    {
        resultado.Clear();
        if (cantidadDeseada <= 0) return;

        var salaActual = ObtenerSalaActualSegura();
        if (salaActual != null) _sala = salaActual;

        var paredes = new List<Pose>();
        var techos = new List<Pose>();
        var muebles = new List<Pose>();

        if (_sala != null)
        {
            Vector3 refCentro = cabeza ? cabeza.position : Vector3.zero;
            float sueloY = AlturaSuelo(refCentro.y - 1.4f);

            foreach (var ancla in _sala.Anchors)
            {
                if (!ancla) continue;

                if (ancla.HasAnyLabel(MRUKAnchor.SceneLabels.WALL_FACE | MRUKAnchor.SceneLabels.INNER_WALL_FACE) &&
                    ancla.PlaneRect.HasValue)
                {
                    MuestrearDianaEnPared(ancla, sueloY, refCentro, paredes);
                }
                else if (ancla.HasAnyLabel(MRUKAnchor.SceneLabels.CEILING) && ancla.PlaneRect.HasValue)
                {
                    MuestrearDianaEnTecho(ancla, techos);
                }
                else if (ancla.HasAnyLabel(Muebles) && ancla.VolumeBounds.HasValue)
                {
                    MuestrearDianaEnMueble(ancla, refCentro, muebles);
                }
            }
        }

        BarajarPoses(paredes);
        BarajarPoses(techos);
        BarajarPoses(muebles);

        float sep2 = separacionMinima * separacionMinima;

        // Reparto equilibrado entre paredes, muebles y techo para aprovechar toda la sala MRUK
        int idxP = 0, idxM = 0, idxT = 0;
        while (resultado.Count < cantidadDeseada &&
               (idxP < paredes.Count || idxM < muebles.Count || idxT < techos.Count))
        {
            IntentarAgregarDiana(paredes, ref idxP, sep2, resultado);
            if (resultado.Count >= cantidadDeseada) break;
            IntentarAgregarDiana(muebles, ref idxM, sep2, resultado);
            if (resultado.Count >= cantidadDeseada) break;
            IntentarAgregarDiana(paredes, ref idxP, sep2, resultado);
            if (resultado.Count >= cantidadDeseada) break;
            IntentarAgregarDiana(techos, ref idxT, sep2, resultado);
        }

        // Respaldo alrededor del jugador solo si no hay anclas MRUK (en el aire no hay mesh sobre la que pintar)
        bool sinAnclasMRUK = _sala == null || _sala.Anchors.Count == 0;
        if (sinAnclasMRUK && resultado.Count < cantidadDeseada && cabeza)
        {
            int intentos = 0;
            while (resultado.Count < cantidadDeseada && intentos < cantidadDeseada * 3)
            {
                float ang = (intentos / (float)Mathf.Max(1, cantidadDeseada)) * 360f;
                Vector3 dir = Quaternion.Euler(0f, ang, 0f) * FrenteHorizontal();
                float radio = 2.0f + (intentos % 3) * 0.45f;
                float altura = cabeza.position.y - 0.1f + ((intentos % 3) - 1) * 0.35f;
                Vector3 pos = cabeza.position + dir * radio;
                pos.y = altura;
                Vector3 mirar = cabeza.position - pos;
                Pose fallback = new Pose(pos, Quaternion.LookRotation(mirar.normalized, Vector3.up));
                if (CumpleSeparacion(pos, sep2, resultado))
                    resultado.Add(fallback);
                intentos++;
            }
        }
    }

    /// <summary>
    /// Obtiene poses de lanzamiento sobre paredes (WALL_FACE / INNER_WALL_FACE, excluyendo puertas y ventanas)
    /// y muebles (TABLE, COUCH, BED, STORAGE, OTHER) para el modo arcade Defensa MR.
    /// La rotación de cada Pose apunta a lo largo de la normal saliente de la superficie hacia la sala.
    /// </summary>
    public void ObtenerPosesOrigenCombateSala(List<Pose> resultado, int cantidadDeseada = 20, float separacionMinima = 0.65f)
    {
        resultado.Clear();
        _sala = ObtenerSalaActualSegura();

        Vector3 refCentro = cabeza ? cabeza.position : Vector3.up * 1.4f;
        float sueloY = AlturaSueloEn(refCentro);

        var paredes = new List<Pose>();
        var muebles = new List<Pose>();

        if (_sala != null)
        {
            foreach (var ancla in _sala.Anchors)
            {
                if (!ancla) continue;

                if (ancla.HasAnyLabel(MRUKAnchor.SceneLabels.WALL_FACE | MRUKAnchor.SceneLabels.INNER_WALL_FACE) &&
                    ancla.PlaneRect.HasValue)
                {
                    MuestrearDianaEnPared(ancla, sueloY, refCentro, paredes);
                }
                else if (ancla.HasAnyLabel(Muebles) && ancla.VolumeBounds.HasValue)
                {
                    MuestrearDianaEnMueble(ancla, refCentro, muebles);
                }
            }
        }

        BarajarPoses(paredes);
        BarajarPoses(muebles);

        float sep2 = separacionMinima * separacionMinima;
        int idxP = 0, idxM = 0;

        // Reparto equilibrado entre paredes y muebles (2 paredes por cada mueble)
        while (resultado.Count < cantidadDeseada && (idxP < paredes.Count || idxM < muebles.Count))
        {
            IntentarAgregarDiana(paredes, ref idxP, sep2, resultado);
            if (resultado.Count >= cantidadDeseada) break;
            IntentarAgregarDiana(muebles, ref idxM, sep2, resultado);
            if (resultado.Count >= cantidadDeseada) break;
            IntentarAgregarDiana(paredes, ref idxP, sep2, resultado);
        }

        // Respaldo 360° alrededor del jugador si la sala no tiene anclas MRUK cargadas
        if (resultado.Count == 0 && cabeza)
        {
            Vector3 frente = FrenteHorizontal();
            int totalFallback = Mathf.Min(12, cantidadDeseada);
            for (int i = 0; i < totalFallback; i++)
            {
                float ang = i * (360f / totalFallback);
                Vector3 dir = Quaternion.Euler(0f, ang, 0f) * frente;
                float dist = 2.1f + (i % 2) * 0.45f;
                float alt = cabeza.position.y - 0.15f + ((i % 3) - 1) * 0.22f;
                Vector3 pos = cabeza.position + dir * dist;
                pos.y = alt;
                Vector3 haciaJugador = (cabeza.position - pos).normalized;
                resultado.Add(new Pose(pos, Quaternion.LookRotation(haciaJugador, Vector3.up)));
            }
        }
    }

    void MuestrearDianaEnPared(MRUKAnchor ancla, float sueloY, Vector3 refCentro, List<Pose> salida)
    {
        var rect = ancla.PlaneRect.Value;
        float margenBorde = 0.28f;
        if (rect.width < margenBorde * 2f || rect.height < 0.6f) return;

        Vector3 normalMundo = ancla.transform.forward;
        Vector3 haciaSala = refCentro - ancla.transform.position;
        if (Vector3.Dot(normalMundo, haciaSala) < 0f)
            normalMundo = -normalMundo;
        normalMundo.y = 0f;
        if (normalMundo.sqrMagnitude < 0.001f) return;
        normalMundo.Normalize();

        int cols = Mathf.Clamp(Mathf.FloorToInt(rect.width / 0.85f), 1, 5);
        int filas = Mathf.Clamp(Mathf.FloorToInt(rect.height / 0.85f), 1, 3);

        for (int ix = 0; ix < cols; ix++)
        {
            float ux = cols == 1 ? 0.5f : (ix + 0.5f) / cols;
            float lx = Mathf.Lerp(rect.xMin + margenBorde, rect.xMax - margenBorde, ux);
            for (int iy = 0; iy < filas; iy++)
            {
                float uy = filas == 1 ? 0.55f : (iy + 0.5f) / filas;
                float ly = Mathf.Lerp(rect.yMin + margenBorde, rect.yMax - margenBorde, uy);
                Vector3 punto = ancla.transform.TransformPoint(new Vector3(lx, ly, 0f));

                if (punto.y < sueloY + 0.85f || punto.y > sueloY + 2.35f) continue;
                if (EnAberturaPared(punto)) continue;

                // Exactamente sobre la pared (se pinta directo sobre la mesh MRUK)
                salida.Add(new Pose(punto, Quaternion.LookRotation(normalMundo, Vector3.up)));
            }
        }
    }

    public bool EstaEnAberturaPared(Vector3 puntoMundo) => EnAberturaPared(puntoMundo);

    bool EnAberturaPared(Vector3 puntoMundo)
    {
        if (_sala == null) return false;
        const MRUKAnchor.SceneLabels aberturas = MRUKAnchor.SceneLabels.DOOR_FRAME | MRUKAnchor.SceneLabels.WINDOW_FRAME;
        foreach (var ancla in _sala.Anchors)
        {
            if (!ancla || !ancla.HasAnyLabel(aberturas) || ancla.PlaneBoundary2D.Count == 0) continue;
            Vector3 local = ancla.transform.InverseTransformPoint(puntoMundo);
            if (Mathf.Abs(local.z) <= 0.25f && ancla.IsPositionInBoundary(new Vector2(local.x, local.y)))
                return true;
        }
        return false;
    }

    void MuestrearDianaEnTecho(MRUKAnchor ancla, List<Pose> salida)
    {
        var rect = ancla.PlaneRect.Value;
        float margenBorde = 0.45f;
        if (rect.width < margenBorde * 2f || rect.height < margenBorde * 2f) return;

        int cols = Mathf.Clamp(Mathf.FloorToInt(rect.width / 1.25f), 1, 3);
        int filas = Mathf.Clamp(Mathf.FloorToInt(rect.height / 1.25f), 1, 3);

        Vector3 arriba = cabeza ? Vector3.ProjectOnPlane(cabeza.forward, Vector3.up).normalized : Vector3.forward;
        if (arriba.sqrMagnitude < 0.001f) arriba = Vector3.forward;

        for (int ix = 0; ix < cols; ix++)
        {
            float ux = cols == 1 ? 0.5f : (ix + 0.5f) / cols;
            float lx = Mathf.Lerp(rect.xMin + margenBorde, rect.xMax - margenBorde, ux);
            for (int iy = 0; iy < filas; iy++)
            {
                float uy = filas == 1 ? 0.5f : (iy + 0.5f) / filas;
                float ly = Mathf.Lerp(rect.yMin + margenBorde, rect.yMax - margenBorde, uy);
                Vector3 punto = ancla.transform.TransformPoint(new Vector3(lx, ly, 0f));

                // Exactamente sobre la cara inferior del techo mirando hacia abajo
                salida.Add(new Pose(punto, Quaternion.LookRotation(Vector3.down, arriba)));
            }
        }
    }

    void MuestrearDianaEnMueble(MRUKAnchor ancla, Vector3 refCentro, List<Pose> salida)
    {
        Bounds vol = ancla.VolumeBounds.Value;
        Transform t = ancla.transform;
        Vector3 centroMundo = t.TransformPoint(vol.center);

        // En MRUK VolumeBounds, +Z local suele ser vertical (arriba) y X/Y horizontales.
        // Detectamos dinámicamente qué eje local está alineado con Vector3.up para soportar
        // tanto salas reales de Quest 3 como salas sintéticas con cualquier rotación/escala.
        Vector3 vecX = t.TransformVector(new Vector3(vol.extents.x, 0f, 0f));
        Vector3 vecY = t.TransformVector(new Vector3(0f, vol.extents.y, 0f));
        Vector3 vecZ = t.TransformVector(new Vector3(0f, 0f, vol.extents.z));

        Vector3 dirX = vecX.sqrMagnitude > 1e-6f ? vecX.normalized : Vector3.right;
        Vector3 dirY = vecY.sqrMagnitude > 1e-6f ? vecY.normalized : Vector3.up;
        Vector3 dirZ = vecZ.sqrMagnitude > 1e-6f ? vecZ.normalized : Vector3.forward;

        float dotX = Mathf.Abs(Vector3.Dot(dirX, Vector3.up));
        float dotY = Mathf.Abs(Vector3.Dot(dirY, Vector3.up));
        float dotZ = Mathf.Abs(Vector3.Dot(dirZ, Vector3.up));

        Vector3 vecVert, dirVert, vecH1, dirH1, vecH2, dirH2;
        if (dotZ >= dotX && dotZ >= dotY)
        {
            vecVert = vecZ; dirVert = dirZ;
            vecH1 = vecX; dirH1 = dirX;
            vecH2 = vecY; dirH2 = dirY;
        }
        else if (dotY >= dotX)
        {
            vecVert = vecY; dirVert = dirY;
            vecH1 = vecX; dirH1 = dirX;
            vecH2 = vecZ; dirH2 = dirZ;
        }
        else
        {
            vecVert = vecX; dirVert = dirX;
            vecH1 = vecY; dirH1 = dirY;
            vecH2 = vecZ; dirH2 = dirZ;
        }

        float signoArriba = Vector3.Dot(dirVert, Vector3.up) >= 0f ? 1f : -1f;
        Vector3 normalArriba = (dirVert * signoArriba).normalized;
        Vector3 arribaMundo = centroMundo + vecVert * signoArriba;

        Vector3 haciaJugador = Vector3.ProjectOnPlane(refCentro - centroMundo, Vector3.up);
        if (haciaJugador.sqrMagnitude < 0.001f) haciaJugador = Vector3.forward;
        haciaJugador.Normalize();

        // Pegada a la cara superior real del mueble (normal hacia arriba)
        salida.Add(new Pose(arribaMundo, Quaternion.LookRotation(normalArriba, haciaJugador)));

        // Y pegada a la cara lateral del mueble orientada al jugador si tiene altura real suficiente
        float alturaMueble = vecVert.magnitude * 2f;
        if (alturaMueble >= 0.65f)
        {
            float d1 = Vector3.Dot(dirH1, haciaJugador);
            float d2 = Vector3.Dot(dirH2, haciaJugador);

            Vector3 vecCara, normalCara;
            if (Mathf.Abs(d1) >= Mathf.Abs(d2))
            {
                float signo = d1 >= 0f ? 1f : -1f;
                vecCara = vecH1 * signo;
                normalCara = (dirH1 * signo).normalized;
            }
            else
            {
                float signo = d2 >= 0f ? 1f : -1f;
                vecCara = vecH2 * signo;
                normalCara = (dirH2 * signo).normalized;
            }

            Vector3 puntoCara = centroMundo + vecCara;
            salida.Add(new Pose(puntoCara, Quaternion.LookRotation(normalCara, Vector3.up)));
        }
    }

    static void BarajarPoses(List<Pose> lista)
    {
        for (int i = lista.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            (lista[i], lista[j]) = (lista[j], lista[i]);
        }
    }

    static void IntentarAgregarDiana(List<Pose> origen, ref int idx, float sep2, List<Pose> destino)
    {
        while (idx < origen.Count)
        {
            Pose candidata = origen[idx++];
            if (CumpleSeparacion(candidata.position, sep2, destino))
            {
                destino.Add(candidata);
                return;
            }
        }
    }

    static bool CumpleSeparacion(Vector3 pos, float sep2, List<Pose> existentes)
    {
        for (int i = 0; i < existentes.Count; i++)
        {
            if ((existentes[i].position - pos).sqrMagnitude < sep2)
                return false;
        }
        return true;
    }

    bool EnAlgunSuelo(Vector3 mundo)
    {
        foreach (var suelo in _sala.FloorAnchors)
        {
            Vector3 local = suelo.transform.InverseTransformPoint(mundo);
            if (suelo.IsPositionInBoundary(new Vector2(local.x, local.y)))
                return true;
        }
        return false;
    }

    float AlturaTecho()
    {
        float altura = float.PositiveInfinity;
        foreach (var techo in _sala.CeilingAnchors)
            altura = Mathf.Min(altura, techo.transform.position.y);
        return float.IsPositiveInfinity(altura) ? 2.4f : altura;
    }

    Vector3 ProyectarAlSuelo(Vector3 mundo)
    {
        Vector3 elegido = mundo;
        float mejor = float.MaxValue;
        foreach (var suelo in _sala.FloorAnchors)
        {
            Vector3 local = suelo.transform.InverseTransformPoint(mundo);
            Vector3 enPlano = suelo.transform.TransformPoint(new Vector3(local.x, local.y, 0f));
            if (suelo.PlaneRect.HasValue)
            {
                var rect = suelo.PlaneRect.Value;
                enPlano.y = suelo.transform.TransformPoint(new Vector3(rect.center.x, rect.center.y, 0f)).y;
            }
            float distancia = (enPlano - mundo).sqrMagnitude;
            if (distancia < mejor)
            {
                mejor = distancia;
                elegido = enPlano;
            }
        }
        return elegido;
    }

    float AlturaSuelo(float fallback)
    {
        float altura = float.PositiveInfinity;
        foreach (var suelo in _sala.FloorAnchors)
            altura = Mathf.Min(altura, suelo.transform.position.y);
        return float.IsPositiveInfinity(altura) ? fallback : altura;
    }

    static bool ProyectaEnMueble(MRUKAnchor ancla, Vector3 punto, float sueloY, float margenExtra)
    {
        Vector3 origenMundo = new Vector3(punto.x, sueloY - 0.5f, punto.z);
        Vector3 p0 = ancla.transform.InverseTransformPoint(origenMundo);
        Vector3 p1 = ancla.transform.InverseTransformPoint(origenMundo + Vector3.up);
        Vector3 delta = p1 - p0;
        float len = delta.magnitude;
        if (len < 1e-5f) return false;
        Vector3 dirLocal = delta / len;

        if (ancla.VolumeBounds.HasValue)
        {
            Bounds b = ancla.VolumeBounds.Value;
            b.Expand(margenExtra * 2f);
            Ray rayo = new Ray(p0, dirLocal);
            if (b.IntersectRay(rayo, out float dist))
            {
                Vector3 impactoMundo = ancla.transform.TransformPoint(rayo.GetPoint(dist));
                if (impactoMundo.y <= sueloY + 1.8f)
                    return true;
            }
            return false;
        }

        if (ancla.PlaneRect.HasValue)
        {
            var rect = ancla.PlaneRect.Value;
            if (Mathf.Abs(dirLocal.z) > 0.05f)
            {
                float t = -p0.z / dirLocal.z;
                if (t >= 0f)
                {
                    Vector3 hit = p0 + dirLocal * t;
                    if (hit.x >= rect.xMin - margenExtra && hit.x <= rect.xMax + margenExtra &&
                        hit.y >= rect.yMin - margenExtra && hit.y <= rect.yMax + margenExtra)
                    {
                        Vector3 hitMundo = ancla.transform.TransformPoint(hit);
                        if (hitMundo.y <= sueloY + 1.8f)
                            return true;
                    }
                }
            }
            else
            {
                Vector3 local = ancla.transform.InverseTransformPoint(punto);
                if (Mathf.Abs(local.z) <= margenExtra &&
                    local.x >= rect.xMin - margenExtra && local.x <= rect.xMax + margenExtra)
                    return true;
            }
        }

        return false;
    }

    static Vector3[] PuntosBajos(Bounds volumen)
    {
        var min = volumen.min;
        var max = volumen.max;
        float y = min.y;
        return new[]
        {
            new Vector3(min.x, y, min.z),
            new Vector3(min.x, y, max.z),
            new Vector3(max.x, y, min.z),
            new Vector3(max.x, y, max.z),
            new Vector3(volumen.center.x, y, volumen.center.z)
        };
    }

    static float DistanciaHorizontal(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    static Quaternion MirarEnPlanta(Vector3 desde, Vector3 hacia)
    {
        Vector3 plano = Vector3.ProjectOnPlane(hacia - desde, Vector3.up);
        if (plano.sqrMagnitude < 0.001f) plano = Vector3.forward;
        return Quaternion.LookRotation(plano.normalized, Vector3.up);
    }

    void OnDrawGizmos()
    {
        Gizmos.color = Color.green;
        foreach (var punto in _libres) Gizmos.DrawSphere(punto + Vector3.up * 0.02f, 0.04f);
        Gizmos.color = Color.red;
        foreach (var punto in _ocupados) Gizmos.DrawSphere(punto + Vector3.up * 0.02f, 0.04f);
        if (_hayHoyo)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawSphere(_hoyo + Vector3.up * 0.08f, 0.08f);
        }
    }
}