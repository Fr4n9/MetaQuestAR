#if UNITY_EDITOR
/*
 * GeneradorPrefabsProyecto.cs (Solo Editor)
 * -------------------------------------------------------------------------
 * Herramienta de Editor utilizada para generar y hornear en disco UNA SOLA VEZ
 * los materiales (.mat), materiales físicos (.physicMaterial), la malla
 * AroRaqueta.asset y los prefabs sólidos de Golf, Tenis y Combate en
 * Assets/Project/ (incluidos los modelos FBX reales normalizados).
 *
 * Una vez generados los prefabs y cableados en Juego.unity, los scripts de
 * runtime ya no necesitan construir esos visuales de forma procedural.
 * Este archivo queda excluido de las builds de Quest (#if UNITY_EDITOR) y
 * solo vuelve a ejecutarse si falta algún prefab o si se pulsa manualmente
 * en Unity: "Proyecto MR / Generar y Actualizar Prefabs".
 */
using System.Collections.Generic;
using System.IO;
using Meta.XR.MRUtilityKit;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Herramienta exclusiva del Editor (#if UNITY_EDITOR, no entra en la build de Quest)
/// que se utilizó para generar y hornear en disco una sola vez los materiales URP,
/// PhysicsMaterials, la malla del aro de la raqueta y todos los prefabs del proyecto.
///
/// Una vez generados los prefabs en Assets/Project/Prefabs/, los scripts de runtime
/// ya no construyen geometría procedural ni materiales al vuelo (salvo el pasillo de
/// bolera cuyo largo se adapta dinámicamente a la sala MRUK). Se conserva aquí para
/// documentar el origen de los assets y permitir regenerarlos desde:
///     Proyecto MR -> Generar y Actualizar Prefabs
/// </summary>
[InitializeOnLoad]
public static class GeneradorPrefabsProyecto
{
    const string RutaEscena = "Assets/Project/Scenes/Juego.unity";

    const string DirMaterials = "Assets/Project/Art/Materials";
    const string DirMeshes = "Assets/Project/Art/Meshes";
    const string DirPhysics = "Assets/Project/Art/Physics";

    const string DirPrefabsTenis = "Assets/Project/Prefabs/Tenis";
    const string DirPrefabsCombate = "Assets/Project/Prefabs/Combate";

    const string FbxPelotaTenis = "Assets/Project/Externo/Tennis/fbx/GreenTennisBall.fbx";

    const int VersionPrefabsActual = 10;
    const string PrefVersionKey = "MetaQuestAR_PrefabsVersion";
    const string SessionAutoKey = "MetaQuestAR_PrefabsAutoGenerados_v10";
    const string RutaMatOclusionMRUK = "Assets/Project/Art/Materials/OclusionMRUK.mat";
    const string RutaMatPintadoMRUK = "Assets/Project/Art/Materials/PintadoMRUK.mat";
    const string RutaPrefabDianaDorada = "Assets/Project/Prefabs/Tenis/DianaDoradaTenis.prefab";
    const string RutaPrefabSalaTenis = "Assets/Project/Prefabs/Tenis/SalaEntrenamientoTenis.prefab";
    const string RutaPrefabDronCombate = "Assets/Project/Prefabs/Combate/DronCombate.prefab";
    const string RutaPrefabCraterCombate = "Assets/Project/Prefabs/Combate/CraterCombate.prefab";
    const string RutaPrefabPortalCombate = "Assets/Project/Prefabs/Combate/PortalCombate.prefab";

    static GeneradorPrefabsProyecto()
    {
        if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (SessionState.GetBool(SessionAutoKey, false))
            return;

        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (SessionState.GetBool(SessionAutoKey, false)) return;
            SessionState.SetBool(SessionAutoKey, true);

            bool faltanPrefabs =
                EditorPrefs.GetInt(PrefVersionKey, 0) < VersionPrefabsActual ||
                !File.Exists(Path.Combine(DirPrefabsTenis, "PelotaTenis.prefab")) ||
                !File.Exists(Path.Combine(DirPrefabsTenis, "LanzapelotasTenis.prefab")) ||
                !File.Exists(Path.Combine(DirPrefabsTenis, "RaquetaMano.prefab")) ||
                !File.Exists(Path.Combine(DirPrefabsTenis, "DianaTenis.prefab")) ||
                !File.Exists(RutaPrefabDianaDorada) ||
                !File.Exists(RutaPrefabSalaTenis) ||
                !File.Exists(Path.Combine(DirPrefabsCombate, "GuanteBoxeo.prefab")) ||
                !File.Exists(Path.Combine(DirPrefabsCombate, "SacoBoxeo.prefab")) ||
                !File.Exists(Path.Combine(DirPrefabsCombate, "DummyPvp.prefab")) ||
                !File.Exists(RutaPrefabDronCombate) ||
                !File.Exists(RutaPrefabCraterCombate) ||
                !File.Exists(RutaPrefabPortalCombate);

            if (faltanPrefabs)
                GenerarTodo();
        };
    }

    [MenuItem("Proyecto MR/Generar y Actualizar Prefabs")]
    public static void GenerarTodo()
    {
        AsegurarCarpetas();

        // 1. Physics Materials
        var physPelotaTenis = GuardarPhysicsMaterial($"{DirPhysics}/FisicaPelotaTenis.physicMaterial", 0.78f, 0.35f, 0.35f, PhysicsMaterialCombine.Maximum, PhysicsMaterialCombine.Average);
        var physDronCombate = GuardarPhysicsMaterial($"{DirPhysics}/FisicaDronCombate.physicMaterial", 0.84f, 0.15f, 0.15f, PhysicsMaterialCombine.Maximum, PhysicsMaterialCombine.Minimum);

        // 2. Materials
        var matLanzadorCuerpo = GuardarMaterial($"{DirMaterials}/MatLanzadorCuerpo.mat", new Color(0.16f, 0.19f, 0.24f, 1f), 0.35f, 0f);
        var matLanzadorAcento = GuardarMaterial($"{DirMaterials}/MatLanzadorAcento.mat", new Color(0.92f, 0.42f, 0.12f, 1f), 0.45f, 0f);
        var matLanzadorLed = GuardarMaterial($"{DirMaterials}/MatLanzadorLed.mat", new Color(0.18f, 0.90f, 0.42f, 1f), 0.60f, 0f, emision: true);
        var matPelotaFallback = GuardarMaterial($"{DirMaterials}/MatPelotaTenisFallback.mat", new Color(0.82f, 0.98f, 0.12f, 1f), 0.20f, 0f);

        var matRaquetaMarco = GuardarMaterial($"{DirMaterials}/MatRaquetaMarco.mat", new Color(0.14f, 0.45f, 0.90f, 1f), 0.55f, 0.25f);
        var matRaquetaMarcoPequena = GuardarMaterial($"{DirMaterials}/MatRaquetaMarcoPequena.mat", new Color(0.90f, 0.24f, 0.16f, 1f), 0.55f, 0.25f);
        var matRaquetaMarcoGrande = GuardarMaterial($"{DirMaterials}/MatRaquetaMarcoGrande.mat", new Color(0.14f, 0.74f, 0.40f, 1f), 0.55f, 0.25f);
        var matRaquetaMango = GuardarMaterial($"{DirMaterials}/MatRaquetaMango.mat", new Color(0.12f, 0.13f, 0.16f, 1f), 0.20f, 0.05f);
        var matRaquetaCuerdas = GuardarMaterial($"{DirMaterials}/MatRaquetaCuerdas.mat", new Color(0.95f, 0.96f, 0.98f, 1f), 0.35f, 0f);

        var matGuanteRojo = GuardarMaterial($"{DirMaterials}/MatGuanteRojo.mat", new Color(0.84f, 0.12f, 0.14f, 1f), 0.58f, 0f);
        var matGuanteNegro = GuardarMaterial($"{DirMaterials}/MatGuanteNegro.mat", new Color(0.11f, 0.12f, 0.15f, 1f), 0.35f, 0f);
        var matGuanteBlanco = GuardarMaterial($"{DirMaterials}/MatGuanteBlanco.mat", new Color(0.94f, 0.94f, 0.96f, 1f), 0.30f, 0f);

        var matSacoCuero = GuardarMaterial($"{DirMaterials}/MatSacoCuero.mat", new Color(0.76f, 0.11f, 0.13f, 1f), 0.52f, 0f);
        var matSacoMetal = GuardarMaterial($"{DirMaterials}/MatSacoMetal.mat", new Color(0.32f, 0.35f, 0.40f, 1f), 0.72f, 0.2f);

        var matDummyBase = GuardarMaterial($"{DirMaterials}/MatDummyBase.mat", new Color(0.16f, 0.18f, 0.23f, 1f), 0.35f, 0f);
        var matDummyCuerpo = GuardarMaterial($"{DirMaterials}/MatDummyCuerpo.mat", new Color(0.86f, 0.25f, 0.14f, 1f), 0.50f, 0f);
        var matDummyCabeza = GuardarMaterial($"{DirMaterials}/MatDummyCabeza.mat", new Color(0.95f, 0.78f, 0.20f, 1f), 0.58f, 0f);
        var matDummyDetalle = GuardarMaterial($"{DirMaterials}/MatDummyDetalle.mat", new Color(0.08f, 0.09f, 0.12f, 1f), 0.45f, 0f);

        // Materiales Tenis Breakout (Diana Dorada + Sala de Entrenamiento Indoor, todos opacos Queue = 2000)
        var matDianaDoradaOro = GuardarMaterial($"{DirMaterials}/MatDianaDoradaOro.mat", new Color(0.98f, 0.76f, 0.14f, 1f), 0.78f, 0.75f, emision: true, factorEmision: 0.50f);
        var matDianaDoradaBrillo = GuardarMaterial($"{DirMaterials}/MatDianaDoradaBrillo.mat", new Color(1.00f, 0.94f, 0.48f, 1f), 0.85f, 0.25f, emision: true, factorEmision: 1.25f);
        var matPistaSuelo = GuardarMaterial($"{DirMaterials}/MatPistaTenisSuelo.mat", new Color(0.13f, 0.38f, 0.66f, 1f), 0.22f, 0f);
        var matPistaExterior = GuardarMaterial($"{DirMaterials}/MatPistaTenisExterior.mat", new Color(0.11f, 0.36f, 0.27f, 1f), 0.20f, 0f);
        var matPistaLineas = GuardarMaterial($"{DirMaterials}/MatPistaLineasBlancas.mat", new Color(0.95f, 0.96f, 0.98f, 1f), 0.25f, 0f, emision: true, factorEmision: 0.28f);
        var matPistaRed = GuardarMaterial($"{DirMaterials}/MatPistaTenisRed.mat", new Color(0.11f, 0.13f, 0.16f, 1f), 0.15f, 0f);
        var matSalaPared = GuardarMaterial($"{DirMaterials}/MatSalaTenisPared.mat", new Color(0.13f, 0.19f, 0.28f, 1f), 0.26f, 0f);
        var matSalaTecho = GuardarMaterial($"{DirMaterials}/MatSalaTenisTecho.mat", new Color(0.09f, 0.13f, 0.19f, 1f), 0.20f, 0f);
        var matSalaCercha = GuardarMaterial($"{DirMaterials}/MatSalaTenisCercha.mat", new Color(0.32f, 0.38f, 0.46f, 1f), 0.45f, 0.55f);
        var matSalaFocoLed = GuardarMaterial($"{DirMaterials}/MatSalaTenisFocoLed.mat", new Color(0.96f, 0.98f, 1.00f, 1f), 0.65f, 0f, emision: true, factorEmision: 1.85f);

        // Materiales Defensa MR (Dron volador, cráteres de impacto y portal de pared/mueble)
        var matDronNucleo = GuardarMaterial($"{DirMaterials}/MatDronNucleo.mat", new Color(0.96f, 0.18f, 0.14f, 1f), 0.75f, 0.15f, emision: true, factorEmision: 1.45f);
        var matDronNucleoDevuelto = GuardarMaterial($"{DirMaterials}/MatDronNucleoDevuelto.mat", new Color(0.16f, 0.88f, 1.00f, 1f), 0.85f, 0.10f, emision: true, factorEmision: 1.90f);
        var matDronAro = GuardarMaterial($"{DirMaterials}/MatDronAro.mat", new Color(0.16f, 0.20f, 0.27f, 1f), 0.62f, 0.72f);
        var matDronDetalle = GuardarMaterial($"{DirMaterials}/MatDronDetalle.mat", new Color(1.00f, 0.74f, 0.14f, 1f), 0.75f, 0.25f, emision: true, factorEmision: 1.10f);
        var matCraterCentro = GuardarMaterial($"{DirMaterials}/MatCraterCombateCentro.mat", new Color(0.06f, 0.06f, 0.08f, 1f), 0.15f, 0.05f);
        var matCraterBorde = GuardarMaterial($"{DirMaterials}/MatCraterCombateBorde.mat", new Color(0.18f, 0.84f, 1.00f, 1f), 0.55f, 0.10f, emision: true, factorEmision: 1.40f);
        var matPortalCombate = GuardarMaterial($"{DirMaterials}/MatPortalCombate.mat", new Color(1.00f, 0.30f, 0.12f, 1f), 0.65f, 0.05f, emision: true, factorEmision: 1.80f);

        // 3. Mesh AroRaqueta
        var mallaAro = GuardarMallaAroRaqueta($"{DirMeshes}/AroRaqueta.asset");

        // 4. Prefabs Tenis
        var prefabPelotaTenis = CrearPrefabPelotaTenis(physPelotaTenis, matPelotaFallback);
        var prefabLanzapelotas = CrearPrefabLanzapelotas(prefabPelotaTenis, matLanzadorCuerpo, matLanzadorAcento, matLanzadorLed);
        var prefabRaquetaMano = CrearPrefabRaquetaMano(
            mallaAro,
            matRaquetaMarcoPequena,
            matRaquetaMarco,
            matRaquetaMarcoGrande,
            matRaquetaMango,
            matRaquetaCuerdas);
        var prefabDianaTenis = CrearPrefabDianaTenis();
        var prefabDianaDorada = CrearPrefabDianaDorada(matDianaDoradaOro, matDianaDoradaBrillo);
        var prefabSalaTenis = CrearPrefabSalaEntrenamientoTenis(
            matPistaSuelo,
            matPistaExterior,
            matPistaLineas,
            matPistaRed,
            matSalaPared,
            matSalaTecho,
            matSalaCercha,
            matSalaFocoLed);

        // 5. Prefabs Combate
        var prefabGuante = CrearPrefabGuanteBoxeo(matGuanteRojo, matGuanteNegro, matGuanteBlanco);
        var prefabSaco = CrearPrefabSacoBoxeo(matSacoCuero, matGuanteNegro, matSacoMetal);
        var prefabDummy = CrearPrefabDummyPvp(matDummyBase, matDummyCuerpo, matDummyCabeza, matDummyDetalle);
        var prefabDron = CrearPrefabDronCombate(physDronCombate, matDronNucleo, matDronNucleoDevuelto, matDronAro, matDronDetalle);
        var prefabCraterCombate = CrearPrefabCraterCombate(matCraterCentro, matCraterBorde);
        var prefabPortalCombate = CrearPrefabPortalCombate(matPortalCombate, matDronDetalle);

        EditorPrefs.SetInt(PrefVersionKey, VersionPrefabsActual);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // 6. Cablear escena activa si es Juego.unity
        CablearEscenaSiAbierta(
            prefabLanzapelotas,
            prefabRaquetaMano,
            prefabDianaTenis,
            prefabDianaDorada,
            prefabSalaTenis,
            prefabSaco,
            prefabGuante,
            prefabDummy,
            prefabDron,
            prefabCraterCombate,
            prefabPortalCombate);

        Debug.Log("[GeneradorPrefabsProyecto] Prefabs, materiales y escena actualizados correctamente.");
    }

    static void AsegurarCarpetas()
    {
        string[] carpetas =
        {
            "Assets/Project/Art",
            DirMaterials,
            DirMeshes,
            DirPhysics,
            "Assets/Project/Prefabs",
            DirPrefabsTenis,
            DirPrefabsCombate
        };

        foreach (var c in carpetas)
        {
            if (!AssetDatabase.IsValidFolder(c))
            {
                string parent = Path.GetDirectoryName(c)?.Replace("\\", "/");
                string name = Path.GetFileName(c);
                if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(name))
                    AssetDatabase.CreateFolder(parent, name);
            }
        }
    }

    static PhysicsMaterial GuardarPhysicsMaterial(
        string ruta,
        float bounciness,
        float dynFriction,
        float statFriction,
        PhysicsMaterialCombine bounceCombine,
        PhysicsMaterialCombine frictionCombine)
    {
        var phys = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(ruta);
        if (!phys)
        {
            phys = new PhysicsMaterial(Path.GetFileNameWithoutExtension(ruta));
            AssetDatabase.CreateAsset(phys, ruta);
        }

        phys.bounciness = bounciness;
        phys.dynamicFriction = dynFriction;
        phys.staticFriction = statFriction;
        phys.bounceCombine = bounceCombine;
        phys.frictionCombine = frictionCombine;
        EditorUtility.SetDirty(phys);
        return phys;
    }

    static Material GuardarMaterial(string ruta, Color color, float smoothness, float metallic, bool emision = false, Texture2D textura = null, float factorEmision = 1.4f)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) shader = Shader.Find("Standard");

        var mat = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (!mat)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, ruta);
        }
        else if (mat.shader != shader)
        {
            mat.shader = shader;
        }

        mat.color = color;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (textura)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", textura);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", textura);
        }
        if (emision)
        {
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", color * factorEmision);
        }
        else
        {
            mat.DisableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
        }
        mat.renderQueue = 2000;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Mesh GuardarMallaAroRaqueta(string ruta)
    {
        var mesh = CrearMallaToroEliptico(0.135f, 0.165f, 0.011f, 28, 10);
        var existente = AssetDatabase.LoadAssetAtPath<Mesh>(ruta);
        if (existente)
        {
            EditorUtility.CopySerialized(mesh, existente);
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existente);
            return existente;
        }

        AssetDatabase.CreateAsset(mesh, ruta);
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    static GameObject CrearPrefabPelotaTenis(PhysicsMaterial phys, Material matFallback)
    {
        string ruta = $"{DirPrefabsTenis}/PelotaTenis.prefab";
        var root = new GameObject("PelotaTenis");

        try
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPelotaTenis);
            if (fbx)
            {
                var contenedor = new GameObject("Modelo");
                contenedor.transform.SetParent(root.transform, false);

                var instanciaFbx = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
                instanciaFbx.name = "Malla";
                instanciaFbx.transform.SetParent(contenedor.transform, false);
                EliminarCollidersRecursivo(instanciaFbx);
                AsegurarMaterialURP(instanciaFbx, matFallback);
                NormalizarCentradoUniforme(contenedor.transform, 0.076f);
            }
            else
            {
                var visual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                visual.name = "Modelo";
                visual.transform.SetParent(root.transform, false);
                visual.transform.localScale = Vector3.one * 0.076f;
                Object.DestroyImmediate(visual.GetComponent<Collider>());
                visual.GetComponent<MeshRenderer>().sharedMaterial = matFallback;
            }

            var col = root.AddComponent<SphereCollider>();
            col.radius = 0.038f;
            col.sharedMaterial = phys;

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 0.058f;
            rb.linearDamping = 0.06f;
            rb.angularDamping = 0.10f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            root.AddComponent<PelotaTenis>();
            var rebote = root.AddComponent<SonidoReboteBola>();
            rebote.esTenis = true;

            return PrefabUtility.SaveAsPrefabAsset(root, ruta);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static GameObject CrearPrefabLanzapelotas(GameObject pelotaPrefab, Material matCuerpo, Material matAcento, Material matLed)
    {
        string ruta = $"{DirPrefabsTenis}/LanzapelotasTenis.prefab";
        var root = new GameObject("LanzapelotasTenis");

        try
        {
            CrearParte(PrimitiveType.Cylinder, "Base", new Vector3(0f, 0.03f, 0f),
                Quaternion.identity, new Vector3(0.42f, 0.03f, 0.42f), matCuerpo, root.transform, true);
            CrearParte(PrimitiveType.Cylinder, "Mastil", new Vector3(0f, 0.32f, 0f),
                Quaternion.identity, new Vector3(0.08f, 0.28f, 0.08f), matCuerpo, root.transform, true);

            var cabezal = new GameObject("Cabezal");
            cabezal.transform.SetParent(root.transform, false);
            cabezal.transform.localPosition = new Vector3(0f, 0.62f, 0f);
            cabezal.transform.localRotation = Quaternion.Euler(-16f, 0f, 0f);

            CrearParte(PrimitiveType.Cube, "Caja", Vector3.zero,
                Quaternion.identity, new Vector3(0.24f, 0.22f, 0.34f), matAcento, cabezal.transform, true);
            CrearParte(PrimitiveType.Cylinder, "Canon", new Vector3(0f, 0f, 0.19f),
                Quaternion.Euler(90f, 0f, 0f), new Vector3(0.11f, 0.08f, 0.11f), matCuerpo, cabezal.transform, true);
            var led = CrearParte(PrimitiveType.Sphere, "IndicadorLED", new Vector3(0f, 0.13f, 0.12f),
                Quaternion.identity, new Vector3(0.055f, 0.055f, 0.055f), matLed, cabezal.transform, false);

            var boca = new GameObject("Boquilla");
            boca.transform.SetParent(cabezal.transform, false);
            boca.transform.localPosition = new Vector3(0f, 0f, 0.34f);

            var lanzador = root.AddComponent<LanzapelotasTenis>();
            lanzador.pelotaPrefab = pelotaPrefab;
            lanzador.boquilla = boca.transform;
            lanzador.ledRenderer = led.GetComponent<MeshRenderer>();

            return PrefabUtility.SaveAsPrefabAsset(root, ruta);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static GameObject CrearPrefabRaquetaMano(
        Mesh mallaAro,
        Material matMarcoPequena,
        Material matMarcoNormal,
        Material matMarcoGrande,
        Material matMango,
        Material matCuerdas)
    {
        string ruta = $"{DirPrefabsTenis}/RaquetaMano.prefab";
        var root = new GameObject("RaquetaMano");

        try
        {
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            var visual = new GameObject("VisualRaqueta");
            visual.transform.SetParent(root.transform, false);

            // Mango común ergonómico para los 3 modelos
            CrearParte(PrimitiveType.Cylinder, "Mango",
                new Vector3(0f, 0.03f, 0f), Quaternion.identity, new Vector3(0.034f, 0.055f, 0.028f), matMango, visual.transform, false);

            // 3 variantes de cabeza (Pequeña 0.72x, Normal 1.00x, Grande 1.38x)
            var varPequena = CrearVarianteCabezaRaqueta(visual.transform, "VariantePequena", 0.72f, 0.214f, mallaAro, matMarcoPequena, matCuerdas);
            var varNormal = CrearVarianteCabezaRaqueta(visual.transform, "VarianteNormal", 1.00f, 0.260f, mallaAro, matMarcoNormal, matCuerdas);
            var varGrande = CrearVarianteCabezaRaqueta(visual.transform, "VarianteGrande", 1.38f, 0.323f, mallaAro, matMarcoGrande, matCuerdas);

            varPequena.SetActive(false);
            varNormal.SetActive(true);
            varGrande.SetActive(false);

            var areaGolpe = new GameObject("AreaGolpe");
            areaGolpe.transform.SetParent(root.transform, false);
            areaGolpe.transform.localPosition = new Vector3(0f, 0.260f, 0f);
            var box = areaGolpe.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(0.28f, 0.34f, 0.09f);
            var golpe = areaGolpe.AddComponent<GolpeRaqueta>();

            var raquetaMano = root.AddComponent<RaquetaMano>();
            raquetaMano.visualRaiz = visual;
            raquetaMano.variantePequena = varPequena;
            raquetaMano.varianteNormal = varNormal;
            raquetaMano.varianteGrande = varGrande;
            raquetaMano.triggerCol = box;
            raquetaMano.golpeRaqueta = golpe;
            raquetaMano.tamanoActual = TamanoRaqueta.Normal;

            return PrefabUtility.SaveAsPrefabAsset(root, ruta);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static GameObject CrearVarianteCabezaRaqueta(
        Transform padreVisual,
        string nombre,
        float escalaCabeza,
        float centroCabezaY,
        Mesh mallaAro,
        Material matMarco,
        Material matCuerdas)
    {
        var contenedor = new GameObject(nombre);
        contenedor.transform.SetParent(padreVisual, false);

        float radioX = 0.135f * escalaCabeza;
        float radioY = 0.165f * escalaCabeza;

        // Tapón inferior del color del modelo para identificarlo también en la base
        CrearParte(PrimitiveType.Cylinder, "Tapon",
            new Vector3(0f, -0.025f, 0f), Quaternion.identity, new Vector3(0.040f, 0.008f, 0.034f), matMarco, contenedor.transform, false);

        // Cuello adaptado al ancho de la cabeza
        float cuelloTopX = 0.068f * escalaCabeza;
        float cuelloTopY = centroCabezaY - radioY + 0.033f * escalaCabeza;
        float grosorCuello = Mathf.Lerp(0.012f, 0.016f, (escalaCabeza - 0.72f) / 0.66f);
        CrearBarra(contenedor.transform, "CuelloIzq",
            new Vector3(-0.01f, 0.075f, 0f), new Vector3(-cuelloTopX, cuelloTopY, 0f), grosorCuello, matMarco);
        CrearBarra(contenedor.transform, "CuelloDer",
            new Vector3(0.01f, 0.075f, 0f), new Vector3(cuelloTopX, cuelloTopY, 0f), grosorCuello, matMarco);

        var aro = new GameObject("Aro");
        aro.transform.SetParent(contenedor.transform, false);
        aro.transform.localPosition = new Vector3(0f, centroCabezaY, 0f);
        aro.transform.localScale = new Vector3(escalaCabeza, escalaCabeza, Mathf.Lerp(1f, escalaCabeza, 0.35f));
        aro.AddComponent<MeshFilter>().sharedMesh = mallaAro;
        aro.AddComponent<MeshRenderer>().sharedMaterial = matMarco;

        var cuerdas = new GameObject("Cordaje");
        cuerdas.transform.SetParent(contenedor.transform, false);
        cuerdas.transform.localPosition = new Vector3(0f, centroCabezaY, 0f);

        int halfV = escalaCabeza >= 1.25f ? 4 : (escalaCabeza <= 0.8f ? 2 : 3);
        int halfH = escalaCabeza >= 1.25f ? 5 : (escalaCabeza <= 0.8f ? 3 : 4);
        float pasoV = radioX / (halfV + 1f);
        float pasoH = radioY / (halfH + 1f);

        for (int i = -halfV; i <= halfV; i++)
        {
            float x = i * pasoV;
            float factor = Mathf.Sqrt(Mathf.Max(0.05f, 1f - (x * x) / (radioX * radioX)));
            float largo = radioY * 2f * factor;
            CrearParte(PrimitiveType.Cube, $"CuerdaV{i}",
                new Vector3(x, 0f, 0f), Quaternion.identity, new Vector3(0.0025f, largo, 0.0025f), matCuerdas, cuerdas.transform, false);
        }

        for (int j = -halfH; j <= halfH; j++)
        {
            float y = j * pasoH;
            float factor = Mathf.Sqrt(Mathf.Max(0.05f, 1f - (y * y) / (radioY * radioY)));
            float ancho = radioX * 2f * factor;
            CrearParte(PrimitiveType.Cube, $"CuerdaH{j}",
                new Vector3(0f, y, 0f), Quaternion.identity, new Vector3(ancho, 0.0025f, 0.0025f), matCuerdas, cuerdas.transform, false);
        }

        return contenedor;
    }

    static GameObject CrearPrefabDianaTenis()
    {
        string ruta = $"{DirPrefabsTenis}/DianaTenis.prefab";
        var root = new GameObject("DianaTenis");

        try
        {
            // Trigger generoso frontal (cara +Z mira hacia la sala / jugador); la visual se pinta en la mesh MRUK
            var col = root.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.24f;
            col.center = new Vector3(0f, 0f, 0.08f);

            var diana = root.AddComponent<DianaTenis>();
            diana.triggerCol = col;
            diana.radioVisual = 0.22f;

            return PrefabUtility.SaveAsPrefabAsset(root, ruta);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static GameObject CrearPrefabDianaDorada(Material matOro, Material matBrillo)
    {
        var root = new GameObject("DianaDoradaTenis");

        try
        {
            var col = root.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.34f;
            col.center = Vector3.zero;

            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);

            var disco = CrearParte(PrimitiveType.Cylinder, "DiscoExterno", Vector3.zero,
                Quaternion.Euler(90f, 0f, 0f), new Vector3(0.54f, 0.024f, 0.54f), matOro, visual.transform, false);
            DesactivarSombras(disco);

            var nucleo = CrearParte(PrimitiveType.Cylinder, "Nucleo", new Vector3(0f, 0f, 0.014f),
                Quaternion.Euler(90f, 0f, 0f), new Vector3(0.28f, 0.026f, 0.28f), matBrillo, visual.transform, false);
            DesactivarSombras(nucleo);

            var rombo = CrearParte(PrimitiveType.Cube, "Rombo", Vector3.zero,
                Quaternion.Euler(0f, 0f, 45f), new Vector3(0.16f, 0.16f, 0.09f), matBrillo, visual.transform, false);
            DesactivarSombras(rombo);

            var diana = root.AddComponent<DianaDoradaTenis>();
            diana.visualRaiz = visual.transform;
            diana.triggerCol = col;
            diana.radioTrigger = 0.34f;

            return PrefabUtility.SaveAsPrefabAsset(root, RutaPrefabDianaDorada);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static GameObject CrearPrefabSalaEntrenamientoTenis(
        Material matPistaSuelo,
        Material matPistaExterior,
        Material matLineas,
        Material matRed,
        Material matPared,
        Material matTecho,
        Material matCercha,
        Material matFocoLed)
    {
        var root = new GameObject("SalaEntrenamientoTenis");

        try
        {
            // Recinto cerrado de pabellón indoor de tenis orientado a lo largo de +Z:
            // - X: [-11, +11] (22 m ancho)
            // - Z: [-9, +19]  (28 m largo), centro de la pista desplazado a z = +6.2 m
            //   para que la red quede siempre FUERA de la habitación real (6.2 m por delante del origen).
            // - Suelo rebajado a ySuelo = -0.06 m para que el FLOOR real (OclusionPassthrough en y = 0)
            //   siempre gane el Z-test y nunca se clipee ni traspase la pista dentro de la habitación.
            const float anchoX = 22f;
            const float zMin = -9f;
            const float zMax = 19f;
            const float fondoZ = zMax - zMin;           // 28 m
            const float zCentroPabellon = (zMin + zMax) * 0.5f; // +5 m
            const float altoY = 6.5f;
            const float mitadX = anchoX * 0.5f;         // 11 m
            const float ySuelo = -0.06f;

            // 1. Suelo exterior + pista hard-court interior (orientada a lo largo de Z, red en z = +6.2 m)
            var pistaGrupo = new GameObject("Pista");
            pistaGrupo.transform.SetParent(root.transform, false);

            CrearParteSinSombras(PrimitiveType.Cube, "SueloExterior", new Vector3(0f, ySuelo - 0.04f, zCentroPabellon),
                Quaternion.identity, new Vector3(anchoX + 0.4f, 0.08f, fondoZ + 0.4f), matPistaExterior, pistaGrupo.transform);

            const float zRed = 6.2f;
            const float pistaAnchoX = 10.0f;            // Dobles en X: [-5, +5]
            const float pistaLargoZ = 19.0f;            // Largo en Z: [-3.3, +15.7]
            CrearParteSinSombras(PrimitiveType.Cube, "SueloPistaInterior", new Vector3(0f, ySuelo + 0.002f, zRed),
                Quaternion.identity, new Vector3(pistaAnchoX, 0.004f, pistaLargoZ), matPistaSuelo, pistaGrupo.transform);

            // Líneas reglamentarias blancas (y = ySuelo + 0.005 = -0.055 m, siempre bajo el suelo real)
            float yLin = ySuelo + 0.005f;
            const float grosorLin = 0.08f;
            const float altoLin = 0.003f;
            float halfLargoZ = pistaLargoZ * 0.5f;      // 9.5 m
            float halfDoblesX = pistaAnchoX * 0.5f;     // 5.0 m
            float halfIndivX = 3.8f;
            float distSaqueZ = 5.0f;

            // Líneas de fondo (Sur y Norte)
            CrearParteSinSombras(PrimitiveType.Cube, "LineaFondoSur", new Vector3(0f, yLin, zRed - halfLargoZ),
                Quaternion.identity, new Vector3(pistaAnchoX + grosorLin, altoLin, grosorLin), matLineas, pistaGrupo.transform);
            CrearParteSinSombras(PrimitiveType.Cube, "LineaFondoNorte", new Vector3(0f, yLin, zRed + halfLargoZ),
                Quaternion.identity, new Vector3(pistaAnchoX + grosorLin, altoLin, grosorLin), matLineas, pistaGrupo.transform);

            // Laterales de dobles (Oeste y Este)
            CrearParteSinSombras(PrimitiveType.Cube, "LineaDoblesOeste", new Vector3(-halfDoblesX, yLin, zRed),
                Quaternion.identity, new Vector3(grosorLin, altoLin, pistaLargoZ + grosorLin), matLineas, pistaGrupo.transform);
            CrearParteSinSombras(PrimitiveType.Cube, "LineaDoblesEste", new Vector3(halfDoblesX, yLin, zRed),
                Quaternion.identity, new Vector3(grosorLin, altoLin, pistaLargoZ + grosorLin), matLineas, pistaGrupo.transform);

            // Laterales individuales (pasillos de dobles)
            CrearParteSinSombras(PrimitiveType.Cube, "LineaIndivOeste", new Vector3(-halfIndivX, yLin, zRed),
                Quaternion.identity, new Vector3(grosorLin, altoLin, pistaLargoZ), matLineas, pistaGrupo.transform);
            CrearParteSinSombras(PrimitiveType.Cube, "LineaIndivEste", new Vector3(halfIndivX, yLin, zRed),
                Quaternion.identity, new Vector3(grosorLin, altoLin, pistaLargoZ), matLineas, pistaGrupo.transform);

            // Líneas de saque + línea central de saque + marcas centrales de fondo
            CrearParteSinSombras(PrimitiveType.Cube, "LineaSaqueSur", new Vector3(0f, yLin, zRed - distSaqueZ),
                Quaternion.identity, new Vector3(halfIndivX * 2f, altoLin, grosorLin), matLineas, pistaGrupo.transform);
            CrearParteSinSombras(PrimitiveType.Cube, "LineaSaqueNorte", new Vector3(0f, yLin, zRed + distSaqueZ),
                Quaternion.identity, new Vector3(halfIndivX * 2f, altoLin, grosorLin), matLineas, pistaGrupo.transform);
            CrearParteSinSombras(PrimitiveType.Cube, "LineaCentralSaque", new Vector3(0f, yLin, zRed),
                Quaternion.identity, new Vector3(grosorLin, altoLin, distSaqueZ * 2f), matLineas, pistaGrupo.transform);
            CrearParteSinSombras(PrimitiveType.Cube, "MarcaCentroSur", new Vector3(0f, yLin, zRed - halfLargoZ + 0.14f),
                Quaternion.identity, new Vector3(grosorLin, altoLin, 0.28f), matLineas, pistaGrupo.transform);
            CrearParteSinSombras(PrimitiveType.Cube, "MarcaCentroNorte", new Vector3(0f, yLin, zRed + halfLargoZ - 0.14f),
                Quaternion.identity, new Vector3(grosorLin, altoLin, 0.28f), matLineas, pistaGrupo.transform);

            // 2. Red central adelantada (z = +6.2 m, fuera de la habitación real) con cinta blanca y postes
            var redGrupo = new GameObject("RedCentral");
            redGrupo.transform.SetParent(root.transform, false);
            const float anchoRed = pistaAnchoX + 0.8f;

            CrearParteSinSombras(PrimitiveType.Cube, "MallaRed", new Vector3(0f, ySuelo + 0.45f, zRed),
                Quaternion.identity, new Vector3(anchoRed, 0.84f, 0.035f), matRed, redGrupo.transform);
            CrearParteSinSombras(PrimitiveType.Cube, "CintaSuperiorRed", new Vector3(0f, ySuelo + 0.90f, zRed),
                Quaternion.identity, new Vector3(anchoRed + 0.04f, 0.08f, 0.055f), matLineas, redGrupo.transform);
            CrearParteSinSombras(PrimitiveType.Cube, "CorreaCentroRed", new Vector3(0f, ySuelo + 0.46f, zRed),
                Quaternion.identity, new Vector3(0.06f, 0.90f, 0.06f), matLineas, redGrupo.transform);
            CrearParteSinSombras(PrimitiveType.Cylinder, "PosteRedOeste", new Vector3(-anchoRed * 0.5f - 0.06f, ySuelo + 0.52f, zRed),
                Quaternion.identity, new Vector3(0.11f, 0.52f, 0.11f), matCercha, redGrupo.transform);
            CrearParteSinSombras(PrimitiveType.Cylinder, "PosteRedEste", new Vector3(anchoRed * 0.5f + 0.06f, ySuelo + 0.52f, zRed),
                Quaternion.identity, new Vector3(0.11f, 0.52f, 0.11f), matCercha, redGrupo.transform);

            // 3. Paredes perimetrales cerradas (arrancando en ySuelo para cerrar sin rendijas)
            var paredesGrupo = new GameObject("ParedesPabellon");
            paredesGrupo.transform.SetParent(root.transform, false);
            const float grosorPared = 0.25f;
            float altoMuro = altoY - ySuelo;

            // Norte (+Z = +19 m) y Sur (-Z = -9 m)
            CrearParedClub(paredesGrupo.transform, "ParedNorte", new Vector3(0f, ySuelo, zMax), Quaternion.identity, anchoX + 0.4f, altoMuro, grosorPared,
                -1f, matPared, matPistaExterior, matPistaSuelo, matLineas, matCercha, columnas: 6);
            CrearParedClub(paredesGrupo.transform, "ParedSur", new Vector3(0f, ySuelo, zMin), Quaternion.identity, anchoX + 0.4f, altoMuro, grosorPared,
                1f, matPared, matPistaExterior, matPistaSuelo, matLineas, matCercha, columnas: 6);

            // Este (+X = +11 m) y Oeste (-X = -11 m)
            CrearParedClub(paredesGrupo.transform, "ParedEste", new Vector3(mitadX, ySuelo, zCentroPabellon), Quaternion.Euler(0f, 90f, 0f), fondoZ + 0.4f, altoMuro, grosorPared,
                -1f, matPared, matPistaExterior, matPistaSuelo, matLineas, matCercha, columnas: 7);
            CrearParedClub(paredesGrupo.transform, "ParedOeste", new Vector3(-mitadX, ySuelo, zCentroPabellon), Quaternion.Euler(0f, 90f, 0f), fondoZ + 0.4f, altoMuro, grosorPared,
                1f, matPared, matPistaExterior, matPistaSuelo, matLineas, matCercha, columnas: 7);

            // 4. Techo cerrado de pabellón (y = 6.5 m) + cerchas metálicas + filas de focos LED emisivos
            var techoGrupo = new GameObject("TechoPabellon");
            techoGrupo.transform.SetParent(root.transform, false);

            CrearParteSinSombras(PrimitiveType.Cube, "CubiertaSuperior", new Vector3(0f, altoY + 0.12f, zCentroPabellon),
                Quaternion.identity, new Vector3(anchoX + 0.6f, 0.24f, fondoZ + 0.6f), matTecho, techoGrupo.transform);

            // Cerchas metálicas transversales a lo largo de Z (7 cerchas cubriendo desde atrás del jugador hasta el fondo)
            float[] zCerchas = { -6.0f, -2.0f, 2.0f, 6.0f, 10.0f, 14.0f, 17.5f };
            for (int i = 0; i < zCerchas.Length; i++)
            {
                CrearParteSinSombras(PrimitiveType.Cube, $"CerchaTransversal_{i}", new Vector3(0f, altoY - 0.22f, zCerchas[i]),
                    Quaternion.identity, new Vector3(anchoX, 0.36f, 0.26f), matCercha, techoGrupo.transform);
            }

            // Correas metálicas longitudinales a lo largo de X (3)
            float[] xCorreas = { -5.5f, 0f, 5.5f };
            for (int j = 0; j < xCorreas.Length; j++)
            {
                CrearParteSinSombras(PrimitiveType.Cube, $"CorreaLongitudinal_{j}", new Vector3(xCorreas[j], altoY - 0.08f, zCentroPabellon),
                    Quaternion.identity, new Vector3(0.18f, 0.16f, fondoZ), matCercha, techoGrupo.transform);
            }

            // Filas de focos LED emisivos mirando hacia abajo (7 x 3 = 21 luminarias)
            for (int i = 0; i < zCerchas.Length; i++)
            {
                float z = zCerchas[i];
                for (int j = 0; j < xCorreas.Length; j++)
                {
                    float x = xCorreas[j];
                    CrearParteSinSombras(PrimitiveType.Cube, $"CarcasaFoco_{i}_{j}", new Vector3(x, altoY - 0.44f, z),
                        Quaternion.identity, new Vector3(0.42f, 0.08f, 1.15f), matCercha, techoGrupo.transform);
                    CrearParteSinSombras(PrimitiveType.Cube, $"PanelLed_{i}_{j}", new Vector3(x, altoY - 0.49f, z),
                        Quaternion.identity, new Vector3(0.32f, 0.04f, 1.02f), matFocoLed, techoGrupo.transform);
                }
            }

            return PrefabUtility.SaveAsPrefabAsset(root, RutaPrefabSalaTenis);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static void CrearParedClub(
        Transform padre,
        string nombre,
        Vector3 posBase,
        Quaternion rot,
        float ancho,
        float alto,
        float grosor,
        float ladoInteriorZ,
        Material matPared,
        Material matZocalo,
        Material matBanda,
        Material matLinea,
        Material matColumna,
        int columnas)
    {
        var grupo = new GameObject(nombre);
        grupo.transform.SetParent(padre, false);
        grupo.transform.localPosition = posBase;
        grupo.transform.localRotation = rot;

        // Muro principal opaco cerrado
        CrearParteSinSombras(PrimitiveType.Cube, "Muro", new Vector3(0f, alto * 0.5f, 0f),
            Quaternion.identity, new Vector3(ancho, alto, grosor), matPared, grupo.transform);

        float zInt = ladoInteriorZ * (grosor * 0.5f + 0.02f);

        // Zócalo deportivo inferior (verde club) + ribete blanco + banda azul superior
        CrearParteSinSombras(PrimitiveType.Cube, "Zocalo", new Vector3(0f, 0.72f, zInt),
            Quaternion.identity, new Vector3(ancho - 0.2f, 1.44f, 0.04f), matZocalo, grupo.transform);
        CrearParteSinSombras(PrimitiveType.Cube, "RibeteZocalo", new Vector3(0f, 1.48f, zInt + ladoInteriorZ * 0.01f),
            Quaternion.identity, new Vector3(ancho - 0.2f, 0.08f, 0.05f), matLinea, grupo.transform);
        CrearParteSinSombras(PrimitiveType.Cube, "BandaClubSuperior", new Vector3(0f, 4.45f, zInt),
            Quaternion.identity, new Vector3(ancho - 0.2f, 0.55f, 0.04f), matBanda, grupo.transform);

        // Pilares estructurales verticales para paralaje claro al mover la cabeza
        float zCol = ladoInteriorZ * (grosor * 0.5f + 0.14f);
        for (int i = 0; i < columnas; i++)
        {
            float u = columnas == 1 ? 0.5f : (float)i / (columnas - 1);
            float x = Mathf.Lerp(-ancho * 0.44f, ancho * 0.44f, u);
            CrearParteSinSombras(PrimitiveType.Cube, $"Pilar_{i}", new Vector3(x, alto * 0.5f, zCol),
                Quaternion.identity, new Vector3(0.28f, alto, 0.28f), matColumna, grupo.transform);
        }
    }

    static GameObject CrearParteSinSombras(PrimitiveType tipo, string nombre, Vector3 pos, Quaternion rot, Vector3 escala, Material mat, Transform padre)
    {
        var go = CrearParte(tipo, nombre, pos, rot, escala, mat, padre, conCollider: false);
        DesactivarSombras(go);
        return go;
    }

    static void DesactivarSombras(GameObject go)
    {
        if (!go) return;
        var mr = go.GetComponent<MeshRenderer>();
        if (mr)
        {
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }
    }

    static GameObject CrearPrefabGuanteBoxeo(Material matRojo, Material matNegro, Material matBlanco)
    {
        string ruta = $"{DirPrefabsCombate}/GuanteBoxeo.prefab";
        var root = new GameObject("GuanteBoxeo");

        try
        {
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            var col = root.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.082f;
            col.center = new Vector3(0f, 0f, 0.015f);

            var visualRaiz = new GameObject("VisualGuante");
            visualRaiz.transform.SetParent(root.transform, false);

            CrearParte(PrimitiveType.Sphere, "Cuerpo", new Vector3(0f, 0.005f, 0.01f),
                Quaternion.identity, new Vector3(0.118f, 0.095f, 0.145f), matRojo, visualRaiz.transform, false);
            CrearParte(PrimitiveType.Sphere, "Nudillos", new Vector3(0f, 0.004f, 0.048f),
                Quaternion.identity, new Vector3(0.106f, 0.082f, 0.085f), matRojo, visualRaiz.transform, false);
            CrearParte(PrimitiveType.Sphere, "Pulgar", new Vector3(-0.056f, -0.01f, 0.015f),
                Quaternion.Euler(12f, 20f, 0f), new Vector3(0.052f, 0.052f, 0.085f), matRojo, visualRaiz.transform, false);
            CrearParte(PrimitiveType.Cylinder, "Munequera", new Vector3(0f, 0f, -0.068f),
                Quaternion.Euler(90f, 0f, 0f), new Vector3(0.082f, 0.036f, 0.072f), matNegro, visualRaiz.transform, false);
            CrearParte(PrimitiveType.Cylinder, "Ribete", new Vector3(0f, 0f, -0.042f),
                Quaternion.Euler(90f, 0f, 0f), new Vector3(0.087f, 0.008f, 0.077f), matBlanco, visualRaiz.transform, false);

            var guante = root.AddComponent<GuanteBoxeo>();
            guante.visualRaiz = visualRaiz;
            guante.triggerCol = col;
            guante.cuerpo = rb;

            return PrefabUtility.SaveAsPrefabAsset(root, ruta);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static GameObject CrearPrefabSacoBoxeo(Material matCuero, Material matNegro, Material matMetal)
    {
        string ruta = $"{DirPrefabsCombate}/SacoBoxeo.prefab";
        var root = new GameObject("SacoBoxeo");

        try
        {
            const float radioSaco = 0.165f;
            const float alturaSaco = 0.86f;
            const float cadenaReal = 0.34f;
            const float altoEstructura = 2.02f;
            const float zPoste = -0.56f;

            var soporte = new GameObject("SoporteYSaco");
            soporte.transform.SetParent(root.transform, false);

            CrearParte(PrimitiveType.Cube, "BaseCentral",
                new Vector3(0f, 0.02f, zPoste * 0.65f), Quaternion.identity,
                new Vector3(0.08f, 0.04f, Mathf.Abs(zPoste) + 0.32f), matNegro, soporte.transform, false);
            CrearParte(PrimitiveType.Cube, "BaseTransversal",
                new Vector3(0f, 0.02f, zPoste), Quaternion.identity,
                new Vector3(0.68f, 0.04f, 0.08f), matNegro, soporte.transform, false);
            CrearParte(PrimitiveType.Cube, "BaseFrontal",
                new Vector3(0f, 0.015f, 0.05f), Quaternion.identity,
                new Vector3(0.46f, 0.03f, 0.07f), matNegro, soporte.transform, false);

            var poste = CrearParte(PrimitiveType.Cylinder, "PosteVertical",
                new Vector3(0f, altoEstructura * 0.5f, zPoste), Quaternion.identity,
                new Vector3(0.065f, altoEstructura * 0.5f, 0.065f), matNegro, soporte.transform, false);
            var brazo = CrearParte(PrimitiveType.Cube, "BrazoSuperior",
                new Vector3(0f, altoEstructura, zPoste * 0.5f), Quaternion.identity,
                new Vector3(0.065f, 0.065f, Mathf.Abs(zPoste) + 0.08f), matNegro, soporte.transform, false);

            var pivote = new GameObject("PivoteCadena");
            pivote.transform.SetParent(soporte.transform, false);
            pivote.transform.localPosition = new Vector3(0f, altoEstructura - 0.03f, 0f);

            CrearParte(PrimitiveType.Cylinder, "Mosqueton",
                new Vector3(0f, -0.02f, 0f), Quaternion.identity,
                new Vector3(0.038f, 0.022f, 0.038f), matMetal, pivote.transform, false);
            var cadena = CrearParte(PrimitiveType.Cylinder, "Cadena",
                new Vector3(0f, -cadenaReal * 0.5f, 0f), Quaternion.identity,
                new Vector3(0.022f, cadenaReal * 0.5f, 0.022f), matMetal, pivote.transform, false);

            var cuerpoSaco = new GameObject("CuerpoSaco");
            cuerpoSaco.transform.SetParent(pivote.transform, false);
            cuerpoSaco.transform.localPosition = new Vector3(0f, -(cadenaReal + alturaSaco * 0.5f), 0f);

            var cap = cuerpoSaco.AddComponent<CapsuleCollider>();
            cap.isTrigger = false;
            cap.radius = radioSaco;
            cap.height = alturaSaco;
            cap.direction = 1;

            float semiAltoCilindro = Mathf.Max(0.1f, (alturaSaco - radioSaco * 1.1f) * 0.5f);
            CrearParte(PrimitiveType.Cylinder, "CilindroCuero",
                Vector3.zero, Quaternion.identity,
                new Vector3(radioSaco * 2f, semiAltoCilindro, radioSaco * 2f), matCuero, cuerpoSaco.transform, false);
            CrearParte(PrimitiveType.Sphere, "TapaSuperior",
                new Vector3(0f, semiAltoCilindro, 0f), Quaternion.identity,
                new Vector3(radioSaco * 2f, radioSaco * 1.1f, radioSaco * 2f), matNegro, cuerpoSaco.transform, false);
            CrearParte(PrimitiveType.Sphere, "TapaInferior",
                new Vector3(0f, -semiAltoCilindro, 0f), Quaternion.identity,
                new Vector3(radioSaco * 2f, radioSaco * 1.1f, radioSaco * 2f), matNegro, cuerpoSaco.transform, false);

            CrearParte(PrimitiveType.Cylinder, "BandaSuperior",
                new Vector3(0f, semiAltoCilindro - 0.05f, 0f), Quaternion.identity,
                new Vector3(radioSaco * 2.04f, 0.032f, radioSaco * 2.04f), matNegro, cuerpoSaco.transform, false);
            CrearParte(PrimitiveType.Cylinder, "BandaInferior",
                new Vector3(0f, -semiAltoCilindro + 0.05f, 0f), Quaternion.identity,
                new Vector3(radioSaco * 2.04f, 0.032f, radioSaco * 2.04f), matNegro, cuerpoSaco.transform, false);

            for (int i = 0; i < 4; i++)
            {
                float ang = i * 90f * Mathf.Deg2Rad;
                Vector3 bordeTop = new Vector3(Mathf.Cos(ang) * radioSaco * 0.78f, semiAltoCilindro + 0.02f, Mathf.Sin(ang) * radioSaco * 0.78f);
                Vector3 topeCadena = new Vector3(0f, alturaSaco * 0.5f + 0.02f, 0f);
                Vector3 delta = topeCadena - bordeTop;
                Quaternion rotCorrea = Quaternion.FromToRotation(Vector3.up, delta.normalized);

                CrearParte(PrimitiveType.Cube, $"Correa_{i}",
                    (bordeTop + topeCadena) * 0.5f, rotCorrea,
                    new Vector3(0.022f, delta.magnitude, 0.008f), matNegro, cuerpoSaco.transform, false);
            }

            var saco = root.AddComponent<SacoBoxeo>();
            saco.soporteRaiz = soporte.transform;
            saco.pivoteCadena = pivote.transform;
            saco.cuerpoSaco = cuerpoSaco.transform;
            saco.posteVertical = poste.transform;
            saco.brazoSuperior = brazo.transform;
            saco.cadenaVisual = cadena.transform;

            return PrefabUtility.SaveAsPrefabAsset(root, ruta);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static GameObject CrearPrefabDummyPvp(Material matBase, Material matCuerpo, Material matCabeza, Material matDetalle)
    {
        string ruta = $"{DirPrefabsCombate}/DummyPvp.prefab";
        var root = new GameObject("DummyPvp");

        try
        {
            var col = root.AddComponent<CapsuleCollider>();
            col.isTrigger = false;
            col.radius = 0.25f;
            col.height = 1.35f;
            col.center = new Vector3(0f, 0.90f, 0f);
            col.direction = 1;

            CrearParte(PrimitiveType.Cylinder, "BaseSuelo",
                new Vector3(0f, 0.025f, 0f), Quaternion.identity,
                new Vector3(0.46f, 0.025f, 0.46f), matBase, root.transform, false);

            var pivote = new GameObject("PivoteCuerpo");
            pivote.transform.SetParent(root.transform, false);

            CrearParte(PrimitiveType.Cylinder, "Poste",
                new Vector3(0f, 0.38f, 0f), Quaternion.identity,
                new Vector3(0.09f, 0.36f, 0.09f), matDetalle, pivote.transform, false);
            var torso = CrearParte(PrimitiveType.Capsule, "Torso",
                new Vector3(0f, 0.90f, 0f), Quaternion.identity,
                new Vector3(0.36f, 0.32f, 0.26f), matCuerpo, pivote.transform, false);
            CrearParte(PrimitiveType.Cylinder, "Cinturon",
                new Vector3(0f, 0.64f, 0f), Quaternion.identity,
                new Vector3(0.35f, 0.045f, 0.25f), matDetalle, pivote.transform, false);
            var brazoIzq = CrearParte(PrimitiveType.Capsule, "BrazoIzq",
                new Vector3(-0.22f, 0.96f, 0.11f), Quaternion.Euler(48f, -15f, 18f),
                new Vector3(0.11f, 0.20f, 0.11f), matCuerpo, pivote.transform, false);
            var brazoDer = CrearParte(PrimitiveType.Capsule, "BrazoDer",
                new Vector3(0.22f, 0.96f, 0.11f), Quaternion.Euler(48f, 15f, -18f),
                new Vector3(0.11f, 0.20f, 0.11f), matCuerpo, pivote.transform, false);
            CrearParte(PrimitiveType.Sphere, "GuardiaIzq",
                new Vector3(-0.15f, 1.12f, 0.24f), Quaternion.identity,
                new Vector3(0.12f, 0.12f, 0.12f), matDetalle, pivote.transform, false);
            CrearParte(PrimitiveType.Sphere, "GuardiaDer",
                new Vector3(0.15f, 1.12f, 0.24f), Quaternion.identity,
                new Vector3(0.12f, 0.12f, 0.12f), matDetalle, pivote.transform, false);
            CrearParte(PrimitiveType.Sphere, "Cabeza",
                new Vector3(0f, 1.35f, 0f), Quaternion.identity,
                new Vector3(0.24f, 0.26f, 0.24f), matCabeza, pivote.transform, false);
            CrearParte(PrimitiveType.Cube, "Visor",
                new Vector3(0f, 1.37f, 0.105f), Quaternion.identity,
                new Vector3(0.16f, 0.06f, 0.06f), matDetalle, pivote.transform, false);

            var dummy = root.AddComponent<DummyPvp>();
            dummy.pivoteCuerpo = pivote.transform;
            dummy.colisionador = col;
            dummy.renderersCuerpo = new[]
            {
                torso.GetComponent<Renderer>(),
                brazoIzq.GetComponent<Renderer>(),
                brazoDer.GetComponent<Renderer>()
            };

            return PrefabUtility.SaveAsPrefabAsset(root, ruta);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static GameObject CrearPrefabDronCombate(
        PhysicsMaterial physDron,
        Material matNucleo,
        Material matNucleoDevuelto,
        Material matAro,
        Material matDetalle)
    {
        var root = new GameObject("DronCombate");

        try
        {
            var col = root.AddComponent<SphereCollider>();
            col.radius = 0.15f;
            col.center = Vector3.zero;
            col.isTrigger = true;
            col.sharedMaterial = physDron;

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 0.35f;
            rb.linearDamping = 0.06f;
            rb.angularDamping = 0.08f;
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);

            // Núcleo brillante central
            var nucleo = CrearParteSinSombras(PrimitiveType.Sphere, "Nucleo", Vector3.zero,
                Quaternion.identity, Vector3.one * 0.175f, matNucleo, visual.transform);

            // Escudo / aros metálicos exteriores giratorios
            var aro = new GameObject("AroExterior");
            aro.transform.SetParent(visual.transform, false);

            // 4 placas de escudo orbitando el núcleo
            const float radioEscudo = 0.125f;
            for (int i = 0; i < 4; i++)
            {
                float ang = i * 90f;
                Quaternion rot = Quaternion.Euler(0f, ang, 0f);
                Vector3 pos = rot * (Vector3.forward * radioEscudo);
                CrearParteSinSombras(PrimitiveType.Cube, $"Escudo_{i}", pos,
                    rot, new Vector3(0.095f, 0.055f, 0.022f), matAro, aro.transform);
                CrearParteSinSombras(PrimitiveType.Cube, $"LuzEscudo_{i}", pos + rot * (Vector3.forward * 0.013f),
                    rot, new Vector3(0.055f, 0.016f, 0.010f), matDetalle, aro.transform);
            }

            // Aro ecuatorial fino y aletas diagonales para silueta clara al volar
            CrearParteSinSombras(PrimitiveType.Cylinder, "AnilloEcuatorial", Vector3.zero,
                Quaternion.identity, new Vector3(0.27f, 0.010f, 0.27f), matAro, aro.transform);
            CrearParteSinSombras(PrimitiveType.Cube, "AletaDiagA", Vector3.zero,
                Quaternion.Euler(45f, 0f, 45f), new Vector3(0.27f, 0.024f, 0.024f), matDetalle, aro.transform);
            CrearParteSinSombras(PrimitiveType.Cube, "AletaDiagB", Vector3.zero,
                Quaternion.Euler(-45f, 0f, -45f), new Vector3(0.27f, 0.024f, 0.024f), matDetalle, aro.transform);

            var dron = root.AddComponent<DronCombate>();
            dron.visualRaiz = visual.transform;
            dron.aroExterior = aro.transform;
            dron.rendererNucleo = nucleo.GetComponent<Renderer>();
            dron.colisionador = col;
            dron.cuerpo = rb;
            dron.materialNucleoAlerta = matNucleo;
            dron.materialNucleoDevuelto = matNucleoDevuelto;

            return PrefabUtility.SaveAsPrefabAsset(root, RutaPrefabDronCombate);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static GameObject CrearPrefabCraterCombate(Material matCentro, Material matBorde)
    {
        var root = new GameObject("CraterCombate");

        try
        {
            // Parche 3D opaco orientado con +Z hacia la normal de la superficie EffectMesh
            CrearParteSinSombras(PrimitiveType.Cylinder, "BordeEnergia", new Vector3(0f, 0f, 0.004f),
                Quaternion.Euler(90f, 0f, 0f), new Vector3(0.24f, 0.004f, 0.24f), matBorde, root.transform);
            CrearParteSinSombras(PrimitiveType.Cylinder, "NucleoOscuro", new Vector3(0f, 0f, 0.008f),
                Quaternion.Euler(90f, 0f, 0f), new Vector3(0.17f, 0.005f, 0.17f), matCentro, root.transform);

            // 5 grietas radiales oscuras + 3 destellos de energía
            for (int i = 0; i < 5; i++)
            {
                float ang = i * 72f + 18f;
                float rad = ang * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Cos(rad) * 0.135f, Mathf.Sin(rad) * 0.135f, 0.006f);
                CrearParteSinSombras(PrimitiveType.Cube, $"Grieta_{i}", pos,
                    Quaternion.Euler(0f, 0f, ang), new Vector3(0.15f, 0.018f, 0.006f), matCentro, root.transform);
            }

            for (int i = 0; i < 3; i++)
            {
                float ang = i * 120f + 50f;
                float rad = ang * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Cos(rad) * 0.115f, Mathf.Sin(rad) * 0.115f, 0.007f);
                CrearParteSinSombras(PrimitiveType.Cube, $"FisuraLuz_{i}", pos,
                    Quaternion.Euler(0f, 0f, ang), new Vector3(0.11f, 0.012f, 0.007f), matBorde, root.transform);
            }

            return PrefabUtility.SaveAsPrefabAsset(root, RutaPrefabCraterCombate);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static GameObject CrearPrefabPortalCombate(Material matPortal, Material matAcento)
    {
        var root = new GameObject("PortalCombate");

        try
        {
            // Destello/portal de salida sobre la superficie de pared o mueble (+Z = normal hacia la sala)
            CrearParteSinSombras(PrimitiveType.Cylinder, "DiscoPortal", new Vector3(0f, 0f, 0.006f),
                Quaternion.Euler(90f, 0f, 0f), new Vector3(0.36f, 0.005f, 0.36f), matPortal, root.transform);
            CrearParteSinSombras(PrimitiveType.Cube, "RomboPortal", new Vector3(0f, 0f, 0.012f),
                Quaternion.Euler(0f, 0f, 45f), new Vector3(0.22f, 0.22f, 0.008f), matAcento, root.transform);

            return PrefabUtility.SaveAsPrefabAsset(root, RutaPrefabPortalCombate);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static void CablearEscenaSiAbierta(
        GameObject lanzapelotasPrefab,
        GameObject raquetaManoPrefab,
        GameObject dianaTenisPrefab,
        GameObject dianaDoradaPrefab,
        GameObject salaTenisPrefab,
        GameObject sacoPrefab,
        GameObject guantePrefab,
        GameObject dummyPrefab,
        GameObject dronCombatePrefab,
        GameObject craterCombatePrefab,
        GameObject portalCombatePrefab)
    {
        Scene escena = SceneManager.GetActiveScene();
        if (!escena.IsValid() || escena.path != RutaEscena)
            return;

        bool modificada = false;

        var tenis = Object.FindFirstObjectByType<TenisManager>();
        if (tenis)
        {
            tenis.lanzapelotasPrefab = lanzapelotasPrefab;
            tenis.raquetaPrefab = raquetaManoPrefab;
            tenis.dianaPrefab = dianaTenisPrefab;
            if (dianaDoradaPrefab) tenis.dianaDoradaPrefab = dianaDoradaPrefab;
            if (salaTenisPrefab) tenis.escenarioExteriorPersonalizado = salaTenisPrefab;
            EditorUtility.SetDirty(tenis);
            modificada = true;
        }

        var partida = Object.FindFirstObjectByType<Partida>();
        var palo = Object.FindFirstObjectByType<SelectorPalo>();
        if (partida && palo)
        {
            partida.selectorPalo = palo;
            var paloMano = palo.GetComponent<PaloMano>();
            if (!paloMano) paloMano = palo.gameObject.AddComponent<PaloMano>();
            partida.paloMano = paloMano;
            EditorUtility.SetDirty(partida);
            modificada = true;
        }

        var playSpace = Object.FindFirstObjectByType<PlaySpace>();
        ControladorGuantesCombate guantesCombate = null;
        if (playSpace)
        {
            if (palo) playSpace.palo = palo.transform;

            var pintor = Object.FindFirstObjectByType<PintorMeshMRUK>();
            if (!pintor) pintor = playSpace.gameObject.AddComponent<PintorMeshMRUK>();
            if (CablearPintadoMRUKEnEscena(pintor, playSpace, tenis, partida))
                modificada = true;

            guantesCombate = playSpace.GetComponent<ControladorGuantesCombate>();
            if (!guantesCombate) guantesCombate = playSpace.gameObject.AddComponent<ControladorGuantesCombate>();
            guantesCombate.guantePrefab = guantePrefab;
            EditorUtility.SetDirty(guantesCombate);

            var gm = playSpace.GetComponent<GameManager>();
            if (!gm) gm = playSpace.gameObject.AddComponent<GameManager>();
            gm.ResolverReferencias();
            EditorUtility.SetDirty(gm);

            var historia = playSpace.GetComponent<ModoHistoriaManager>();
            if (!historia) historia = playSpace.gameObject.AddComponent<ModoHistoriaManager>();
            EditorUtility.SetDirty(historia);
            modificada = true;
        }

        var boxeo = Object.FindFirstObjectByType<BoxeoManager>();
        if (boxeo)
        {
            boxeo.sacoPrefab = sacoPrefab;
            boxeo.guantePrefab = guantePrefab;
            if (guantesCombate) boxeo.guantesCombate = guantesCombate;
            EditorUtility.SetDirty(boxeo);
            modificada = true;
        }

        var pvp = Object.FindFirstObjectByType<PvpManager>();
        if (pvp)
        {
            pvp.dummyPrefab = dummyPrefab;
            if (dronCombatePrefab) pvp.dronPrefab = dronCombatePrefab;
            if (craterCombatePrefab) pvp.craterPrefab = craterCombatePrefab;
            if (portalCombatePrefab) pvp.portalPrefab = portalCombatePrefab;
            pvp.roomColliders = Object.FindFirstObjectByType<RoomColliders>();
            pvp.modificadorMesh = Object.FindFirstObjectByType<ModificadorMeshMRUK>();
            pvp.guantePrefab = guantePrefab;
            if (guantesCombate) pvp.guantesCombate = guantesCombate;
            EditorUtility.SetDirty(pvp);
            modificada = true;
        }

        if (modificada)
        {
            EditorSceneManager.MarkSceneDirty(escena);
            EditorSceneManager.SaveScene(escena);
        }
    }

    [MenuItem("Proyecto MR/Configurar Pintado MRUK en Escena")]
    public static void ConfigurarPintadoMRUKMenu()
    {
        Scene escena = SceneManager.GetActiveScene();
        if (!escena.IsValid() || escena.path != RutaEscena)
        {
            if (File.Exists(RutaEscena))
                escena = EditorSceneManager.OpenScene(RutaEscena);
        }

        var playSpace = Object.FindFirstObjectByType<PlaySpace>();
        var tenis = Object.FindFirstObjectByType<TenisManager>();
        var partida = Object.FindFirstObjectByType<Partida>();
        var pintor = Object.FindFirstObjectByType<PintorMeshMRUK>();

        if (!pintor && playSpace)
            pintor = playSpace.gameObject.AddComponent<PintorMeshMRUK>();

        if (CablearPintadoMRUKEnEscena(pintor, playSpace, tenis, partida))
        {
            EditorSceneManager.MarkSceneDirty(escena);
            EditorSceneManager.SaveScene(escena);
            Debug.Log("[GeneradorPrefabsProyecto] PintorMeshMRUK y EffectMesh configurados en Juego.unity.");
        }
    }

    static bool CablearPintadoMRUKEnEscena(
        PintorMeshMRUK pintor,
        PlaySpace playSpace,
        TenisManager tenis,
        Partida partida)
    {
        bool modificada = false;
        var effectMesh = Object.FindFirstObjectByType<EffectMesh>();
        var matOclusion = AssetDatabase.LoadAssetAtPath<Material>(RutaMatOclusionMRUK);
        var matPintado = AssetDatabase.LoadAssetAtPath<Material>(RutaMatPintadoMRUK);

        if (effectMesh)
        {
            effectMesh.Labels |= MRUKAnchor.SceneLabels.FLOOR | MRUKAnchor.SceneLabels.CEILING;
            if (matOclusion) effectMesh.MeshMaterial = matOclusion;
            EditorUtility.SetDirty(effectMesh);
            modificada = true;
        }

        if (pintor)
        {
            pintor.effectMesh = effectMesh;
            if (matOclusion) pintor.materialOclusion = matOclusion;
            if (matPintado) pintor.materialPintado = matPintado;
            EditorUtility.SetDirty(pintor);
            modificada = true;
        }

        var guia = playSpace ? playSpace.GetComponent<GuiaVisual>() : Object.FindFirstObjectByType<GuiaVisual>();
        if (guia && pintor)
        {
            guia.pintorMesh = pintor;
            EditorUtility.SetDirty(guia);
            modificada = true;
        }

        if (partida && pintor)
        {
            partida.pintorMesh = pintor;
            EditorUtility.SetDirty(partida);
            modificada = true;
        }

        var modificador = playSpace ? playSpace.GetComponent<ModificadorMeshMRUK>() : Object.FindFirstObjectByType<ModificadorMeshMRUK>();
        if (!modificador && playSpace) modificador = playSpace.gameObject.AddComponent<ModificadorMeshMRUK>();
        if (modificador)
        {
            modificador.effectMesh = effectMesh;
            modificador.pintorMesh = pintor;
            modificador.espacio = playSpace;
            EditorUtility.SetDirty(modificador);
            modificada = true;
        }

        if (partida && modificador)
        {
            partida.modificadorMesh = modificador;
            EditorUtility.SetDirty(partida);
            modificada = true;
        }

        var gm = playSpace ? playSpace.GetComponent<GameManager>() : Object.FindFirstObjectByType<GameManager>();
        if (gm)
        {
            if (modificador) gm.modificadorMesh = modificador;
            if (pintor) gm.pintorMesh = pintor;
            EditorUtility.SetDirty(gm);
            modificada = true;
        }

        if (tenis && pintor)
        {
            tenis.pintorMesh = pintor;
            var prefabDianaDorada = AssetDatabase.LoadAssetAtPath<GameObject>(RutaPrefabDianaDorada);
            var prefabSalaTenis = AssetDatabase.LoadAssetAtPath<GameObject>(RutaPrefabSalaTenis);
            if (prefabDianaDorada) tenis.dianaDoradaPrefab = prefabDianaDorada;
            if (prefabSalaTenis) tenis.escenarioExteriorPersonalizado = prefabSalaTenis;

            var breakout = playSpace ? playSpace.GetComponent<BreakoutEntornoMRUK>() : Object.FindFirstObjectByType<BreakoutEntornoMRUK>();
            if (!breakout && playSpace) breakout = playSpace.gameObject.AddComponent<BreakoutEntornoMRUK>();
            if (breakout)
            {
                breakout.espacio = playSpace;
                breakout.effectMesh = effectMesh;
                breakout.pintorMesh = pintor;
                if (modificador) breakout.modificadorMesh = modificador;
                breakout.roomColliders = Object.FindFirstObjectByType<RoomColliders>();
                if (prefabDianaDorada) breakout.dianaDoradaPrefab = prefabDianaDorada;
                if (prefabSalaTenis) breakout.escenarioExteriorPersonalizado = prefabSalaTenis;
                tenis.breakoutEntorno = breakout;
                EditorUtility.SetDirty(breakout);
            }

            EditorUtility.SetDirty(tenis);
            modificada = true;
        }

        return modificada;
    }

    static void AsegurarMaterialURP(GameObject go, Material matFallback)
    {
        if (!matFallback) return;
        var rends = go.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rends.Length; i++)
        {
            var mat = rends[i].sharedMaterial;
            if (!mat || !mat.shader || !mat.shader.name.Contains("Universal Render Pipeline"))
                rends[i].sharedMaterial = matFallback;
        }
    }

    static void EliminarCollidersRecursivo(GameObject go)
    {
        var cols = go.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++)
            Object.DestroyImmediate(cols[i]);
    }

    static void AplicarMaterialRecursivo(GameObject go, Material mat)
    {
        if (!mat) return;
        var rends = go.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rends.Length; i++)
            rends[i].sharedMaterial = mat;
    }

    static void NormalizarCentradoUniforme(Transform objetivo, float diametroObjetivo)
    {
        if (!CalcularBounds(objetivo, out Bounds bounds)) return;
        float maxExt = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
        if (maxExt <= 1e-5f) return;

        float escala = diametroObjetivo / maxExt;
        objetivo.localScale = Vector3.one * escala;
        if (CalcularBounds(objetivo, out Bounds b2))
            objetivo.localPosition -= b2.center;
    }

    static void NormalizarPivoteEnBase(Transform objetivo, float alturaObjetivo)
    {
        if (!CalcularBounds(objetivo, out Bounds bounds)) return;
        if (bounds.size.y <= 1e-5f) return;

        float escala = alturaObjetivo / bounds.size.y;
        objetivo.localScale = Vector3.one * escala;
        if (CalcularBounds(objetivo, out Bounds b2))
            objetivo.localPosition -= new Vector3(b2.center.x, b2.min.y, b2.center.z);
    }

    static bool CalcularBounds(Transform raiz, out Bounds total)
    {
        var rends = raiz.GetComponentsInChildren<Renderer>(true);
        total = default;
        bool iniciado = false;
        for (int i = 0; i < rends.Length; i++)
        {
            if (!rends[i]) continue;
            if (!iniciado)
            {
                total = rends[i].bounds;
                iniciado = true;
            }
            else
            {
                total.Encapsulate(rends[i].bounds);
            }
        }
        return iniciado;
    }

    static GameObject CrearParte(PrimitiveType tipo, string nombre, Vector3 pos, Quaternion rot, Vector3 escala, Material mat, Transform padre, bool conCollider)
    {
        var go = GameObject.CreatePrimitive(tipo);
        go.name = nombre;
        go.transform.SetParent(padre, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = escala;

        if (!conCollider)
        {
            var col = go.GetComponent<Collider>();
            if (col) Object.DestroyImmediate(col);
        }

        var mr = go.GetComponent<MeshRenderer>();
        if (mr) mr.sharedMaterial = mat;
        return go;
    }

    static void CrearBarra(Transform padre, string nombre, Vector3 a, Vector3 b, float diametro, Material mat)
    {
        Vector3 delta = b - a;
        float largo = delta.magnitude;
        if (largo < 0.001f) return;
        Quaternion rot = Quaternion.FromToRotation(Vector3.up, delta.normalized);
        CrearParte(PrimitiveType.Cylinder, nombre, (a + b) * 0.5f, rot,
            new Vector3(diametro, largo * 0.5f, diametro), mat, padre, false);
    }

    static Mesh CrearMallaToroEliptico(float rx, float ry, float rTubo, int segAnillo, int segTubo)
    {
        var mesh = new Mesh { name = "AroRaqueta" };
        int vertsPorAnillo = segTubo + 1;
        int totalVerts = (segAnillo + 1) * vertsPorAnillo;
        var verts = new Vector3[totalVerts];
        var normals = new Vector3[totalVerts];
        var tris = new int[segAnillo * segTubo * 6];

        for (int i = 0; i <= segAnillo; i++)
        {
            float u = (float)i / segAnillo * Mathf.PI * 2f;
            float cosU = Mathf.Cos(u);
            float sinU = Mathf.Sin(u);
            Vector3 centro = new Vector3(cosU * rx, sinU * ry, 0f);
            Vector3 radial = new Vector3(cosU / rx, sinU / ry, 0f).normalized;

            for (int j = 0; j <= segTubo; j++)
            {
                float v = (float)j / segTubo * Mathf.PI * 2f;
                Vector3 normal = radial * Mathf.Cos(v) + Vector3.forward * Mathf.Sin(v);
                int idx = i * vertsPorAnillo + j;
                verts[idx] = centro + normal * rTubo;
                normals[idx] = normal.normalized;
            }
        }

        int t = 0;
        for (int i = 0; i < segAnillo; i++)
        {
            for (int j = 0; j < segTubo; j++)
            {
                int a = i * vertsPorAnillo + j;
                int b = (i + 1) * vertsPorAnillo + j;
                int c = (i + 1) * vertsPorAnillo + j + 1;
                int d = i * vertsPorAnillo + j + 1;

                tris[t++] = a; tris[t++] = b; tris[t++] = d;
                tris[t++] = b; tris[t++] = c; tris[t++] = d;
            }
        }

        mesh.vertices = verts;
        mesh.normals = normals;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
        return mesh;
    }
}
#endif
