using System.Collections;
using TMPro;
using UnityEngine;

public class Partida : MonoBehaviour
{
    public Rigidbody bola;
    public TextMeshPro cartel;
    public float pausaEntreNiveles = 2.5f;

    Vector3 _salida;
    int _golpes;
    int _nivel = 1;
    bool _reset;
    bool _enTransicion;
    float _tiempoLenta;

    public CargadorNiveles cargador;
    public bool EnTransicion => _enTransicion;

    void Awake()
    {
        if (bola) bola.isKinematic = true;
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
        Refrescar();
    }


    public void SumarGolpe()
    {
        if (_enTransicion) return;
        _golpes++;
        _tiempoLenta = 0f;
        Refrescar();
    }


    void OnTriggerEnter(Collider otro)
    {
        if (_enTransicion || _reset) return;
        if (!otro.CompareTag("Ball")) return;

        _enTransicion = true;
        if (bola)
        {
            bola.linearVelocity = Vector3.zero;
            bola.angularVelocity = Vector3.zero;
            bola.isKinematic = true;
        }

        if (cartel)
            cartel.text = $"¡Hoyo!\nGolpes: {_golpes}\nSiguiente nivel...";

        StartCoroutine(PasarAlSiguienteNivel());
    }

    IEnumerator PasarAlSiguienteNivel()
    {
        yield return new WaitForSeconds(pausaEntreNiveles);
        if (cargador) cargador.Siguiente();
        else _enTransicion = false;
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

        if (bola.isKinematic || bola.IsSleeping()) return;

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
            }
        }
        else
        {
            _tiempoLenta = 0f;
        }
    }

    void Refrescar()
    {
        if (cartel) cartel.text = $"Golpes: {_golpes}\nNivel: {_nivel}";
    }
}