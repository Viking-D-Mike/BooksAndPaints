using UnityEngine;

namespace BibliotecaMod
{
    // El boceto automatico del cuaderno: de una foto saca un dibujo a lapiz.
    //  1. Aclara la foto y le quita el detalle fino (vetas, piedrecitas).
    //  2. Busca los contornos y los sigue en su direccion, para que salgan lineas largas y no puntitos.
    //  3. Sombrea lo oscuro con rayitas inclinadas, mas apretadas cuanto mas oscuro.
    //  4. Hace temblar un poco el trazo, le pone el grano del papel y deja los bordes sin acabar.
    // Solo hace cuentas (nada de Unity): asi puede ir en segundo plano sin parar el juego.
    public static class Lapiz
    {
        // foto: fw x fh. Devuelve lo oscuro del lapiz (0..1) en cada punto de un dibujo de w x h. anchoHoja: lo ancho que es en la hoja
        // Las filas, en el mismo orden que la foto
        public static float[] Dibujar(Color32[] foto, int fw, int fh, int w, int h, float anchoHoja, int semilla)
        {
            // Se calcula a un tamano que depende de lo grande que se vera en la hoja: asi el lapiz tiene siempre el mismo grosor
            float esc = Mathf.Min(1f, anchoHoja * 1.7f / w);
            int a = Mathf.Max(48, (int)(w * esc)), b = Mathf.Max(48, (int)(h * esc)), n = a * b;
            float[] R = new float[n], G = new float[n], B = new float[n], L = new float[n];
            Reducir(foto, fw, fh, a, b, R, G, B);
            for (int i = 0; i < n; i++) L[i] = 0.3f * R[i] + 0.59f * G[i] + 0.11f * B[i];
            // 1. Aclarar: de lo mas oscuro a lo mas claro de esta foto
            float lo, hi;
            Extremos(L, out lo, out hi);
            float gan = 1f / Mathf.Max(0.22f, hi - lo);
            for (int i = 0; i < n; i++)
            {
                L[i] = Mathf.Clamp01((L[i] - lo) * gan);
                R[i] = (R[i] - lo) * gan; G[i] = (G[i] - lo) * gan; B[i] = (B[i] - lo) * gan;
            }
            // En lo oscuro tambien se tienen que ver las cosas: se abren las sombras y se sube el contraste de cada zona
            float[] orden = Orden(L);
            for (int i = 0; i < n; i++)
            {
                float nuevo = 0.6f * Mathf.Pow(L[i], 0.62f) + 0.4f * orden[i], k = nuevo / Mathf.Max(0.03f, L[i]);
                k = Mathf.Min(k, 5f); R[i] *= k; G[i] *= k; B[i] *= k; L[i] = nuevo;
            }
            float[] tono = Alisar(L, a, b, 6, 0.012f), med = Media(Media(L, a, b, 28), a, b, 28);
            float[] dif = new float[n];
            for (int i = 0; i < n; i++) dif[i] = (L[i] - med[i]) * (L[i] - med[i]);
            dif = Media(Media(dif, a, b, 28), a, b, 28);
            for (int i = 0; i < n; i++)
            {
                float k = Mathf.Min(2.2f, 0.20f / (Mathf.Sqrt(dif[i]) + 0.05f));
                R[i] *= k; G[i] *= k; B[i] *= k; L[i] = (L[i] - med[i]) * k;
                tono[i] = tono[i] * 0.62f + (0.5f + (tono[i] - med[i]) * 1.5f) * 0.38f;
            }
            float[] luz = Alisar(L, a, b, 2, 0.004f);
            R = Alisar(R, a, b, 2, 0.006f); G = Alisar(G, a, b, 2, 0.006f); B = Alisar(B, a, b, 2, 0.006f);

            // 2. Contornos: hacia donde cambia el color
            float[] xx = new float[n], yy = new float[n], xy = new float[n];
            foreach (float[] c in new[] { R, G, B })
                for (int y = 1; y < b - 1; y++)
                    for (int x = 1; x < a - 1; x++)
                    {
                        int i = y * a + x;
                        float gx = (c[i - a + 1] + 2f * c[i + 1] + c[i + a + 1] - c[i - a - 1] - 2f * c[i - 1] - c[i + a - 1]) * 0.25f;
                        float gy = (c[i + a - 1] + 2f * c[i + a] + c[i + a + 1] - c[i - a - 1] - 2f * c[i - a] - c[i - a + 1]) * 0.25f;
                        xx[i] += gx * gx; yy[i] += gy * gy; xy[i] += gx * gy;
                    }
            for (int k = 0; k < 2; k++) { xx = Media(xx, a, b, 2); yy = Media(yy, a, b, 2); xy = Media(xy, a, b, 2); }
            float[] nx = new float[n], ny = new float[n];   // a traves del contorno
            for (int i = 0; i < n; i++)
            {
                float ang = 0.5f * Mathf.Atan2(2f * xy[i], xx[i] - yy[i]);
                nx[i] = Mathf.Cos(ang); ny[i] = Mathf.Sin(ang);
            }
            // El perfil a traves del contorno: lo del centro menos lo de alrededor. Se mira el color que mas cambie
            const int m = 5;
            float[] g1 = new float[m + 1], g2 = new float[m + 1];
            float s1 = 0f, s2 = 0f;
            for (int k = 0; k <= m; k++) { g1[k] = Mathf.Exp(-k * k / (2f * 0.8f * 0.8f)); g2[k] = Mathf.Exp(-k * k / (2f * 1.7f * 1.7f)); s1 += k == 0 ? g1[k] : 2f * g1[k]; s2 += k == 0 ? g2[k] : 2f * g2[k]; }
            float[] dog = new float[n], fuerza = new float[n];
            float[] mezcla = new float[n];
            for (int i = 0; i < n; i++) mezcla[i] = luz[i];
            for (int y = 0; y < b; y++)
                for (int x = 0; x < a; x++)
                {
                    int i = y * a + x;
                    float c1 = mezcla[i] * g1[0], c2 = mezcla[i] * g2[0];
                    for (int k = 1; k <= m; k++)
                    {
                        float v = Punto(mezcla, a, b, x + nx[i] * k, y + ny[i] * k) + Punto(mezcla, a, b, x - nx[i] * k, y - ny[i] * k);
                        c1 += v * g1[k]; c2 += v * g2[k];
                    }
                    float borde = Mathf.Sqrt(xx[i] + yy[i]);
                    fuerza[i] = borde;
                    dog[i] = Mathf.Max(0f, c2 / s2 - c1 / s1) + Mathf.Max(0f, Mathf.Min(borde, 0.5f) - 0.10f) * 0.07f;   // tambien donde solo cambia el color
                }
            // Se suma a lo largo del contorno: los trocitos sueltos se borran y las lineas se unen
            float[] linea = new float[n];
            const int largo = 9;
            for (int y = 0; y < b; y++)
                for (int x = 0; x < a; x++)
                {
                    int i = y * a + x;
                    if (fuerza[i] < 0.008f) continue;
                    float suma = dog[i], peso = 1f;
                    for (int lado = -1; lado <= 1; lado += 2)
                    {
                        float px = x, py = y, tx = -ny[i] * lado, ty = nx[i] * lado;
                        for (int k = 1; k <= largo; k++)
                        {
                            px += tx; py += ty;
                            int ix = (int)(px + 0.5f), iy = (int)(py + 0.5f);
                            if (ix < 0 || iy < 0 || ix >= a || iy >= b) break;
                            int j = iy * a + ix;
                            float q = 1f - k / (largo + 1f);
                            suma += Punto(dog, a, b, px, py) * q; peso += q;
                            float ux = -ny[j], uy = nx[j];
                            if (ux * tx + uy * ty < 0f) { ux = -ux; uy = -uy; }
                            tx = ux; ty = uy;
                        }
                    }
                    float f = suma / peso;
                    linea[i] = Mathf.Clamp01((f - 0.011f) / 0.045f);
                }

            // 3 y 4. Al tamano bueno: lineas con pulso, rayitas de sombra y grano
            float[] res = new float[w * h];
            Ruido r1 = new Ruido(semilla), r2 = new Ruido(semilla + 31), r3 = new Ruido(semilla + 77), r4 = new Ruido(semilla + 101);
            float ka = (float)a / w, kb = (float)b / h, u = 1f / ka;   // u: puntos del dibujo por cada punto de calculo
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float X = (x + 0.5f) * ka - 0.5f, Y = (y + 0.5f) * kb - 0.5f;   // en puntos de calculo
                    float tx = r1.En(X / 38f, Y / 38f) * 2.6f, ty = r2.En(X / 38f, Y / 38f) * 2.6f;
                    float l1 = Punto(linea, a, b, X + tx, Y + ty);
                    float l2 = Punto(linea, a, b, X - ty * 1.3f + 0.8f, Y + tx * 1.3f - 0.8f);   // un segundo repaso que no coincide del todo
                    float presion = 0.72f + 0.5f * r3.En(X / 55f, Y / 55f);
                    float v = Mathf.Max(l1 * Mathf.Clamp01(presion + 0.15f), l2 * 0.42f * presion);

                    float t = Punto(tono, a, b, X + tx, Y + ty);
                    float som = 0f;
                    som = Mathf.Max(som, Rayas(X, Y, 0.82f, 5.2f, 64f, (0.50f - t) / 0.30f, semilla, r4) * 0.62f);
                    som = Mathf.Max(som, Rayas(X, Y, 0.98f, 4.3f, 46f, (0.33f - t) / 0.22f, semilla + 5, r4) * 0.72f);
                    som = Mathf.Max(som, Rayas(X, Y, -0.55f, 4.8f, 52f, (0.20f - t) / 0.15f, semilla + 9, r4) * 0.72f);
                    v = 1f - (1f - v) * (1f - som * 0.85f);

                    // el dibujo se deshace hacia los bordes
                    float bx = Mathf.Min(X, a - 1 - X), by = Mathf.Min(Y, b - 1 - Y), c = Mathf.Min(bx, by), anchoB = Mathf.Min(a, b) * 0.10f;
                    v *= Mathf.SmoothStep(0f, 1f, (c + r3.En(X / 17f, Y / 17f) * anchoB * 0.8f) / anchoB);
                    res[y * w + x] = v;
                }
            return res;
        }

