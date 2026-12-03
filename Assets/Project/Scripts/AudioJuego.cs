using System.Collections.Generic;
using UnityEngine;

public class AudioJuego : MonoBehaviour
{
    public static AudioJuego Instancia { get; private set; }

    [Header("Volumen")]
    [Range(0f, 1f)]
    public float volumenMaestro = 0.85f;

    [Header("Clips opcionales (si se dejan vacíos se generan automáticamente)")]
    public AudioClip clipGolpeGolf;
    public AudioClip clipHoyo;
    public AudioClip clipVictoria;
    public AudioClip clipDerrota;
    public AudioClip clipUiClick;
    public AudioClip clipCambioPalo;
    public AudioClip clipGesto;
    public AudioClip clipPenalizacion;
    public AudioClip clipReboteGolf;
    public AudioClip clipReboteTenis;
    public AudioClip clipGolpeRaqueta;
    public AudioClip clipDisparoTenis;
    public AudioClip clipImpactoBolos;
    public AudioClip clipLanzamientoBola;
    public AudioClip clipGolpeSaco;
    public AudioClip clipKnockoutPvp;
    public AudioClip clipPintarSuperficie;
    public AudioClip clipSuperficieRepetida;
    public AudioClip clipDespegueBolo;

    const int Frecuencia = 22050;
    const int TamanoPool3D = 4;

    AudioSource _fuente2D;
    AudioSource[] _pool3D;
    int _indicePool;
    readonly List<AudioClip> _clipsGenerados = new();

    void Awake()
    {
        if (Instancia && Instancia != this)
        {
            Destroy(this);
            return;
        }
        Instancia = this;

        PrepararFuentes();
        PrepararClips();
    }

    void OnDestroy()
    {
        if (Instancia == this) Instancia = null;
        for (int i = 0; i < _clipsGenerados.Count; i++)
        {
            if (_clipsGenerados[i]) Destroy(_clipsGenerados[i]);
        }
        _clipsGenerados.Clear();
    }

    void PrepararFuentes()
    {
        _fuente2D = gameObject.AddComponent<AudioSource>();
        _fuente2D.playOnAwake = false;
        _fuente2D.spatialBlend = 0f;

        _pool3D = new AudioSource[TamanoPool3D];
        for (int i = 0; i < TamanoPool3D; i++)
        {
            var go = new GameObject($"FuenteAudio3D_{i}");
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0.85f;
            src.minDistance = 0.4f;
            src.maxDistance = 12f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            _pool3D[i] = src;
        }
    }

    void PrepararClips()
    {
        if (!clipGolpeGolf) clipGolpeGolf = Registrar(CrearClipGolpeGolf());
        if (!clipHoyo) clipHoyo = Registrar(CrearClipHoyo());
        if (!clipVictoria) clipVictoria = Registrar(CrearClipMelodia("SfxVictoria", new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.11f, 0.28f));
        if (!clipDerrota) clipDerrota = Registrar(CrearClipMelodia("SfxDerrota", new[] { 329.63f, 261.63f }, 0.16f, 0.25f));
        if (!clipUiClick) clipUiClick = Registrar(CrearClipBarrido("SfxUiClick", 0.045f, 740f, 1120f, 0.22f));
        if (!clipCambioPalo) clipCambioPalo = Registrar(CrearClipBarrido("SfxCambioPalo", 0.11f, 340f, 680f, 0.24f));
        if (!clipGesto) clipGesto = Registrar(CrearClipMelodia("SfxGesto", new[] { 880f, 1108.73f }, 0.065f, 0.16f));
        if (!clipPenalizacion) clipPenalizacion = Registrar(CrearClipMelodia("SfxPenalizacion", new[] { 392f, 293.66f }, 0.10f, 0.24f));
        if (!clipReboteGolf) clipReboteGolf = Registrar(CrearClipRebote("SfxReboteGolf", 0.06f, 240f, 0.20f, 0.08f));
        if (!clipReboteTenis) clipReboteTenis = Registrar(CrearClipRebote("SfxReboteTenis", 0.08f, 165f, 0.26f, 0.12f));
        if (!clipGolpeRaqueta) clipGolpeRaqueta = Registrar(CrearClipRaqueta());
        if (!clipDisparoTenis) clipDisparoTenis = Registrar(CrearClipBarrido("SfxDisparoTenis", 0.13f, 210f, 85f, 0.30f));
        if (!clipImpactoBolos) clipImpactoBolos = Registrar(CrearClipImpactoBolos());
        if (!clipLanzamientoBola) clipLanzamientoBola = Registrar(CrearClipBarrido("SfxLanzamientoBola", 0.18f, 150f, 75f, 0.28f));
        if (!clipGolpeSaco) clipGolpeSaco = Registrar(CrearClipGolpeSaco());
        if (!clipKnockoutPvp) clipKnockoutPvp = Registrar(CrearClipMelodia("SfxKnockoutPvp", new[] { 440f, 659.25f }, 0.06f, 0.24f));
        if (!clipPintarSuperficie) clipPintarSuperficie = Registrar(CrearClipMelodia("SfxPintarSuperficie", new[] { 587.33f, 880f }, 0.045f, 0.24f));
        if (!clipSuperficieRepetida) clipSuperficieRepetida = Registrar(CrearClipSuperficieRepetida());
        if (!clipDespegueBolo) clipDespegueBolo = Registrar(CrearClipBarrido("SfxDespegueBolo", 0.16f, 360f, 920f, 0.28f));
    }

