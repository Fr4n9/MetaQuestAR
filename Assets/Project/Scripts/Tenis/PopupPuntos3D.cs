using TMPro;
using UnityEngine;

/// <summary>
/// Pool ligero (0 asignaciones por impacto) de textos 3D flotantes en el mundo
/// para dar feedback inmediato de puntuación (+25, +100, +350 ¡DORADA!) en Quest 3.
/// </summary>
public class PopupPuntos3D : MonoBehaviour
{
    const int TamanoPool = 8;

    struct Slot
    {
        public GameObject go;
        public TextMeshPro tmp;
        public Vector3 posInicio;
        public Color colorBase;
        public float tiempo;
        public float duracion;
        public float alturaSubida;
        public float escalaBase;
        public bool activo;
    }

    Slot[] _slots;
    int _siguiente;
    Transform _cabeza;

    public void Inicializar(Transform cabeza)
    {
        _cabeza = cabeza;
        AsegurarPool();
    }

    public void ActualizarCabeza(Transform cabeza)
    {
        if (cabeza) _cabeza = cabeza;
    }

    void AsegurarPool()
    {
        if (_slots != null) return;

        _slots = new Slot[TamanoPool];
        for (int i = 0; i < TamanoPool; i++)
        {
            var go = new GameObject($"PopupPuntos3D_{i}");
            go.transform.SetParent(transform, false);

            var tmp = go.AddComponent<TextMeshPro>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontStyle = FontStyles.Bold;
            tmp.fontSize = 2.6f;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.sortingOrder = 50;

            var rt = tmp.rectTransform;
            rt.sizeDelta = new Vector2(3f, 1.2f);

            go.SetActive(false);

            _slots[i] = new Slot
            {
                go = go,
                tmp = tmp,
                activo = false
            };
        }
    }

    public void Mostrar(Vector3 posicionMundo, string texto, Color color, float escala = 1f, float duracion = 0.95f)
    {
        AsegurarPool();

        if (!_cabeza && Camera.main)
            _cabeza = Camera.main.transform;

        Vector3 posSpawn = posicionMundo;
        if (_cabeza)
        {
            // Desplazar ligeramente hacia el jugador para que no quede ocluido por la pared intacta
            Vector3 haciaJugador = _cabeza.position - posicionMundo;
            float dist = haciaJugador.magnitude;
            if (dist > 0.25f)
                posSpawn += (haciaJugador / dist) * Mathf.Min(0.18f, dist * 0.15f);
        }

        int idx = _siguiente;
        _siguiente = (_siguiente + 1) % _slots.Length;

        ref Slot slot = ref _slots[idx];
        slot.posInicio = posSpawn;
        slot.colorBase = color;
        slot.tiempo = 0f;
        slot.duracion = Mathf.Max(0.35f, duracion);
        slot.alturaSubida = 0.36f + 0.12f * escala;
        slot.escalaBase = escala;
        slot.activo = true;

        slot.tmp.text = texto;
        slot.tmp.color = color;
        slot.go.transform.position = posSpawn;
        slot.go.transform.localScale = Vector3.one * (escala * 0.55f);
        OrientarACabeza(slot.go.transform, posSpawn);
        slot.go.SetActive(true);
    }

    public void OcultarTodos()
    {
        if (_slots == null) return;
        for (int i = 0; i < _slots.Length; i++)
        {
            _slots[i].activo = false;
            if (_slots[i].go) _slots[i].go.SetActive(false);
        }
    }

    void Update()
    {
        if (_slots == null) return;
        float dt = Time.deltaTime;

        for (int i = 0; i < _slots.Length; i++)
        {
            if (!_slots[i].activo) continue;

            ref Slot slot = ref _slots[i];
            slot.tiempo += dt;
            float u = slot.tiempo / slot.duracion;
            if (u >= 1f)
            {
                slot.activo = false;
                if (slot.go) slot.go.SetActive(false);
                continue;
            }

            // Subida suave con desaceleración
            float easeOut = 1f - (1f - u) * (1f - u);
            Vector3 pos = slot.posInicio + Vector3.up * (slot.alturaSubida * easeOut);
            slot.go.transform.position = pos;
            OrientarACabeza(slot.go.transform, pos);

            // Pop de escala al nacer
            float factorEscala = u < 0.18f
                ? Mathf.Lerp(0.55f, 1.28f, u / 0.18f)
                : (u < 0.35f
                    ? Mathf.Lerp(1.28f, 1.0f, (u - 0.18f) / 0.17f)
                    : 1.0f);
            slot.go.transform.localScale = Vector3.one * (slot.escalaBase * factorEscala);

            // Desvanecimiento suave al final
            float alpha = u > 0.65f ? Mathf.Clamp01(1f - (u - 0.65f) / 0.35f) : 1f;
            Color c = slot.colorBase;
            c.a = alpha;
            slot.tmp.color = c;
        }
    }

    void OrientarACabeza(Transform t, Vector3 pos)
    {
        if (!_cabeza) return;
        Vector3 dir = pos - _cabeza.position;
        if (dir.sqrMagnitude > 0.0001f)
            t.rotation = Quaternion.LookRotation(dir, Vector3.up);
    }
}
