using System.Collections.Generic;
using System.Globalization;
using MuadDib.Motor.Dominio;
using MuadDib.Motor.Escenarios;
using MuadDib.Motor.Nucleo;
using MuadDib.Motor.Reglas;
using UnityEngine;

namespace MuadDib.Vista
{
    /// <summary>
    /// Vista mínima de la simulación. Corre el escenario base y el alternativo en
    /// paralelo con la misma semilla, muestra su estado y permite intervenir parámetros.
    /// Solo lee el estado del motor y lo hace avanzar: no contiene reglas.
    ///
    /// La abre <see cref="VistaCiudad"/> con el botón «Comparar».
    /// </summary>
    public sealed class PanelSimulacion : MonoBehaviour
    {
        private const int DosAnios = 731;
        private const int MaxTicksPorFrame = 8;

        private static readonly CultureInfo Formato = CultureInfo.InvariantCulture;
        private static readonly Color ColorBase = new Color(0.45f, 0.75f, 1f);
        private static readonly Color ColorAlternativo = new Color(1f, 0.7f, 0.3f);
        private static readonly Color ColorCompleta = new Color(0.55f, 0.85f, 0.55f);
        private static readonly Color ColorParcial = new Color(0.95f, 0.85f, 0.4f);
        private static readonly Color ColorPlazoFijo = new Color(0.5f, 0.75f, 0.95f);
        private static readonly Color ColorSinTrabajo = new Color(0.85f, 0.35f, 0.35f);

        private readonly Simulacion[] _corridas = new Simulacion[2];
        private string _semillaTexto = "2028";
        private ulong _semilla = 2028;
        private bool _enMarcha;
        private bool _avisoDosAnios;
        private float _diasPorSegundo = 30f;
        private float _acumulado;
        private int _habitante;
        private int _serie;
        private Texture2D _blanco;
        private Texture2D _logo;
        private GUIStyle _titulo;
        private GUIStyle _celda;
        private Vector2 _desplazamiento;

        private static readonly string[] Series = { "Empleo", "Pago de horas extra", "Impuesto único", "Indemnizaciones", "Hallazgos" };

        private void Awake()
        {
            _blanco = Texture2D.whiteTexture;
            _logo = Resources.Load<Texture2D>("muaddib");
            Reiniciar();
        }

        private void Reiniciar()
        {
            _corridas[0] = Corrida.Crear(CatalogoEscenarios.Chile2028(), _semilla);
            _corridas[1] = Corrida.Crear(CatalogoEscenarios.Chile2028Jornada36(), _semilla);
            _acumulado = 0f;
            _avisoDosAnios = false;
        }

        /// <summary>El tiempo simulado avanza en ticks enteros, a un ritmo independiente del frame rate.</summary>
        private void Update()
        {
            if (!_enMarcha) return;
            _acumulado += Time.unscaledDeltaTime * _diasPorSegundo;
            int pasos = 0;
            while (_acumulado >= 1f && pasos < MaxTicksPorFrame)
            {
                _acumulado -= 1f;
                pasos++;
                Paso();
                if (!_enMarcha) break;
            }
            if (_acumulado > MaxTicksPorFrame) _acumulado = MaxTicksPorFrame;
        }

        private void Paso()
        {
            for (int i = 0; i < _corridas.Length; i++) _corridas[i].Avanzar();
            if (!_avisoDosAnios && _corridas[0].Estado.Tick >= DosAnios)
            {
                _avisoDosAnios = true;
                _enMarcha = false; // pausa al completar los dos años; se puede continuar
            }
        }

        private void OnGUI()
        {
            if (_titulo == null)
            {
                _titulo = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold };
                _celda = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight };
            }
            GUI.color = new Color(0f, 0f, 0f, 0.82f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _blanco);
            GUI.color = Color.white;

