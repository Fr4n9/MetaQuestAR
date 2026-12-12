using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using UnityEngine;

/// <summary>
/// Analiza la sala cargada por MRUK para encontrar suelo libre, calcular posiciones
/// válidas de hoyo, salida de bola, obstáculos y rutas navegables sobre el suelo.
/// </summary>
public class PlaySpace : MonoBehaviour
{
    private const float FactorAlcanceRejilla = 1.6f;
    private const float MargenTecho = 0.05f;
    private const float AlturaTechoPorDefecto = 2.4f;
    private const float UmbralProductoPuntoFrente = 0.25f;
    private const float UmbralVectorMinimo = 0.001f;
    private const float RadioBolaPorDefecto = 0.05f;
    private const float ElevacionSalidaBola = 0.005f;
    private const float DistanciaSalidaFallback = 0.6f;
    private const float DistanciaObjetivoSalida = 0.65f;
    private const float DistanciaMinimaSalidaCabeza = 0.35f;
    private const float PasoMuestreoSlots = 0.3f;
    private const float MargenFinalCaminoSlots = 0.4f;
    private const float PasoComprobacionLinea = 0.15f;
    private const float DistanciaMinimaLineaLibre = 0.05f;
    private const float DesfaseRayoBajoSuelo = 0.5f;
    private const float AlturaMaximaMueble = 1.8f;
    private const float UmbralNormalPlanoMueble = 0.05f;
    private const float DistanciaFrentePalo = 0.55f;
    private const float DistanciaDerechaPalo = 0.35f;
    private const float ElevacionInicialPalo = 0.05f;

    private static readonly float[] DistanciasSalida = { 0.65f, 0.55f, 0.75f, 0.45f, 0.85f };
    private static readonly float[] AngulosSalida = { 0f, 15f, -15f, 30f, -30f, 45f, -45f, 60f, -60f, 90f, -90f };
    private static readonly Vector3 TamanoSondaLinea = new Vector3(0.16f, 0.08f, 0.16f);

    private static readonly MRUKAnchor.SceneLabels Muebles =
        MRUKAnchor.SceneLabels.TABLE | MRUKAnchor.SceneLabels.COUCH |
        MRUKAnchor.SceneLabels.BED | MRUKAnchor.SceneLabels.STORAGE |
        MRUKAnchor.SceneLabels.OTHER;

    private static readonly MRUKAnchor.SceneLabels Planos =
        MRUKAnchor.SceneLabels.WALL_FACE | MRUKAnchor.SceneLabels.INNER_WALL_FACE |
        MRUKAnchor.SceneLabels.INVISIBLE_WALL_FACE | MRUKAnchor.SceneLabels.DOOR_FRAME |
        MRUKAnchor.SceneLabels.WINDOW_FRAME;

    [Header("Referencias")]
    public Transform cabeza;
    public Partida partida;
    public CargadorNiveles cargador;
    public Transform palo;

    [Header("Rejilla y espacio libre")]
    public float distanciaMinima = 2f;
    public float pasoRejilla = 0.25f;
    public float margen = 0.15f;
    public Vector3 tamanoHoyo = new Vector3(0.4f, 0.05f, 0.4f);

    [Header("Depuración / Gizmos")]
    public int slotsDePrueba = 2;
    public Vector3 tamanoDePrueba = new Vector3(0.8f, 0.25f, 0.15f);

    public bool TieneHoyo => _hayHoyo;
    public Pose PoseHoyo => new Pose(_hoyo, MirarEnPlanta(_hoyo, cabeza.position));

    private MRUKRoom _sala;
    private bool _hayHoyo;
    private Vector3 _hoyo;

    private readonly List<Vector3> _libres = new();
    private readonly List<Vector3> _ocupados = new();
    private readonly List<Vector3> _slots = new();
    private readonly List<Vector3> _camino = new();
    private readonly List<Vector3> _rutaCrudaTemporal = new();
    private readonly Vector3[] _puntosBajosBuffer = new Vector3[5];

