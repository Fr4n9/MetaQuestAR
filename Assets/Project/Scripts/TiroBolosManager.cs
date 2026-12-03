using System;
using System.Collections;
using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using Oculus.Interaction;
using UnityEngine;
using UnityEngine.InputSystem;

public class TiroBolosManager : MonoBehaviour
{
    const int MaxBolosOleada = 6;
    const float RadioBola = 0.095f;
    const float AlturaSoporte = 0.66f;

    struct PuntoObjetivo
    {
        public Vector3 posicion;
        public Vector3 normal;
        public BoloBolera.TipoBolo tipo;
        public SuperficieEscaneadaMR superficie;
    }

    [Header("Referencias")]
    public PlaySpace espacio;
    public Partida partida;
    public ControladorMeshesMR controladorMeshes;
    public GameObject bolaBoleraPrefab;

    [Header("Configuración Tiro al Bolo")]
    public float separacionMinimaBolos = 0.55f;
    public float distanciaMinObjetivo = 1.15f;
    public float distanciaMaxObjetivo = 4.2f;

    GameObject _soporteBola;
    BolaBolera _bola;
    Grabbable _agarreBola;
    readonly List<BoloBolera> _bolos = new();
    readonly List<GameObject> _plataformasFallback = new();

    Material _matSoporte;
    Material _matAroSoporte;

    bool _activo;
    bool _enPausa;
    bool _esperandoOleada;
    int _oleada = 1;
    int _derribadosOleada;
    int _totalOleada;
    int _puntosTotales;
    int _bolasLanzadas;
    float _alturaSuelo;
    float _instanteLanzamiento = -10f;
    bool _bolaEnVuelo;
    Vector3 _posSoporteMundo;
    Quaternion _rotSoporteMundo = Quaternion.identity;
    string _mensajeEstado = "";

    public bool Activo => _activo;
    public int Oleada => _oleada;
    public int DerribadosOleada => _derribadosOleada;
    public int TotalOleada => _totalOleada;
    public int PuntosTotales => _puntosTotales;
    public int BolasLanzadas => _bolasLanzadas;
    public string MensajeEstado => _mensajeEstado;
    public Grabbable AgarreBola => _agarreBola;

    public event Action OnEstadoTiroBolosCambiado;

    void Awake()
    {
        if (!espacio) espacio = GetComponent<PlaySpace>();
        if (!espacio) espacio = FindFirstObjectByType<PlaySpace>();
        if (!controladorMeshes) controladorMeshes = GetComponent<ControladorMeshesMR>();
        if (!controladorMeshes) controladorMeshes = FindFirstObjectByType<ControladorMeshesMR>();
        if (!partida && espacio) partida = espacio.partida;
        if (!partida) partida = FindFirstObjectByType<Partida>();
    }

    void OnDestroy()
    {
        if (_bola)
        {
            _bola.OnLanzada -= AlLanzarBola;
            _bola.OnColisionFisica -= AlColisionarBola;
            Destroy(_bola.gameObject);
        }
        LimpiarBolos();
        if (_soporteBola) Destroy(_soporteBola);
        if (_matSoporte) Destroy(_matSoporte);
        if (_matAroSoporte) Destroy(_matAroSoporte);
    }

    public void Activar()
    {
        StopAllCoroutines();
        _activo = true;
        _esperandoOleada = false;
        _bolaEnVuelo = false;

        AsegurarSoporteYBola();
        ReiniciarEstadisticas();
        PosicionarSoporteEnSuelo();
        GenerarOleada();
        ColocarBolaEnSoporte();

        if (_soporteBola) _soporteBola.SetActive(true);
        if (_bola) _bola.gameObject.SetActive(true);

        _mensajeEstado = "Lanza la bola a los bolos en paredes, techo y muebles";
        OnEstadoTiroBolosCambiado?.Invoke();
    }

