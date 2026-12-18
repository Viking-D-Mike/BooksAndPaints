using System.Collections.Generic;
using UnityEngine;

namespace BibliotecaMod
{
    // ======================= Repartir el texto de una hoja del cuaderno =======================
    // Cada letra tiene su estilo, en otra cadena igual de larga que el texto: '0'..'3' = tamano, y +4 si va subrayada.
    // Las lineas se acortan para no pisar los dibujos, y son tan altas como su letra mas grande.
    public static class Maqueta
    {
        public const int W = 760, H = 1120, MX = 70, Arriba = 80, Limite = 1014, Ancho = W - 2 * MX;
        public const char Normal = '1';
        // Por tamano (0 pequena, 1 normal, 2 grande, 3 titulo): alto de linea, donde apoyan las letras y el de la letra de los libros
        public static readonly int[] Alto = { 36, 46, 58, 78 }, Base = { 27, 34, 43, 58 }, Otra = { 23, 30, 38, 50 };
        public static readonly string[] Nombres = { "Small", "Normal", "Large", "Title" };
        public static System.Func<char, int, float> Avance;   // lo que ocupa cada letra segun el tamano

        public class Renglon { public int Ini, Fin, Alto, Base; public float X, Y, Ancho; public bool Fuera; }

        public static int Tam(char e) { return (e - '0') & 3; }
        public static bool Sub(char e) { return ((e - '0') & 4) != 0; }
        public static char Est(int tam, bool sub) { return (char)('0' + tam + (sub ? 4 : 0)); }

        // ---------------- Donde hay dibujo ----------------
        // La hoja en casillas de 8 puntos. Los trazos que estan cerca cuentan como un solo dibujo, y cada dibujo ocupa
        // de su borde izquierdo a su borde derecho (para que el texto no se meta dentro de un circulo).
        // recto = cada dibujo ocupa una caja: el texto queda con el margen recto, a la altura de lo que mas sobresale
        public const int Casilla = 8, CW = W / Casilla, CH = H / Casilla, Manchita = 12;
        public static bool[] Ocupado(Color32[] px, bool recto)
        {
            bool[] con = new bool[CW * CH];
            int[] mx0 = new int[CW * CH], mx1 = new int[CW * CH], my0 = new int[CW * CH], my1 = new int[CW * CH];   // lo pintado dentro de cada casilla
            for (int y = 0; y < CH * Casilla; y++)
            {
                int fila = (H - 1 - y) * W;   // en la imagen, la fila 0 es la de abajo
                for (int x = 0; x < CW * Casilla; x++)
                {
                    if (px[fila + x].a <= 50) continue;
                    int c = y / Casilla * CW + x / Casilla;
                    if (!con[c]) { con[c] = true; mx0[c] = mx1[c] = x; my0[c] = my1[c] = y; continue; }
                    if (x < mx0[c]) mx0[c] = x; if (x > mx1[c]) mx1[c] = x; if (y > my1[c]) my1[c] = y;
                }
            }
            // Trazos sueltos: cuales son de verdad un trazo y cuales solo un puntito
            bool[] mirado = new bool[CW * CH], trazo = new bool[CW * CH], cabeza = new bool[CW * CH];
            Stack<int> pila = new Stack<int>();
            List<int> grupo = new List<int>();
            for (int k = 0; k < con.Length; k++)
            {
                if (!con[k] || mirado[k]) continue;
                int x0 = W, x1 = 0, yy0 = H, yy1 = 0;
                grupo.Clear(); pila.Push(k); mirado[k] = true; cabeza[k] = true;
                while (pila.Count > 0)
                {
                    int a = pila.Pop(), ax = a % CW, ay = a / CW; grupo.Add(a);
                    x0 = Mathf.Min(x0, mx0[a]); x1 = Mathf.Max(x1, mx1[a]); yy0 = Mathf.Min(yy0, my0[a]); yy1 = Mathf.Max(yy1, my1[a]);
                    for (int by = Mathf.Max(0, ay - 1); by <= Mathf.Min(CH - 1, ay + 1); by++)
                        for (int bx = Mathf.Max(0, ax - 1); bx <= Mathf.Min(CW - 1, ax + 1); bx++)
                        {
                            int b = by * CW + bx;
                            if (!con[b] || mirado[b] || mx0[b] - mx1[a] > 3 || mx0[a] - mx1[b] > 3 || my0[b] - my1[a] > 3 || my0[a] - my1[b] > 3) continue;
                            mirado[b] = true; pila.Push(b);
                        }
                }
                if (x1 - x0 >= Manchita || yy1 - yy0 >= Manchita) foreach (int a in grupo) trazo[a] = true;
            }
            bool[] visto = new bool[CW * CH], res = new bool[CW * CH];
            int aire = recto ? 2 : 1;   // casillas de separacion
            int[] izq = new int[CH], der = new int[CH];
            for (int k = 0; k < con.Length; k++)
            {
                if (!con[k] || visto[k]) continue;
                for (int y = 0; y < CH; y++) { izq[y] = CW; der[y] = -1; }
                bool hayTrazo = false; int puntitos = 0;
                pila.Push(k); visto[k] = true;
                while (pila.Count > 0)
                {
                    int a = pila.Pop(), ax = a % CW, ay = a / CW;
                    if (trazo[a]) hayTrazo = true; else if (cabeza[a]) puntitos++;
                    izq[ay] = Mathf.Min(izq[ay], ax); der[ay] = Mathf.Max(der[ay], ax);
                    for (int dy = -3; dy <= 3; dy++)
                        for (int dx = -3; dx <= 3; dx++)
                        {
                            int bx = ax + dx, by = ay + dy, b = by * CW + bx;
                            if (bx < 0 || by < 0 || bx >= CW || by >= CH || !con[b] || visto[b]) continue;
                            visto[b] = true; pila.Push(b);
                        }
                }
                if (!hayTrazo && puntitos < 25) continue;   // unos puntitos sueltos no cuentan (muchos juntos si: es un dibujo a puntos)
                if (recto)
                {
                    int mi = CW, ma = -1, y0 = CH, y1 = -1;
                    for (int y = 0; y < CH; y++) if (der[y] >= 0) { mi = Mathf.Min(mi, izq[y]); ma = Mathf.Max(ma, der[y]); y0 = Mathf.Min(y0, y); y1 = y; }
                    for (int y = y0; y <= y1; y++) { izq[y] = mi; der[y] = ma; }
                }
                for (int y = 0; y < CH; y++)
                    for (int x = Mathf.Max(0, izq[y] - aire); x <= Mathf.Min(CW - 1, der[y] + aire) && der[y] >= 0; x++) res[y * CW + x] = true;
            }
            return res;
        }

