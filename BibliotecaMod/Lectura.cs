using System.Collections.Generic;
using UnityEngine;

namespace BibliotecaMod
{
    // ======================= Leer: el texto en las paginas del libro abierto =======================
    // El libro lleva solo el texto. Al abrirlo se "maqueta" una vez (se reparte en lineas y paginas segun la letra)
    // y se "imprimen" solo las dos paginas que se ven, en dos texturas que van en las hojas del libro abierto.
    // Rueda del raton: pasar pagina (de dos en dos). El libro recuerda por donde va (se guarda con la partida).
    public partial class Plugin
    {
        public const int PagAncho = 760, PagAlto = 1120;   // puntos de cada pagina (misma forma que la hoja del modelo)
        public static RenderTexture PagIzq, PagDer;
        public static LibroItem Leyendo;                   // el libro que tienes abierto en la mano
        public static bool PaginasSucias;                  // hay que volver a imprimir las dos paginas
        private static Font letra;
        private static GUIStyle estTexto, estTitulo, estSub, estNumero;
        private static int letraHecha = -1;

        // Una linea ya maquetada: el texto y como va (0 normal, 1 con sangria, 2 titulo, 3 subtitulo, 4 vacia)
        public struct Linea { public string T; public byte Tipo; public Linea(string t, byte tipo) { T = t; Tipo = tipo; } }   // Tipo 5 = imagen (T = donde esta)
        public static BepInEx.Configuration.ConfigEntry<bool> VerImagenes;

        public static int TamLetra = 30;                    // el jugador la cambia leyendo con + y - (se guarda en la configuracion)
        public static float SitioPendiente = -1f;           // al cambiar la letra: por donde ibas (0..1), para no perderte
        private const int MargenX = 70, MargenArriba = 80, MargenAbajo = 110, Sangria = 34;
        private static int AltoLinea { get { return Mathf.RoundToInt(TamLetra * 1.38f); } }
        private static int LineasPorPagina { get { return (PagAlto - MargenArriba - MargenAbajo) / AltoLinea; } }

        public static int Pliegos(DatosLibro d) { return d.Diario ? Cuaderno.Paginas / 2 : d.Paginas == null ? 0 : (d.Paginas.Count + 1) / 2; }

        private static RenderTexture NuevaPagina()
        {
            RenderTexture rt = new RenderTexture(PagAncho, PagAlto, 0, RenderTextureFormat.ARGB32);
            rt.useMipMap = true; rt.autoGenerateMips = true;   // que se lea bien aunque este un poco lejos
            rt.anisoLevel = 4; rt.wrapMode = TextureWrapMode.Clamp;
            rt.Create();
            return rt;
        }

        // Solo dentro de OnGUI (los estilos de texto del juego solo existen ahi)
        private static void PrepararLetra()
        {
            if (letra == null)
            {
                letra = Font.CreateDynamicFontFromOSFont(new[] { "Palatino Linotype", "Book Antiqua", "Georgia", "Times New Roman" }, TamLetra);
                if (letra == null) letra = GUI.skin.font;
            }
            if (letraHecha == TamLetra && estTexto != null) return;
            Color tinta = new Color(0.17f, 0.12f, 0.08f);
            estTexto = new GUIStyle { font = letra, fontSize = TamLetra, wordWrap = false, richText = false, alignment = TextAnchor.UpperLeft, clipping = TextClipping.Overflow };
            estTexto.normal.textColor = tinta;
            estTitulo = new GUIStyle(estTexto) { fontSize = Mathf.RoundToInt(TamLetra * 1.35f), fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperCenter };
            estSub = new GUIStyle(estTexto) { fontStyle = FontStyle.Italic, alignment = TextAnchor.UpperCenter, fontSize = Mathf.RoundToInt(TamLetra * 0.85f) };
            estNumero = new GUIStyle(estTexto) { fontSize = Mathf.RoundToInt(TamLetra * 0.75f), alignment = TextAnchor.UpperCenter };
            if (letraHecha != TamLetra) { foreach (DatosLibro d in Libros) d.Paginas = null; foreach (DatosLibro d in propios) d.Paginas = null; }   // otra letra: hay que volver a maquetar
            letraHecha = TamLetra;
        }

        private static readonly Dictionary<string, float> anchos = new Dictionary<string, float>();
        private static float AnchoPalabra(GUIStyle e, string palabra)
        {
            string k = e.fontSize + "|" + (int)e.fontStyle + "|" + palabra;
            float a;
            if (!anchos.TryGetValue(k, out a)) { a = e.CalcSize(new GUIContent(palabra)).x; anchos[k] = a; }
            return a;
        }

