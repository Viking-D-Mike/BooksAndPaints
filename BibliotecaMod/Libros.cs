using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx.Configuration;
using UnityEngine;

namespace BibliotecaMod
{
    // ======================= Los libros: modelo cerrado y abierto, hechos desde el codigo =======================
    // Cada libro usa una sola imagen (Recursos/libro_<clave>.jpg, 1024x1024) con todo: tapa, contratapa, lomo,
    // cantos de las hojas, cuero liso, papel y guardas. Los trozos (en pixeles, desde arriba a la izquierda):
    public partial class Plugin
    {
        public class DatosLibro
        {
            public string Clave, Nombre, Autor;
            public string Archivo;      // libro propio: el .txt del jugador (null = uno de los nuestros)
            public bool EnBlanco;       // el libro en blanco (se convierte en el libro que elijas)
            public bool Diario;         // el cuaderno para escribir y dibujar (Diario.cs)
            public bool CuadernoExportado;   // un libro propio que es un cuaderno exportado (.epub con la marca): hojas enteras, sin margenes
            public Vector3[] EsquinasHoja;   // donde estan las dos hojas en el libro abierto
            public int Indice, Precio;
            public float Grosor, Escala = 1f;   // Escala: cuanto mas grande que los demas (el cuaderno)
            public GameObject Prefab;
            public Mesh Cerrado, Abierto;
            public Material Cuero, Papel;
            public List<Linea[]> Paginas;   // el texto ya repartido en paginas (se hace al abrirlo la primera vez)
        }
        public static readonly List<DatosLibro> Libros = new List<DatosLibro>();
        private static GameObject almacenLibros;
        public static ConfigEntry<float> LibroManoDist, LibroManoAlto, LibroAbierto, LeerDist, LeerAlto;
        public static ConfigEntry<float> DistLectura;   // del jugador: lo cerca que tiene el libro al leer (Shift + rueda)
        public static ConfigEntry<int> LetraLectura;    // del jugador: el tamano de la letra (+ y - al leer)

        public const float AnchoLibro = 0.19f, AltoLibro = 0.28f, Tapa = 0.003f, Saliente = 0.004f;

        private static readonly RectInt TFrente = new RectInt(0, 0, 384, 576), TDetras = new RectInt(384, 0, 384, 576),
            TLomo = new RectInt(768, 0, 128, 576), TCanto = new RectInt(896, 0, 128, 576), TArriba = new RectInt(0, 576, 384, 128),
            TCuero = new RectInt(384, 576, 128, 128), TPapel = new RectInt(512, 576, 256, 384), TGuarda = new RectInt(768, 576, 256, 384),
            TLaton = new RectInt(0, 704, 128, 128);   // solo en el cuaderno

