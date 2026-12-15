using System;
using Oculus.Interaction.Input;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Gestiona el modo Boxeo: coloca el saco colgante frente al jugador dentro de la sala MRUK,
/// activa los guantes de combate y registra golpes, combos y fuerza máxima.
/// </summary>
public class BoxeoManager : MonoBehaviour
{
    [Header("Referencias")]
    public PlaySpace espacio;
    public Partida partida;
    public GameObject sacoPrefab;
    public GameObject guantePrefab;
    public ControladorGuantesCombate guantesCombate;

    [Header("Colocación MR")]
    public float distanciaIdealSaco = 0.92f;
    public float distanciaMinSaco = 0.68f;
    public float distanciaMaxSaco = 1.40f;
    public float ventanaCombo = 2.2f;

    SacoBoxeo _saco;

    bool _activo;
    bool _enPausa;
    int _golpes;
    int _comboActual;
    int _mejorCombo;
    float _fuerzaUltima;
    float _fuerzaMaxima;
    float _expiraCombo;
    string _ultimoTipoGolpe = "";
#if UNITY_EDITOR
    bool _alternarManoEditor;
#endif

    public bool Activo => _activo;
    public int Golpes => _golpes;
    public int ComboActual => _comboActual;
    public int MejorCombo => _mejorCombo;
    public float FuerzaUltima => _fuerzaUltima;
    public float FuerzaMaxima => _fuerzaMaxima;
    public string UltimoTipoGolpe => _ultimoTipoGolpe;

    public event Action OnEstadoBoxeoCambiado;

    void Awake()
    {
        if (!espacio) espacio = GetComponent<PlaySpace>();
        if (!espacio) espacio = FindFirstObjectByType<PlaySpace>();
        if (!partida && espacio) partida = espacio.partida;
        if (!partida) partida = FindFirstObjectByType<Partida>();
        if (!guantesCombate) guantesCombate = GetComponent<ControladorGuantesCombate>();
        if (!guantesCombate) guantesCombate = FindFirstObjectByType<ControladorGuantesCombate>();
        if (!guantesCombate) guantesCombate = gameObject.AddComponent<ControladorGuantesCombate>();
    }

    void OnDestroy()
    {
        if (_saco)
        {
            _saco.OnSacoGolpeado -= AlGolpearSaco;
            Destroy(_saco.gameObject);
        }
    }

    public void Activar()
    {
        _activo = true;
        AsegurarSaco();
        ReiniciarEstadisticas();

        if (_saco)
        {
            _saco.gameObject.SetActive(true);
            ColocarSacoDelanteJugador();
            _saco.EstablecerPausa(_enPausa);
        }

        if (guantesCombate)
            guantesCombate.ActivarPara(this._saco, guantePrefab, !_enPausa);

        OnEstadoBoxeoCambiado?.Invoke();
    }

    public void Desactivar()
    {
        _activo = false;
        if (_saco) _saco.gameObject.SetActive(false);
        if (guantesCombate) guantesCombate.Desactivar();
        OnEstadoBoxeoCambiado?.Invoke();
    }

    public void EstablecerPausa(bool pausado)
    {
        _enPausa = pausado;
        if (_saco && _activo)
            _saco.EstablecerPausa(pausado);
        if (_activo && guantesCombate)
            guantesCombate.EstablecerVisible(true, !_enPausa);
        OnEstadoBoxeoCambiado?.Invoke();
    }

    public void Reiniciar()
    {
        if (!_activo) return;
        ReiniciarEstadisticas();
        if (_saco) _saco.ReiniciarMovimiento();
        ColocarSacoDelanteJugador();
        OnEstadoBoxeoCambiado?.Invoke();
    }

    public void RecolocarDelanteJugador()
    {
        if (!_activo) return;
        ColocarSacoDelanteJugador();
        OnEstadoBoxeoCambiado?.Invoke();
    }

    void ReiniciarEstadisticas()
    {
        _golpes = 0;
        _comboActual = 0;
        _fuerzaUltima = 0f;
        _expiraCombo = 0f;
        _ultimoTipoGolpe = "";
    }