        // Rayitas paralelas hechas a mano: cada una con su largo, su presion y las puntas afinadas
        private static float Rayas(float x, float y, float ang, float sep, float largo, float cuanto, int sem, Ruido r)
        {
            if (cuanto <= 0f) return 0f;
            if (cuanto > 1f) cuanto = 1f;
            float c = Mathf.Cos(ang), s = Mathf.Sin(ang);
            float p = x * c + y * s, q = -x * s + y * c;   // p: a lo largo de las rayas; q: a traves
            q += r.En(x / 60f, y / 60f) * 3.2f;
            float f = q / sep; int fila = Mathf.FloorToInt(f);
            float v = 0f;
            float desp = Azar(fila, 0, sem) * largo;
            float g = (p + desp) / largo; int tro = Mathf.FloorToInt(g); g -= tro;
            float centro = 0.5f + (Azar(fila, tro, sem + 1) - 0.5f) * 0.45f + (g - 0.5f) * (Azar(fila, tro, sem + 2) - 0.5f) * 0.5f;
            float d = Mathf.Abs(f - fila - centro) * sep;
            float gr = (0.55f + 0.75f * cuanto) * (0.75f + 0.5f * Azar(fila, tro, sem + 3));
            float punta = Mathf.Clamp01(Mathf.Min(g, 1f - g) * 7f);
            v = Mathf.Clamp01(gr * (0.5f + 0.5f * punta) + 0.6f - d) * punta;
            return v * (0.45f + 0.55f * cuanto) * (0.7f + 0.3f * Azar(fila, tro, sem + 4));
        }