    private struct CandidatoPunto
    {
        public bool Valido;
        public float Puntuacion;
        public Vector3 Posicion;

        public void ConsiderarMayor(Vector3 posicion, float puntuacion)
        {
            if (!Valido || puntuacion > Puntuacion)
            {
                Valido = true;
                Puntuacion = puntuacion;
                Posicion = posicion;
            }
        }

        public void ConsiderarMenor(Vector3 posicion, float puntuacion)
        {
            if (!Valido || puntuacion < Puntuacion)
            {
                Valido = true;
                Puntuacion = puntuacion;
                Posicion = posicion;
            }
        }
    }

    private void Start()
    {
        MRUK.Instance.RegisterSceneLoadedCallback(AlCargar);
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.green;
        foreach (Vector3 punto in _libres)
            Gizmos.DrawSphere(punto + Vector3.up * 0.02f, 0.04f);

        Gizmos.color = Color.red;
        foreach (Vector3 punto in _ocupados)
            Gizmos.DrawSphere(punto + Vector3.up * 0.02f, 0.04f);

        if (_hayHoyo)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawSphere(_hoyo + Vector3.up * 0.08f, 0.08f);
        }

        Gizmos.color = Color.cyan;
        foreach (Vector3 slot in _slots)
            Gizmos.DrawCube(slot + Vector3.up * 0.1f, tamanoDePrueba);

