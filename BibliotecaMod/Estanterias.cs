using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace BibliotecaMod
{
    // ======================= Las estanterias =======================
    // Dos muebles hechos desde el codigo, de madera:
    //  - Balda de pared (24807): una tabla con dos topes a los lados; se cuelga en la pared y se clava con el martillo.
    //  - Libreria (24808): mueble de suelo con 4 baldas.
    // Con un libro en la mano, apuntas a la estanteria y haces clic: el libro se pone de pie en la balda a la que
    // apuntas, con el lomo hacia ti, al lado de los que ya hay. Para cogerlo, lo coges como cualquier objeto.
    public partial class Plugin
    {
        public const int IndiceBalda = 24807, IndiceLibreria = 24808;
        public static GameObject PrefabBalda, PrefabLibreria;

        // Medidas (metros). Delante de la estanteria es -Z (hacia ti); detras, +Z (contra la pared)
        public const float BaldaAncho = 0.90f, BaldaFondo = 0.25f, Grueso = 0.022f;
        public const float LibAncho = 0.82f, LibFondo = 0.26f, LibAlto = 1.60f;
        public static readonly float[] AlturasBalda = { 0f };                          // la balda de pared: la tabla esta en y = 0
        public static readonly float[] AlturasLibreria = { 0.08f, 0.44f, 0.80f, 1.16f }; // encima de cada balda de la libreria

        private void PrepararEstanterias()
        {
            Material madera = MaterialLibro(TexturaMadera());   // nogal oscuro con vetas

            // ---- Balda de pared ----
            List<Vector3> v = new List<Vector3>(); List<Vector3> n = new List<Vector3>(); List<int> t = new List<int>();
            float a = BaldaAncho / 2f, f = BaldaFondo / 2f;
            // El juego cuelga los objetos de pared con la espalda (z = 0) contra la pared: todo el mueble va delante (z < 0)
            Caja(v, n, t, new Vector3(0f, -Grueso / 2f, -f), new Vector3(BaldaAncho, Grueso, BaldaFondo));              // la tabla
            Caja(v, n, t, new Vector3(-a + Grueso / 2f, 0.09f, -f), new Vector3(Grueso, 0.18f, BaldaFondo));           // tope izquierdo
            Caja(v, n, t, new Vector3(a - Grueso / 2f, 0.09f, -f), new Vector3(Grueso, 0.18f, BaldaFondo));            // tope derecho
            Caja(v, n, t, new Vector3(0f, 0.04f, -0.008f), new Vector3(BaldaAncho, 0.08f, 0.016f));                      // liston de atras (contra la pared)
            foreach (float x in new[] { -a + 0.12f, a - 0.12f })                                                          // escuadras de debajo
            {
                Caja(v, n, t, new Vector3(x, -0.07f, -0.01f), new Vector3(0.025f, 0.12f, 0.02f));
                Caja(v, n, t, new Vector3(x, -0.03f, -f), new Vector3(0.025f, 0.025f, BaldaFondo * 0.8f));
            }
            PrefabBalda = MuebleLibros("bookshelf", v, n, t, madera, 15, 2.5f, IndiceBalda, AlturasBalda, BaldaAncho - 2f * Grueso, -BaldaFondo);
            ShipItem sb = PrefabBalda.GetComponent<ShipItem>();
            sb.big = false;
            sb.wallAttachment = true;   // se cuelga en la pared y se clava con el martillo, como los cuadros

            // (la libreria de suelo se quito: solo queda la balda de pared)
        }

        private GameObject MuebleLibros(string nombre, List<Vector3> v, List<Vector3> n, List<int> t, Material mat,
                                        int precio, float masa, int indice, float[] alturas, float ancho, float frente)
        {
            Mesh m = new Mesh();
            m.name = nombre;
            m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0);
            // UV de caja: cada cara toma la textura de frente; la veta sigue a lo largo de cada tabla
            List<Vector2> uv = new List<Vector2>(v.Count);
            for (int i = 0; i < v.Count; i++)
            {
                Vector3 p = v[i], q = n[i];
                Vector2 c;
                if (Mathf.Abs(q.x) > 0.5f) c = new Vector2(p.y, p.z);        // lados: veta de arriba abajo
                else if (Mathf.Abs(q.y) > 0.5f) c = new Vector2(p.x, p.z);   // tablas: veta de lado a lado
                else c = new Vector2(p.x, p.y);                              // frentes y fondo: veta de lado a lado
                uv.Add(c * 1.6f);
            }
            m.SetUVs(0, uv);
            m.RecalculateBounds();
            GameObject go = new GameObject(nombre);
            go.transform.SetParent(almacenLibros.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            BoxCollider col = go.AddComponent<BoxCollider>();
            col.center = m.bounds.center;
            col.size = m.bounds.size;
            EstanteriaItem e = go.AddComponent<EstanteriaItem>();
            Preparar(e, nombre, precio, masa, 1.2f, -0.55f, indice);   // en la mano, por debajo del punto de mira (si no, el juego se queja en el log)
            e.alturas = alturas;
            e.ancho = ancho;
            e.frente = frente;
            return go;
        }

        // Textura de madera hecha en el momento: nogal oscuro con vetas largas onduladas y algun nudo suave
        private static Texture2D texMadera;
        private static Texture2D TexturaMadera()
        {
            if (texMadera != null) return texMadera;
            const int n = 256;
            texMadera = new Texture2D(n, n, TextureFormat.RGB24, true);
            texMadera.wrapMode = TextureWrapMode.Repeat;
            // Como la madera de los barcos del juego: pardo apagado, vetas anchas y difuminadas a lo largo de la tabla
            Color oscuro = new Color(0.30f, 0.22f, 0.17f), claro = new Color(0.50f, 0.38f, 0.30f);
            Color[] c = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = x / (float)n, w = y / (float)n;
                    float onda = Mathf.PerlinNoise(u * 1.5f, w * 3f) * 0.6f;
                    float franjas = Mathf.PerlinNoise(u * 1.2f + 3f, w * 10f + onda * 4f);        // manchas largas y suaves
                    float finas = Mathf.PerlinNoise(u * 2.5f + 11f, w * 28f + onda * 6f) * 0.35f;  // alguna veta mas estrecha, sin borde marcado
                    float t = Mathf.Clamp01(0.15f + franjas * 0.75f + finas - 0.12f);
                    c[y * n + x] = Color.Lerp(oscuro, claro, t);
                }
            texMadera.SetPixels(c);
            texMadera.Apply(true);
            return texMadera;
        }

        // Una caja de 6 caras planas (cada cara con su normal: aristas marcadas, como un mueble)
        private static void Caja(List<Vector3> v, List<Vector3> n, List<int> t, Vector3 c, Vector3 tam)
        {
            Vector3 h = tam / 2f;
            Vector3[] ejes = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (Vector3 e in ejes)
            {
                Vector3 u = Mathf.Abs(e.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 w = Vector3.Cross(e, u);
                Vector3 centro = c + Vector3.Scale(e, h);
                Vector3 du = Vector3.Scale(u, h), dw = Vector3.Scale(w, h);
                int b = v.Count;
                v.Add(centro - du - dw); v.Add(centro - du + dw); v.Add(centro + du + dw); v.Add(centro + du - dw);
                for (int i = 0; i < 4; i++) n.Add(e);
                // orden para que la cara mire hacia fuera (e)
                // Unity: la cara se ve por el lado hacia el que apunta Cross(b-a, c-a)
                if (Vector3.Dot(Vector3.Cross(v[b + 1] - v[b], v[b + 2] - v[b]), e) > 0f) { t.Add(b); t.Add(b + 1); t.Add(b + 2); t.Add(b); t.Add(b + 2); t.Add(b + 3); }
                else { t.Add(b); t.Add(b + 2); t.Add(b + 1); t.Add(b); t.Add(b + 3); t.Add(b + 2); }
            }
        }

#if DEBUG
        // F11: una balda de pared y una libreria delante de ti (para probar)
        private IEnumerator EstanteriasDePrueba()
        {
            Camera cam = Camera.main;
            if (cam == null || !registrados) yield break;
            Vector3 delante = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            Vector3 derecha = Vector3.Cross(Vector3.up, delante);
            Quaternion giro = Quaternion.LookRotation(delante, Vector3.up);   // el frente (-Z) hacia ti
            yield return CrearObjeto(IndiceBalda, cam.transform.position + delante * 1.4f + derecha * 1.1f, giro);
            Logger.LogInfo("PRUEBA: balda de pared y libreria creadas delante de ti");
        }
#endif
    }

    // El mueble de los libros: guarda que libros hay en cada balda y los coloca de pie, uno al lado del otro
    public class EstanteriaItem : ShipItem
    {
        public float[] alturas;   // altura de la superficie de cada balda
        public float ancho, frente;   // frente: la z del borde de delante de las baldas
        private List<ShipItem>[] baldas;
        private readonly Dictionary<ShipItem, float> desde = new Dictionary<ShipItem, float>();
        private float empezo = -1f, proxima;
        private static FieldInfo campoAtt;
        private const float Hueco = 0.003f;   // aire entre libros

        public static readonly List<EstanteriaItem> todas = new List<EstanteriaItem>();
        private void OnEnable() { if (!todas.Contains(this)) todas.Add(this); }
        private void OnDisable() { todas.Remove(this); }

        private List<ShipItem>[] Baldas()
        {
            if (baldas == null) { baldas = new List<ShipItem>[alturas.Length]; for (int i = 0; i < baldas.Length; i++) baldas[i] = new List<ShipItem>(); }
            return baldas;
        }
        private static float Grosor(ShipItem s)
        {
            LibroItem l = s as LibroItem;
            Plugin.DatosLibro d = l != null ? l.Datos : null;
            return d != null ? d.Grosor : 0.03f;
        }
        // El cuaderno es mas grande que los demas: de pie sobresale por arriba y un par de dedos por delante
        private static float Escala(ShipItem s)
        {
            LibroItem l = s as LibroItem;
            Plugin.DatosLibro d = l != null ? l.Datos : null;
            return d != null ? d.Escala : 1f;
        }
        private float Ocupado(int b) { float o = 0f; foreach (ShipItem s in Baldas()[b]) o += Grosor(s) + Hueco; return o; }
        private bool Cabe(int b, ShipItem s) { return Ocupado(b) + Grosor(s) <= ancho; }
        private bool Tiene(ShipItem s) { foreach (List<ShipItem> l in Baldas()) if (l.Contains(s)) return true; return false; }

        // La estanteria donde esta este libro (o null)
        public static EstanteriaItem De(ShipItem libro)
        {
            if (libro == null) return null;
            foreach (EstanteriaItem e in todas) if (e != null && e.Tiene(libro)) return e;
            return null;
        }

        // La balda a la que apuntas (por la altura del punto que miras); si esta llena, la mas cercana con sitio
        private int BaldaApuntada(ShipItem s)
        {
            Transform yo = itemRigidbodyC != null ? itemRigidbodyC.transform : transform;
            float y = 0f;
            Camera cam = Camera.main;
            if (cam != null)
            {
                Plane frente = new Plane(yo.forward, yo.position);
                Ray r = new Ray(cam.transform.position, cam.transform.forward);
                float d;
                if (frente.Raycast(r, out d)) y = yo.InverseTransformPoint(r.GetPoint(d)).y;
            }
            int mejor = -1; float dMejor = float.MaxValue;
            for (int b = 0; b < alturas.Length; b++)
            {
                if (!Cabe(b, s)) continue;
                float centro = alturas[b] + Plugin.AltoLibro / 2f;
                float dd = Mathf.Abs(y - centro);
                if (dd < dMejor) { dMejor = dd; mejor = b; }
            }
            return mejor;
        }

        // El contorno que se ilumina al mirarla: el de una caja sencilla (la tabla), no el de cada pieza del mueble
        private bool contornoHecho;
        private void ContornoSencillo()
        {
            if (contornoHecho) return;
            cakeslice.Outline[] os = GetComponents<cakeslice.Outline>();
            if (os.Length == 0) return;   // el juego lo crea al arrancar
            contornoHecho = true;
            MeshFilter mf = GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;
            Bounds b = mf.sharedMesh.bounds;
            GameObject caja = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(caja.GetComponent<Collider>());
            caja.name = "contorno";
            caja.transform.SetParent(transform, false);
            caja.transform.localPosition = new Vector3(b.center.x, -Plugin.Grueso / 2f, b.center.z);
            caja.transform.localScale = new Vector3(b.size.x, Plugin.Grueso, b.size.z);
            MeshRenderer r = caja.GetComponent<MeshRenderer>();
            r.enabled = false;
            foreach (cakeslice.Outline o in os) { o.meshRenderer = r; o.meshFilter = caja.GetComponent<MeshFilter>(); }
        }

        public bool Admite(ShipItem s) { return s is LibroItem && sold && held == null && !Tiene(s); }

        public override bool OnItemClick(PickupableItem heldItem)
        {
            ShipItem s = heldItem as ShipItem;
            if (s == null || !Admite(s)) return base.OnItemClick(heldItem);
            int b = BaldaApuntada(s);
            if (b < 0) return base.OnItemClick(heldItem);   // no cabe en ninguna balda
            Baldas()[b].Add(s); desde[s] = Time.time;
            return true;   // el juego lo suelta de la mano; nosotros lo ponemos en la balda
        }

        private static void Sujetar(ShipItem s, bool si)
        {
            if (s == null || s.itemRigidbodyC == null) return;
            if (campoAtt == null) campoAtt = s.itemRigidbodyC.GetType().GetField("attached", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (campoAtt != null) campoAtt.SetValue(s.itemRigidbodyC, si);
            Rigidbody rb = s.itemRigidbodyC.GetComponent<Rigidbody>();
            if (rb != null && si) { rb.velocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        }

        // Donde va cada libro: de pie, lomo hacia ti (-Z), en fila desde la izquierda
        private Vector3 Sitio(int b, float x, ShipItem s)
        {
            float e = Escala(s), z = Mathf.Min(frente + 0.012f, -0.022f - Plugin.AnchoLibro * e) + Plugin.AnchoLibro * e / 2f;   // sin meterse en el liston de atras
            return new Vector3(-ancho / 2f + x + Grosor(s) / 2f, alturas[b] + Plugin.AltoLibro * e / 2f + 0.002f, z);
        }
        private static readonly Quaternion Giro = Quaternion.Euler(0f, -90f, 0f);   // el lomo (-X del libro) mira a -Z

        public override void ExtraLateUpdate()
        {
            base.ExtraLateUpdate();
            ContornoSencillo();
            if (!sold || itemRigidbodyC == null || alturas == null) return;
            if (empezo < 0f) empezo = Time.time;
            Transform yo = itemRigidbodyC.transform;
            List<ShipItem>[] bs = Baldas();
            if (held != null)
            {
                // Si te llevas la estanteria, los libros se caen
                foreach (List<ShipItem> l in bs) { foreach (ShipItem s in l) Sujetar(s, false); l.Clear(); }
                return;
            }
            for (int b = 0; b < bs.Length; b++)
            {
                float x = 0f;
                for (int i = 0; i < bs[b].Count; i++)
                {
                    ShipItem s = bs[b][i];
                    float t0; desde.TryGetValue(s, out t0);
                    if (s == null || (s.held != null && Time.time - t0 > 0.4f)) { if (s != null) { Sujetar(s, false); desde.Remove(s); } bs[b].RemoveAt(i); i--; continue; }   // lo has cogido
                    if (s.held != null) { x += Grosor(s) + Hueco; continue; }   // aun se esta soltando de la mano
                    Sujetar(s, true);
                    s.itemRigidbodyC.transform.position = yo.TransformPoint(Sitio(b, x, s));
                    s.itemRigidbodyC.transform.rotation = yo.rotation * Giro;
                    x += Grosor(s) + Hueco;
                }
            }
            // Al cargar la partida: durante unos segundos recoge los libros que estan en sus baldas (antes de que caigan)
            if (Time.time - empezo < 6f && Time.time >= proxima)
            {
                proxima = Time.time + 0.1f;
                List<KeyValuePair<float, ShipItem>>[] nuevos = new List<KeyValuePair<float, ShipItem>>[bs.Length];
                foreach (LibroItem l in FindObjectsOfType<LibroItem>())
                {
                    if (l == null || !l.sold || l.held != null || l.itemRigidbodyC == null || De(l) != null) continue;
                    Vector3 p = yo.InverseTransformPoint(l.itemRigidbodyC.transform.position);
                    if (Mathf.Abs(p.x) > ancho / 2f + 0.02f || p.z < frente - 0.07f || p.z > frente + Plugin.AnchoLibro + 0.08f) continue;
                    for (int b = 0; b < bs.Length; b++)
                    {
                        float c = alturas[b] + Plugin.AltoLibro * Escala(l) / 2f;
                        if (Mathf.Abs(p.y - c) > 0.08f) continue;
                        if (nuevos[b] == null) nuevos[b] = new List<KeyValuePair<float, ShipItem>>();
                        nuevos[b].Add(new KeyValuePair<float, ShipItem>(p.x, l));
                        break;
                    }
                }
                for (int b = 0; b < bs.Length; b++)
                {
                    if (nuevos[b] == null) continue;
                    nuevos[b].Sort((q, w) => q.Key.CompareTo(w.Key));   // en el mismo orden en que estaban
                    foreach (KeyValuePair<float, ShipItem> q in nuevos[b]) if (Cabe(b, q.Value)) { bs[b].Add(q.Value); desde[q.Value] = Time.time; }
                }
            }
        }
    }
}