    public void Desactivar()
    {
        StopAllCoroutines();
        _activo = false;
        _esperandoOleada = false;
        _bolaEnVuelo = false;

        if (_soporteBola) _soporteBola.SetActive(false);
        if (_bola) _bola.gameObject.SetActive(false);
        for (int i = 0; i < _bolos.Count; i++)
        {
            if (_bolos[i]) _bolos[i].gameObject.SetActive(false);
        }
        LimpiarPlataformasFallback();

        OnEstadoTiroBolosCambiado?.Invoke();
    }

    public void EstablecerPausa(bool pausado)
    {
        _enPausa = pausado;
        OnEstadoTiroBolosCambiado?.Invoke();
    }

    public void Reiniciar()
    {
        if (!_activo) return;
        StopAllCoroutines();
        _esperandoOleada = false;
        _bolaEnVuelo = false;
        ReiniciarEstadisticas();
        PosicionarSoporteEnSuelo();
        GenerarOleada();
        ColocarBolaEnSoporte();
        _mensajeEstado = "Tiro al Bolo reiniciado · Oleada 1";
        OnEstadoTiroBolosCambiado?.Invoke();
    }

    public void RecolocarDelanteJugador()
    {
        if (!_activo) return;
        StopAllCoroutines();
        _esperandoOleada = false;
        _bolaEnVuelo = false;
        PosicionarSoporteEnSuelo();
        GenerarOleada();
        ColocarBolaEnSoporte();
        _mensajeEstado = "Soporte y bolos recolocados en tu sala";
        OnEstadoTiroBolosCambiado?.Invoke();
    }

    void ReiniciarEstadisticas()
    {
        _oleada = 1;
        _derribadosOleada = 0;
        _totalOleada = 0;
        _puntosTotales = 0;
        _bolasLanzadas = 0;
    }

    void AsegurarSoporteYBola()
    {
        if (!_matSoporte) _matSoporte = CrearMaterial(new Color(0.20f, 0.24f, 0.30f, 1f), 0.45f);
        if (!_matAroSoporte) _matAroSoporte = CrearMaterial(new Color(0.14f, 0.62f, 0.88f, 1f), 0.55f);

        if (!_soporteBola)
        {
            _soporteBola = new GameObject("SoporteBolaTiro");
            CrearParte(_soporteBola.transform, PrimitiveType.Cylinder, "Base",
                new Vector3(0f, 0.015f, 0f), Quaternion.identity,
                new Vector3(0.24f, 0.015f, 0.24f), _matSoporte);
            CrearParte(_soporteBola.transform, PrimitiveType.Cylinder, "Mastil",
                new Vector3(0f, AlturaSoporte * 0.5f, 0f), Quaternion.identity,
                new Vector3(0.055f, AlturaSoporte * 0.5f, 0.055f), _matSoporte);
            CrearParte(_soporteBola.transform, PrimitiveType.Cylinder, "Cuna",
                new Vector3(0f, AlturaSoporte - 0.015f, 0f), Quaternion.identity,
                new Vector3(0.155f, 0.015f, 0.155f), _matAroSoporte);
        }

        if (!_bola && bolaBoleraPrefab)
        {
            var go = Instantiate(bolaBoleraPrefab);
            go.name = "BolaTiroBolos";
            _bola = go.GetComponent<BolaBolera>();
            _agarreBola = go.GetComponent<Grabbable>();
            if (_bola)
            {
                _bola.asistenciaDireccion = 0f;
                _bola.multiplicadorLanzamiento = 1.62f;
                _bola.velocidadMaxima = 11.5f;
                _bola.OnLanzada += AlLanzarBola;
                _bola.OnColisionFisica += AlColisionarBola;
            }
        }
    }