        // Lo que ocupa el dibujo de un recuadro: por cada fila de casillas, la primera y la ultima con trazos (-1 = ninguna).
        // Sin nada dibujado, listas vacias
        public static void Forma(Color32[] px, int w, int h, Rect r, out int[] izq, out int[] der)
        {
            int cw = Mathf.Max(1, Mathf.CeilToInt(r.width / Casilla)), ch = Mathf.Max(1, Mathf.CeilToInt(r.height / Casilla));
            int[] n = new int[cw * ch];
            float kx = r.width / w / Casilla, ky = r.height / h / Casilla;
            for (int y = 0; y < h; y++)
            {
                int fila = (h - 1 - y) * w, cy = Mathf.Min(ch - 1, (int)(y * ky)) * cw;
                for (int x = 0; x < w; x++) if (px[fila + x].a > 60) n[cy + Mathf.Min(cw - 1, (int)(x * kx))]++;
            }
            float lleno = 0.04f / (kx * ky);   // una casilla cuenta con un 4% pintado
            izq = new int[ch]; der = new int[ch];
            bool algo = false;
            for (int y = 0; y < ch; y++)
            {
                izq[y] = der[y] = -1; int cuantas = 0;
                for (int x = 0; x < cw; x++) if (n[y * cw + x] >= lleno) { if (izq[y] < 0) izq[y] = x; der[y] = x; cuantas++; }
                if (cuantas < 2 && cw > 8) izq[y] = der[y] = -1; else if (cuantas > 0) algo = true;
            }
            if (!algo) izq = der = new int[0];
        }

