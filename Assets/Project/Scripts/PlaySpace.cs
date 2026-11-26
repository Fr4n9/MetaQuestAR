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
    public int slotsDePrueba = 2;
    public Vector3 tamanoDePrueba = new Vector3(0.8f, 0.25f, 0.15f);
    public Partida partida;
    public CargadorNiveles cargador;
    public Transform palo;

    MRUKRoom _sala;
    bool _hayHoyo;
    Vector3 _hoyo;
    readonly List<Vector3> _libres = new();
    readonly List<Vector3> _ocupados = new();
    readonly List<Vector3> _slots = new();
    readonly List<Vector3> _camino = new();
    public bool TieneHoyo => _hayHoyo;
    public Pose PoseHoyo => new Pose(_hoyo, MirarEnPlanta(_hoyo, cabeza.position));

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
        MRUK.Instance.RegisterSceneLoadedCallback(AlCargar);
    }

    void AlCargar()
    {
        if (!cabeza)
        {
            var ojo = GameObject.Find("CenterEyeAnchor");
            if (ojo) cabeza = ojo.transform;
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

        if (cargador) cargador.Empezar();
    }

    void ColocarPaloCerca()
    {
        if (!palo)
        {
            var golpe = FindFirstObjectByType<GolpePalo>();
            if (golpe && golpe.transform.parent)
                palo = golpe.transform.parent;
        }
        if (!palo || !cabeza) return;

        Vector3 frente = FrenteHorizontal();
        Vector3 derecha = Vector3.Cross(Vector3.up, frente).normalized;
        Vector3 destino = cabeza.position + frente * 0.55f + derecha * 0.35f;
        float sueloY = AlturaSuelo(0f);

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
        _libres.Clear();
        _ocupados.Clear();
        _hayHoyo = false;
        if (_sala == null || !cabeza) return false;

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
                    var caja = new Bounds(mundo + Vector3.up * (tamanoHoyo.y * 0.5f), tamanoHoyo);
                    if (IsFree(caja))
                        _libres.Add(mundo);
                    else
                        _ocupados.Add(mundo);
                }
            }
        }

        if (_libres.Count == 0) return false;

        var mancha = Mancha(IndiceCercano(cabeza.position));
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
        _hayHoyo = true;
        pose = new Pose(mejor, MirarEnPlanta(mejor, cabeza.position));
        return true;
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

        var mancha = Mancha(IndiceCercano(cabeza.position));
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

    public void ConstruirCamino(Vector3 desde, Vector3 hasta)
    {
        _camino.Clear();
        if (_libres.Count == 0) return;

        int origen = IndiceCercano(desde);
        int meta = IndiceCercano(hasta);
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
            _camino.Add(desde);
            _camino.Add(hasta);
            return;
        }

        var pila = new Stack<Vector3>();
        for (int i = meta; i != origen; i = previo[i])
            pila.Push(_libres[i]);
        pila.Push(_libres[origen]);
        while (pila.Count > 0)
            _camino.Add(pila.Pop());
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

    public List<Pose> GetSlots(int cantidad, Vector3 tamano, List<Bounds> ocupados = null, float desde = 0.4f, float lado = 0f)
    {
        var resultado = new List<Pose>();
        if (_camino.Count < 2 || cantidad <= 0) return resultado;

        float recorrido = 0f;
        float largo = 0f;
        for (int i = 1; i < _camino.Count; i++)
            largo += DistanciaHorizontal(_camino[i - 1], _camino[i]);

        for (int i = 0; i < _camino.Count - 1 && resultado.Count < cantidad; i++)
        {
            Vector3 a = _camino[i];
            Vector3 b = _camino[i + 1];
            Vector3 delta = b - a;
            delta.y = 0f;
            float tramo = delta.magnitude;
            if (tramo < 0.001f) continue;

            Vector3 dir = delta / tramo;
            Vector3 lateral = Vector3.Cross(Vector3.up, dir);
            for (float d = 0f; d < tramo && resultado.Count < cantidad; d += 0.3f)
            {
                float distancia = recorrido + d;
                if (distancia < desde || distancia > largo - 0.4f) continue;

                Vector3 punto = ProyectarAlSuelo(a + dir * d + lateral * lado);
                Vector3 centro = punto + Vector3.up * (tamano.y * 0.5f);
                var caja = new Bounds(centro, Vector3.zero);
                Vector3 mediaLargo = dir * (tamano.z * 0.5f);
                Vector3 mediaAncho = lateral * (tamano.x * 0.5f);
                Vector3 mediaAlto = Vector3.up * (tamano.y * 0.5f);
                caja.Encapsulate(centro + mediaLargo + mediaAncho + mediaAlto);
                caja.Encapsulate(centro + mediaLargo - mediaAncho + mediaAlto);
                caja.Encapsulate(centro - mediaLargo + mediaAncho + mediaAlto);
                caja.Encapsulate(centro - mediaLargo - mediaAncho + mediaAlto);
                caja.Encapsulate(centro + mediaLargo + mediaAncho - mediaAlto);
                caja.Encapsulate(centro + mediaLargo - mediaAncho - mediaAlto);
                caja.Encapsulate(centro - mediaLargo + mediaAncho - mediaAlto);
                caja.Encapsulate(centro - mediaLargo - mediaAncho - mediaAlto);
                if (ocupados != null && ocupados.Exists(o => o.Intersects(caja))) continue;
                if (!IsFree(caja)) continue;

                resultado.Add(new Pose(punto, MirarEnPlanta(punto, punto + dir)));
            }

            recorrido += tramo;
        }

        return resultado;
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

    public void MostrarSlots(List<Pose> poses)
    {
        _slots.Clear();
        foreach (var pose in poses) _slots.Add(pose.position);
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
        Gizmos.color = Color.cyan;
        foreach (var slot in _slots) Gizmos.DrawCube(slot + Vector3.up * 0.1f, tamanoDePrueba);
        Gizmos.color = Color.white;
        for (int i = 1; i < _camino.Count; i++)
            Gizmos.DrawLine(_camino[i - 1] + Vector3.up * 0.05f, _camino[i] + Vector3.up * 0.05f);
    }
}