    void PosicionarSoporteEnSuelo()
    {
        if (!_soporteBola) return;

        Vector3 frente = Vector3.forward;
        Vector3 cabezaPos = Vector3.up * 1.4f;
        if (espacio && espacio.cabeza)
        {
            cabezaPos = espacio.cabeza.position;
            frente = Vector3.ProjectOnPlane(espacio.cabeza.forward, Vector3.up);
            if (frente.sqrMagnitude < 0.001f) frente = Vector3.forward;
            frente.Normalize();
        }

        Vector3 derecha = Vector3.Cross(Vector3.up, frente).normalized;
        Vector3 suelo = cabezaPos + frente * 0.44f + derecha * 0.34f;
        if (espacio) suelo = espacio.ProyectarAlSueloPublico(suelo);
        if (Mathf.Abs(suelo.y - cabezaPos.y) < 0.05f)
            suelo.y -= 1.4f;

        _alturaSuelo = suelo.y;
        Quaternion rot = Quaternion.LookRotation(frente, Vector3.up);
        _soporteBola.transform.SetPositionAndRotation(suelo, rot);
        _posSoporteMundo = suelo + Vector3.up * (AlturaSoporte + RadioBola);
        _rotSoporteMundo = rot;
    }

    void ColocarBolaEnSoporte()
    {
        if (!_bola) return;
        _bolaEnVuelo = false;
        _bola.ColocarEnSoporte(_posSoporteMundo, _rotSoporteMundo);
    }

    void GenerarOleada()
    {
        LimpiarPlataformasFallback();
        var objetivos = RecopilarPuntosEnMeshes();

        if (objetivos.Count == 0)
            GenerarObjetivosFallback(objetivos);

        int cantidad = Mathf.Min(MaxBolosOleada, objetivos.Count);
        AsegurarCantidadBolos(cantidad);

        _derribadosOleada = 0;
        _totalOleada = cantidad;

        for (int i = 0; i < _bolos.Count; i++)
        {
            if (i < cantidad)
            {
                var obj = objetivos[i];
                _bolos[i].ColocarEnSuperficie(obj.posicion, obj.normal, obj.tipo, obj.superficie);
            }
            else
            {
                _bolos[i].gameObject.SetActive(false);
            }
        }
    }

    List<PuntoObjetivo> RecopilarPuntosEnMeshes()
    {
        var candidatosMuebles = new List<PuntoObjetivo>();
        var candidatosParedes = new List<PuntoObjetivo>();
        var candidatosTecho = new List<PuntoObjetivo>();

        if (controladorMeshes)
        {
            if (controladorMeshes.Superficies.Count == 0)
                controladorMeshes.RefrescarSuperficies();

            var lista = controladorMeshes.Superficies;
            float techoY = espacio ? espacio.AlturaTechoPublica() : (_alturaSuelo + 2.4f);

            for (int i = 0; i < lista.Count; i++)
            {
                var sup = lista[i];
                if (!sup || !sup.Ancla) continue;
                var ancla = sup.Ancla;

                if (sup.Tiene(MRUKAnchor.SceneLabels.TABLE | MRUKAnchor.SceneLabels.STORAGE |
                              MRUKAnchor.SceneLabels.COUCH | MRUKAnchor.SceneLabels.BED | MRUKAnchor.SceneLabels.OTHER))
                {
                    AgregarPuntosMueble(sup, ancla, techoY, candidatosMuebles);
                }
                else if (sup.Tiene(MRUKAnchor.SceneLabels.WALL_FACE | MRUKAnchor.SceneLabels.INNER_WALL_FACE))
                {
                    AgregarPuntosPared(sup, ancla, techoY, candidatosParedes);
                }
                else if (sup.Tiene(MRUKAnchor.SceneLabels.CEILING))
                {
                    AgregarPuntosTecho(sup, ancla, candidatosTecho);
                }
            }
        }

        Barajar(candidatosMuebles);
        Barajar(candidatosParedes);
        Barajar(candidatosTecho);

        var elegidos = new List<PuntoObjetivo>();
        // Reparte primero por categorías distintas para garantizar variedad entre muebles, paredes y techo
        SeleccionarSeparado(candidatosMuebles, elegidos, 2);
        SeleccionarSeparado(candidatosParedes, elegidos, 3);
        SeleccionarSeparado(candidatosTecho, elegidos, 1);

        // Rellena huecos restantes hasta MaxBolosOleada si faltó alguna categoría
        SeleccionarSeparado(candidatosParedes, elegidos, MaxBolosOleada - elegidos.Count);
        SeleccionarSeparado(candidatosMuebles, elegidos, MaxBolosOleada - elegidos.Count);
        SeleccionarSeparado(candidatosTecho, elegidos, MaxBolosOleada - elegidos.Count);

        return elegidos;
    }