        Gizmos.color = Color.white;
        for (int i = 1; i < _camino.Count; i++)
            Gizmos.DrawLine(_camino[i - 1] + Vector3.up * 0.05f, _camino[i] + Vector3.up * 0.05f);
    }

    /// <summary>Comprueba si un volumen cabe sobre el suelo libre sin interferir con muebles, paredes ni techo.</summary>
    public bool IsFree(Bounds volumen)
    {
        if (_sala == null)
            return false;
        if (volumen.max.y > AlturaTecho() - MargenTecho)
            return false;

        RellenarPuntosBajos(volumen, _puntosBajosBuffer);
        for (int i = 0; i < _puntosBajosBuffer.Length; i++)
        {
            if (!EnAlgunSuelo(_puntosBajosBuffer[i]))
                return false;
        }

        float sueloY = AlturaSuelo(volumen.min.y);

        foreach (MRUKAnchor ancla in _sala.Anchors)
        {
            if (ancla.HasAnyLabel(Muebles))
            {
                for (int i = 0; i < _puntosBajosBuffer.Length; i++)
                {
                    if (ProyectaEnMueble(ancla, _puntosBajosBuffer[i], sueloY, margen))
                        return false;
                }
            }

            if (!ancla.HasAnyLabel(Planos) || ancla.PlaneBoundary2D.Count == 0)
                continue;

            for (int i = 0; i < _puntosBajosBuffer.Length; i++)
            {
                if (ChocaConPlano(ancla, _puntosBajosBuffer[i], margen))
                    return false;
            }
        }

        return true;
    }

    /// <summary>Muestrea la sala y elige la mejor pose libre para colocar el hoyo.</summary>
    public bool GetHolePose(
        float distanciaMinimaHoyo,
        out Pose pose,
        Vector3 lejosDe = default,
        bool priorizarFrente = true)
    {
        pose = default;
        _libres.Clear();
        _ocupados.Clear();
        _hayHoyo = false;

        if (_sala == null || !cabeza)
            return false;

        MuestrearSuelo();
        if (_libres.Count == 0)
            return false;

        Vector3 mejor = ElegirMejorHoyo(distanciaMinimaHoyo, lejosDe, priorizarFrente);
        float distanciaFinal = DistanciaHorizontal(cabeza.position, mejor);
        if (distanciaFinal < distanciaMinimaHoyo)
            Debug.LogWarning($"Hoyo a {distanciaFinal:0.00} m, por debajo de {distanciaMinimaHoyo:0.00} m.");

        _hoyo = mejor;
        _hayHoyo = true;
        pose = new Pose(mejor, MirarEnPlanta(mejor, cabeza.position));
        return true;
    }

    /// <summary>Calcula una posición libre en el suelo cerca del jugador para colocar la bola.</summary>
    public bool GetSpawnPose(out Pose pose, Vector3? haciaObjetivo = null)
    {
        pose = default;
        if (!cabeza || _sala == null)
            return false;

        Vector3 dirPreferida = FrenteHorizontal();
        if (haciaObjetivo.HasValue)
        {
            Vector3 hacia = Vector3.ProjectOnPlane(haciaObjetivo.Value - cabeza.position, Vector3.up);
            if (hacia.sqrMagnitude > 0.01f)
                dirPreferida = hacia.normalized;
        }

        float radioBola = RadioBola();
        if (BuscarSalidaEnArco(dirPreferida, radioBola, out pose))
            return true;

        if (_libres.Count == 0)
        {
            Vector3 fallback = ProyectarAlSuelo(cabeza.position + dirPreferida * DistanciaSalidaFallback);
            pose = CrearPoseBola(fallback, radioBola);
            return true;
        }

        Vector3 elegido = BuscarSalidaEnRejilla(dirPreferida);
        pose = CrearPoseBola(elegido, radioBola);
        return true;
    }

    /// <summary>Construye y guarda internamente el camino sobre la rejilla libre entre dos puntos.</summary>
    public void ConstruirCamino(Vector3 desde, Vector3 hasta)
    {
        _camino.Clear();
        if (_libres.Count == 0)
            return;

        int origen = IndiceCercano(desde);
        int meta = IndiceCercano(hasta);
        if (!BuscarCaminoEnRejilla(origen, meta, _camino))
        {
            _camino.Add(desde);
            _camino.Add(hasta);
        }
    }

    /// <summary>Busca hasta <paramref name="cantidad"/> huecos libres a lo largo del camino construido.</summary>
    public List<Pose> GetSlots(
        int cantidad,
        Vector3 tamano,
        List<Bounds> ocupados = null,
        float desde = 0.4f,
        float lado = 0f)
    {
        var resultado = new List<Pose>();
        if (_camino.Count < 2 || cantidad <= 0)
            return resultado;

        float largo = CalcularLongitudHorizontal(_camino);
        float recorrido = 0f;

        for (int i = 0; i < _camino.Count - 1 && resultado.Count < cantidad; i++)
        {
            Vector3 a = _camino[i];
            Vector3 b = _camino[i + 1];
            Vector3 delta = b - a;
            delta.y = 0f;
            float tramo = delta.magnitude;
            if (tramo < UmbralVectorMinimo)
                continue;

            Vector3 dir = delta / tramo;
            Vector3 lateral = Vector3.Cross(Vector3.up, dir);

            for (float d = 0f; d < tramo && resultado.Count < cantidad; d += PasoMuestreoSlots)
            {
                float distancia = recorrido + d;
                if (distancia < desde || distancia > largo - MargenFinalCaminoSlots)
                    continue;

                Vector3 punto = ProyectarAlSuelo(a + dir * d + lateral * lado);
                Vector3 centro = punto + Vector3.up * (tamano.y * 0.5f);
                Bounds caja = CalcularBoundsOrientados(centro, dir, lateral, tamano);

                if (ocupados != null && ocupados.Exists(o => o.Intersects(caja)))
                    continue;
                if (!IsFree(caja))
                    continue;

                resultado.Add(new Pose(punto, MirarEnPlanta(punto, punto + dir)));
            }

            recorrido += tramo;
        }

        return resultado;
    }

    /// <summary>Calcula una ruta simplificada con línea de visión entre dos puntos del suelo.</summary>
    public void CalcularCamino(Vector3 desde, Vector3 hasta, List<Vector3> destino)
    {
        destino.Clear();
        if (_sala == null)
            return;

        Vector3 inicio = ProyectarAlSuelo(desde);
        Vector3 fin = ProyectarAlSuelo(hasta);

        if (LineaLibre(inicio, fin) || _libres.Count == 0)
        {
            destino.Add(inicio);
            destino.Add(fin);
            return;
        }

        int origen = IndiceCercano(inicio);
        int meta = IndiceCercano(fin);
        if (!BuscarCaminoEnRejilla(origen, meta, _rutaCrudaTemporal))
        {
            destino.Add(inicio);
            destino.Add(fin);
            return;
        }

        _rutaCrudaTemporal[0] = inicio;
        _rutaCrudaTemporal[_rutaCrudaTemporal.Count - 1] = fin;
        SimplificarCamino(_rutaCrudaTemporal, destino);
    }

    /// <summary>Devuelve la altura del techo detectado o un valor por defecto.</summary>
    public float AlturaTechoPublica() => AlturaTecho();

    /// <summary>Actualiza la lista de posiciones mostradas por los gizmos de slots.</summary>
    public void MostrarSlots(List<Pose> poses)
    {
        _slots.Clear();
        foreach (Pose pose in poses)
            _slots.Add(pose.position);
    }

    private void AlCargar()
    {
        if (!cabeza)
        {
            GameObject ojo = GameObject.Find("CenterEyeAnchor");
            if (ojo)
                cabeza = ojo.transform;
        }

        _sala = MRUK.Instance.GetCurrentRoom();
        if (_sala == null && MRUK.Instance.Rooms.Count > 0)
            _sala = MRUK.Instance.Rooms[0];

        if (_sala == null)
        {
            Debug.LogWarning("[PlaySpace] MRUK no cargó ninguna sala (Rooms=0). Revisa Space Setup y permisos en Quest 3.");
            if (partida && partida.cartel)
                partida.cartel.text = "Sin sala MRUK\nHaz Space Setup";
            return;
        }

        if (cabeza)
        {
            GetHolePose(distanciaMinima, out _, cabeza.position);
            ColocarPaloCerca();
        }

        Debug.Log($"[PlaySpace] Sala '{_sala.name}' ({_sala.Anchors.Count} anclas): {_libres.Count} libres, {_ocupados.Count} ocupados.");

        if (_libres.Count == 0 && partida && partida.cartel)
            partida.cartel.text = $"Sin espacio libre\n(0 / {_ocupados.Count})";

        if (cargador)
            cargador.Empezar();
    }

    private void ColocarPaloCerca()
    {
        if (!palo)
        {
            GolpePalo golpe = FindFirstObjectByType<GolpePalo>();
            if (golpe && golpe.transform.parent)
                palo = golpe.transform.parent;
        }

        if (!palo || !cabeza)
            return;

        Vector3 frente = FrenteHorizontal();
        Vector3 derecha = Vector3.Cross(Vector3.up, frente).normalized;
        Vector3 destino = cabeza.position + frente * DistanciaFrentePalo + derecha * DistanciaDerechaPalo;
        float sueloY = AlturaSuelo(0f);

        Vector3 offsetXZ = Vector3.zero;
        BoxCollider caja = palo.GetComponent<BoxCollider>();
        if (caja)
            offsetXZ = new Vector3(caja.center.x, 0f, caja.center.z);

        palo.rotation = Quaternion.identity;
        palo.position = new Vector3(destino.x, sueloY + ElevacionInicialPalo, destino.z) - palo.TransformVector(offsetXZ);
    }

    private void MuestrearSuelo()
    {
        foreach (MRUKAnchor suelo in _sala.FloorAnchors)
        {
            if (!suelo.PlaneRect.HasValue)
                continue;

            Rect rect = suelo.PlaneRect.Value;
            float alturaNivelada = CalcularAlturaNiveladaSuelo(suelo, rect);

            for (float x = rect.xMin; x <= rect.xMax; x += pasoRejilla)
            {
                for (float y = rect.yMin; y <= rect.yMax; y += pasoRejilla)
                {
                    if (!suelo.IsPositionInBoundary(new Vector2(x, y)))
                        continue;

                    Vector3 mundo = suelo.transform.TransformPoint(new Vector3(x, y, 0f));
                    mundo.y = alturaNivelada;

                    var caja = new Bounds(mundo + Vector3.up * (tamanoHoyo.y * 0.5f), tamanoHoyo);
                    if (IsFree(caja))
                        _libres.Add(mundo);
                    else
                        _ocupados.Add(mundo);
                }
            }
        }
    }

    private Vector3 ElegirMejorHoyo(float distanciaMinimaHoyo, Vector3 lejosDe, bool priorizarFrente)
    {
        bool[] mancha = Mancha(IndiceCercano(cabeza.position));
        Vector3 frente = FrenteHorizontal();

        CandidatoPunto lejosDelante = default;
        CandidatoPunto lejos360 = default;
        CandidatoPunto cabezaDelante = default;
        CandidatoPunto cabeza360 = default;

        for (int i = 0; i < _libres.Count; i++)
        {
            if (!mancha[i])
                continue;

            Vector3 mundo = _libres[i];
            Vector3 delta = mundo - cabeza.position;
            delta.y = 0f;
            float desdeCabeza = delta.magnitude;
            bool delante = desdeCabeza > UmbralVectorMinimo &&
                Vector3.Dot(frente, delta / desdeCabeza) > UmbralProductoPuntoFrente;

            cabeza360.ConsiderarMayor(mundo, desdeCabeza);
            if (delante)
                cabezaDelante.ConsiderarMayor(mundo, desdeCabeza);

            if (desdeCabeza < distanciaMinimaHoyo)
                continue;

            float desdeReferencia = DistanciaHorizontal(lejosDe, mundo);
            if (delante)
                lejosDelante.ConsiderarMayor(mundo, desdeReferencia);
            lejos360.ConsiderarMayor(mundo, desdeReferencia);
        }

        if (priorizarFrente)
        {
            if (lejosDelante.Valido) return lejosDelante.Posicion;
            if (lejos360.Valido) return lejos360.Posicion;
            if (cabezaDelante.Valido) return cabezaDelante.Posicion;
            return cabeza360.Posicion;
        }

        return lejos360.Valido ? lejos360.Posicion : cabeza360.Posicion;
    }

    private bool BuscarSalidaEnArco(Vector3 dirPreferida, float radioBola, out Pose pose)
    {
        pose = default;
        Vector3 tamanoBola = new Vector3(radioBola * 2.2f, radioBola * 2f, radioBola * 2.2f);

        foreach (float angulo in AngulosSalida)
        {
            Vector3 dir = Quaternion.Euler(0f, angulo, 0f) * dirPreferida;
            foreach (float dist in DistanciasSalida)
            {
                Vector3 candidato = ProyectarAlSuelo(cabeza.position + dir * dist);
                var caja = new Bounds(candidato + Vector3.up * radioBola, tamanoBola);
                if (IsFree(caja))
                {
                    pose = CrearPoseBola(candidato, radioBola);
                    return true;
                }
            }
        }

        return false;
    }

    private Vector3 BuscarSalidaEnRejilla(Vector3 dirPreferida)
    {
        bool[] mancha = Mancha(IndiceCercano(cabeza.position));
        Vector3 objetivo = cabeza.position + dirPreferida * DistanciaObjetivoSalida;

        CandidatoPunto delante = default;
        CandidatoPunto cualquiera = default;

        for (int i = 0; i < _libres.Count; i++)
        {
            Vector3 punto = _libres[i];
            Vector3 delta = punto - cabeza.position;
            delta.y = 0f;
            float distancia = delta.magnitude;
            if (distancia < DistanciaMinimaSalidaCabeza)
                continue;

            cualquiera.ConsiderarMenor(punto, distancia);

            if (!mancha[i])
                continue;

            float dot = Vector3.Dot(dirPreferida, delta / distancia);
            if (dot > UmbralProductoPuntoFrente)
                delante.ConsiderarMenor(punto, DistanciaHorizontal(objetivo, punto));
        }

        if (delante.Valido) return delante.Posicion;
        if (cualquiera.Valido) return cualquiera.Posicion;
        return _libres[0];
    }

    private bool[] Mancha(int origen)
    {
        var visto = new bool[_libres.Count];
        var cola = new Queue<int>();
        visto[origen] = true;
        cola.Enqueue(origen);

        float alcanceCuadrado = AlcanceVecinoCuadrado();

        while (cola.Count > 0)
        {
            int actual = cola.Dequeue();
            for (int i = 0; i < _libres.Count; i++)
            {
                if (visto[i]) continue;
                if ((_libres[i] - _libres[actual]).sqrMagnitude > alcanceCuadrado) continue;

                visto[i] = true;
                cola.Enqueue(i);
            }
        }

        return visto;
    }

    private bool BuscarCaminoEnRejilla(int origen, int meta, List<Vector3> destino)
    {
        destino.Clear();

        int cantidad = _libres.Count;
        var previo = new int[cantidad];
        var visto = new bool[cantidad];
        var cola = new Queue<int>();

        for (int i = 0; i < cantidad; i++)
            previo[i] = -1;

        cola.Enqueue(origen);
        visto[origen] = true;
        previo[origen] = origen;

        float alcanceCuadrado = AlcanceVecinoCuadrado();

        while (cola.Count > 0)
        {
            int actual = cola.Dequeue();
            if (actual == meta)
                break;

            for (int i = 0; i < cantidad; i++)
            {
                if (visto[i]) continue;
                if ((_libres[i] - _libres[actual]).sqrMagnitude > alcanceCuadrado) continue;

                visto[i] = true;
                previo[i] = actual;
                cola.Enqueue(i);
            }
        }

        if (!visto[meta])
            return false;

        var pila = new Stack<Vector3>();
        for (int i = meta; i != origen; i = previo[i])
            pila.Push(_libres[i]);
        pila.Push(_libres[origen]);

        while (pila.Count > 0)
            destino.Add(pila.Pop());

        return true;
    }

    private void SimplificarCamino(List<Vector3> crudo, List<Vector3> destino)
    {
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

    private bool LineaLibre(Vector3 a, Vector3 b)
    {
        float dist = DistanciaHorizontal(a, b);
        if (dist < DistanciaMinimaLineaLibre)
            return true;

        int pasos = Mathf.Max(2, Mathf.CeilToInt(dist / PasoComprobacionLinea));
        for (int i = 1; i < pasos; i++)
        {
            float t = (float)i / pasos;
            Vector3 p = Vector3.Lerp(a, b, t);
            if (!IsFree(new Bounds(p + Vector3.up * 0.05f, TamanoSondaLinea)))
                return false;
        }

        return true;
    }

    private int IndiceCercano(Vector3 punto)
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

    private float AlcanceVecinoCuadrado()
    {
        float alcance = pasoRejilla * FactorAlcanceRejilla;
        return alcance * alcance;
    }

    private Vector3 FrenteHorizontal()
    {
        Vector3 frente = Vector3.ProjectOnPlane(cabeza.forward, Vector3.up);
        return frente.sqrMagnitude > UmbralVectorMinimo ? frente.normalized : Vector3.forward;
    }

    private float RadioBola()
    {
        if (partida && partida.bola)
        {
            SphereCollider esfera = partida.bola.GetComponent<SphereCollider>();
            if (esfera)
            {
                Vector3 escala = partida.bola.transform.lossyScale;
                float maxEscala = Mathf.Max(Mathf.Abs(escala.x), Mathf.Abs(escala.y), Mathf.Abs(escala.z));
                return esfera.radius * maxEscala;
            }
        }

        return RadioBolaPorDefecto;
    }

    private bool EnAlgunSuelo(Vector3 mundo)
    {
        foreach (MRUKAnchor suelo in _sala.FloorAnchors)
        {
            Vector3 local = suelo.transform.InverseTransformPoint(mundo);
            if (suelo.IsPositionInBoundary(new Vector2(local.x, local.y)))
                return true;
        }

        return false;
    }

    private float AlturaTecho()
    {
        float altura = float.PositiveInfinity;
        foreach (MRUKAnchor techo in _sala.CeilingAnchors)
            altura = Mathf.Min(altura, techo.transform.position.y);
        return float.IsPositiveInfinity(altura) ? AlturaTechoPorDefecto : altura;
    }

    private float AlturaSuelo(float fallback)
    {
        float altura = float.PositiveInfinity;
        foreach (MRUKAnchor suelo in _sala.FloorAnchors)
            altura = Mathf.Min(altura, suelo.transform.position.y);
        return float.IsPositiveInfinity(altura) ? fallback : altura;
    }

    private Vector3 ProyectarAlSuelo(Vector3 mundo)
    {
        Vector3 elegido = mundo;
        float mejor = float.MaxValue;

        foreach (MRUKAnchor suelo in _sala.FloorAnchors)
        {
            Vector3 local = suelo.transform.InverseTransformPoint(mundo);
            Vector3 enPlano = suelo.transform.TransformPoint(new Vector3(local.x, local.y, 0f));
            if (suelo.PlaneRect.HasValue)
                enPlano.y = CalcularAlturaNiveladaSuelo(suelo, suelo.PlaneRect.Value);

            float distancia = (enPlano - mundo).sqrMagnitude;
            if (distancia < mejor)
            {
                mejor = distancia;
                elegido = enPlano;
            }
        }

        return elegido;
    }

    private static float CalcularAlturaNiveladaSuelo(MRUKAnchor suelo, Rect rect)
    {
        return suelo.transform.TransformPoint(new Vector3(rect.center.x, rect.center.y, 0f)).y;
    }

    private static Pose CrearPoseBola(Vector3 puntoSuelo, float radioBola)
    {
        return new Pose(puntoSuelo + Vector3.up * (radioBola + ElevacionSalidaBola), Quaternion.identity);
    }

    private static bool ChocaConPlano(MRUKAnchor ancla, Vector3 punto, float margenPlano)
    {
        Vector3 local = ancla.transform.InverseTransformPoint(punto);
        return Mathf.Abs(local.z) <= margenPlano &&
            ancla.IsPositionInBoundary(new Vector2(local.x, local.y));
    }

    private static bool ProyectaEnMueble(MRUKAnchor ancla, Vector3 punto, float sueloY, float margenExtra)
    {
        Vector3 origenMundo = new Vector3(punto.x, sueloY - DesfaseRayoBajoSuelo, punto.z);
        Vector3 p0 = ancla.transform.InverseTransformPoint(origenMundo);
        Vector3 p1 = ancla.transform.InverseTransformPoint(origenMundo + Vector3.up);
        Vector3 delta = p1 - p0;
        float len = delta.magnitude;
        if (len < 1e-5f)
            return false;

        Vector3 dirLocal = delta / len;

        if (ancla.VolumeBounds.HasValue)
            return ProyectaEnVolumenMueble(ancla, ancla.VolumeBounds.Value, p0, dirLocal, sueloY, margenExtra);

        if (ancla.PlaneRect.HasValue)
            return ProyectaEnPlanoMueble(ancla, ancla.PlaneRect.Value, punto, p0, dirLocal, sueloY, margenExtra);

        return false;
    }

    private static bool ProyectaEnVolumenMueble(
        MRUKAnchor ancla,
        Bounds volumen,
        Vector3 p0,
        Vector3 dirLocal,
        float sueloY,
        float margenExtra)
    {
        volumen.Expand(margenExtra * 2f);
        var rayo = new Ray(p0, dirLocal);
        if (!volumen.IntersectRay(rayo, out float dist))
            return false;

        Vector3 impactoMundo = ancla.transform.TransformPoint(rayo.GetPoint(dist));
        return impactoMundo.y <= sueloY + AlturaMaximaMueble;
    }

    private static bool ProyectaEnPlanoMueble(
        MRUKAnchor ancla,
        Rect rect,
        Vector3 punto,
        Vector3 p0,
        Vector3 dirLocal,
        float sueloY,
        float margenExtra)
    {
        if (Mathf.Abs(dirLocal.z) > UmbralNormalPlanoMueble)
        {
            float t = -p0.z / dirLocal.z;
            if (t < 0f)
                return false;

            Vector3 hit = p0 + dirLocal * t;
            bool dentroRect = hit.x >= rect.xMin - margenExtra && hit.x <= rect.xMax + margenExtra &&
                hit.y >= rect.yMin - margenExtra && hit.y <= rect.yMax + margenExtra;
            if (!dentroRect)
                return false;

            Vector3 hitMundo = ancla.transform.TransformPoint(hit);
            return hitMundo.y <= sueloY + AlturaMaximaMueble;
        }

        Vector3 local = ancla.transform.InverseTransformPoint(punto);
        return Mathf.Abs(local.z) <= margenExtra &&
            local.x >= rect.xMin - margenExtra && local.x <= rect.xMax + margenExtra;
    }

    private static Bounds CalcularBoundsOrientados(Vector3 centro, Vector3 dir, Vector3 lateral, Vector3 tamano)
    {
        Vector3 mediaLargo = dir * (tamano.z * 0.5f);
        Vector3 mediaAncho = lateral * (tamano.x * 0.5f);
        Vector3 mediaAlto = Vector3.up * (tamano.y * 0.5f);

        Vector3 extensiones = new Vector3(
            Mathf.Abs(mediaLargo.x) + Mathf.Abs(mediaAncho.x) + Mathf.Abs(mediaAlto.x),
            Mathf.Abs(mediaLargo.y) + Mathf.Abs(mediaAncho.y) + Mathf.Abs(mediaAlto.y),
            Mathf.Abs(mediaLargo.z) + Mathf.Abs(mediaAncho.z) + Mathf.Abs(mediaAlto.z));

        return new Bounds(centro, extensiones * 2f);
    }

    private static void RellenarPuntosBajos(Bounds volumen, Vector3[] destino)
    {
        Vector3 min = volumen.min;
        Vector3 max = volumen.max;
        float y = min.y;

        destino[0] = new Vector3(min.x, y, min.z);
        destino[1] = new Vector3(min.x, y, max.z);
        destino[2] = new Vector3(max.x, y, min.z);
        destino[3] = new Vector3(max.x, y, max.z);
        destino[4] = new Vector3(volumen.center.x, y, volumen.center.z);
    }

    private static float CalcularLongitudHorizontal(List<Vector3> puntos)
    {
        float largo = 0f;
        for (int i = 1; i < puntos.Count; i++)
            largo += DistanciaHorizontal(puntos[i - 1], puntos[i]);
        return largo;
    }

    private static float DistanciaHorizontal(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    private static Quaternion MirarEnPlanta(Vector3 desde, Vector3 hacia)
    {
        Vector3 plano = Vector3.ProjectOnPlane(hacia - desde, Vector3.up);
        if (plano.sqrMagnitude < UmbralVectorMinimo)
            plano = Vector3.forward;
        return Quaternion.LookRotation(plano.normalized, Vector3.up);
    }
}