        private void PrepararLibros()
        {
            LibroManoDist = Fijo("Book", "Hand distance", 0.45f, "Distance from the camera when held (open)");
            LibroManoAlto = Fijo("Book", "Hand height", -0.08f, "Height when held (open)");
            LeerDist = Fijo("Book", "Reading distance", 0.23f, "Distance from the camera when the book is open (to read it)");
            LeerAlto = Fijo("Book", "Reading height", 0f, "Height when the book is open");
            DistLectura = Config.Bind("Reading", "Book distance", LeerDist.Value, new ConfigDescription("How close the open book is to your eyes (meters). While reading: Shift + mouse wheel", new AcceptableValueRange<float>(0.15f, 0.45f)));
            LetraLectura = Config.Bind("Reading", "Text size", 30, new ConfigDescription("Size of the letters in the books. While reading: + and - keys", new AcceptableValueRange<int>(20, 44)));
            TamLetra = LetraLectura.Value;
            VerImagenes = Config.Bind("My books", "Show pictures", true, "Show the pictures of your own books (.epub, or [img: file.png] lines in a .txt). Uses a bit more memory while reading.");
            VerImagenes.SettingChanged += (o, e) => { foreach (DatosLibro d in propios) d.Paginas = null; PaginasSucias = Leyendo != null; };
            LibroAbierto = Fijo("Book", "Opening angle", 14f, "How much the open book bends towards you (degrees per side)");
            almacenLibros = new GameObject("BooksAndPaints libros");
            almacenLibros.SetActive(false);   // aqui viven los moldes sin aparecer en el mundo
            DontDestroyOnLoad(almacenLibros);
            NuevoLibro("treasure_island", "Treasure Island", 24802, 60, 0.053f);
            NuevoLibro("forty_thieves", "Ali Baba and the Forty Thieves", 24803, 25, 0.020f);
            NuevoLibro("sindbad", "The Seven Voyages of Sindbad", 24804, 40, 0.033f);
            NuevoLibro("art_of_war", "The Art of War", 24805, 35, 0.028f);
            NuevoLibro("blank", "Blank book", 24806, 20, 0.030f);
            Libros[Libros.Count - 1].EnBlanco = true;
            PrepararDiario();
            try { System.IO.Directory.CreateDirectory(CarpetaPropios); } catch { }   // que el jugador encuentre la carpeta
#if DEBUG
            LibroAbierto.SettingChanged += (o, e) => { foreach (DatosLibro d in Libros) { d.Abierto = MallaAbierta(d.Grosor, d.Escala); d.EsquinasHoja = null; } };
#endif
        }

