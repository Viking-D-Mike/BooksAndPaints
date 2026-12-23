using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BibliotecaMod
{
    // ======================= Libros propios: el "libro en blanco" =======================
    // Cada jugador mete sus libros (.txt) en BepInEx/config/BooksAndPaints/MyBooks. La primera vez que abre un libro
    // en blanco elige uno de la lista y ese ejemplar se convierte en ese libro para siempre (titulo impreso en la tapa).
    // La partida guarda que libro es cada ejemplar en BooksAndPaints/slotN/books.txt ("numero|archivo").
    public partial class Plugin
    {
        public static string CarpetaPropios { get { return Path.Combine(Path.Combine(BepInEx.Paths.ConfigPath, "BooksAndPaints"), "MyBooks"); } }
        private static readonly List<DatosLibro> propios = new List<DatosLibro>();
        private static Dictionary<int, string> elegidos;
        private static int slotElegidos = -1;

        private static string RutaElegidos() { return Path.Combine(CarpetaCuadros(), "books.txt"); }

        private static Dictionary<int, string> Elegidos()
        {
            if (elegidos != null && slotElegidos == SaveSlots.currentSlot) return elegidos;
            elegidos = new Dictionary<int, string>();
            slotElegidos = SaveSlots.currentSlot;
            try
            {
                if (File.Exists(RutaElegidos()))
                    foreach (string l in File.ReadAllLines(RutaElegidos()))
                    {
                        int i = l.IndexOf('|'), id;
                        if (i > 0 && int.TryParse(l.Substring(0, i), out id)) elegidos[id] = l.Substring(i + 1);
                    }
            }
            catch (System.Exception e) { Log.LogWarning("LIBROS PROPIOS: no he podido leer " + RutaElegidos() + ": " + e.Message); }
            return elegidos;
        }

        public static string ArchivoGuardado(int id) { string a; return Elegidos().TryGetValue(id, out a) ? a : null; }

        public static void GuardarArchivo(int id, string archivo)
        {
            Dictionary<int, string> e = Elegidos();
            e[id] = archivo;
            try
            {
                Directory.CreateDirectory(CarpetaCuadros());
                List<string> lineas = new List<string>();
                foreach (KeyValuePair<int, string> p in e) lineas.Add(p.Key + "|" + p.Value);
                File.WriteAllLines(RutaElegidos(), lineas.ToArray());
            }
            catch (System.Exception ex) { Log.LogWarning("LIBROS PROPIOS: no he podido guardar " + RutaElegidos() + ": " + ex.Message); }
        }

        public static string[] ArchivosPropios()
        {
            try
            {
                Directory.CreateDirectory(CarpetaPropios);
                List<string> l = new List<string>(Directory.GetFiles(CarpetaPropios, "*.txt"));
                // Los cuadernos exportados (de otros jugadores o tuyos) no salen en la lista: van a los barriles a la deriva
                foreach (string f in Directory.GetFiles(CarpetaPropios, "*.epub")) if (!EsCuadernoExportado(f)) l.Add(f);
                string[] a = l.ToArray();
                for (int i = 0; i < a.Length; i++) a[i] = Path.GetFileName(a[i]);
                System.Array.Sort(a);
                return a;
            }
            catch (System.Exception e) { Log.LogWarning("LIBROS PROPIOS: " + e.Message); return new string[0]; }
        }

        // Si un .epub es un cuaderno exportado por Books & Paints (lleva la marca). Se recuerda por archivo, tamano y fecha
        // para no tener que abrirlo cada vez.
        private static readonly Dictionary<string, KeyValuePair<string, bool>> marcados = new Dictionary<string, KeyValuePair<string, bool>>();
        public static bool EsCuadernoExportado(string ruta)
        {
            try
            {
                FileInfo fi = new FileInfo(ruta);
                string huella = fi.Length + "|" + fi.LastWriteTimeUtc.Ticks;
                KeyValuePair<string, bool> v;
                if (marcados.TryGetValue(ruta, out v) && v.Key == huella) return v.Value;
                string opf = Epub.Opf(ruta);
                bool si = opf != null && opf.Contains(EpubSalida.Marca);
                marcados[ruta] = new KeyValuePair<string, bool>(huella, si);
                return si;
            }
            catch { return false; }
        }

        // Un libro en blanco convertido en el libro de un archivo: misma forma, su propio texto
        public static DatosLibro LibroPropio(DatosLibro blanco, string archivo)
        {
            string ruta = RutaLibro(archivo);   // MyBooks, o la coleccion del barril ("sea:")
            string titulo, autor;
            string cuerpo = LeerPropio(ruta, out titulo, out autor);
            DatosLibro d = new DatosLibro
            {
                Clave = null, Archivo = ruta, Nombre = titulo, Autor = autor, Indice = blanco.Indice, Precio = blanco.Precio, Grosor = blanco.Grosor,
                Cuero = blanco.Cuero, Papel = blanco.Papel, Cerrado = blanco.Cerrado, Abierto = blanco.Abierto
            };
            // Un cuaderno exportado tiene la forma y la tapa del Logbook (mas grande, azul con laton), no la del libro en blanco
            DatosLibro diario = cuerpo != null && cuerpo.StartsWith("[logbook]") ? Libros.Find(x => x.Diario) : null;
            if (diario != null)
            {
                d.CuadernoExportado = true;
                d.Cuero = diario.Cuero; d.Papel = diario.Papel; d.Cerrado = diario.Cerrado; d.Abierto = diario.Abierto;
                d.Grosor = diario.Grosor; d.Escala = diario.Escala;
            }
            propios.Add(d);
            return d;
        }

        // Lee un .txt: quita la cabecera y el pie de Project Gutenberg si los tiene, y saca titulo y autor
        private static string LeerPropio(string ruta, out string titulo, out string autor)
        {
            titulo = Path.GetFileNameWithoutExtension(ruta).Replace('_', ' ');
            autor = null;
            if (ruta.EndsWith(".epub", System.StringComparison.OrdinalIgnoreCase))
            {
                string ti, au;
                string libro = Epub.Convertir(ruta, out ti, out au);
                if (libro == null) { Log.LogWarning("LIBROS PROPIOS: no he podido leer el epub " + ruta + " (con proteccion o roto?)"); return null; }
                if (!string.IsNullOrEmpty(ti)) titulo = ti.Length > 80 ? ti.Substring(0, 80) : ti;
                autor = au;
                return libro;
            }
            string t;
            try { t = File.ReadAllText(ruta); }
            catch (System.Exception e) { Log.LogWarning("LIBROS PROPIOS: no puedo leer " + ruta + ": " + e.Message); return null; }
            t = t.Replace("\r", "");
            int ini = t.IndexOf("*** START OF");
            string cabecera = ini >= 0 ? t.Substring(0, ini) : "";
            foreach (string l in cabecera.Split('\n'))
            {
                if (l.StartsWith("Title:")) titulo = l.Substring(6).Trim();
                if (l.StartsWith("Author:")) autor = l.Substring(7).Trim();
            }
            if (ini >= 0) { int fin = t.IndexOf('\n', ini); t = fin >= 0 ? t.Substring(fin + 1) : ""; }
            int pie = t.IndexOf("*** END OF");
            if (pie >= 0) t = t.Substring(0, pie);
            if (ini < 0)
            {
                // sin cabecera de Gutenberg: la primera linea con algo es el titulo
                foreach (string l in t.Split('\n')) if (l.Trim().Length > 0) { titulo = l.Trim(); break; }
            }
            if (titulo.Length > 80) titulo = titulo.Substring(0, 80);
            return t;
        }

        // Una imagen de un libro propio: dentro del .epub, o junto al .txt en la carpeta
        public static byte[] LeerImagen(DatosLibro d, string referencia)
        {
            if (d.Archivo == null) return null;
            try
            {
                if (d.Archivo.EndsWith(".epub", System.StringComparison.OrdinalIgnoreCase)) return Epub.Leer(d.Archivo, referencia);
                string r = Path.Combine(Path.GetDirectoryName(d.Archivo), referencia);
                return File.Exists(r) ? File.ReadAllBytes(r) : null;
            }
            catch (System.Exception e) { Log.LogWarning("LIBROS PROPIOS: imagen " + referencia + ": " + e.Message); return null; }
        }

        public static string TextoDe(DatosLibro d)
        {
            if (d.Archivo == null) return TextoLibro(d.Clave);
            string titulo, autor;
            string cuerpo = LeerPropio(d.Archivo, out titulo, out autor);
            if (cuerpo == null) return d.Nombre + "\n\n(this book's file is missing: " + Path.GetFileName(d.Archivo) + ")";
            if (cuerpo.StartsWith("[logbook]")) return cuerpo;   // un cuaderno exportado: sin portadilla, sus hojas emparejadas como en el original
            // portadilla: titulo y autor (o un adorno), y luego el texto
            return titulo + "\n\n" + (autor != null ? "by " + autor : "* * *") + "\n\n" + cuerpo;
        }

        // ---------------- Elegir libro (lista en pantalla) ----------------
        public static LibroItem Eligiendo;
        private Vector2 desplazamiento;
        private string[] listaArchivos;

        public static void AbrirLista(LibroItem l)
        {
            Eligiendo = l;
            MouseLook.ToggleMouseLookAndCursor(false);
        }

        private void CerrarLista()
        {
            Eligiendo = null;
            listaArchivos = null;
            MouseLook.ToggleMouseLookAndCursor(true);
        }

        private void DibujarLista()
        {
            LibroItem l = Eligiendo;
            if (l == null) return;
            if (l.held == null || (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)) { CerrarLista(); return; }
            if (listaArchivos == null) listaArchivos = ArchivosPropios();
            float e = Escala();
            float w = 620f * e, h = 460f * e;
            Rect caja = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
            GUI.Box(caja, "");
            GUI.Box(caja, "");
            GUIStyle t = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(17f * e), wordWrap = true, alignment = TextAnchor.UpperCenter };
            GUI.Label(new Rect(caja.x + 16f * e, caja.y + 12f * e, w - 32f * e, 30f * e), "Blank book: choose which book it will be", t);
            t.fontSize = Mathf.RoundToInt(13f * e);
            GUI.Label(new Rect(caja.x + 16f * e, caja.y + 42f * e, w - 32f * e, 44f * e), "Put your books (.txt or .epub files) in:\n" + CarpetaPropios, t);
            Rect zona = new Rect(caja.x + 16f * e, caja.y + 94f * e, w - 32f * e, h - 150f * e);
            float alto = 34f * e;
            if (listaArchivos.Length == 0)
                GUI.Label(zona, "There are no books in that folder yet.\nAdd a .txt or .epub file, then open the blank book again.", t);
            else
            {
                Rect dentro = new Rect(0, 0, zona.width - 20f * e, listaArchivos.Length * (alto + 4f * e));
                desplazamiento = GUI.BeginScrollView(zona, desplazamiento, dentro);
                GUIStyle b = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(15f * e), alignment = TextAnchor.MiddleLeft };
                for (int i = 0; i < listaArchivos.Length; i++)
                    if (GUI.Button(new Rect(0, i * (alto + 4f * e), dentro.width, alto), "  " + listaArchivos[i], b))
                    {
                        string elegido = listaArchivos[i];
                        GUI.EndScrollView();
                        CerrarLista();
                        l.Elegir(elegido, true);
                        l.AbrirYa();
                        return;
                    }
                GUI.EndScrollView();
            }
            if (GUI.Button(new Rect(caja.x + w / 2f - 80f * e, caja.yMax - 46f * e, 160f * e, 34f * e), "Cancel")) CerrarLista();
        }

        // ---------------- Imprimir el titulo en la tapa y el lomo del libro propio ----------------
        // Se dibuja "a mano" (letra a letra con GL, en puntos de la imagen 1024x1024): asi sale siempre en su sitio
        public static readonly List<LibroItem> TapasPendientes = new List<LibroItem>();
        private static Material matLetra;

        private static void ImprimirTapas()
        {
            if (TapasPendientes.Count == 0) return;
            PrepararLetra();
            if (letra == null) return;
            Color oro = new Color(0.84f, 0.70f, 0.38f), sombra = new Color(0.10f, 0.06f, 0.03f, 0.9f);
            RenderTexture antes = RenderTexture.active;
            foreach (LibroItem l in TapasPendientes)
            {
                DatosLibro d = l != null ? l.Datos : null;
                if (d == null || d.Cuero == null || d.Cuero.mainTexture == null) continue;
                if (l.Tapa == null)
                {
                    l.Tapa = new RenderTexture(1024, 1024, 0, RenderTextureFormat.ARGB32) { useMipMap = true, autoGenerateMips = false, anisoLevel = 4, wrapMode = TextureWrapMode.Clamp };   // los mipmaps los hacemos al acabar
                    l.Tapa.Create();
                }
                // Logbook con tapa propia (boton Cover): su color de cuero y, si tiene titulo, el titulo en vez de "SHIP'S LOG"
                bool tapaLogbook = l.EsDiario && !d.CuadernoExportado && l.TapaDiario != null;
                string tituloPropio = tapaLogbook && l.TapaDiario.Titulo.Trim().Length > 0 ? l.TapaDiario.Titulo.Trim() : null;
                Texture fondo = tapaLogbook ? BaseTapa(d.Cuero.mainTexture, l.TapaDiario.Color, tituloPropio != null) : d.Cuero.mainTexture;
                Graphics.Blit(fondo, l.Tapa);   // la tapa en blanco tal cual
                if (d.CuadernoExportado) { TapaCuaderno(l, d, oro, sombra); continue; }
                if (tapaLogbook && tituloPropio == null) { l.Tapa.GenerateMips(); l.PonerTapa(); continue; }   // solo el color

                // Medidas: titulo de la tapa (hasta 4 lineas de 300 puntos), autor y lomo (una linea de 400 puntos)
                // En el logbook, el titulo va donde estaba "SHIP'S LOG", encima de la rosa: hasta 2 lineas, y el lomo es mas corto
                string titulo = (tituloPropio ?? d.Nombre).ToUpperInvariant();
                int maxLineas = tituloPropio != null ? 2 : 4; float anchoLomo = tituloPropio != null ? 320f : 400f;
                int tam = tituloPropio != null ? 50 : 58; List<string> lineas;
                do { lineas = PartirGL(titulo, tam, 300f); tam -= 4; } while ((lineas.Count > maxLineas || MasAncha(lineas, tam + 4) > 300f) && tam > 18);
                tam += 4;
                string autor = tituloPropio == null && d.Autor != null ? d.Autor.ToUpperInvariant() : null;
                int tamAutor = 22; while (autor != null && AnchoGL(autor, tamAutor) > 320f && tamAutor > 10) tamAutor--;
                int tamLomo = 46; while (AnchoGL(titulo, tamLomo) > anchoLomo && tamLomo > 12) tamLomo -= 2;
                // Pedir todas las letras antes de dibujar (si no, la imagen de letras puede cambiar a medias)
                foreach (string li in lineas) letra.RequestCharactersInTexture(li, tam, FontStyle.Bold);
                if (autor != null) letra.RequestCharactersInTexture(autor, tamAutor, FontStyle.Bold);
                letra.RequestCharactersInTexture(titulo, tamLomo, FontStyle.Bold);

                RenderTexture.active = l.Tapa;
                GL.PushMatrix();
                GL.LoadPixelMatrix(0, 1024, 1024, 0);   // puntos de la imagen, y hacia abajo
                if (matLetra == null) matLetra = new Material(letra.material);
                matLetra.mainTexture = letra.material.mainTexture;
                matLetra.SetPass(0);
                GL.Begin(GL.QUADS);
                float y = 150f - (lineas.Count - 1) * tam * 0.55f;
                foreach (string li in lineas)
                {
                    float x = 192f - AnchoGL(li, tam) / 2f;
                    LetrasGL(li, tam, x + 2f, y + tam + 2f, sombra, 0f, Vector2.zero);
                    LetrasGL(li, tam, x, y + tam, oro, 0f, Vector2.zero);
                    y += tam * 1.1f;
                }
                if (autor != null)
                {
                    float x = 192f - AnchoGL(autor, tamAutor) / 2f;
                    LetrasGL(autor, tamAutor, x + 1.5f, 470f + 1.5f, sombra, 0f, Vector2.zero);
                    LetrasGL(autor, tamAutor, x, 470f, oro, 0f, Vector2.zero);
                }
                // Lomo: centrado en (832, 288), girado 90 grados (se lee de arriba abajo, como los libros ingleses)
                Vector2 c = new Vector2(832f, 288f);
                float xl = c.x - AnchoGL(titulo, tamLomo) / 2f, yl = c.y + tamLomo * 0.35f;
                LetrasGL(titulo, tamLomo, xl + 2f, yl + 2f, sombra, 90f, c);
                LetrasGL(titulo, tamLomo, xl, yl, oro, 90f, c);
                GL.End();
                GL.PopMatrix();
                l.Tapa.GenerateMips();
                l.PonerTapa();
            }
            TapasPendientes.Clear();
            RenderTexture.active = antes;
        }

        // Cuaderno exportado: se deja "SHIP'S LOG" y la rosa de los vientos, y debajo de la rosa va su titulo y, bajo el adorno,
        // el nombre del capitan (en la tapa del Logbook hay hueco entre la rosa, y=435, y el marco de abajo, y=545)
        private static void TapaCuaderno(LibroItem l, DatosLibro d, Color oro, Color sombra)
        {
            string titulo = d.Nombre.ToUpperInvariant();
            int tam = 34; List<string> lineas;
            do { lineas = PartirGL(titulo, tam, 270f); tam -= 2; } while ((lineas.Count > 2 || MasAncha(lineas, tam + 2) > 270f) && tam > 14);
            tam += 2;
            string autor = d.Autor != null && d.Autor.Trim().Length > 0 ? d.Autor.ToUpperInvariant() : null;
            int tamAutor = 20; while (autor != null && AnchoGL(autor, tamAutor) > 270f && tamAutor > 10) tamAutor--;
            foreach (string li in lineas) letra.RequestCharactersInTexture(li, tam, FontStyle.Bold);
            if (autor != null) letra.RequestCharactersInTexture(autor, tamAutor, FontStyle.Bold);

            RenderTexture.active = l.Tapa;
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, 1024, 1024, 0);
            if (matLetra == null) matLetra = new Material(letra.material);
            matLetra.mainTexture = letra.material.mainTexture;
            matLetra.SetPass(0);
            GL.Begin(GL.QUADS);
            float y = (lineas.Count == 1 ? 475f : 452f) - tam * 0.5f;
            foreach (string li in lineas)
            {
                float x = 192f - AnchoGL(li, tam) / 2f;
                LetrasGL(li, tam, x + 2f, y + tam + 2f, sombra, 0f, Vector2.zero);
                LetrasGL(li, tam, x, y + tam, oro, 0f, Vector2.zero);
                y += tam * 1.1f;
            }
            if (autor != null)
            {
                float x = 192f - AnchoGL(autor, tamAutor) / 2f;
                LetrasGL(autor, tamAutor, x + 1.5f, 532f + 1.5f, sombra, 0f, Vector2.zero);
                LetrasGL(autor, tamAutor, x, 532f, oro, 0f, Vector2.zero);
            }
            GL.End();
            GL.PopMatrix();
            l.Tapa.GenerateMips();
            l.PonerTapa();
        }

        private static float AnchoGL(string s, int tam)
        {
            letra.RequestCharactersInTexture(s, tam, FontStyle.Bold);
            float a = 0f; CharacterInfo ci;
            foreach (char ch in s) if (letra.GetCharacterInfo(ch, out ci, tam, FontStyle.Bold)) a += ci.advance;
            return a;
        }

        private static float MasAncha(List<string> lineas, int tam)
        {
            float m = 0f;
            foreach (string l in lineas) m = Mathf.Max(m, AnchoGL(l, tam));
            return m;
        }

        private static List<string> PartirGL(string texto, int tam, float ancho)
        {
            List<string> lineas = new List<string>();
            string actual = "";
            foreach (string p in texto.Split(' '))
            {
                if (p.Length == 0) continue;
                string prueba = actual.Length == 0 ? p : actual + " " + p;
                if (actual.Length > 0 && AnchoGL(prueba, tam) > ancho) { lineas.Add(actual); actual = p; }
                else actual = prueba;
            }
            if (actual.Length > 0) lineas.Add(actual);
            return lineas;
        }

        // Dibuja las letras de una linea (x = izquierda, base = linea de apoyo de las letras), girada 'grados' alrededor de 'pivote'
        private static void LetrasGL(string s, int tam, float x, float base_, Color col, float grados, Vector2 pivote)
        {
            float cs = Mathf.Cos(grados * Mathf.Deg2Rad), sn = Mathf.Sin(grados * Mathf.Deg2Rad);
            GL.Color(col);
            CharacterInfo ci;
            foreach (char ch in s)
            {
                if (!letra.GetCharacterInfo(ch, out ci, tam, FontStyle.Bold)) continue;
                float x0 = x + ci.minX, x1 = x + ci.maxX, y0 = base_ - ci.maxY, y1 = base_ - ci.minY;
                Punto(x0, y0, ci.uvTopLeft, cs, sn, pivote);
                Punto(x1, y0, ci.uvTopRight, cs, sn, pivote);
                Punto(x1, y1, ci.uvBottomRight, cs, sn, pivote);
                Punto(x0, y1, ci.uvBottomLeft, cs, sn, pivote);
                x += ci.advance;
            }
        }

        private static void Punto(float x, float y, Vector2 uv, float cs, float sn, Vector2 p)
        {
            float dx = x - p.x, dy = y - p.y;
            GL.TexCoord2(uv.x, uv.y);
            GL.Vertex3(p.x + dx * cs - dy * sn, p.y + dx * sn + dy * cs, 0f);
        }
    }
}
