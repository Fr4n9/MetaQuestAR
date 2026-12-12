using Meta.XR.MRUtilityKit;
using UnityEngine;

/// <summary>
/// Genera colliders físicos para suelos, paredes y muebles detectados por MRUK.
/// </summary>
public class RoomColliders : MonoBehaviour
{
    private const float GrosorSuelo = 0.04f;
    private const float GrosorPared = 0.08f;
    private const float GrosorPlanoMueble = 0.05f;
    private const float UmbralEjeHorizontalCuadrado = 0.001f;

    private static readonly MRUKAnchor.SceneLabels EtiquetasMuebles =
        MRUKAnchor.SceneLabels.TABLE | MRUKAnchor.SceneLabels.COUCH |
        MRUKAnchor.SceneLabels.BED | MRUKAnchor.SceneLabels.STORAGE |
        MRUKAnchor.SceneLabels.OTHER;

    [Header("Materiales físicos")]
    public PhysicsMaterial suelo;
    public PhysicsMaterial mueble;

    private void Start()
    {
        MRUK.Instance.RegisterSceneLoadedCallback(AlCargar);
    }

    private void AlCargar()
    {
        foreach (MRUKRoom sala in MRUK.Instance.Rooms)
            CrearCollidersSala(sala);
    }

    private void CrearCollidersSala(MRUKRoom sala)
    {
        foreach (MRUKAnchor ancla in sala.Anchors)
        {
            if (TieneEtiqueta(ancla, MRUKAnchor.SceneLabels.FLOOR))
                CrearSuelo(ancla);
            else if (TieneEtiqueta(ancla, MRUKAnchor.SceneLabels.WALL_FACE))
                CrearPared(ancla);
            else if (TieneEtiqueta(ancla, EtiquetasMuebles))
                CrearCaja(ancla, mueble);
        }
    }

    private void CrearSuelo(MRUKAnchor ancla)
    {
        if (!ancla.PlaneRect.HasValue)
            return;

        Rect rect = ancla.PlaneRect.Value;
        Vector3 centroMundo = ancla.transform.TransformPoint(new Vector3(rect.center.x, rect.center.y, 0f));

        Vector3 ejeX = Vector3.ProjectOnPlane(ancla.transform.right, Vector3.up);
        ejeX = ejeX.sqrMagnitude < UmbralEjeHorizontalCuadrado ? Vector3.right : ejeX.normalized;
        Vector3 ejeZ = Vector3.Cross(ejeX, Vector3.up).normalized;

        var go = new GameObject("ColliderSuelo");
        go.transform.SetParent(ancla.transform, true);
        go.transform.SetPositionAndRotation(
            centroMundo - Vector3.up * (GrosorSuelo * 0.5f),
            Quaternion.LookRotation(ejeZ, Vector3.up));
        go.transform.localScale = Vector3.one;

        BoxCollider caja = go.AddComponent<BoxCollider>();
        caja.size = new Vector3(rect.width, GrosorSuelo, rect.height);
        caja.material = suelo;
    }

    private void CrearPared(MRUKAnchor ancla)
    {
        if (ancla.VolumeBounds.HasValue)
        {
            CrearCaja(ancla, mueble);
            return;
        }

        if (!ancla.PlaneRect.HasValue)
            return;

        Rect rect = ancla.PlaneRect.Value;
        CrearColliderLocal(
            ancla,
            "ColliderPared",
            new Vector3(rect.center.x, rect.center.y, 0f),
            new Vector3(rect.width, rect.height, GrosorPared),
            mueble);
    }

    private void CrearCaja(MRUKAnchor ancla, PhysicsMaterial material)
    {
        string nombre = "Collider" + ancla.Label;

        if (ancla.VolumeBounds.HasValue)
        {
            Bounds volumen = ancla.VolumeBounds.Value;
            CrearColliderLocal(ancla, nombre, volumen.center, volumen.size, material);
            return;
        }

        if (!ancla.PlaneRect.HasValue)
            return;

        Rect rect = ancla.PlaneRect.Value;
        CrearColliderLocal(
            ancla,
            nombre,
            new Vector3(rect.center.x, rect.center.y, 0f),
            new Vector3(rect.width, rect.height, GrosorPlanoMueble),
            material);
    }

    private static void CrearColliderLocal(
        MRUKAnchor ancla,
        string nombre,
        Vector3 posicionLocal,
        Vector3 tamano,
        PhysicsMaterial material)
    {
        var go = new GameObject(nombre);
        go.transform.SetParent(ancla.transform, false);
        go.transform.localPosition = posicionLocal;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        BoxCollider caja = go.AddComponent<BoxCollider>();
        caja.size = tamano;
        caja.material = material;
    }

    private static bool TieneEtiqueta(MRUKAnchor ancla, MRUKAnchor.SceneLabels etiquetas)
    {
        return (ancla.Label & etiquetas) != 0;
    }
}