        private void NuevoLibro(string clave, string nombre, int indice, int precio, float grosor, float escala = 1f)
        {
            DatosLibro d = new DatosLibro { Clave = clave, Nombre = nombre, Indice = indice, Precio = precio, Grosor = grosor, Escala = escala };
            Texture2D tex = null;
            byte[] img = Recurso("libro_" + clave + ".jpg");
            if (img != null)
            {
                tex = new Texture2D(2, 2, TextureFormat.RGB24, true);
                if (!tex.LoadImage(img)) tex = null;
                else { tex.wrapMode = TextureWrapMode.Clamp; tex.anisoLevel = 4; }
            }
            if (tex == null) Logger.LogError("LIBRO: no encuentro la imagen de " + clave + " dentro de la DLL");
            d.Cuero = MaterialLibro(tex);
            // Las paginas del libro abierto: de momento, el trozo de papel de la imagen (luego llevaran el texto)
            d.Papel = MaterialLibro(tex);
            d.Papel.mainTextureScale = new Vector2(TPapel.width / 1024f, TPapel.height / 1024f);
            d.Papel.mainTextureOffset = new Vector2(TPapel.x / 1024f, 1f - (TPapel.y + TPapel.height) / 1024f);
            d.Cerrado = MallaCerrada(grosor, escala);
            d.Abierto = MallaAbierta(grosor, escala);

            GameObject go = new GameObject(nombre);
            go.transform.SetParent(almacenLibros.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = d.Cerrado;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { d.Cuero, d.Papel, d.Papel };
            BoxCollider col = go.AddComponent<BoxCollider>();
            col.center = d.Cerrado.bounds.center;
            col.size = d.Cerrado.bounds.size;
            LibroItem li = go.AddComponent<LibroItem>();
            Preparar(li, nombre, precio, 0.3f + grosor * 12f, LibroManoDist.Value, LibroManoAlto.Value, indice);
            li.inventoryScale = 1f / escala;   // en el inventario, como los demas
            li.inventoryRotation = 180f;        // sin esto, en el inventario (y en las cajas) se veia la contracubierta: ahora la tapa
            li.big = false;             // cabe en el inventario y se lleva en la mano, como los pergaminos
            li.furniturePlaceHeight = 0.005f;
            li.libro = Libros.Count;
            d.Prefab = go;
            Libros.Add(d);
        }

        private static Material MaterialLibro(Texture2D tex)
        {
            Shader s = Shader.Find("Standard");
            if (s == null) s = Shader.Find("Legacy Shaders/Diffuse");
            Material m = new Material(s);
            m.color = Color.white;
            if (tex != null) m.mainTexture = tex;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.12f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_GlossyReflections")) { m.SetFloat("_GlossyReflections", 0f); m.EnableKeyword("_GLOSSYREFLECTIONS_OFF"); }
            return m;
        }

        private static byte[] Recurso(string nombre)
        {
            using (Stream st = Assembly.GetExecutingAssembly().GetManifestResourceStream("BibliotecaMod.Recursos." + nombre))
            {
                if (st == null) return null;
                using (MemoryStream ms = new MemoryStream()) { st.CopyTo(ms); return ms.ToArray(); }
            }
        }

        public static string TextoLibro(string clave)
        {
            byte[] b = Recurso(clave + ".txt");
            return b != null ? System.Text.Encoding.UTF8.GetString(b) : null;
        }

        // ---------------- Fabricar las mallas ----------------
        // Ayudante: caras planas de cuatro esquinas, cada una con su trozo de la imagen. 3 partes (sub-mallas):
        // 0 = tapas, lomo y cantos (la imagen del libro), 1 = pagina izquierda, 2 = pagina derecha
        private class Malla
        {
            public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int>[] sub = { new List<int>(), new List<int>(), new List<int>() };

            // Una cara vista de frente: o = esquina de abajo a la izquierda, r = hacia tu derecha, u = hacia arriba
            public void Cara(Vector3 o, Vector3 r, Vector3 u, Vector2 uv0, Vector2 uv1, int parte = 0)
            {
                int i = v.Count;
                Vector3 nor = Vector3.Cross(u, r).normalized;
                v.Add(o); v.Add(o + r); v.Add(o + r + u); v.Add(o + u);
                for (int k = 0; k < 4; k++) n.Add(nor);
                uv.Add(new Vector2(uv0.x, uv0.y)); uv.Add(new Vector2(uv1.x, uv0.y)); uv.Add(new Vector2(uv1.x, uv1.y)); uv.Add(new Vector2(uv0.x, uv1.y));
                sub[parte].AddRange(new[] { i, i + 3, i + 2, i, i + 2, i + 1 });
            }
            public void Cara(Vector3 o, Vector3 r, Vector3 u, RectInt t) { Vector2 a, b; UV(t, out a, out b); Cara(o, r, u, a, b); }

            // Una caja; cada cara con su trozo (null = sin esa cara). Orden: -Z (delante), +Z, -X, +X, +Y, -Y
            public void Caja(float x0, float x1, float y0, float y1, float z0, float z1, RectInt?[] t)
            {
                float w = x1 - x0, h = y1 - y0, p = z1 - z0;
                if (t[0].HasValue) Cara(new Vector3(x0, y0, z0), Vector3.right * w, Vector3.up * h, t[0].Value);
                if (t[1].HasValue) Cara(new Vector3(x1, y0, z1), Vector3.left * w, Vector3.up * h, t[1].Value);
                if (t[2].HasValue) Cara(new Vector3(x0, y0, z1), Vector3.back * p, Vector3.up * h, t[2].Value);
                if (t[3].HasValue) Cara(new Vector3(x1, y0, z0), Vector3.forward * p, Vector3.up * h, t[3].Value);
                if (t[4].HasValue) Cara(new Vector3(x0, y1, z0), Vector3.right * w, Vector3.forward * p, t[4].Value);
                if (t[5].HasValue) Cara(new Vector3(x1, y0, z0), Vector3.left * w, Vector3.forward * p, t[5].Value);
            }

            // Gira todo lo hecho desde 'desde' alrededor del lomo (el eje Y)
            public void Girar(int desde, float grados)
            {
                Quaternion q = Quaternion.Euler(0f, grados, 0f);
                for (int i = desde; i < v.Count; i++) { v[i] = q * v[i]; n[i] = q * n[i]; }
            }

            public Mesh Hacer(string nombre)
            {
                Mesh m = new Mesh { name = nombre };
                m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv);
                m.subMeshCount = 3;
                for (int s = 0; s < 3; s++) m.SetTriangles(sub[s], s);
                m.RecalculateBounds();
                m.RecalculateTangents();
                return m;
            }
        }