        // Reparte el texto en paginas. Primera pagina: portadilla (titulo y de donde sale). Cada capitulo empieza pagina.
        private static void Maquetar(DatosLibro d)
        {
            anchos.Clear();
            List<List<Linea>> pags = new List<List<Linea>>();
            List<Linea> pag = new List<Linea>();
            int max = LineasPorPagina;
            float ancho = PagAncho - 2 * MargenX, espacio = AnchoPalabra(estTexto, "a b") - AnchoPalabra(estTexto, "ab");
            string texto = TextoDe(d) ?? "(missing text)";
            string[] bloques = texto.Replace("\r", "").Split(new[] { "\n\n" }, System.StringSplitOptions.RemoveEmptyEntries);

            System.Action nueva = () => { if (pag.Count > 0) { pags.Add(pag); pag = new List<Linea>(); } };
            System.Action<Linea> poner = l => { if (pag.Count >= max) nueva(); if (l.Tipo == 4 && pag.Count == 0) return; pag.Add(l); };

            for (int b = 0; b < bloques.Length; b++)
            {
                string bl = bloques[b].Trim().Replace("\n", " ");
                if (bl.Length == 0) continue;
                if (bl == "[logbook]") { d.CuadernoExportado = true; continue; }
                if (bl.StartsWith("[img:") && bl.EndsWith("]"))
                {
                    // imagen: una pagina para ella sola (solo en los libros propios, si la opcion esta puesta, y si es png o jpg)
                    string img = bl.Substring(5, bl.Length - 6).Trim(), ext = System.IO.Path.GetExtension(img).ToLowerInvariant();
                    if (d.Archivo != null && (d.CuadernoExportado || VerImagenes != null && VerImagenes.Value) && (ext == ".png" || ext == ".jpg" || ext == ".jpeg"))
                    { nueva(); pag.Add(new Linea(img, 5)); nueva(); }
                    continue;
                }
                bool titulo = b == 0 || bl.StartsWith("## ");
                if (bl.StartsWith("## ")) bl = bl.Substring(3);
                GUIStyle e = titulo ? estTitulo : estTexto;
                if (titulo)
                {
                    nueva();
                    for (int i = 0; i < (b == 0 ? 5 : 1); i++) pag.Add(new Linea("", 4));
                }
                if (b == 1) bl = System.Text.RegularExpressions.Regex.Replace(bl, @"\s*\(\d{4}\)", "");   // sin anos: en Sailwind no hay fechas reales
                if (b == 1) { foreach (string l in Partir(bl, estSub, ancho, 0f, espacio)) poner(new Linea(l, 3)); nueva(); continue; }   // la portadilla va sola
                bool primera = true;
                foreach (string l in Partir(bl, e, ancho, titulo ? 0f : Sangria, espacio))
                {
                    poner(new Linea(l, titulo ? (byte)2 : primera ? (byte)1 : (byte)0));
                    primera = false;
                }
                if (titulo) { poner(new Linea("", 4)); if (b == 0) poner(new Linea("", 4)); }
            }
            nueva();
            d.Paginas = new List<Linea[]>();
            foreach (List<Linea> p in pags) d.Paginas.Add(p.ToArray());
            Log.LogInfo("LIBRO: " + d.Nombre + " maquetado en " + d.Paginas.Count + " paginas");
        }

        // Corta un parrafo en lineas que quepan en el ancho
        private static List<string> Partir(string parrafo, GUIStyle e, float ancho, float sangria, float espacio)
        {
            List<string> lineas = new List<string>();
            string[] palabras = parrafo.Split(' ');
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            float x = sangria, esp = AnchoPalabra(e, "a b") - AnchoPalabra(e, "ab");   // el espacio de esta letra
            foreach (string p in palabras)
            {
                if (p.Length == 0) continue;
                float a = AnchoPalabra(e, p);
                if (sb.Length > 0 && x + esp + a > ancho) { lineas.Add(sb.ToString()); sb.Length = 0; x = 0f; }
                if (sb.Length > 0) { sb.Append(' '); x += esp; }
                sb.Append(p); x += a;
            }
            if (sb.Length > 0) lineas.Add(sb.ToString());
            return lineas;
        }