        // Apunta en las casillas de la hoja lo que ocupa ese dibujo. recto: su rectangulo; si no, fila a fila
        public static void Marcar(bool[] o, int[] izq, int[] der, Rect r, bool recto)
        {
            int mi = int.MaxValue, ma = -1, y0 = -1, y1 = -1;
            for (int y = 0; y < izq.Length; y++) if (izq[y] >= 0) { if (y0 < 0) y0 = y; y1 = y; mi = Mathf.Min(mi, izq[y]); ma = Mathf.Max(ma, der[y]); }
            for (int y = y0; y <= y1 && y0 >= 0; y++)
            {
                int a = mi, b = ma;
                if (!recto)
                {
                    a = int.MaxValue; b = -1;
                    for (int k = Mathf.Max(y0, y - 1); k <= Mathf.Min(y1, y + 1); k++) if (izq[k] >= 0) { a = Mathf.Min(a, izq[k]); b = Mathf.Max(b, der[k]); }
                    if (b < 0) continue;
                }
                int x0 = Mathf.Max(0, Mathf.FloorToInt(r.x / Casilla + a) - 1), x1 = Mathf.Min(CW - 1, Mathf.CeilToInt(r.x / Casilla + b + 1));
                int f0 = Mathf.Max(0, Mathf.FloorToInt(r.y / Casilla + y)), f1 = Mathf.Min(CH - 1, Mathf.CeilToInt(r.y / Casilla + y + 1) - 1);
                for (int f = f0; f <= f1; f++) for (int x = x0; x <= x1; x++) o[f * CW + x] = true;
            }
        }

        // El hueco libre mas ancho a la altura y (false = no hay sitio para escribir ahi)
        private static bool Hueco(float y, int alto, bool[] ocupado, List<Rect> cajas, out float x, out float ancho)
        {
            x = MX; ancho = Ancho;
            if (ocupado == null && (cajas == null || cajas.Count == 0)) return true;
            float y0 = y + alto * 0.12f, y1 = y + alto * 0.95f;
            int f0 = Mathf.Max(0, (int)(y0 / Casilla)), f1 = Mathf.Min(CH - 1, (int)(y1 / Casilla));
            float mejorX = 0f, mejorA = 0f, desde = -1f;
            for (int c = MX / Casilla; c <= (W - MX) / Casilla; c++)
            {
                float cx = c * Casilla;
                bool libre = cx < W - MX;
                for (int f = f0; f <= f1 && libre && ocupado != null; f++) if (ocupado[f * CW + c]) libre = false;
                if (libre && cajas != null)
                    foreach (Rect r in cajas) if (cx + Casilla > r.xMin - 12f && cx < r.xMax + 12f && y1 > r.yMin - 4f && y0 < r.yMax + 4f) { libre = false; break; }
                if (libre) { if (desde < 0f) desde = Mathf.Max(MX, cx); continue; }
                if (desde >= 0f && Mathf.Min(cx, W - MX) - desde > mejorA) { mejorX = desde; mejorA = Mathf.Min(cx, W - MX) - desde; }
                desde = -1f;
            }
            if (desde >= 0f && W - MX - desde > mejorA) { mejorX = desde; mejorA = W - MX - desde; }   // libre hasta el margen
            x = mejorX; ancho = mejorA;
            return mejorA >= 130f;
        }

        // ---------------- Repartir ----------------
        public static List<Renglon> Hacer(string t, string e, bool[] ocupado, List<Rect> cajas, out bool cabe)
        {
            List<Renglon> l = new List<Renglon>();
            cabe = true;
            float y = Arriba;
            int a = 0;
            while (true)
            {
                int b = t.IndexOf('\n', a);
                if (b < 0) b = t.Length;
                int ini = a;
                while (true)
                {
                    // de alta, como su letra mas grande: se prueba con la primera y, si luego sale otra mayor, se repite
                    int tam = ini < e.Length ? Tam(e[ini]) : ini > 0 ? Tam(e[ini - 1]) : 1, fin;
                    float x = MX, ancho = Ancho; bool fuera, rota = false, hueco = true;
                    while (true)
                    {
                        fuera = y + Alto[tam] > Limite;
                        if (fuera) { x = MX; ancho = Ancho; }
                        else if (!Hueco(y, Alto[tam], ocupado, cajas, out x, out ancho)) { hueco = false; fin = ini; break; }
                        fin = Cortar(t, e, ini, b, ancho, out rota);
                        int mayor = tam;
                        for (int i = ini; i < fin; i++) mayor = Mathf.Max(mayor, Tam(e[i]));
                        if (mayor == tam) break;
                        tam = mayor;
                    }
                    if (!hueco || (rota && ancho < Ancho && !fuera)) { y += Casilla; continue; }   // aqui no cabe ni una palabra: mas abajo
                    if (fuera) cabe = false;
                    l.Add(new Renglon { Ini = ini, Fin = fin, Alto = Alto[tam], Base = Base[tam], X = x, Y = y, Ancho = ancho, Fuera = fuera });
                    y += Alto[tam];
                    ini = fin;
                    if (ini >= b) break;
                }
                if (b >= t.Length) return l;
                a = b + 1;
            }
        }