        private static void UV(RectInt t, out Vector2 a, out Vector2 b)
        {
            const float borde = 2f;   // un poco hacia dentro, para que no se cuele el color del trozo de al lado
            a = new Vector2((t.x + borde) / 1024f, 1f - (t.y + t.height - borde) / 1024f);
            b = new Vector2((t.x + t.width - borde) / 1024f, 1f - (t.y + borde) / 1024f);
        }

        // Cerrado, de pie: ancho en X, alto en Y, grosor en Z. La tapa mira a -Z (hacia ti al cogerlo) y el lomo a la izquierda (-X)
        private static Mesh MallaCerrada(float T, float escala)
        {
            float W = AnchoLibro * escala, H = AltoLibro * escala, Tapa = Plugin.Tapa * escala, Saliente = Plugin.Saliente * escala;
            Malla k = new Malla();
            RectInt? c = TCuero, g = TGuarda;
            // lomo (toda la altura y todo el grosor)
            k.Caja(-W / 2f, -W / 2f + Tapa, -H / 2f, H / 2f, -T / 2f, T / 2f, new RectInt?[] { null, null, TLomo, null, c, c });
            // tapa de delante y de detras
            k.Caja(-W / 2f + Tapa, W / 2f, -H / 2f, H / 2f, -T / 2f, -T / 2f + Tapa, new RectInt?[] { TFrente, g, null, c, c, c });
            k.Caja(-W / 2f + Tapa, W / 2f, -H / 2f, H / 2f, T / 2f - Tapa, T / 2f, new RectInt?[] { g, TDetras, null, c, c, c });
            // las hojas (solo se ven los cantos)
            k.Caja(-W / 2f + Tapa, W / 2f - Saliente, -H / 2f + Saliente, H / 2f - Saliente, -T / 2f + Tapa, T / 2f - Tapa,
                new RectInt?[] { null, null, null, TCanto, TArriba, TArriba });
            if (escala > 1f)
            {
                // El cuaderno: dos cierres de laton en el lado de abrir y cuatro nervios en el lomo
                RectInt? m = TLaton;
                RectInt?[] todo = { m, m, m, m, m, m };
                foreach (float y in new[] { -0.24f * H, 0.24f * H })
                    k.Caja(W / 2f - 0.030f, W / 2f + 0.004f, y - 0.013f, y + 0.013f, -T / 2f - 0.0025f, T / 2f + 0.0025f, todo);
                foreach (float y in new[] { -0.43f * H, 0.43f * H })
                    k.Caja(-W / 2f - 0.0035f, -W / 2f + 0.006f, y - 0.006f, y + 0.006f, -T / 2f - 0.002f, T / 2f + 0.002f, todo);
            }
            return k.Hacer("libro cerrado");
        }

