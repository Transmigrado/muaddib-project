using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MuadDib.Vista
{
    /// <summary>
    /// Junta geometría de la ciudad (edificios, calles, áreas verdes) en una sola malla,
    /// para dibujar miles de piezas con un solo objeto. Los contornos llegan como los
    /// entrega el motor: enteros (x, y) alternados, que se pasan a metros con una escala.
    /// </summary>
    public sealed class MallaCiudad
    {
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<int> _triangulos = new List<int>();
        private readonly List<Vector2> _poligono = new List<Vector2>();
        private readonly List<int> _indices = new List<int>();
        private readonly float _escala;

        public MallaCiudad(float escala)
        {
            _escala = escala;
        }

        public bool Vacia => _triangulos.Count == 0;

        /// <summary>Edificio: el contorno levantado desde el suelo hasta <paramref name="altura"/>, con techo.</summary>
        public void AgregarPrisma(int[] contorno, float altura)
        {
            CargarPoligono(contorno);
            int n = _poligono.Count;
            if (n < 3) return;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = _poligono[i], b = _poligono[(i + 1) % n];
                int v = _vertices.Count;
                _vertices.Add(new Vector3(a.x, 0f, a.y));
                _vertices.Add(new Vector3(a.x, altura, a.y));
                _vertices.Add(new Vector3(b.x, altura, b.y));
                _vertices.Add(new Vector3(b.x, 0f, b.y));
                // Con el contorno en sentido antihorario, este orden deja la cara hacia afuera.
                _triangulos.Add(v); _triangulos.Add(v + 1); _triangulos.Add(v + 2);
                _triangulos.Add(v); _triangulos.Add(v + 2); _triangulos.Add(v + 3);
            }
            Tapa(altura);
        }

        /// <summary>Superficie plana a una altura dada (plaza, área verde).</summary>
        public void AgregarPlano(int[] contorno, float altura)
        {
            CargarPoligono(contorno);
            if (_poligono.Count >= 3) Tapa(altura);
        }

        /// <summary>Tramo de calle: una cinta de un punto a otro.</summary>
        public void AgregarCinta(Vector2 a, Vector2 b, float ancho, float altura)
        {
            a *= _escala;
            b *= _escala;
            Vector2 direccion = b - a;
            if (direccion.sqrMagnitude < 1e-6f) return;
            direccion.Normalize();
            Vector2 lado = new Vector2(-direccion.y, direccion.x) * (ancho * _escala * 0.5f);
            // Se alarga medio ancho en cada punta para que los tramos se monten en las esquinas.
            a -= direccion * lado.magnitude;
            b += direccion * lado.magnitude;
            int v = _vertices.Count;
            _vertices.Add(new Vector3(a.x - lado.x, altura, a.y - lado.y));
            _vertices.Add(new Vector3(a.x + lado.x, altura, a.y + lado.y));
            _vertices.Add(new Vector3(b.x + lado.x, altura, b.y + lado.y));
            _vertices.Add(new Vector3(b.x - lado.x, altura, b.y - lado.y));
            HaciaArriba(v, v + 1, v + 2);
            HaciaArriba(v, v + 2, v + 3);
        }

        public Mesh Crear(string nombre)
        {
            var malla = new Mesh { name = nombre, indexFormat = IndexFormat.UInt32 };
            malla.SetVertices(_vertices);
            malla.SetTriangles(_triangulos, 0);
            malla.RecalculateNormals();
            malla.RecalculateBounds();
            return malla;
        }

        /// <summary>Pasa el contorno a metros, sin vértices repetidos y en sentido antihorario.</summary>
        private void CargarPoligono(int[] contorno)
        {
            _poligono.Clear();
            for (int i = 0; i + 1 < contorno.Length; i += 2)
            {
                var p = new Vector2(contorno[i] * _escala, contorno[i + 1] * _escala);
                if (_poligono.Count > 0 && (_poligono[_poligono.Count - 1] - p).sqrMagnitude < 1e-6f) continue;
                _poligono.Add(p);
            }
            if (_poligono.Count > 1 && (_poligono[0] - _poligono[_poligono.Count - 1]).sqrMagnitude < 1e-6f)
                _poligono.RemoveAt(_poligono.Count - 1);
            float doble = 0f;
            for (int i = 0; i < _poligono.Count; i++)
            {
                Vector2 a = _poligono[i], b = _poligono[(i + 1) % _poligono.Count];
                doble += a.x * b.y - b.x * a.y;
            }
            if (doble < 0f) _poligono.Reverse();
        }

        /// <summary>Triangula el polígono cargado (recorte de orejas) y lo agrega mirando hacia arriba.</summary>
        private void Tapa(float altura)
        {
            int n = _poligono.Count;
            int primero = _vertices.Count;
            for (int i = 0; i < n; i++) _vertices.Add(new Vector3(_poligono[i].x, altura, _poligono[i].y));

            _indices.Clear();
            for (int i = 0; i < n; i++) _indices.Add(i);
            int intentos = 0;
            while (_indices.Count > 3 && intentos < _indices.Count)
            {
                int m = _indices.Count;
                bool recortada = false;
                for (int k = 0; k < m; k++)
                {
                    int ia = _indices[(k + m - 1) % m], ib = _indices[k], ic = _indices[(k + 1) % m];
                    if (!EsOreja(ia, ib, ic)) continue;
                    HaciaArriba(primero + ia, primero + ib, primero + ic);
                    _indices.RemoveAt(k);
                    recortada = true;
                    break;
                }
                intentos = recortada ? 0 : intentos + 1;
                if (!recortada) break;
            }
            // Lo que quede (un triángulo, o un polígono degenerado) se cierra en abanico.
            for (int k = 1; k + 1 < _indices.Count; k++)
                HaciaArriba(primero + _indices[0], primero + _indices[k], primero + _indices[k + 1]);
        }

        private bool EsOreja(int ia, int ib, int ic)
        {
            Vector2 a = _poligono[ia], b = _poligono[ib], c = _poligono[ic];
            if (Cruz(a, b, c) <= 1e-7f) return false; // vértice cóncavo o alineado
            for (int i = 0; i < _indices.Count; i++)
            {
                int ip = _indices[i];
                if (ip == ia || ip == ib || ip == ic) continue;
                Vector2 p = _poligono[ip];
                if (Cruz(a, b, p) >= 0f && Cruz(b, c, p) >= 0f && Cruz(c, a, p) >= 0f) return false;
            }
            return true;
        }

        private static float Cruz(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);

        /// <summary>Agrega el triángulo con el orden que lo deja visible desde arriba.</summary>
        private void HaciaArriba(int a, int b, int c)
        {
            Vector3 va = _vertices[a], vb = _vertices[b], vc = _vertices[c];
            bool antihorario = (vb.x - va.x) * (vc.z - va.z) - (vb.z - va.z) * (vc.x - va.x) > 0f;
            _triangulos.Add(a);
            _triangulos.Add(antihorario ? c : b);
            _triangulos.Add(antihorario ? b : c);
        }
    }
}