    void AsegurarSaco()
    {
        if (!_saco)
        {
            if (sacoPrefab)
            {
                var go = Instantiate(sacoPrefab);
                go.name = "SacoBoxeo";
                _saco = go.GetComponent<SacoBoxeo>();
                if (!_saco) _saco = go.AddComponent<SacoBoxeo>();
                _saco.OnSacoGolpeado += AlGolpearSaco;
            }
            else
            {
                Debug.LogWarning("[BoxeoManager] Falta sacoPrefab. Ejecuta 'Proyecto MR / Generar y Actualizar Prefabs'.", this);
            }
        }
    }

    void ColocarSacoDelanteJugador()
    {
        if (!_saco || !espacio || !espacio.cabeza) return;

        Pose poseColocacion;
        if (espacio.GetPoseDelanteJugador(distanciaIdealSaco, distanciaMinSaco, distanciaMaxSaco,
            new Vector3(0.65f, 1.9f, 0.90f), out Pose pose))
        {
            poseColocacion = pose;
        }
        else
        {
            Vector3 frente = Vector3.ProjectOnPlane(espacio.cabeza.forward, Vector3.up);
            if (frente.sqrMagnitude < 0.001f) frente = Vector3.forward;
            frente.Normalize();
            Vector3 suelo = espacio.ProyectarAlSueloPublico(espacio.cabeza.position + frente * distanciaIdealSaco);
            if (Mathf.Abs(suelo.y - espacio.cabeza.position.y) < 0.05f)
                suelo.y -= 1.4f;
            poseColocacion = new Pose(suelo, Quaternion.LookRotation(-frente, Vector3.up));
        }

        float alturaSuelo = poseColocacion.position.y;
        float alturaCentro = espacio.cabeza.position.y - 0.30f - alturaSuelo;
        float techoSobreSuelo = espacio.AlturaTechoPublica() - alturaSuelo;

        _saco.transform.SetPositionAndRotation(poseColocacion.position, poseColocacion.rotation);
        _saco.ConfigurarAltura(alturaCentro, techoSobreSuelo);
    }

    void AlGolpearSaco(float velocidad, string tipoGolpe, Handedness _)
    {
        _golpes++;
        _fuerzaUltima = velocidad;
        if (velocidad > _fuerzaMaxima) _fuerzaMaxima = velocidad;

        if (Time.time <= _expiraCombo)
            _comboActual++;
        else
            _comboActual = 1;

        if (_comboActual > _mejorCombo) _mejorCombo = _comboActual;
        _expiraCombo = Time.time + ventanaCombo;
        _ultimoTipoGolpe = $"{tipoGolpe} · {velocidad:0.0} m/s";

        OnEstadoBoxeoCambiado?.Invoke();
    }

    void Update()
    {
        if (!_activo) return;

        if (guantesCombate)
            guantesCombate.ActualizarManosSiFaltan(_saco);

        if (_comboActual > 0 && Time.time > _expiraCombo)
        {
            _comboActual = 0;
            OnEstadoBoxeoCambiado?.Invoke();
        }

#if UNITY_EDITOR
        if (_enPausa || Keyboard.current == null) return;
        if (Keyboard.current.spaceKey.wasPressedThisFrame)
            SimularGolpeEditor();
#endif
    }

#if UNITY_EDITOR
    void SimularGolpeEditor()
    {
        if (!_saco || !espacio || !espacio.cabeza) return;

        _alternarManoEditor = !_alternarManoEditor;
        Handedness mano = _alternarManoEditor ? Handedness.Right : Handedness.Left;

        Vector3 dirBase = (_saco.CentroSacoMundo - espacio.cabeza.position);
        dirBase.y = 0f;
        if (dirBase.sqrMagnitude < 0.01f) dirBase = Vector3.forward;
        dirBase.Normalize();

        Vector3 lateral = Vector3.Cross(Vector3.up, dirBase).normalized;
        float signo = mano == Handedness.Right ? 1f : -1f;

        Vector3 dirGolpe = _alternarManoEditor
            ? (dirBase * 4.6f + lateral * (signo * 1.4f))
            : (dirBase * 3.8f + lateral * (signo * 2.5f) + Vector3.up * 0.6f);

        Vector3 puntoImpacto = _saco.CentroSacoMundo - dirBase * _saco.RadioSaco + lateral * (signo * 0.05f);
        _saco.RecibirGolpe(puntoImpacto, dirGolpe, mano);
    }
#endif
}
