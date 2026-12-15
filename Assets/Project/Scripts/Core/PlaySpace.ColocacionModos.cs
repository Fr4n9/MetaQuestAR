using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using UnityEngine;

/// <summary>
/// Muestreo de superficies MRUK para dianas de Tenis, orígenes 360° de Defensa MR,
/// detección de aberturas y helpers de proyección sobre suelo, techo y muebles.
/// </summary>
public partial class PlaySpace
{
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

    static Quaternion MirarEnPlanta(Vector3 desde, Vector3 hacia)
    {
        Vector3 plano = Vector3.ProjectOnPlane(hacia - desde, Vector3.up);
        if (plano.sqrMagnitude < 0.001f) plano = Vector3.forward;
        return Quaternion.LookRotation(plano.normalized, Vector3.up);
    }
}