    AudioClip Registrar(AudioClip clip)
    {
        if (clip) _clipsGenerados.Add(clip);
        return clip;
    }

    public void ReproducirGolpeGolf(Vector3 posicion, float intensidadNormalizada)
    {
        float vol = Mathf.Lerp(0.35f, 0.95f, Mathf.Clamp01(intensidadNormalizada));
        float pitch = UnityEngine.Random.Range(0.94f, 1.08f);
        Reproducir3D(clipGolpeGolf, posicion, vol, pitch);
    }

    public void ReproducirHoyo(Vector3 posicion) => Reproducir3D(clipHoyo, posicion, 0.9f, 1f);
    public void ReproducirVictoria() => Reproducir2D(clipVictoria, 0.8f, 1f);
    public void ReproducirDerrota() => Reproducir2D(clipDerrota, 0.75f, 1f);
    public void ReproducirUIClick() => Reproducir2D(clipUiClick, 0.65f, UnityEngine.Random.Range(0.97f, 1.04f));
    public void ReproducirCambioPalo() => Reproducir2D(clipCambioPalo, 0.7f, 1f);
    public void ReproducirGesto() => Reproducir2D(clipGesto, 0.65f, 1f);
    public void ReproducirPenalizacion() => Reproducir2D(clipPenalizacion, 0.8f, 1f);

    public void ReproducirRebote(Vector3 posicion, float intensidadNormalizada, bool esTenis)
    {
        float vol = Mathf.Lerp(0.15f, 0.75f, Mathf.Clamp01(intensidadNormalizada));
        float pitch = UnityEngine.Random.Range(0.92f, 1.10f);
        Reproducir3D(esTenis ? clipReboteTenis : clipReboteGolf, posicion, vol, pitch);
    }

    public void ReproducirGolpeRaqueta(Vector3 posicion, float intensidadNormalizada)
    {
        float vol = Mathf.Lerp(0.45f, 1.0f, Mathf.Clamp01(intensidadNormalizada));
        float pitch = UnityEngine.Random.Range(0.93f, 1.07f);
        Reproducir3D(clipGolpeRaqueta, posicion, vol, pitch);
    }

    public void ReproducirDisparoTenis(Vector3 posicion)
    {
        Reproducir3D(clipDisparoTenis, posicion, 0.75f, UnityEngine.Random.Range(0.96f, 1.04f));
    }

    public void ReproducirImpactoBolos(Vector3 posicion, float intensidadNormalizada)
    {
        float vol = Mathf.Lerp(0.32f, 0.92f, Mathf.Clamp01(intensidadNormalizada));
        float pitch = UnityEngine.Random.Range(0.90f, 1.12f);
        Reproducir3D(clipImpactoBolos, posicion, vol, pitch);
    }

    public void ReproducirLanzamientoBola(Vector3 posicion)
    {
        Reproducir3D(clipLanzamientoBola, posicion, 0.65f, UnityEngine.Random.Range(0.95f, 1.05f));
    }

    public void ReproducirGolpeSaco(Vector3 posicion, float intensidadNormalizada)
    {
        float vol = Mathf.Lerp(0.38f, 1.0f, Mathf.Clamp01(intensidadNormalizada));
        float pitch = UnityEngine.Random.Range(0.88f, 1.06f);
        Reproducir3D(clipGolpeSaco, posicion, vol, pitch);
    }

    public void ReproducirKnockoutPvp(Vector3 posicion)
    {
        Reproducir3D(clipKnockoutPvp, posicion, 0.85f, UnityEngine.Random.Range(0.96f, 1.06f));
    }

    public void ReproducirPintarSuperficie(Vector3 posicion, int combo)
    {
        float pitch = Mathf.Clamp(0.90f + Mathf.Max(0, combo - 1) * 0.08f, 0.90f, 1.55f);
        Reproducir3D(clipPintarSuperficie, posicion, 0.90f, pitch);
    }

    public void ReproducirSuperficieRepetida(Vector3 posicion)
    {
        Reproducir3D(clipSuperficieRepetida, posicion, 0.88f, 1f);
    }