    void AgregarPuntosMueble(SuperficieEscaneadaMR sup, MRUKAnchor ancla, float techoY, List<PuntoObjetivo> destino)
    {
        if (ancla.VolumeBounds.HasValue)
        {
            Bounds b = ancla.VolumeBounds.Value;
            float minDim = Mathf.Min(b.size.x, b.size.z);
            if (minDim < 0.08f) return;

            bool estrechaOAlta = minDim < 0.40f || b.size.y >= 0.75f;
            var tipo = estrechaOAlta ? BoloBolera.TipoBolo.Bonus : BoloBolera.TipoBolo.Normal;

            float[] offsets = { -0.25f, 0f, 0.25f };
            for (int ix = 0; ix < offsets.Length; ix++)
            {
                for (int iz = 0; iz < offsets.Length; iz++)
                {
                    Vector3 local = new Vector3(
                        b.center.x + b.size.x * offsets[ix],
                        b.max.y + 0.004f,
                        b.center.z + b.size.z * offsets[iz]);
                    Vector3 mundo = ancla.transform.TransformPoint(local);
                    if (mundo.y < _alturaSuelo + 0.16f || mundo.y > techoY - 0.35f) continue;
                    if (!EnRangoHorizontalJugador(mundo)) continue;

                    destino.Add(new PuntoObjetivo
                    {
                        posicion = mundo,
                        normal = Vector3.up,
                        tipo = tipo,
                        superficie = sup
                    });
                }
            }
            return;
        }

        if (ancla.PlaneRect.HasValue && Vector3.Dot(ancla.transform.forward, Vector3.up) > 0.7f)
        {
            Rect rect = ancla.PlaneRect.Value;
            Vector3 mundo = ancla.transform.TransformPoint(new Vector3(rect.center.x, rect.center.y, 0.005f));
            if (mundo.y >= _alturaSuelo + 0.16f && mundo.y <= techoY - 0.35f && EnRangoHorizontalJugador(mundo))
            {
                destino.Add(new PuntoObjetivo
                {
                    posicion = mundo,
                    normal = Vector3.up,
                    tipo = Mathf.Min(rect.width, rect.height) < 0.45f ? BoloBolera.TipoBolo.Bonus : BoloBolera.TipoBolo.Normal,
                    superficie = sup
                });
            }
        }
    }

    void AgregarPuntosPared(SuperficieEscaneadaMR sup, MRUKAnchor ancla, float techoY, List<PuntoObjetivo> destino)
    {
        if (!ancla.PlaneRect.HasValue) return;

        Rect rect = ancla.PlaneRect.Value;
        float minY = Mathf.Max(rect.yMin + 0.22f, _alturaSuelo + 0.85f - ancla.transform.position.y);
        float maxY = Mathf.Min(rect.yMax - 0.22f, techoY - 0.40f - ancla.transform.position.y);
        if (maxY < rect.yMin + 0.25f)
        {
            minY = rect.yMin + 0.22f;
            maxY = rect.yMax - 0.22f;
        }

        for (int i = 0; i < 4; i++)
        {
            float rx = Mathf.Lerp(rect.xMin + 0.22f, rect.xMax - 0.22f, (i + 0.5f) / 4f);
            float ry = Mathf.Lerp(minY, maxY, (i % 2 == 0) ? 0.35f : 0.70f);
            if (!ancla.IsPositionInBoundary(new Vector2(rx, ry))) continue;

            Vector3 mundo = ancla.transform.TransformPoint(new Vector3(rx, ry, 0.01f));
            if (mundo.y < _alturaSuelo + 0.70f || mundo.y > techoY - 0.35f) continue;
            if (!EnRangoHorizontalJugador(mundo)) continue;

            // La normal debe apuntar hacia el jugador
            Vector3 normal = ancla.transform.forward;
            if (espacio && espacio.cabeza && Vector3.Dot(normal, espacio.cabeza.position - mundo) < 0f)
                normal = -normal;

            destino.Add(new PuntoObjetivo
            {
                posicion = mundo + normal * 0.015f,
                normal = normal,
                tipo = BoloBolera.TipoBolo.Magnetico,
                superficie = sup
            });
        }
    }

