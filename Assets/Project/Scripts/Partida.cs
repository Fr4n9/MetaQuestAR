using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// Gestiona el estado de la partida actual: golpes, colocación de hoyo/bola,
/// detección de hoyo, parada de la bola y transición entre niveles.
/// </summary>
public class Partida : MonoBehaviour
{
    private const string TagBola = "Ball";
    private const float ElevacionHoyo = 0.02f;
    private const float VelocidadVerticalMaximaParada = 0.02f;
    private const float VelocidadLinealCuadradaParada = 0.0009f;
    private const float VelocidadAngularCuadradaParada = 0.09f;
    private const float TiempoParaDormirBola = 0.25f;

    [Header("Referencias")]
    public Rigidbody bola;
    public TextMeshPro cartel;
    public CargadorNiveles cargador;

    [Header("Configuración")]
    public float pausaEntreNiveles = 2.5f;

    public bool EnTransicion => _enTransicion;

    private Vector3 _salida;
    private int _golpes;
    private int _nivel = 1;
    private bool _reset;
    private bool _enTransicion;
    private float _tiempoLenta;

    private void Awake()
    {
        if (bola)
            bola.isKinematic = true;
    }

    private void FixedUpdate()
    {
        if (!bola)
            return;

        if (_reset)
        {
            AplicarResetBola();
            return;
        }

        if (bola.isKinematic || bola.IsSleeping())
            return;

        ComprobarParadaBola();
    }

    private void OnTriggerEnter(Collider otro)
    {
        if (_enTransicion || _reset)
            return;
        if (!otro.CompareTag(TagBola))
            return;

        _enTransicion = true;
        if (bola)
        {
            DetenerVelocidadesBola();
            bola.isKinematic = true;
        }

        if (cartel)
            cartel.text = $"¡Hoyo!\nGolpes: {_golpes}\nSiguiente nivel...";

        StartCoroutine(PasarAlSiguienteNivel());
    }

    /// <summary>Coloca el hoyo y la bola para iniciar el nivel indicado.</summary>
    public void Colocar(Vector3 salida, Pose hoyo, int nivel)
    {
        StopAllCoroutines();
        _enTransicion = false;
        _salida = salida;
        _nivel = nivel;
        _golpes = 0;

        transform.SetPositionAndRotation(hoyo.position + Vector3.up * ElevacionHoyo, hoyo.rotation);
        if (bola)
            bola.transform.SetPositionAndRotation(_salida, Quaternion.identity);

        _reset = true;
        _tiempoLenta = 0f;
        Refrescar();
    }

    /// <summary>Incrementa el contador de golpes si no hay una transición de nivel en curso.</summary>
    public void SumarGolpe()
    {
        if (_enTransicion)
            return;

        _golpes++;
        _tiempoLenta = 0f;
        Refrescar();
    }

    private IEnumerator PasarAlSiguienteNivel()
    {
        yield return new WaitForSeconds(pausaEntreNiveles);

        if (cargador)
            cargador.Siguiente();
        else
            _enTransicion = false;
    }

    private void AplicarResetBola()
    {
        _reset = false;

        RigidbodyInterpolation interpolacionPrevia = bola.interpolation;
        bola.interpolation = RigidbodyInterpolation.None;
        bola.isKinematic = false;
        bola.transform.SetPositionAndRotation(_salida, Quaternion.identity);
        bola.position = _salida;
        bola.rotation = Quaternion.identity;
        DetenerVelocidadesBola();
        Physics.SyncTransforms();
        bola.Sleep();
        bola.interpolation = interpolacionPrevia;
    }

    private void ComprobarParadaBola()
    {
        Vector3 vel = bola.linearVelocity;
        bool casiQuieta = Mathf.Abs(vel.y) < VelocidadVerticalMaximaParada
            && vel.sqrMagnitude < VelocidadLinealCuadradaParada
            && bola.angularVelocity.sqrMagnitude < VelocidadAngularCuadradaParada;

        if (!casiQuieta)
        {
            _tiempoLenta = 0f;
            return;
        }

        _tiempoLenta += Time.fixedDeltaTime;
        if (_tiempoLenta >= TiempoParaDormirBola)
        {
            DetenerVelocidadesBola();
            bola.Sleep();
            _tiempoLenta = 0f;
        }
    }

    private void DetenerVelocidadesBola()
    {
        bola.linearVelocity = Vector3.zero;
        bola.angularVelocity = Vector3.zero;
    }

    private void Refrescar()
    {
        if (cartel)
            cartel.text = $"Golpes: {_golpes}\nNivel: {_nivel}";
    }
}
