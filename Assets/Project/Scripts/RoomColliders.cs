using System;
using Meta.XR.MRUtilityKit;
using UnityEngine;

public class RoomColliders : MonoBehaviour
{
    public PhysicsMaterial suelo;
    public PhysicsMaterial mueble;

    public event Action OnCollidersCreados;

    void Start()
    {
        MRUK.Instance.RegisterSceneLoadedCallback(AlCargar);
    }

    void AlCargar()
    {
        foreach (var sala in MRUK.Instance.Rooms)
            Crear(sala);
        OnCollidersCreados?.Invoke();
    }

    void Crear(MRUKRoom sala)
    {
        foreach (var ancla in sala.Anchors)
        {
            if (!ancla || ancla.GetComponentInChildren<Collider>(true) != null)
                continue;

            if (Tiene(ancla, MRUKAnchor.SceneLabels.FLOOR))
                CrearSuelo(ancla);
            else if (Tiene(ancla, MRUKAnchor.SceneLabels.WALL_FACE
                                  | MRUKAnchor.SceneLabels.INNER_WALL_FACE
                                  | MRUKAnchor.SceneLabels.INVISIBLE_WALL_FACE
                                  | MRUKAnchor.SceneLabels.CEILING))
                CrearPared(ancla);
            else if (Tiene(ancla, MRUKAnchor.SceneLabels.TABLE)
                  || Tiene(ancla, MRUKAnchor.SceneLabels.COUCH)
                  || Tiene(ancla, MRUKAnchor.SceneLabels.BED)
                  || Tiene(ancla, MRUKAnchor.SceneLabels.STORAGE)
                  || Tiene(ancla, MRUKAnchor.SceneLabels.OTHER))
                CrearCaja(ancla, mueble);
        }
    }

    void CrearSuelo(MRUKAnchor ancla)
    {
        if (!ancla.PlaneRect.HasValue) return;

        var rect = ancla.PlaneRect.Value;
        Vector3 centroMundo = ancla.transform.TransformPoint(new Vector3(rect.center.x, rect.center.y, 0f));

        Vector3 ejeX = Vector3.ProjectOnPlane(ancla.transform.right, Vector3.up);
        if (ejeX.sqrMagnitude < 0.001f) ejeX = Vector3.right;
        else ejeX.Normalize();
        Vector3 ejeZ = Vector3.Cross(ejeX, Vector3.up).normalized;

        const float grosor = 0.04f;
        var go = new GameObject("ColliderSuelo");
        go.transform.SetParent(ancla.transform, true);
        go.transform.SetPositionAndRotation(
            centroMundo - Vector3.up * (grosor * 0.5f),
            Quaternion.LookRotation(ejeZ, Vector3.up));
        go.transform.localScale = Vector3.one;

        var caja = go.AddComponent<BoxCollider>();
        caja.size = new Vector3(rect.width, grosor, rect.height);
        caja.material = suelo;
    }

    void CrearPared(MRUKAnchor ancla)
    {
        if (ancla.VolumeBounds.HasValue)
        {
            CrearCaja(ancla, mueble);
            return;
        }

        if (!ancla.PlaneRect.HasValue) return;

        var rect = ancla.PlaneRect.Value;
        var go = new GameObject("ColliderPared");
        go.transform.SetParent(ancla.transform, false);
        go.transform.localPosition = new Vector3(rect.center.x, rect.center.y, 0f);

        var caja = go.AddComponent<BoxCollider>();
        caja.size = new Vector3(rect.width, rect.height, 0.08f);
        caja.material = mueble;
    }

    void CrearCaja(MRUKAnchor ancla, PhysicsMaterial material)
    {
        if (ancla.VolumeBounds.HasValue)
        {
            var volumen = ancla.VolumeBounds.Value;
            var go = new GameObject("Collider" + ancla.Label);
            go.transform.SetParent(ancla.transform, false);
            go.transform.localPosition = volumen.center;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            var caja = go.AddComponent<BoxCollider>();
            caja.size = volumen.size;
            caja.material = material;
            return;
        }

        if (!ancla.PlaneRect.HasValue) return;

        var rect = ancla.PlaneRect.Value;
        var plano = new GameObject("Collider" + ancla.Label);
        plano.transform.SetParent(ancla.transform, false);
        plano.transform.localPosition = new Vector3(rect.center.x, rect.center.y, 0f);
        plano.transform.localRotation = Quaternion.identity;
        plano.transform.localScale = Vector3.one;

        var cajaPlano = plano.AddComponent<BoxCollider>();
        cajaPlano.size = new Vector3(rect.width, rect.height, 0.05f);
        cajaPlano.material = material;
    }

    static bool Tiene(MRUKAnchor ancla, MRUKAnchor.SceneLabels etiqueta)
    {
        return (ancla.Label & etiqueta) != 0;
    }
}