        // Hasta donde cabe desde 'ini': corta en el ultimo espacio; si la primera palabra no cabe, por donde toque (rota)
        private static int Cortar(string t, string e, int ini, int b, float ancho, out bool rota)
        {
            rota = false;
            float x = 0f; int espacio = -1;
            for (int i = ini; i < b; i++)
            {
                x += Avance(t[i], Tam(e[i]));
                if (t[i] == ' ') { espacio = i; continue; }   // los espacios del final no cuentan
                if (x <= ancho) continue;
                if (espacio >= 0) return espacio + 1;
                rota = true;
                return Mathf.Max(i, ini + 1);
            }
            return b;
        }

        public static int RenglonDe(List<Renglon> l, int c) { int r = 0; for (int i = 0; i < l.Count; i++) if (l[i].Ini <= c) r = i; return r; }
        public static float AnchoHasta(string t, string e, int ini, int fin) { float x = 0f; for (int i = ini; i < fin; i++) x += Avance(t[i], Tam(e[i])); return x; }
        public static int LetraEn(string t, string e, Renglon r, float x)
        {
            float a = 0f;
            for (int i = r.Ini; i < r.Fin; i++)
            {
                float w = Avance(t[i], Tam(e[i]));
                if (x < a + w / 2f) return i;
                a += w;
            }
            // el final de un renglon partido es ya el principio del siguiente: quedarse antes del espacio
            return r.Fin > r.Ini && r.Fin < t.Length && t[r.Fin] != '\n' && t[r.Fin - 1] == ' ' ? r.Fin - 1 : r.Fin;
        }

        // ---------------- En el archivo ----------------
        // El estilo va escrito en el texto, y dura hasta que se cambia: {small} {normal} {large} {title}, {u} subrayado {/u}.
        // Una llave normal se escribe doble: {{
        private static readonly string[] marcas = { "{small}", "{normal}", "{large}", "{title}" };
        public static string AArchivo(string t, string e)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            int tam = 1; bool sub = false;
            for (int i = 0; i < t.Length; i++)
            {
                if (Tam(e[i]) != tam) { tam = Tam(e[i]); sb.Append(marcas[tam]); }
                if (Sub(e[i]) != sub) { sub = !sub; sb.Append(sub ? "{u}" : "{/u}"); }
                if (t[i] == '{') sb.Append("{{"); else sb.Append(t[i]);
            }
            return sb.ToString();
        }
        // viejo = los primeros cuadernos: el tamano valia solo para su parrafo y no habia llaves dobles
        public static void DeArchivo(string s, bool viejo, out string t, out string e)
        {
            System.Text.StringBuilder st = new System.Text.StringBuilder(), se = new System.Text.StringBuilder();
            int tam = 1; bool sub = false;
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '{')
                {
                    int k = 0;
                    while (k < 4 && string.CompareOrdinal(s, i, marcas[k], 0, marcas[k].Length) != 0) k++;
                    if (k < 4) { tam = k; i += marcas[k].Length - 1; continue; }
                    if (!viejo && string.CompareOrdinal(s, i, "{u}", 0, 3) == 0) { sub = true; i += 2; continue; }
                    if (!viejo && string.CompareOrdinal(s, i, "{/u}", 0, 4) == 0) { sub = false; i += 3; continue; }
                    if (!viejo && i + 1 < s.Length && s[i + 1] == '{') i++;
                }
                if (viejo && s[i] == '\n') tam = 1;
                st.Append(s[i]); se.Append(Est(tam, sub));
            }
            t = st.ToString(); e = se.ToString();
        }
    }
}