    public void ReproducirDespegueBolo(Vector3 posicion)
    {
        Reproducir3D(clipDespegueBolo, posicion, 0.85f, UnityEngine.Random.Range(0.95f, 1.08f));
    }

    void Reproducir2D(AudioClip clip, float volumen, float pitch)
    {
        if (!clip || !_fuente2D) return;
        _fuente2D.pitch = pitch;
        _fuente2D.PlayOneShot(clip, volumen * volumenMaestro);
    }

    void Reproducir3D(AudioClip clip, Vector3 posicion, float volumen, float pitch)
    {
        if (!clip || _pool3D == null || _pool3D.Length == 0) return;
        var src = _pool3D[_indicePool];
        _indicePool = (_indicePool + 1) % _pool3D.Length;
        src.transform.position = posicion;
        src.pitch = pitch;
        src.PlayOneShot(clip, volumen * volumenMaestro);
    }

    static AudioClip CrearClipGolpeGolf()
    {
        int muestras = Mathf.RoundToInt(Frecuencia * 0.09f);
        var datos = new float[muestras];
        var rng = new System.Random(17);

        for (int i = 0; i < muestras; i++)
        {
            float t = (float)i / Frecuencia;
            float ruido = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 280f) * 0.45f;
            float cuerpo = Mathf.Sin(2f * Mathf.PI * 440f * t) * Mathf.Exp(-t * 58f) * 0.55f;
            float brillo = Mathf.Sin(2f * Mathf.PI * 1180f * t) * Mathf.Exp(-t * 95f) * 0.30f;
            datos[i] = Mathf.Clamp(ruido + cuerpo + brillo, -1f, 1f);
        }
        return ConstruirClip("SfxGolpeGolf", datos);
    }

    static AudioClip CrearClipRaqueta()
    {
        int muestras = Mathf.RoundToInt(Frecuencia * 0.13f);
        var datos = new float[muestras];
        var rng = new System.Random(31);

        for (int i = 0; i < muestras; i++)
        {
            float t = (float)i / Frecuencia;
            float impacto = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 160f) * 0.35f;
            float cuerda1 = Mathf.Sin(2f * Mathf.PI * 245f * t) * Mathf.Exp(-t * 32f) * 0.50f;
            float cuerda2 = Mathf.Sin(2f * Mathf.PI * 560f * t) * Mathf.Exp(-t * 42f) * 0.32f;
            datos[i] = Mathf.Clamp(impacto + cuerda1 + cuerda2, -1f, 1f);
        }
        return ConstruirClip("SfxGolpeRaqueta", datos);
    }

    static AudioClip CrearClipHoyo()
    {
        int muestras = Mathf.RoundToInt(Frecuencia * 0.52f);
        var datos = new float[muestras];
        var rng = new System.Random(47);

        for (int i = 0; i < muestras; i++)
        {
            float t = (float)i / Frecuencia;
            float s = 0f;

            // Dos pequeños clacs de la bola cayendo en el hoyo
            if (t < 0.07f)
                s += (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 180f) * 0.25f +
                     Mathf.Sin(2f * Mathf.PI * 680f * t) * Mathf.Exp(-t * 90f) * 0.35f;

            if (t >= 0.06f && t < 0.14f)
            {
                float dt = t - 0.06f;
                s += Mathf.Sin(2f * Mathf.PI * 820f * dt) * Mathf.Exp(-dt * 85f) * 0.32f;
            }

            // Campana cálida ascendente
            if (t >= 0.12f)
            {
                float dt = t - 0.12f;
                float env = Mathf.Min(1f, dt / 0.012f) * Mathf.Exp(-dt * 9f);
                s += (Mathf.Sin(2f * Mathf.PI * 523.25f * dt) * 0.45f +
                      Mathf.Sin(2f * Mathf.PI * 783.99f * dt) * 0.35f) * env;
            }

            datos[i] = Mathf.Clamp(s, -1f, 1f);
        }
        return ConstruirClip("SfxHoyo", datos);
    }

    static AudioClip CrearClipRebote(string nombre, float duracion, float freqBase, float decaimientoRuido, float amplitudRuido)
    {
        int muestras = Mathf.RoundToInt(Frecuencia * duracion);
        var datos = new float[muestras];
        var rng = new System.Random(nombre.GetHashCode());

        for (int i = 0; i < muestras; i++)
        {
            float t = (float)i / Frecuencia;
            float tono = Mathf.Sin(2f * Mathf.PI * freqBase * t) * Mathf.Exp(-t * 65f) * 0.48f;
            float click = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t / Mathf.Max(0.002f, decaimientoRuido * 0.05f)) * amplitudRuido;
            datos[i] = Mathf.Clamp(tono + click, -1f, 1f);
        }
        return ConstruirClip(nombre, datos);
    }

    static AudioClip CrearClipBarrido(string nombre, float duracion, float freqInicio, float freqFin, float amplitud)
    {
        int muestras = Mathf.RoundToInt(Frecuencia * duracion);
        var datos = new float[muestras];
        float fase = 0f;

        for (int i = 0; i < muestras; i++)
        {
            float t = (float)i / Frecuencia;
            float u = t / duracion;
            float freq = Mathf.Lerp(freqInicio, freqFin, u);
            fase += 2f * Mathf.PI * freq / Frecuencia;
            float env = Mathf.Min(1f, t / 0.005f) * Mathf.Exp(-u * 4.5f);
            datos[i] = Mathf.Sin(fase) * env * amplitud;
        }
        return ConstruirClip(nombre, datos);
    }

    static AudioClip CrearClipMelodia(string nombre, float[] notas, float pasoSegundos, float amplitud)
    {
        float duracionTotal = notas.Length * pasoSegundos + 0.18f;
        int muestras = Mathf.RoundToInt(Frecuencia * duracionTotal);
        var datos = new float[muestras];

        for (int n = 0; n < notas.Length; n++)
        {
            float inicio = n * pasoSegundos;
            int idxInicio = Mathf.RoundToInt(inicio * Frecuencia);
            float freq = notas[n];

            for (int i = idxInicio; i < muestras; i++)
            {
                float dt = (float)(i - idxInicio) / Frecuencia;
                float env = Mathf.Min(1f, dt / 0.01f) * Mathf.Exp(-dt * 10f);
                float onda = Mathf.Sin(2f * Mathf.PI * freq * dt) * 0.75f +
                             Mathf.Sin(2f * Mathf.PI * freq * 2f * dt) * 0.25f;
                datos[i] = Mathf.Clamp(datos[i] + onda * env * amplitud, -1f, 1f);
            }
        }
        return ConstruirClip(nombre, datos);
    }

    static AudioClip CrearClipImpactoBolos()
    {
        int muestras = Mathf.RoundToInt(Frecuencia * 0.16f);
        var datos = new float[muestras];
        var rng = new System.Random(73);

        for (int i = 0; i < muestras; i++)
        {
            float t = (float)i / Frecuencia;
            float golpe = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 170f) * 0.35f;
            float madera1 = Mathf.Sin(2f * Mathf.PI * 520f * t) * Mathf.Exp(-t * 42f) * 0.45f;
            float madera2 = Mathf.Sin(2f * Mathf.PI * 860f * t) * Mathf.Exp(-t * 55f) * 0.35f;
            float eco = t >= 0.045f
                ? Mathf.Sin(2f * Mathf.PI * 690f * (t - 0.045f)) * Mathf.Exp(-(t - 0.045f) * 48f) * 0.25f
                : 0f;
            datos[i] = Mathf.Clamp(golpe + madera1 + madera2 + eco, -1f, 1f);
        }
        return ConstruirClip("SfxImpactoBolos", datos);
    }

    static AudioClip CrearClipGolpeSaco()
    {
        int muestras = Mathf.RoundToInt(Frecuencia * 0.18f);
        var datos = new float[muestras];
        var rng = new System.Random(91);

        for (int i = 0; i < muestras; i++)
        {
            float t = (float)i / Frecuencia;
            float cuero = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 95f) * 0.42f;
            float grave = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(145f, 58f, t / 0.18f) * t) * Mathf.Exp(-t * 22f) * 0.65f;
            float medio = Mathf.Sin(2f * Mathf.PI * 220f * t) * Mathf.Exp(-t * 40f) * 0.25f;
            datos[i] = Mathf.Clamp(cuero + grave + medio, -1f, 1f);
        }
        return ConstruirClip("SfxGolpeSaco", datos);
    }

    static AudioClip CrearClipSuperficieRepetida()
    {
        int muestras = Mathf.RoundToInt(Frecuencia * 0.22f);
        var datos = new float[muestras];

        for (int i = 0; i < muestras; i++)
        {
            float t = (float)i / Frecuencia;
            float freq = t < 0.10f ? 290f : 195f;
            float dt = t < 0.10f ? t : t - 0.10f;
            float env = Mathf.Min(1f, dt / 0.008f) * Mathf.Exp(-dt * 18f);
            float onda = Mathf.Sin(2f * Mathf.PI * freq * dt) * 0.65f +
                         Mathf.Sin(2f * Mathf.PI * freq * 1.5f * dt) * 0.35f;
            datos[i] = Mathf.Clamp(onda * env * 0.34f, -1f, 1f);
        }
        return ConstruirClip("SfxSuperficieRepetida", datos);
    }

    static AudioClip ConstruirClip(string nombre, float[] datos)
    {
        var clip = AudioClip.Create(nombre, datos.Length, 1, Frecuencia, false);
        clip.SetData(datos, 0);
        return clip;
    }
}
