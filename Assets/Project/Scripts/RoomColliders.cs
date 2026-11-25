using Meta.XR.MRUtilityKit;
using UnityEngine;

public class RoomColliders : MonoBehaviour
{
    public PhysicsMaterial suelo;
    public PhysicsMaterial mueble;

    void OnEnable()
    {
        MRUK.Instance.RegisterSceneLoadedCallback(AlCargar);
    }
    void AlCargar()
    {
        foreach (var sala in MRUK.Instance.Rooms)
            Crear(sala);
    }

    void Crear(MRUKRoom sala)
    {
        foreach (var ancla in sala.Anchors)
        {
            if (Tiene(ancla, MRUKAnchor.SceneLabels.FLOOR))
                CrearSuelo(ancla);
            else if (Tiene(ancla, MRUKAnchor.SceneLabels.WALL_FACE))
                CrearCaja(ancla, mueble);
            else if (Tiene(ancla, MRUKAnchor.SceneLabels.TABLE)
                  || Tiene(ancla, MRUKAnchor.SceneLabels.COUCH)
                  || Tiene(ancla, MRUKAnchor.SceneLabels.BED)
                  || Tiene(ancla, MRUKAnchor.SceneLabels.STORAGE))
                CrearCaja(ancla, mueble);
        }
    }

    void CrearSuelo(MRUKAnchor ancla)
    {
        if (!ancla.PlaneRect.HasValue) return;

        // En el suelo, la normal del ancla es su eje Z local y apunta hacia arriba.
        var rect = ancla.PlaneRect.Value;
        var go = new GameObject("ColliderSuelo");
        go.transform.SetParent(ancla.transform, false);
        go.transform.localPosition = new Vector3(rect.center.x, rect.center.y, -0.01f);

        var caja = go.AddComponent<BoxCollider>();
        caja.size = new Vector3(rect.width, rect.height, 0.02f);
        caja.material = suelo;
    }

    void CrearCaja(MRUKAnchor ancla, PhysicsMaterial material)
    {
        if (!ancla.VolumeBounds.HasValue) return;

        var volumen = ancla.VolumeBounds.Value;
        var go = new GameObject("Collider" + ancla.Label);
        go.transform.SetParent(ancla.transform, false);
        go.transform.localPosition = volumen.center;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        var caja = go.AddComponent<BoxCollider>();
        caja.size = volumen.size;
        caja.material = material;
    }

    static bool Tiene(MRUKAnchor ancla, MRUKAnchor.SceneLabels etiqueta)
    {
        return (ancla.Label & etiqueta) != 0;
    }
}