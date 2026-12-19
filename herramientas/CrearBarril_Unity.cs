using UnityEditor;
using UnityEngine;

// Crea el prefab del barril flotante (Books & Paints) a partir de Assets/Models/barril_libro.fbx
// - Raiz vacia "barril_libro" con el modelo dentro (el barril con sus piezas)
// - Quita camaras y luces que pudiera traer el FBX
// - Pone una caja de choque que envuelve todo el barril
// - Lo mete en el paquete "pintura_bundle" (el mismo del caballete)
// Menu: Assets > Crear prefab barril
public class CrearBarril
{
    const string FBX = "Assets/Models/barril_libro.fbx";
    const string PREFAB = "Assets/Prefabs/barril_libro.prefab";
    const string BUNDLE = "pintura_bundle";

    [MenuItem("Assets/Crear prefab barril")]
    static void Crear()
    {
        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FBX);
        if (fbx == null) { Debug.LogWarning("BARRIL: no encuentro " + FBX); return; }

        // La malla se tiene que poder leer desde el mod (el trapo ondea moviendo sus puntos)
        ModelImporter imp = (ModelImporter)AssetImporter.GetAtPath(FBX);
        if (!imp.isReadable)
        {
            imp.isReadable = true;
            imp.SaveAndReimport();
            fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FBX);
            Debug.Log("BARRIL: activado Read/Write en el FBX");
        }

        // Si el FBX viniera 100 veces grande, se corrige la escala de importacion
        if (Medir(fbx).size.y > 10f)
        {
            ModelImporter mi = (ModelImporter)AssetImporter.GetAtPath(FBX);
            mi.globalScale = mi.globalScale * 0.01f;
            mi.SaveAndReimport();
            fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FBX);
            Debug.Log("BARRIL: el FBX venia 100 veces grande, escala corregida");
        }

        GameObject raiz = new GameObject("barril_libro");
        GameObject modelo = (GameObject)Object.Instantiate(fbx);
        modelo.name = "barril";   // la raiz del FBX es el propio barril
        modelo.transform.SetParent(raiz.transform, false);
        foreach (Camera c in modelo.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(c.gameObject);
        foreach (Light l in modelo.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(l.gameObject);

        // Caja de choque que envuelve todo
        Bounds b = Medir(raiz);
        BoxCollider caja = raiz.AddComponent<BoxCollider>();
        caja.center = raiz.transform.InverseTransformPoint(b.center);
        caja.size = b.size;

        // Comprobar que estan las piezas que movera el codigo
        string falta = "";
        foreach (string n in new[] { "barril", "palo", "nudo", "trapo", "farol", "cristal" })
            if (Buscar(raiz.transform, n) == null) falta += n + " ";

        PrefabUtility.SaveAsPrefabAsset(raiz, PREFAB);
        Object.DestroyImmediate(raiz);
        AssetImporter.GetAtPath(PREFAB).assetBundleName = BUNDLE;
        AssetDatabase.SaveAssets();

        Debug.Log("BARRIL: prefab creado. Tamano " + b.size.ToString("F3") + " m" +
                  (falta == "" ? ". Estan todas las piezas." : ". FALTAN: " + falta));
    }

    static Bounds Medir(GameObject g)
    {
        Renderer[] rs = g.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(g.transform.position, Vector3.zero);
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static Transform Buscar(Transform t, string n)
    {
        if (t.name == n) return t;
        foreach (Transform h in t) { Transform r = Buscar(h, n); if (r != null) return r; }
        return null;
    }
}
