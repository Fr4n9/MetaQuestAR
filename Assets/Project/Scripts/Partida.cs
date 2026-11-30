using System;
using System.Collections;
using TMPro;
using UnityEngine;

public enum ModoJuego
{
    Infinito,
    Desafio
}

public class Partida : MonoBehaviour
{
    public Rigidbody bola;
    public TextMeshPro cartel;
    public float pausaEntreNiveles = 2.5f;
    public ModoJuego modoActual = ModoJuego.Infinito;
    public int maxGolpesDesafio = 3;

    Vector3 _salida;
    int _golpes;
    int _golpesTotales;
    int _hoyosCompletados;
    int _nivel = 1;
    bool _reset;
    bool _enTransicion;
    float _tiempoLenta;
    float _tiempoDesdeUltimoGolpe;

    public CargadorNiveles cargador;
    public SelectorPalo selectorPalo;
    public bool EnTransicion => _enTransicion;
    public bool PuedeGolpear => !_enTransicion && !_reset && (modoActual != ModoJuego.Desafio || _golpes < maxGolpesDesafio);
    public ModoJuego ModoActual => modoActual;
    public int Golpes => _golpes;
    public int GolpesTotales => _golpesTotales;
    public int HoyosCompletados => _hoyosCompletados;
    public int NivelActual => _nivel;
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

    void Awake()
    {
        if (bola) bola.isKinematic = true;
        if (!selectorPalo) selectorPalo = FindFirstObjectByType<SelectorPalo>();
    }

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
        _salida = salida;
        _nivel = nivel;
        _golpes = 0;
        transform.SetPositionAndRotation(hoyo.position + Vector3.up * 0.02f, hoyo.rotation);
        if (bola)
            bola.transform.SetPositionAndRotation(_salida, Quaternion.identity);
        _reset = true;
        _tiempoLenta = 0f;
        _tiempoDesdeUltimoGolpe = 0f;
        Refrescar();
    }

    public void SumarGolpe()
    {
        if (_enTransicion) return;
        _golpes++;
        _golpesTotales++;
        _tiempoLenta = 0f;
        _tiempoDesdeUltimoGolpe = 0f;
        Refrescar();
    }

    void OnTriggerEnter(Collider otro)
    {
        if (_enTransicion || _reset) return;
        if (!otro.CompareTag("Ball")) return;

        if (modoActual == ModoJuego.Desafio)
        {
            FinalizarDesafio(victoria: true);
            return;
        }

        _enTransicion = true;
        _hoyosCompletados++;
        CongelarBola();

        if (cartel)
            cartel.text = $"¡Hoyo {_nivel}!\nGolpes: {_golpes}\nSiguiente hoyo...";

        OnEstadoCambiado?.Invoke();
        StartCoroutine(PasarAlSiguienteHoyo(reiniciarModo: false));
    }

    void FinalizarDesafio(bool victoria)
    {
        _enTransicion = true;
        CongelarBola();

        if (victoria)
        {
            _hoyosCompletados++;
            if (cartel)
                cartel.text = $"¡Victoria!\nHoyo en {_golpes} / {maxGolpesDesafio} golpes\nNueva partida...";
        }
        else
        {
            if (cartel)
                cartel.text = $"¡Derrota!\nSin golpes ({_golpes} / {maxGolpesDesafio})\nReiniciando...";
        }

        OnEstadoCambiado?.Invoke();
        StartCoroutine(PasarAlSiguienteHoyo(reiniciarModo: true));
    }

    void CongelarBola()
    {
        if (!bola) return;
        bola.linearVelocity = Vector3.zero;
        bola.angularVelocity = Vector3.zero;
        bola.isKinematic = true;
    }

    IEnumerator PasarAlSiguienteHoyo(bool reiniciarModo)
    {
        yield return new WaitForSeconds(pausaEntreNiveles);
        if (cargador)
        {
            if (reiniciarModo) cargador.Empezar();
            else cargador.Siguiente();
        }
        else
        {
            _enTransicion = false;
        }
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

        if (modoActual == ModoJuego.Desafio && !_enTransicion && _golpes >= maxGolpesDesafio &&
            bola.IsSleeping() && _tiempoDesdeUltimoGolpe >= 0.3f)
        {
            FinalizarDesafio(victoria: false);
        }
    }

    void Refrescar()
    {
        if (cartel)
        {
            string texto = modoActual == ModoJuego.Desafio
                ? $"Modo Desafío\nGolpes: {_golpes} / {maxGolpesDesafio}"
                : $"Modo Infinito\nHoyo: {_nivel}\nGolpes: {_golpes} (Total: {_golpesTotales})";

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