    void AgregarPuntosTecho(SuperficieEscaneadaMR sup, MRUKAnchor ancla, List<PuntoObjetivo> destino)
    {
        if (!ancla.PlaneRect.HasValue) return;
        Rect rect = ancla.PlaneRect.Value;

        for (int i = 0; i < 5; i++)
        {
            float rx = Mathf.Lerp(rect.xMin + 0.3f, rect.xMax - 0.3f, (i % 3 + 0.5f) / 3f);
            float ry = Mathf.Lerp(rect.yMin + 0.3f, rect.yMax - 0.3f, (i / 3 + 0.5f) / 2f);
            if (!ancla.IsPositionInBoundary(new Vector2(rx, ry))) continue;

            Vector3 mundo = ancla.transform.TransformPoint(new Vector3(rx, ry, 0.01f));
            if (!EnRangoHorizontalJugador(mundo)) continue;

            destino.Add(new PuntoObjetivo
            {
                posicion = mundo - Vector3.up * 0.015f,
                normal = Vector3.down,
                tipo = BoloBolera.TipoBolo.Magnetico,
                superficie = sup
            });
        }
    }

    bool EnRangoHorizontalJugador(Vector3 punto)
    {
        if (!espacio || !espacio.cabeza) return true;
        Vector3 delta = punto - espacio.cabeza.position;
        delta.y = 0f;
        float d = delta.magnitude;
        return d >= distanciaMinObjetivo && d <= distanciaMaxObjetivo;
    }

    void SeleccionarSeparado(List<PuntoObjetivo> origen, List<PuntoObjetivo> destino, int maximoAAgregar)
    {
        if (maximoAAgregar <= 0) return;

        int agregados = 0;
        float minDist2 = separacionMinimaBolos * separacionMinimaBolos;

        for (int i = 0; i < origen.Count && agregados < maximoAAgregar; i++)
        {
            var cand = origen[i];
            bool muyCerca = false;
            for (int j = 0; j < destino.Count; j++)
            {
                if ((cand.posicion - destino[j].posicion).sqrMagnitude < minDist2)
                {
                    muyCerca = true;
                    break;
                }
            }
            if (muyCerca) continue;

            destino.Add(cand);
            agregados++;
        }
    }