        private static float Azar(int x, int y, int s)
        {
            unchecked { uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)s * 2246822519u; h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16; return (h & 0xffffff) / 16777216f; }
        }

        private class Ruido   // ondas suaves entre -0.5 y 0.5
        {
            private readonly int s;
            public Ruido(int semilla) { s = semilla; }
            public float En(float x, float y)
            {
                int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y);
                float u = x - i, v = y - j; u = u * u * (3f - 2f * u); v = v * v * (3f - 2f * v);
                float p = Azar(i, j, s) + (Azar(i + 1, j, s) - Azar(i, j, s)) * u, q = Azar(i, j + 1, s) + (Azar(i + 1, j + 1, s) - Azar(i, j + 1, s)) * u;
                return p + (q - p) * v - 0.5f;
            }
        }

        private static float Punto(float[] f, int w, int h, float x, float y)
        {
            if (x < 0f) x = 0f; else if (x > w - 1.001f) x = w - 1.001f;
            if (y < 0f) y = 0f; else if (y > h - 1.001f) y = h - 1.001f;
            int i = (int)x, j = (int)y, k = j * w + i;
            float u = x - i, v = y - j, p = f[k] + (f[k + 1] - f[k]) * u, q = f[k + w] + (f[k + w + 1] - f[k + w]) * u;
            return p + (q - p) * v;
        }

        private static void Reducir(Color32[] f, int fw, int fh, int a, int b, float[] R, float[] G, float[] B)
        {
            for (int y = 0; y < b; y++)
            {
                int y0 = y * fh / b, y1 = Mathf.Max(y0 + 1, (y + 1) * fh / b);
                for (int x = 0; x < a; x++)
                {
                    int x0 = x * fw / a, x1 = Mathf.Max(x0 + 1, (x + 1) * fw / a), r = 0, g = 0, bb = 0, n = 0;
                    for (int j = y0; j < y1 && j < fh; j++)
                        for (int i = x0; i < x1 && i < fw; i++) { Color32 c = f[j * fw + i]; r += c.r; g += c.g; bb += c.b; n++; }
                    float k = n > 0 ? 1f / (255f * n) : 0f; int q = y * a + x;
                    R[q] = r * k; G[q] = g * k; B[q] = bb * k;
                }
            }
        }

        private static void Extremos(float[] L, out float lo, out float hi)
        {
            int[] h = new int[256];
            foreach (float v in L) h[Mathf.Clamp((int)(v * 255f), 0, 255)]++;
            int corte = L.Length / 50, s = 0, i = 0;
            while (i < 255 && (s += h[i]) < corte) i++;
            lo = i / 255f; s = 0; i = 255;
            while (i > 0 && (s += h[i]) < corte) i--;
            hi = i / 255f;
        }

        // Para cada punto, que parte de la foto es mas oscura que el (0..1)
        private static float[] Orden(float[] L)
        {
            float[] h = new float[257], o = new float[L.Length];
            foreach (float v in L) h[Mathf.Clamp((int)(v * 255f), 0, 255) + 1] += 1f / L.Length;
            for (int i = 1; i < 257; i++) h[i] += h[i - 1];
            for (int i = 0; i < o.Length; i++) { float v = Mathf.Clamp01(L[i]) * 255f; int k = Mathf.Min(254, (int)v); o[i] = Mathf.Lerp(h[k + 1] * 0.5f + h[k] * 0.5f, h[k + 2] * 0.5f + h[k + 1] * 0.5f, v - k); }
            return o;
        }

        // Media de un cuadrado de lado 2r+1, deprisa
        private static float[] Media(float[] f, int w, int h, int r)
        {
            float[] t = new float[f.Length], o = new float[f.Length];
            for (int y = 0; y < h; y++)
            {
                float s = 0f; int n = 0, q = y * w;
                for (int x = 0; x < Mathf.Min(r, w); x++) { s += f[q + x]; n++; }
                for (int x = 0; x < w; x++)
                {
                    if (x + r < w) { s += f[q + x + r]; n++; }
                    if (x - r - 1 >= 0) { s -= f[q + x - r - 1]; n--; }
                    t[q + x] = s / n;
                }
            }
            for (int x = 0; x < w; x++)
            {
                float s = 0f; int n = 0;
                for (int y = 0; y < Mathf.Min(r, h); y++) { s += t[y * w + x]; n++; }
                for (int y = 0; y < h; y++)
                {
                    if (y + r < h) { s += t[(y + r) * w + x]; n++; }
                    if (y - r - 1 >= 0) { s -= t[(y - r - 1) * w + x]; n--; }
                    o[y * w + x] = s / n;
                }
            }
            return o;
        }

        // Quita el detalle fino sin emborronar los contornos (filtro guiado)
        private static float[] Alisar(float[] f, int w, int h, int r, float eps)
        {
            int n = f.Length;
            float[] m = Media(f, w, h, r), c = new float[n], A = new float[n], B = new float[n];
            for (int i = 0; i < n; i++) c[i] = f[i] * f[i];
            c = Media(c, w, h, r);
            for (int i = 0; i < n; i++) { float v = Mathf.Max(0f, c[i] - m[i] * m[i]); A[i] = v / (v + eps); B[i] = m[i] * (1f - A[i]); }
            A = Media(A, w, h, r); B = Media(B, w, h, r);
            for (int i = 0; i < n; i++) c[i] = A[i] * f[i] + B[i];
            return c;
        }
    }
}