        // Abierto, para leer: las paginas miran a -Z (hacia ti), el lomo en el centro (X = 0) y cada mitad un poco
        // doblada hacia ti. Las paginas son las partes 1 (izquierda) y 2 (derecha), con su propio material.
        private static Mesh MallaAbierta(float T, float escala)
        {
            float W = AnchoLibro * escala, H = AltoLibro * escala, Tapa = Plugin.Tapa * escala, Saliente = Plugin.Saliente * escala, hojas = Mathf.Max(0.002f, (T - 2f * Tapa) / 2f);
            float giro = LibroAbierto != null ? LibroAbierto.Value : 14f;
            Malla k = new Malla();
            RectInt? c = TCuero, g = TGuarda;
            // mitad derecha (la contratapa)
            int desde = k.v.Count;
            k.Caja(0f, W, -H / 2f, H / 2f, 0f, Tapa, new RectInt?[] { g, TDetras, null, c, c, c });
            k.Caja(0.002f, W - Saliente, -H / 2f + Saliente, H / 2f - Saliente, -hojas, 0f, new RectInt?[] { null, null, null, TCanto, TArriba, TArriba });
            k.Cara(new Vector3(0.002f, -H / 2f + Saliente, -hojas), Vector3.right * (W - Saliente - 0.002f), Vector3.up * (H - 2f * Saliente), Vector2.zero, Vector2.one, 2);
            k.Girar(desde, giro);
            // mitad izquierda (la tapa)
            desde = k.v.Count;
            k.Caja(-W, 0f, -H / 2f, H / 2f, 0f, Tapa, new RectInt?[] { g, TFrente, c, null, c, c });
            k.Caja(-W + Saliente, -0.002f, -H / 2f + Saliente, H / 2f - Saliente, -hojas, 0f, new RectInt?[] { null, null, TCanto, null, TArriba, TArriba });
            k.Cara(new Vector3(-W + Saliente, -H / 2f + Saliente, -hojas), Vector3.right * (W - Saliente - 0.002f), Vector3.up * (H - 2f * Saliente), Vector2.zero, Vector2.one, 1);
            k.Girar(desde, -giro);
            // el lomo por detras, tapando la junta
            float a = Mathf.Sin(giro * Mathf.Deg2Rad) * Tapa + 0.004f;
            k.Caja(-a, a, -H / 2f, H / 2f, Tapa * 0.5f, Tapa * 1.6f, new RectInt?[] { null, c, c, c, c, c });
            return k.Hacer("libro abierto");
        }

#if DEBUG
        // F9: los libros en fila delante de ti
        private IEnumerator LibrosDePrueba()
        {
            Camera cam = Camera.main;
            if (cam == null || !registrados) yield break;
            Vector3 delante = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            Vector3 derecha = Vector3.Cross(Vector3.up, delante);
            Quaternion giro = Quaternion.LookRotation(delante, Vector3.up);   // la tapa (-Z) hacia ti
            for (int i = 0; i < Libros.Count; i++)
                yield return CrearObjeto(Libros[i].Indice, cam.transform.position + delante * 1.2f + derecha * ((i - 1.5f) * 0.25f) + Vector3.up * 0.1f, giro);
            Logger.LogInfo("PRUEBA: " + Libros.Count + " libros delante de ti");
        }
#endif
    }

    // ======================= El libro =======================
    // Se coge cerrado; clic derecho lo abre o lo cierra. Al soltarlo (o guardarlo) se cierra.
    public class LibroItem : ShipItem
    {
        public int libro;
        private MeshFilter filtro;
        private bool abierto;

        public Plugin.DatosLibro Base { get { return libro >= 0 && libro < Plugin.Libros.Count ? Plugin.Libros[libro] : null; } }
        public Plugin.DatosLibro Datos { get { Plugin.DatosLibro b = Base; return b != null && b.EnBlanco && propio != null ? propio : b; } }

        // ---- Libro en blanco: que libro es este ejemplar ----
        private Plugin.DatosLibro propio;
        private bool mirado;
        public RenderTexture Tapa;   // su tapa con el titulo impreso
        private SaveablePrefab sp;
        public int Id { get { if (sp == null) sp = GetComponent<SaveablePrefab>(); return sp != null ? sp.instanceId : 0; } }
        // ---- Cuaderno: lo escrito y dibujado en este ejemplar ----
        private Cuaderno hojas;
        public bool EsDiario { get { Plugin.DatosLibro b = Base; return b != null && b.Diario; } }
        public Cuaderno Hojas { get { if (hojas == null) hojas = new Cuaderno(Id); return hojas; } }
        public Plugin.TapaPropia TapaDiario;   // titulo y color de la tapa (boton Cover); null = aun sin mirar
        private bool tapaMirada;
        public new void OnDestroy()
        {
            base.OnDestroy();
            if (hojas != null) { hojas.Guardar(); hojas.SoltarMenos(-1); }
        }
        public bool SinElegir { get { Plugin.DatosLibro b = Base; return b != null && b.EnBlanco && propio == null; } }

