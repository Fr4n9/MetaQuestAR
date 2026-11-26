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


    MRUKRoom _sala;
    bool _hayHoyo;
    Vector3 _hoyo;
    GameObject _marcador;
    readonly List<Vector3> _libres = new();
    readonly List<Vector3> _ocupados = new();
    readonly List<Vector3> _slots = new();
    public bool TieneHoyo => _hayHoyo;
    public Pose PoseHoyo => new Pose(_hoyo, MirarEnPlanta(_hoyo, cabeza.position));

    static readonly MRUKAnchor.SceneLabels Volumenes =
        MRUKAnchor.SceneLabels.WALL_FACE | MRUKAnchor.SceneLabels.INNER_WALL_FACE |
        MRUKAnchor.SceneLabels.INVISIBLE_WALL_FACE | MRUKAnchor.SceneLabels.TABLE |
        MRUKAnchor.SceneLabels.COUCH | MRUKAnchor.SceneLabels.BED |
        MRUKAnchor.SceneLabels.STORAGE;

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
        _sala = MRUK.Instance.Rooms.Count > 0 ? MRUK.Instance.Rooms[0] : null;
        if (GetHolePose(distanciaMinima, out Pose hoyo))
            MostrarHoyo(hoyo.position);
        _slots.Clear();
        foreach (var slot in GetSlots(slotsDePrueba, tamanoDePrueba))
            _slots.Add(slot.position);

        if (cargador) cargador.Empezar();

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

        foreach (var ancla in _sala.Anchors)
        {
            if (ancla.VolumeBounds.HasValue && ancla.HasAnyLabel(Volumenes))
            {
                if (BoundsMundo(ancla, margen).Intersects(volumen))
                    return false;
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

    public bool GetHolePose(float distanciaMinimaHoyo, out Pose pose, Vector3 lejosDe = default)
    {
        pose = default;
        _libres.Clear();
        _ocupados.Clear();
        _hayHoyo = false;
        if (_sala == null || !cabeza) return false;

        float mejorDistancia = -1f;
        Vector3 mejor = Vector3.zero;

        foreach (var suelo in _sala.FloorAnchors)
        {
            if (!suelo.PlaneRect.HasValue) continue;
            var rect = suelo.PlaneRect.Value;

            for (float x = rect.xMin; x <= rect.xMax; x += pasoRejilla)
            {
                for (float y = rect.yMin; y <= rect.yMax; y += pasoRejilla)
                {
                    if (!suelo.IsPositionInBoundary(new Vector2(x, y))) continue;

                    Vector3 mundo = suelo.transform.TransformPoint(new Vector3(x, y, 0f));
                    var caja = new Bounds(mundo + Vector3.up * (tamanoHoyo.y * 0.5f), tamanoHoyo);
                    if (IsFree(caja))
                    {
                        _libres.Add(mundo);
                        float distancia = DistanciaHorizontal(cabeza.position, mundo);
                        if (distancia > mejorDistancia)
                        {
                            mejorDistancia = distancia;
                            mejor = mundo;
                        }
                    }
                    else
                    {
                        _ocupados.Add(mundo);
                    }
                }
            }
        }

        if (mejorDistancia < 0f) return false;
        if (mejorDistancia < distanciaMinimaHoyo)
            Debug.LogWarning($"Hoyo a {mejorDistancia:0.00} m, por debajo de {distanciaMinimaHoyo:0.00} m.");

        _hoyo = mejor;
        _hayHoyo = true;
        pose = new Pose(mejor, MirarEnPlanta(mejor, cabeza.position));
        return true;
    }

    public bool GetSpawnPose(out Pose pose)
    {
        pose = default;
        if (!cabeza || _libres.Count == 0) return false;

        float mejor = float.MaxValue;
        Vector3 elegido = _libres[0];
        foreach (var punto in _libres)
        {
            float distancia = DistanciaHorizontal(cabeza.position, punto);
            if (distancia < 0.35f) continue;
            if (distancia < mejor)
            {
                mejor = distancia;
                elegido = punto;
            }
        }

        pose = new Pose(elegido + Vector3.up * 0.02f, Quaternion.identity);
        return true;
    }

    public List<Pose> GetSlots(int cantidad, Vector3 tamano)
    {
        var resultado = new List<Pose>();
        if (!_hayHoyo || !cabeza || cantidad <= 0) return resultado;

        Vector3 origen = ProyectarAlSuelo(cabeza.position);
        Vector3 recorrido = _hoyo - origen;
        recorrido.y = 0f;
        float largo = recorrido.magnitude;
        if (largo < 0.5f) return resultado;

        Vector3 adelante = recorrido / largo;
        Vector3 lateral = Vector3.Cross(Vector3.up, adelante);
        float[] lados = { 0f, 0.4f, -0.4f, 0.8f, -0.8f };

        for (float distancia = 0.4f; distancia < largo - 0.4f && resultado.Count < cantidad; distancia += 0.3f)
        {
            foreach (float lado in lados)
            {
                if (resultado.Count >= cantidad) break;

                Vector3 punto = ProyectarAlSuelo(origen + adelante * distancia + lateral * lado);
                var caja = new Bounds(punto + Vector3.up * (tamano.y * 0.5f), tamano);
                if (!IsFree(caja)) continue;

                bool separado = true;
                foreach (var ya in resultado)
                {
                    if (Vector3.Distance(ya.position, punto) < Mathf.Max(tamano.x, tamano.z))
                        separado = false;
                }
                if (!separado) continue;

                resultado.Add(new Pose(punto, MirarEnPlanta(punto, _hoyo)));
            }
        }

        return resultado;
    }

    void MostrarHoyo(Vector3 posicion)
    {
        if (!_marcador)
        {
            _marcador = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _marcador.name = "MarcadorHoyo";
            Destroy(_marcador.GetComponent<Collider>());
            _marcador.transform.localScale = Vector3.one * 0.12f;
        }

        _marcador.transform.position = posicion + Vector3.up * 0.06f;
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
            float distancia = (enPlano - mundo).sqrMagnitude;
            if (distancia < mejor)
            {
                mejor = distancia;
                elegido = enPlano;
            }
        }
        return elegido;
    }

    static Bounds BoundsMundo(MRUKAnchor ancla, float margenExtra)
    {
        var local = ancla.VolumeBounds.Value;
        var mundo = new Bounds(ancla.transform.TransformPoint(local.center), Vector3.zero);
        Vector3 e = local.extents;
        for (int i = 0; i < 8; i++)
        {
            var esquina = local.center + new Vector3(
                (i & 1) == 0 ? -e.x : e.x,
                (i & 2) == 0 ? -e.y : e.y,
                (i & 4) == 0 ? -e.z : e.z);
            mundo.Encapsulate(ancla.transform.TransformPoint(esquina));
        }
        mundo.Expand(margenExtra * 2f);
        return mundo;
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
    }
}