        // Imprime las dos paginas que se ven. Se llama desde OnGUI (en el repintado), solo cuando cambian.
        private void ImprimirPaginas()
        {
            LibroItem l = Leyendo;
            DatosLibro d = l != null ? l.Datos : null;
            if (d == null) { PaginasSucias = false; return; }
            PrepararLetra();
            if (d.Diario) { ImprimirDiario(l); return; }
            if (d.Paginas == null)
            {
                Maquetar(d);
                if (SitioPendiente >= 0f) { l.amount = Mathf.Round(SitioPendiente * Mathf.Max(0, Pliegos(d) - 1)); SitioPendiente = -1f; }
            }
            if (PagIzq == null) PagIzq = NuevaPagina();
            if (PagDer == null) PagDer = NuevaPagina();
            int pliego = Mathf.Clamp(Mathf.RoundToInt(l.amount), 0, Mathf.Max(0, Pliegos(d) - 1));
            l.amount = pliego;
            RenderTexture antes = RenderTexture.active;
            Matrix4x4 mAntes = GUI.matrix;
            Color cAntes = GUI.color;
            GUI.color = Color.white;
            // IMGUI dibuja en coordenadas de pantalla: escalamos para dibujar en puntos de la pagina
            GUI.matrix = Matrix4x4.Scale(new Vector3(Screen.width / (float)PagAncho, Screen.height / (float)PagAlto, 1f));
            SoltarImagenes(d, pliego);
            Pagina(PagIzq, d, pliego * 2);
            Pagina(PagDer, d, pliego * 2 + 1);
            RenderTexture.active = antes;   // primero la pantalla y luego la escala (al reves, la interfaz queda estirada un momento)
            GUI.matrix = mAntes;
            GUI.color = cAntes;
            l.PonerPaginas();
            PaginasSucias = false;
        }

        // Las imagenes de las paginas a la vista (solo esas: al pasar pagina se sueltan las demas)
        private static readonly Dictionary<string, Texture2D> imagenes = new Dictionary<string, Texture2D>();
        private static readonly List<string> sobran = new List<string>();
        private static Texture2D Imagen(DatosLibro d, string referencia)
        {
            string k = d.Archivo + "|" + referencia;
            Texture2D t;
            if (imagenes.TryGetValue(k, out t)) return t;
            byte[] b = LeerImagen(d, referencia);
            t = null;
            if (b != null)
            {
                t = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                if (!t.LoadImage(b)) { Object.Destroy(t); t = null; }
            }
            imagenes[k] = t;
            return t;
        }
        private static void SoltarImagenes(DatosLibro d, int pliego)
        {
            sobran.Clear();
            foreach (KeyValuePair<string, Texture2D> p in imagenes)
            {
                bool vista = false;
                for (int n = pliego * 2; n <= pliego * 2 + 1; n++)
                    if (n < d.Paginas.Count && d.Paginas[n].Length > 0 && d.Paginas[n][0].Tipo == 5 && p.Key == d.Archivo + "|" + d.Paginas[n][0].T) vista = true;
                if (!vista) sobran.Add(p.Key);
            }
            foreach (string k in sobran) { if (imagenes[k] != null) Object.Destroy(imagenes[k]); imagenes.Remove(k); }
        }

        private static void Pagina(RenderTexture rt, DatosLibro d, int n)
        {
            RenderTexture.active = rt;
            GL.Clear(true, true, new Color(0.93f, 0.89f, 0.80f));
            Texture papel = d.Cuero != null ? d.Cuero.mainTexture : null;
            if (papel != null)
            {
                Rect uv = new Rect(TPapel.x / 1024f, 1f - (TPapel.y + TPapel.height) / 1024f, TPapel.width / 1024f, TPapel.height / 1024f);
                GUI.DrawTextureWithTexCoords(new Rect(0, 0, PagAncho, PagAlto), papel, uv);
            }
            if (n < 0 || n >= d.Paginas.Count) return;   // hoja en blanco al final
            Linea[] lineas = d.Paginas[n];
            if (lineas.Length > 0 && lineas[0].Tipo == 5)
            {
                Texture2D img = Imagen(d, lineas[0].T);
                if (d.CuadernoExportado) { if (img != null) GUI.DrawTexture(new Rect(0, 0, PagAncho, PagAlto), img, ScaleMode.StretchToFill); return; }   // la hoja entera, con su numero
                if (img != null) GUI.DrawTexture(new Rect(MargenX, MargenArriba, PagAncho - 2 * MargenX, PagAlto - MargenArriba - MargenAbajo), img, ScaleMode.ScaleToFit);
                if (n > 0) GUI.Label(new Rect(0, PagAlto - MargenAbajo + 40, PagAncho, AltoLinea), n.ToString(), estNumero);
                return;
            }
            float y = MargenArriba, ancho = PagAncho - 2 * MargenX;
            for (int i = 0; i < lineas.Length; i++, y += AltoLinea)
            {
                Linea li = lineas[i];
                if (li.Tipo == 4) continue;
                GUIStyle e = li.Tipo == 2 ? estTitulo : li.Tipo == 3 ? estSub : estTexto;
                float x = MargenX + (li.Tipo == 1 ? Sangria : 0);
                GUI.Label(new Rect(x, y, li.Tipo >= 2 ? ancho : ancho + 40, AltoLinea * 1.5f), li.T, e);
            }
            if (n > 0) GUI.Label(new Rect(0, PagAlto - MargenAbajo + 40, PagAncho, AltoLinea), n.ToString(), estNumero);
        }
    }
}