        public void Elegir(string archivo, bool guardar)
        {
            propio = Plugin.LibroPropio(Base, archivo);
            name = propio.Nombre;
            if (guardar && Id != 0) Plugin.GuardarArchivo(Id, archivo);
            if (propio.CuadernoExportado) ComoLogbook();   // con la tapa de Ship's Log (el titulo y el capitan se imprimen debajo de la rosa)
            if (!Plugin.TapasPendientes.Contains(this)) Plugin.TapasPendientes.Add(this);
        }
        // Este ejemplar pasa a tener la malla, los materiales y el tamano del Logbook
        private void ComoLogbook()
        {
            if (filtro == null) filtro = GetComponent<MeshFilter>();
            if (filtro != null) filtro.sharedMesh = abierto ? propio.Abierto : propio.Cerrado;
            MeshRenderer r = GetComponent<MeshRenderer>();
            if (r != null) { r.sharedMaterials = new[] { propio.Cuero, propio.Papel, propio.Papel }; mats = null; }
            BoxCollider caja = GetComponent<BoxCollider>();
            if (caja != null) { caja.center = propio.Cerrado.bounds.center; caja.size = propio.Cerrado.bounds.size; }
            BoxCollider cajaFisica = itemRigidbodyC != null ? itemRigidbodyC.GetComponent<BoxCollider>() : null;
            if (cajaFisica != null) { cajaFisica.center = propio.Cerrado.bounds.center; cajaFisica.size = propio.Cerrado.bounds.size; }
            inventoryScale = 1f / Mathf.Max(0.01f, propio.Escala);
        }
        public void AbrirYa() { if (held != null) Abrir(true); }
        public void PonerTapa()
        {
            if (mats == null) { MeshRenderer r = GetComponent<MeshRenderer>(); if (r == null) return; mats = r.materials; }
            if (Tapa != null && mats.Length > 0) mats[0].mainTexture = Tapa;
        }

        private void Abrir(bool si)
        {
            if (filtro == null) filtro = GetComponent<MeshFilter>();
            Plugin.DatosLibro d = Datos;
            if (filtro == null || d == null || abierto == si) return;
            if (si && SinElegir) return;   // un libro en blanco sin elegir no tiene nada que leer
            abierto = si;
            filtro.sharedMesh = si ? d.Abierto : d.Cerrado;
            Collider caja = GetComponent<Collider>();
            if (caja != null) caja.enabled = !si;   // abierto y pegado a la cara, el puntero del juego no debe chocar con el (daba errores en el log)
            if (si) { heldRotationOffset = 0f; Plugin.Leyendo = this; Plugin.PaginasSucias = true; }
            else if (Plugin.Leyendo == this) Plugin.Leyendo = null;
            if (!si && hojas != null) { hojas.Guardar(); hojas.SoltarMenos(-1); }   // cuaderno cerrado: todo guardado y fuera de la memoria
            if (UISoundPlayer.instance != null) { if (si) UISoundPlayer.instance.PlayOpenSound(); else UISoundPlayer.instance.PlayCloseSound(); }
        }

        // Se coge cerrado; con el boton de usar (clic derecho) se abre y se cierra.
        // En la tienda (sin comprar) el clic derecho sigue siendo para comprarlo, como todo.
        public override void OnAltActivate()
        {
            if (!sold) { base.OnAltActivate(); return; }
            if (held == null) return;
            if (SinElegir) { Plugin.AbrirLista(this); return; }   // libro en blanco: primero eliges que libro sera
            Abrir(!abierto);
        }
        // Las hojas de este libro muestran las dos paginas impresas
        private Material[] mats;
        public void PonerPaginas()
        {
            if (mats == null) { MeshRenderer r = GetComponent<MeshRenderer>(); if (r == null) return; mats = r.materials; }   // copia solo para este libro
            if (mats.Length < 3) return;
            mats[1].mainTexture = Plugin.PagIzq; mats[2].mainTexture = Plugin.PagDer;
            mats[1].mainTextureScale = mats[2].mainTextureScale = Vector2.one;
            mats[1].mainTextureOffset = mats[2].mainTextureOffset = Vector2.zero;
        }