    void GenerarObjetivosFallback(List<PuntoObjetivo> destino)
    {
        Vector3 origen = _soporteBola ? _soporteBola.transform.position : Vector3.zero;
        Vector3 frente = Vector3.forward;
        if (espacio && espacio.cabeza)
        {
            frente = Vector3.ProjectOnPlane(espacio.cabeza.forward, Vector3.up);
            if (frente.sqrMagnitude < 0.001f) frente = Vector3.forward;
            frente.Normalize();
        }

        Vector3[] offsets =
        {
            new Vector3(-0.95f, 0.85f, 2.0f),
            new Vector3(0.0f, 1.35f, 2.5f),
            new Vector3(0.95f, 0.95f, 2.1f),
            new Vector3(-0.55f, 1.75f, 2.3f),
            new Vector3(0.65f, 1.65f, 2.4f),
            new Vector3(0.0f, 0.60f, 1.7f)
        };

        Quaternion rotFrente = Quaternion.LookRotation(frente, Vector3.up);
        for (int i = 0; i < offsets.Length; i++)
        {
            Vector3 pos = new Vector3(origen.x, _alturaSuelo, origen.z) + rotFrente * offsets[i];
            var plat = CrearParte(null, PrimitiveType.Cylinder, $"PlataformaFallback_{i}",
                pos - Vector3.up * 0.02f, Quaternion.identity, new Vector3(0.24f, 0.02f, 0.24f), _matSoporte);
            _plataformasFallback.Add(plat);

            var tipo = i == 3 || i == 4 ? BoloBolera.TipoBolo.Bonus : (i == 1 ? BoloBolera.TipoBolo.Magnetico : BoloBolera.TipoBolo.Normal);
            destino.Add(new PuntoObjetivo
            {
                posicion = pos,
                normal = i == 1 ? -frente : Vector3.up,
                tipo = tipo,
                superficie = null
            });
        }
    }

    void LimpiarPlataformasFallback()
    {
        for (int i = 0; i < _plataformasFallback.Count; i++)
        {
            if (_plataformasFallback[i]) Destroy(_plataformasFallback[i]);
        }
        _plataformasFallback.Clear();
    }

    void AsegurarCantidadBolos(int cantidad)
    {
        while (_bolos.Count < cantidad)
        {
            var go = new GameObject($"BoloTiro_{_bolos.Count + 1}");
            var bolo = go.AddComponent<BoloBolera>();
            bolo.OnDerribado += AlDerribarBolo;
            _bolos.Add(bolo);
        }
    }

    void LimpiarBolos()
    {
        for (int i = 0; i < _bolos.Count; i++)
        {
            if (_bolos[i])
            {
                _bolos[i].OnDerribado -= AlDerribarBolo;
                Destroy(_bolos[i].gameObject);
            }
        }
        _bolos.Clear();
        LimpiarPlataformasFallback();
    }

    void AlLanzarBola()
    {
        if (!_activo) return;
        _bolasLanzadas++;
        _bolaEnVuelo = true;
        _instanteLanzamiento = Time.time;
        OnEstadoTiroBolosCambiado?.Invoke();
    }

    void AlColisionarBola(Collision col)
    {
        if (!_activo || !_bolaEnVuelo || !controladorMeshes) return;

        var sup = controladorMeshes.ObtenerSuperficieDeCollider(col.collider);
        if (sup)
            sup.LanzarPulso(new Color(0.24f, 0.88f, 1.0f, 1f), 0.85f);
    }

    void AlDerribarBolo(BoloBolera bolo)
    {
        if (!_activo || _esperandoOleada) return;

        _derribadosOleada++;
        int puntos = bolo.Tipo switch
        {
            BoloBolera.TipoBolo.Bonus => 20,
            BoloBolera.TipoBolo.Magnetico => 15,
            _ => 10
        };
        _puntosTotales += puntos;

        string etiqueta = bolo.Tipo switch
        {
            BoloBolera.TipoBolo.Bonus => "Bolo Bonus",
            BoloBolera.TipoBolo.Magnetico => "Bolo Pared/Techo",
            _ => "Bolo"
        };
        _mensajeEstado = $"¡{etiqueta} derribado! (+{puntos} pts)";
        OnEstadoTiroBolosCambiado?.Invoke();

        StartCoroutine(OcultarBoloTrasCaidaCoroutine(bolo, 0.9f));

        if (_totalOleada > 0 && _derribadosOleada >= _totalOleada)
            StartCoroutine(SiguienteOleadaCoroutine());
    }

    IEnumerator OcultarBoloTrasCaidaCoroutine(BoloBolera bolo, float espera)
    {
        float rest = espera;
        while (rest > 0f)
        {
            if (!_enPausa) rest -= Time.deltaTime;
            yield return null;
        }
        if (bolo && _activo)
            bolo.OcultarSiDerribado();
    }