            GUILayout.BeginArea(new Rect(16, 12, Screen.width - 32, Screen.height - 24));
            _desplazamiento = GUILayout.BeginScrollView(_desplazamiento);
            Encabezado();
            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < _corridas.Length; i++)
            {
                GUILayout.BeginVertical(GUI.skin.box, GUILayout.Width((Screen.width - 48) / 2f));
                ColumnaEscenario(_corridas[i], i == 0 ? ColorBase : ColorAlternativo);
                GUILayout.EndVertical();
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(8);
            Grafico();
            GUILayout.Space(8);
            Inspector();
            GUILayout.Space(8);
            Intervenciones();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void Encabezado()
        {
            EstadoMundo e = _corridas[0].Estado;
            GUILayout.BeginHorizontal();
            if (_logo != null) GUILayout.Label(_logo, GUILayout.Width(44), GUILayout.Height(42));
            GUILayout.Label("MuadDib · " + e.Fecha + "  (día " + e.Tick.ToString(Formato) + ")", _titulo, GUILayout.Height(42));
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Volver a la ciudad", GUILayout.Width(130), GUILayout.Height(30)))
            {
                _enMarcha = false;
                enabled = false;
            }
            if (GUILayout.Button(_enMarcha ? "Pausar" : "Correr", GUILayout.Width(80), GUILayout.Height(30))) _enMarcha = !_enMarcha;
            if (GUILayout.Button("+1 día", GUILayout.Width(60), GUILayout.Height(30))) Paso();
            if (GUILayout.Button("+1 mes", GUILayout.Width(60), GUILayout.Height(30)))
            {
                int meses = e.Sociedad.Meses.Count;
                for (int i = 0; i < 31 && e.Sociedad.Meses.Count == meses; i++) Paso();
            }
            GUILayout.Label("  días/seg " + Mathf.RoundToInt(_diasPorSegundo).ToString(Formato), GUILayout.Width(90));
            _diasPorSegundo = GUILayout.HorizontalSlider(_diasPorSegundo, 1f, 240f, GUILayout.Width(140));
            GUILayout.Label("  semilla", GUILayout.Width(52));
            _semillaTexto = GUILayout.TextField(_semillaTexto, GUILayout.Width(80));
            if (GUILayout.Button("Reiniciar", GUILayout.Width(80), GUILayout.Height(30)))
            {
                if (ulong.TryParse(_semillaTexto, NumberStyles.None, Formato, out ulong nueva)) _semilla = nueva;
                _semillaTexto = _semilla.ToString(Formato);
                _enMarcha = false;
                Reiniciar();
            }
            GUILayout.EndHorizontal();
            if (_avisoDosAnios && !_enMarcha && e.Tick == DosAnios)
                GUILayout.Label("Se completaron los dos años. «Correr» continúa la simulación.");
        }

        private void ColumnaEscenario(Simulacion sim, Color color)
        {
            EstadoMundo e = sim.Estado;
            Sociedad s = e.Sociedad;
            GUI.color = color;
            GUILayout.Label(e.Escenario.Nombre, _titulo);
            GUI.color = Color.white;

            int empleados = 0;
            for (int i = 0; i < s.Habitantes.Count; i++) if (s.Habitantes[i].ContratoId >= 0) empleados++;
            long impuestos = 0, extra = 0, indemnizaciones = 0, terminos = 0;
            for (int i = 0; i < s.Meses.Count; i++)
            {
                impuestos += s.Meses[i].Impuestos;
                extra += s.Meses[i].PagoHorasExtra;
                indemnizaciones += s.Meses[i].Indemnizaciones;
                terminos += s.Meses[i].Terminos;
            }
            Fila("Jornada máxima vigente", s.JornadaMaximaVigente.ToString(Formato) + " h");
            Fila("Con contrato / sin contrato", empleados.ToString(Formato) + " / " + (s.Habitantes.Count - empleados).ToString(Formato));
            Fila("Liquidaciones emitidas", s.Liquidaciones.Count.ToString(Formato));
            Fila("Pago de horas extra (acum.)", Millones(extra));
            Fila("Impuesto único (acum.)", Millones(impuestos));
            Fila("Términos de contrato / finiquitos", terminos.ToString(Formato) + " / " + s.Finiquitos.Count.ToString(Formato));
            Fila("Indemnizaciones (acum.)", Millones(indemnizaciones));
            Fila("Hallazgos del auditor", s.Hallazgos.Count.ToString(Formato));
            Fila("Dinero: emitido = suma de saldos", Millones(e.Libro.TotalEmitido) + " = " + Millones(e.Libro.SumaDeSaldos()));
            Fila("Eventos · huella del registro", e.Registro.Cantidad.ToString(Formato) + " · " + e.Registro.Huella.ToString("x16", Formato));

            GUILayout.Space(4);
            GUILayout.Label("Habitantes (verde: jornada completa · amarillo: parcial · azul: plazo fijo · rojo: sin contrato)");
            Rect zona = GUILayoutUtility.GetRect(10, 104, GUILayout.ExpandWidth(true));
            const int columnas = 50;
            float lado = Mathf.Min(zona.width / columnas, 10f);
            for (int i = 0; i < s.Habitantes.Count; i++)
            {
                Contrato c = s.ContratoDe(s.Habitantes[i]);
                GUI.color = c == null ? ColorSinTrabajo
                    : c.Tipo == TipoContrato.PlazoFijo ? ColorPlazoFijo
                    : c.JornadaCompleta ? ColorCompleta : ColorParcial;
                GUI.DrawTexture(new Rect(zona.x + (i % columnas) * lado, zona.y + (i / columnas) * lado, lado - 1f, lado - 1f), _blanco);
            }
            GUI.color = Color.white;

            if (s.Hallazgos.Count > 0)
            {
                Hallazgo h = s.Hallazgos[s.Hallazgos.Count - 1];
                GUILayout.Label("Último hallazgo: " + h.Documento + " " + h.DocumentoId.ToString(Formato) + " · " + h.Observacion);
            }
            else GUILayout.Label("Sin hallazgos todavía.");
        }

        private void Fila(string nombre, string valor)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(nombre);
            GUILayout.Label(valor, _celda);
            GUILayout.EndHorizontal();
        }

        private static string Millones(long pesos) => "$" + (pesos / 1000000.0).ToString("0.0", Formato) + " MM";

        private void Grafico()
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Por mes:", GUILayout.Width(60));
            _serie = GUILayout.Toolbar(_serie, Series);
            GUILayout.EndHorizontal();
            Rect zona = GUILayoutUtility.GetRect(10, 120, GUILayout.ExpandWidth(true));

            long maximo = 1;
            for (int k = 0; k < _corridas.Length; k++)
            {
                IReadOnlyList<EstadisticasMes> meses = _corridas[k].Estado.Sociedad.Meses;
                for (int i = 0; i < meses.Count; i++) maximo = System.Math.Max(maximo, Valor(meses[i]));
            }
            int cantidad = Mathf.Max(24, _corridas[0].Estado.Sociedad.Meses.Count);
            float ancho = zona.width / cantidad;
            for (int k = 0; k < _corridas.Length; k++)
            {
                IReadOnlyList<EstadisticasMes> meses = _corridas[k].Estado.Sociedad.Meses;
                GUI.color = k == 0 ? ColorBase : ColorAlternativo;
                for (int i = 0; i < meses.Count; i++)
                {
                    float alto = zona.height * Valor(meses[i]) / maximo;
                    GUI.DrawTexture(new Rect(zona.x + i * ancho + k * ancho * 0.45f, zona.yMax - alto, ancho * 0.4f, alto), _blanco);
                }
            }
            GUI.color = Color.white;
            GUILayout.Label("Máximo del gráfico: " + (_serie == 0 || _serie == 4 ? maximo.ToString(Formato) : Millones(maximo)) +
                            "   ·   azul: base   ·   naranja: jornada de 36 horas");
            GUILayout.EndVertical();
        }

        private long Valor(EstadisticasMes m)
        {
            switch (_serie)
            {
                case 0: return m.Empleados;
                case 1: return m.PagoHorasExtra;
                case 2: return m.Impuestos;
                case 3: return m.Indemnizaciones;
                default: return m.Hallazgos;
            }
        }

        private void Inspector()
        {
            GUILayout.BeginVertical(GUI.skin.box);
            Sociedad sociedad = _corridas[0].Estado.Sociedad;
            GUILayout.BeginHorizontal();
            GUILayout.Label("Habitante " + _habitante.ToString(Formato), GUILayout.Width(110));
            _habitante = Mathf.RoundToInt(GUILayout.HorizontalSlider(_habitante, 0, sociedad.Habitantes.Count - 1));
            GUILayout.EndHorizontal();
            for (int k = 0; k < _corridas.Length; k++)
            {
                EstadoMundo e = _corridas[k].Estado;
                Sociedad s = e.Sociedad;
                Habitante h = s.Habitantes[_habitante];
                Contrato c = s.ContratoDe(h);
                string texto = e.Escenario.Nombre + ": saldo $" + e.Libro.Saldo(h.Cuenta).ToString("N0", Formato) +
                               (h.Profesional ? " · profesional" : "");
                texto += c == null
                    ? " · sin contrato"
                    : " · empresa " + c.EmpresaId.ToString(Formato) + " · " + c.Tipo + " desde " + c.FechaInicio +
                      " · $" + c.SueldoBase.ToString("N0", Formato) + " · " + c.JornadaSemanal.ToString(Formato) + " h";
                GUI.color = k == 0 ? ColorBase : ColorAlternativo;
                GUILayout.Label(texto);
            }
            GUI.color = Color.white;
            GUILayout.EndVertical();
        }

        /// <summary>
        /// Cambia un parámetro en ambas corridas a la vez, para que sigan siendo comparables.
        /// Cada cambio pasa por <see cref="Simulacion.Intervenir"/> y queda en el registro de eventos.
        /// </summary>
        private void Intervenciones()
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("Intervenir (se aplica a ambos escenarios y queda en el registro de eventos)");
            ParametrosEscenario p = _corridas[0].Estado.Escenario.Parametros;
            for (int i = 0; i < ParametrosEscenario.Intervenibles.Length; i++)
            {
                string nombre = ParametrosEscenario.Intervenibles[i];
                long actual = p.Leer(nombre);
                bool esMonto = nombre == "IngresoMinimo";
                GUILayout.BeginHorizontal();
                GUILayout.Label(nombre, GUILayout.Width(260));
                GUILayout.Label(actual.ToString("N0", Formato), _celda, GUILayout.Width(90));
                float maximo = esMonto ? 1200000f : (nombre == "ConsumoSemanalPorMil" || nombre == "ProbHorasExtraPorMil" ? 1000f : 100f);
                long nuevo = (long)Mathf.Round(GUILayout.HorizontalSlider(actual, 0f, maximo));
                if (esMonto) nuevo = nuevo / 10000 * 10000;
                GUILayout.EndHorizontal();
                if (nuevo != actual)
                    for (int k = 0; k < _corridas.Length; k++) _corridas[k].Intervenir(nombre, nuevo);
            }
            GUILayout.EndVertical();
        }
    }
}