        // Rueda: abierto pasa pagina (de dos en dos, como los pergaminos del juego); cerrado, lo gira en la mano como siempre
        private float proximaHoja;
        public override void OnScroll(float input)
        {
            if (Plugin.TecladoNuestro || Plugin.SoloMirar) return;   // escribiendo en el cuaderno
            if (!abierto) { base.OnScroll(input); return; }
            if (input == 0f) return;
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))   // acercar o alejar el libro
            {
                Plugin.DistLectura.Value = Mathf.Clamp(Plugin.DistLectura.Value - Mathf.Sign(input) * 0.01f, 0.15f, 0.45f);
                return;
            }
            if (Time.time < proximaHoja) return;
            Plugin.DatosLibro d = Datos;
            int total = d != null ? Plugin.Pliegos(d) : 0;
            int antes = Mathf.RoundToInt(amount), ahora = antes + (input < 0f ? 1 : -1);
            if (total > 0) ahora = Mathf.Clamp(ahora, 0, total - 1); else ahora = Mathf.Max(0, ahora);
            if (ahora == antes) return;
            amount = ahora;   // el marcapaginas: el juego guarda "amount" con la partida
            proximaHoja = Time.time + 0.12f;
            Plugin.PaginasSucias = true;
            if (UISoundPlayer.instance != null) UISoundPlayer.instance.PlayParchmentSound();
        }

        // Con el libro en la mano, el juego solo deja hacer clic en lo que miras si el libro lo permite:
        // permitimos las estanterias del mod (balda y libreria) que tengan sitio
        public override bool AllowOnItemClick(GoPointerButton apuntado)
        {
            EstanteriaItem e = apuntado as EstanteriaItem;
            if (e != null && e.Admite(this)) return true;
            return base.AllowOnItemClick(apuntado);
        }

        public override void OnDrop() { base.OnDrop(); Abrir(false); }
        public override void OnEnterInventory() { base.OnEnterInventory(); Abrir(false); }

        public override void ExtraLateUpdate()
        {
            base.ExtraLateUpdate();
            if (abierto && held == null) Abrir(false);   // por si se suelta de una forma que no avisa
            // Libro en blanco: al cargar la partida, mira si ya era un libro y cual
            if (!mirado && sold && Id != 0 && SinElegir) { mirado = true; string a = Plugin.ArchivoGuardado(Id); if (a != null) Elegir(a, false); }
            // Logbook: al cargar la partida, mira si tiene titulo o color propios
            if (!tapaMirada && sold && Id != 0 && EsDiario) { tapaMirada = true; if (TapaDiario == null) TapaDiario = Plugin.LeerTapa(Id); if (!TapaDiario.Vacia && !Plugin.TapasPendientes.Contains(this)) Plugin.TapasPendientes.Add(this); }
            if (Tapa != null && !Tapa.IsCreated() && !Plugin.TapasPendientes.Contains(this)) Plugin.TapasPendientes.Add(this);   // la tarjeta grafica la borro: reimprimir
            // Abierto se acerca a la cara para poder leerlo (poco a poco, como cuando bebes de una botella); cerrado vuelve a su sitio
            float dist = abierto ? Plugin.DistLectura.Value : Plugin.LibroManoDist.Value, alto = abierto ? Plugin.LeerAlto.Value : Plugin.LibroManoAlto.Value;
            if (Datos != null) dist *= Datos.Escala;   // el cuaderno es mas grande: un poco mas lejos
            if (abierto && EsDiario && Plugin.TecladoNuestro) { dist = Plugin.DistEscribir(Datos.Escala); alto = 0.008f * Datos.Escala; }
            if (held == null) { holdDistance = dist; holdHeight = alto; return; }
            holdDistance = Mathf.Lerp(holdDistance, dist, Time.deltaTime * 8f);
            holdHeight = Mathf.Lerp(holdHeight, alto, Time.deltaTime * 8f);
        }
    }
}