    IEnumerator SiguienteOleadaCoroutine()
    {
        _esperandoOleada = true;
        _mensajeEstado = $"¡Oleada {_oleada} completada! · Nuevos objetivos...";
        if (AudioJuego.Instancia) AudioJuego.Instancia.ReproducirVictoria();
        OnEstadoTiroBolosCambiado?.Invoke();

        float rest = 1.6f;
        while (rest > 0f)
        {
            if (!_enPausa) rest -= Time.deltaTime;
            yield return null;
        }

        _esperandoOleada = false;
        if (_activo)
        {
            _oleada++;
            GenerarOleada();
            ColocarBolaEnSoporte();
            _mensajeEstado = $"Oleada {_oleada} · ¡Apunta a paredes, techo y muebles!";
            OnEstadoTiroBolosCambiado?.Invoke();
        }
    }

    void Update()
    {
        if (!_activo || _enPausa) return;

        // Recarga rápida para simular juego de disparos con bola y bolos
        if (_bola)
        {
            if (_bolaEnVuelo)
            {
                bool expirado = Time.time - _instanteLanzamiento >= 1.55f;
                bool paradoOCaido = (_bola.Cuerpo && _bola.Cuerpo.linearVelocity.magnitude < 0.45f && Time.time - _instanteLanzamiento >= 0.75f) ||
                                    _bola.transform.position.y < _alturaSuelo - 0.35f;
                if (expirado || paradoOCaido)
                    ColocarBolaEnSoporte();
            }
            else if ((_bola.Estado == BolaBolera.EstadoBola.Caida && _bola.TiempoEnEstado >= 0.75f) ||
                     (_bola.Estado != BolaBolera.EstadoBola.EnSoporte &&
                      _bola.Estado != BolaBolera.EstadoBola.Agarrada &&
                      _bola.transform.position.y < _alturaSuelo - 0.35f))
            {
                ColocarBolaEnSoporte();
            }
        }

#if UNITY_EDITOR
        var kb = Keyboard.current;
        if (kb != null && kb.spaceKey.wasPressedThisFrame && !_esperandoOleada)
            DispararBolaEditor();
#endif
    }

#if UNITY_EDITOR
    void DispararBolaEditor()
    {
        if (!_bola || !espacio || !espacio.cabeza) return;

        BoloBolera objetivo = null;
        float mejorDist = float.MaxValue;
        for (int i = 0; i < _bolos.Count; i++)
        {
            var b = _bolos[i];
            if (!b || !b.gameObject.activeInHierarchy || b.Derribado) continue;
            float d = Vector3.Distance(b.transform.position, espacio.cabeza.position);
            if (d < mejorDist)
            {
                mejorDist = d;
                objetivo = b;
            }
        }

        Vector3 origen = espacio.cabeza.position + espacio.cabeza.forward * 0.45f - Vector3.up * 0.20f;
        _bola.ColocarEnSoporte(origen, Quaternion.identity);

        Vector3 dir = espacio.cabeza.forward;
        if (objetivo)
        {
            Vector3 centroBolo = objetivo.transform.position + objetivo.transform.up * 0.14f;
            dir = (centroBolo - origen).normalized;
        }

        _bola.ImpulsarDesdeCodigo(dir * 8.5f + Vector3.up * 0.9f);
    }
#endif

    static void Barajar<T>(List<T> lista)
    {
        for (int i = lista.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            (lista[i], lista[j]) = (lista[j], lista[i]);
        }
    }

    static GameObject CrearParte(Transform padre, PrimitiveType tipo, string nombre, Vector3 pos, Quaternion rot, Vector3 escala, Material mat)
    {
        var go = GameObject.CreatePrimitive(tipo);
        go.name = nombre;
        if (padre) go.transform.SetParent(padre, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = escala;

        var col = go.GetComponent<Collider>();
        if (col) Destroy(col);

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
