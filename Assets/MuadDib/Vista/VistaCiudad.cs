using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using MuadDib.Motor.Azar;
using MuadDib.Motor.Dominio;
using MuadDib.Motor.Escenarios;
using MuadDib.Motor.Eventos;
using MuadDib.Motor.Nucleo;
using MuadDib.Motor.Paquetes;
using MuadDib.Motor.Tiempo;
using MuadDib.Motor.Medicion;
using MuadDib.Motor.Relato;
using UnityEngine;
using UnityEngine.Rendering;

namespace MuadDib.Vista
{
    /// <summary>
    /// La ciudad en 3D: calles, viviendas, empresas y sus habitantes moviéndose durante
    /// el día. Se crea sola al entrar en Play, en cualquier escena. El mapa es un sector
    /// real de Santiago tomado de OpenStreetMap, o un damero sintético.
    ///
    /// El motor avanza de a un día; lo que se ve dentro del día (a qué hora sale cada
    /// uno, por dónde camina) es una representación que arma esta vista a partir de los
    /// hechos del motor: quién tiene contrato y dónde, si es día laboral, dónde compró.
    /// La vista no decide nada de la simulación.
    /// </summary>
    public sealed class VistaCiudad : MonoBehaviour
    {
        private const float HoraInicio = 5f;
        private const float HoraFin = 23f;
        private const float AnchoPanel = 350f;
        /// <summary>Metros por unidad del mapa del motor (que va en decímetros).</summary>
        private const float E = 1f / Mapa.UnidadesPorMetro;
        private const string RecursoPlano = "Mapas/plaza-nunoa";

        private static readonly CultureInfo Formato = CultureInfo.InvariantCulture;
        private static readonly ulong DominioRutina = DominioAzar.De("vista.rutina");
        private static readonly string[] NombresEscenario = { "Ley vigente", "Con la reforma" };
        private static readonly string[] TitulosReforma = CrearTitulosReforma();
        private static readonly string[] NombresMapa = { "Plaza Ñuñoa (OSM)", "Damero" };
        private static readonly string[] DiasSemana = { "lunes", "martes", "miércoles", "jueves", "viernes", "sábado", "domingo" };

        private static readonly Color ColorCompleta = new Color(0.35f, 0.8f, 0.4f);
        private static readonly Color ColorParcial = new Color(0.95f, 0.8f, 0.25f);
        private static readonly Color ColorPlazoFijo = new Color(0.3f, 0.6f, 0.95f);
        private static readonly Color ColorSinContrato = new Color(0.9f, 0.3f, 0.3f);
        private static readonly Color ColorVacaciones = new Color(0.8f, 0.55f, 0.95f);

        /// <summary>Un desplazamiento a pie dentro del día.</summary>
        private struct Viaje
        {
            public float Salida;
            public float Llegada;
            public int Hasta;
            public int[] Puntos;
            public float Largo;
        }

        private Simulacion _sim;
        private int _escenario;
        private int _mapaElegido;
        /// <summary>Reforma que se muestra o contra la que se compara: índice en <see cref="CatalogoEscenarios.Nombres"/> (desde 1).</summary>
        private int _reforma = 1;
        /// <summary>El otro escenario, con la misma semilla y avanzando a la par: contra él se mide el impacto.</summary>
        private Simulacion _gemela;
        private InformeImpacto _impacto;
        private Plano _plano;
        private ulong _semilla = 2028;
        private string _semillaTexto = "2028";
        private bool _enMarcha = true;
        private float _segundosPorDia = 8f;
        private float _hora = HoraInicio;
        private Fecha _fechaMostrada;
        private bool _diaLaboral;

        private Transform _raiz;
        private Transform[] _ciudadanos;
        private Renderer[] _renderers;
        private List<Viaje>[] _planes;
        private int[] _lugarDeTrabajo;
        private bool[] _jornadaParcial;
        private bool[] _deFeriado;
        private Transform[] _edificios;
        private float[] _alturas;
        private float _escalaHabitantes = 1f;
        private Transform _marca;
        private Material[] _materialesEstado;
        private Camera _camara;
        private Light _sol;
        private Vector3 _foco;

        private int _habitanteElegido = -1;
        private int _lugarElegido = -1;
        private string _detalle = "";
        private bool _seguir;
        private string _busqueda = "";
        private Vector2 _scrollFicha;
        private Vector2 _scrollExplicacion;
        /// <summary>Lo que se puede abrir desde la ficha: Tipo −1 subtítulo, 0 texto, 1 liquidación, 2 finiquito, 3 persona.</summary>
        private struct Enlace
        {
            public string Texto;
            public int Tipo;
            public int Id;
        }
        private readonly List<Enlace> _enlaces = new List<Enlace>();
        private readonly List<string> _explicacion = new List<string>();
        /// <summary>Acción pedida con un botón; se ejecuta al terminar de dibujar, para no cambiar la interfaz a medio camino.</summary>
        private Action _pendiente;
        private int _eventosLeidos;
        private readonly List<string> _novedades = new List<string>();
        private readonly List<int> _ruta = new List<int>();

        private PanelSimulacion _comparacion;
        private Texture2D _logo;
        private GUIStyle _titulo;
        private GUIStyle _pequeno;
        private GUIStyle _subtitulo;
        private GUIStyle _enlace;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CrearAlIniciar()
        {
            if (FindAnyObjectByType<VistaCiudad>() != null) return;
            new GameObject("MuadDib · Ciudad").AddComponent<VistaCiudad>();
        }

        private void Awake()
        {
            _logo = Resources.Load<Texture2D>("muaddib");
            // El plano es un archivo del proyecto: la vista nunca consulta la red.
            var recurso = Resources.Load<TextAsset>(RecursoPlano);
            if (recurso != null) _plano = Plano.Leer(new StringReader(recurso.text));
            else _mapaElegido = 1;
            PrepararCamaraYLuz();
            Reiniciar();
        }

        // ------------------------------------------------------------------ simulación

        private void Reiniciar()
        {
            if (_raiz != null) Destroy(_raiz.gameObject);
            Plano plano = _mapaElegido == 0 ? _plano : null;
            string reforma = CatalogoEscenarios.Nombres[_reforma];
            _sim = Corrida.Crear(CatalogoEscenarios.PorNombre(_escenario == 0 ? CatalogoEscenarios.Base : reforma, plano), _semilla);
            // La gemela no necesita el plano: la historia económica no depende del mapa.
            _gemela = Corrida.Crear(CatalogoEscenarios.PorNombre(_escenario == 0 ? reforma : CatalogoEscenarios.Base), _semilla);
            _eventosLeidos = _sim.Estado.Registro.Cantidad;
            _novedades.Clear();
            _habitanteElegido = -1;
            _lugarElegido = -1;
            _detalle = "";
            _enlaces.Clear();
            _explicacion.Clear();
            _seguir = false;
            ConstruirCiudad();
            NuevoDia();
        }

        /// <summary>Hace avanzar el motor un día y prepara lo que se verá durante ese día.</summary>
        private void NuevoDia()
        {
            EstadoMundo e = _sim.Estado;
            Sociedad s = e.Sociedad;
            int dia = e.Tick;
            _fechaMostrada = e.Fecha;
            _diaLaboral = e.Escenario.EsDiaLaboral(_fechaMostrada);

            // Quién trabaja hoy se mira antes de avanzar: un contrato que termina hoy se trabajó hoy.
            for (int i = 0; i < s.Habitantes.Count; i++)
            {
                Contrato c = s.ContratoDe(s.Habitantes[i]);
                _deFeriado[i] = s.DeFeriado(s.Habitantes[i], dia);
                _lugarDeTrabajo[i] = c == null || _deFeriado[i] ? -1 : s.Empresas[c.EmpresaId].LugarId;
                _jornadaParcial[i] = c != null && !c.JornadaCompleta;
            }

            _sim.Avanzar();
            _gemela.Avanzar();
            _impacto = _escenario == 0 ? Impacto.Comparar(_sim, _gemela) : Impacto.Comparar(_gemela, _sim);

            LeerNovedades();
            for (int i = 0; i < s.Habitantes.Count; i++)
            {
                PlanificarDia(s, i, dia);
                Contrato c = s.ContratoDe(s.Habitantes[i]);
                _renderers[i].sharedMaterial = _materialesEstado[
                    c == null ? 3 : _deFeriado[i] ? 4 : c.Tipo == TipoContrato.PlazoFijo ? 2 : c.JornadaCompleta ? 0 : 1];
            }
            ActualizarEdificios();
            _hora = HoraInicio;
            ActualizarDetalle();
        }

        /// <summary>Arma los desplazamientos de un habitante para el día, a partir de los hechos del motor.</summary>
        private void PlanificarDia(Sociedad s, int id, int dia)
        {
            List<Viaje> plan = _planes[id];
            plan.Clear();
            Habitante h = s.Habitantes[id];
            Mapa mapa = s.Mapa;
            // Azar propio de la vista: se deriva de la semilla, así que la misma corrida se ve igual.
            Pcg32 azar = _sim.Estado.Azar.Flujo(DominioRutina, (ulong)id, (ulong)dia);
            int tienda = h.UltimaCompraTick == dia ? s.Empresas[h.UltimaCompraEmpresaId].LugarId : -1;
            int lugar = h.ViviendaId;
            float hora;

            if (_lugarDeTrabajo[id] >= 0 && _diaLaboral)
            {
                int trabajo = _lugarDeTrabajo[id];
                hora = 6.5f + azar.Entero(150) / 60f;
                float salidaDelTrabajo = hora + (_jornadaParcial[id] ? 5.5f : 9.5f);
                Viajar(mapa, plan, ref lugar, trabajo, ref hora);
                if (!_jornadaParcial[id] && azar.Ocurre(300, 1000))
                {
                    hora = Mathf.Max(hora + 0.2f, 12.8f + azar.Entero(60) / 60f);
                    Viajar(mapa, plan, ref lugar, mapa.PlazaId, ref hora);
                    hora += 0.4f;
                    Viajar(mapa, plan, ref lugar, trabajo, ref hora);
                }
                hora = Mathf.Max(hora + 0.2f, salidaDelTrabajo);
                if (tienda >= 0 && tienda != trabajo)
                {
                    Viajar(mapa, plan, ref lugar, tienda, ref hora);
                    hora += 0.6f;
                }
                Viajar(mapa, plan, ref lugar, h.ViviendaId, ref hora);
            }
            else if (tienda >= 0)
            {
                hora = 9.5f + azar.Entero(420) / 60f;
                Viajar(mapa, plan, ref lugar, tienda, ref hora);
                hora += 0.7f;
                Viajar(mapa, plan, ref lugar, h.ViviendaId, ref hora);
            }
            else if (azar.Ocurre(_deFeriado[id] ? 800u : 400u, 1000))
            {
                hora = 10f + azar.Entero(480) / 60f;
                Viajar(mapa, plan, ref lugar, mapa.PlazaId, ref hora);
                hora += 0.8f + azar.Entero(90) / 60f;
                Viajar(mapa, plan, ref lugar, h.ViviendaId, ref hora);
            }
        }

        private void Viajar(Mapa mapa, List<Viaje> plan, ref int lugar, int destino, ref float hora)
        {
            if (destino == lugar) return;
            _ruta.Clear();
            mapa.Ruta(lugar, destino, _ruta);
            float largo = 0f; // en metros
            for (int i = 2; i < _ruta.Count; i += 2)
                largo += new Vector2(_ruta[i] - _ruta[i - 2], _ruta[i + 1] - _ruta[i - 1]).magnitude * E;
            // Ritmo visual, no real: a paso real el barrio se cruza en minutos y no se alcanzaría a ver.
            float duracion = 0.4f + largo / 900f;
            plan.Add(new Viaje { Salida = hora, Llegada = hora + duracion, Hasta = destino, Puntos = _ruta.ToArray(), Largo = largo });
            lugar = destino;
            hora += duracion;
        }

        private void LeerNovedades()
        {
            RegistroEventos registro = _sim.Estado.Registro;
            Sociedad s = _sim.Estado.Sociedad;
            string fecha = _fechaMostrada.ToString().Substring(5);
            for (int i = _eventosLeidos; i < registro.Cantidad; i++)
            {
                Evento ev = registro.Eventos[i];
                IReadOnlyList<long> d = ev.Datos;
                string linea = null;
                switch (ev.Tipo)
                {
                    case TiposEvento.ContratoCelebrado:
                        linea = s.Empresas[(int)d[1]].Nombre + " contrata a " + s.Habitantes[(int)d[2]].Nombre + " (" + Pesos(d[3]) + ")";
                        break;
                    case TiposEvento.ContratoTerminado:
                    {
                        Contrato c = s.Contratos[(int)d[0]];
                        linea = s.Habitantes[c.HabitanteId].Nombre + " deja " + s.Empresas[c.EmpresaId].Nombre + ": " +
                                Explicador.NombreCausal(c.CausalFin) + ", tras " + Explicador.Antiguedad(d[2]);
                        break;
                    }
                    case TiposEvento.FeriadoConcedido:
                        if (s.Contratos[(int)d[0]].HabitanteId == _habitanteElegido)
                            linea = s.Habitantes[_habitanteElegido].Nombre + " sale de vacaciones por " + d[1] + " días hábiles";
                        break;
                    case TiposEvento.FiniquitoEmitido:
                        if (d[2] + d[3] + d[4] > 0)
                            linea = "Finiquito de " + s.Habitantes[s.Finiquitos[(int)d[0]].HabitanteId].Nombre + ": años de servicio " + Pesos(d[2]) + ", aviso " + Pesos(d[3]) +
                                    (d[4] > 0 ? ", recargo " + Pesos(d[4]) : "");
                        break;
                    case TiposEvento.Hallazgo:
                    {
                        int persona = (TipoDocumento)d[0] == TipoDocumento.Liquidacion
                            ? s.Liquidaciones[(int)d[1]].HabitanteId : s.Finiquitos[(int)d[1]].HabitanteId;
                        linea = "El auditor objeta " + ((TipoDocumento)d[0] == TipoDocumento.Liquidacion ? "la liquidación" : "el finiquito") +
                                " de " + s.Habitantes[persona].Nombre;
                        break;
                    }
                    case TiposEvento.JornadaMaxima:
                        linea = "La jornada máxima pasa a " + d[0] + " horas semanales";
                        break;
                    case TiposEvento.ContratoTransformado:
                        linea = "El contrato de " + s.Habitantes[s.Contratos[(int)d[0]].HabitanteId].Nombre + " pasa a indefinido";
                        break;
                }
                if (linea != null) _novedades.Add(fecha + "  " + linea);
            }
            _eventosLeidos = registro.Cantidad;
            if (_novedades.Count > 6) _novedades.RemoveRange(0, _novedades.Count - 6);
        }

        // ------------------------------------------------------------------ escena

        private void PrepararCamaraYLuz()
        {
            _camara = Camera.main;
            if (_camara == null)
            {
                _camara = new GameObject("Cámara").AddComponent<Camera>();
                _camara.tag = "MainCamera";
            }
            _camara.orthographic = true;
            _camara.clearFlags = CameraClearFlags.SolidColor;
            _camara.nearClipPlane = 1f;
            _camara.farClipPlane = 4000f;
            _camara.transform.rotation = Quaternion.Euler(55f, 0f, 0f);

            _sol = FindAnyObjectByType<Light>();
            if (_sol == null || _sol.type != LightType.Directional)
            {
                _sol = new GameObject("Sol").AddComponent<Light>();
                _sol.type = LightType.Directional;
            }
            _sol.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
        }

        private static Material Material(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var material = new Material(shader) { color = color };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.05f);
            return material;
        }

        private Transform Pieza(PrimitiveType forma, string nombre, Vector3 posicion, Vector3 escala, Material material, bool sombra)
        {
            GameObject pieza = GameObject.CreatePrimitive(forma);
            pieza.name = nombre;
            Destroy(pieza.GetComponent<Collider>());
            pieza.transform.SetParent(_raiz, false);
            pieza.transform.localPosition = posicion;
            pieza.transform.localScale = escala;
            var render = pieza.GetComponent<Renderer>();
            render.sharedMaterial = material;
            render.shadowCastingMode = sombra ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return pieza.transform;
        }

        private Transform Objeto(string nombre, Mesh malla, Material material, bool sombra)
        {
            var objeto = new GameObject(nombre);
            objeto.transform.SetParent(_raiz, false);
            objeto.AddComponent<MeshFilter>().sharedMesh = malla;
            var render = objeto.AddComponent<MeshRenderer>();
            render.sharedMaterial = material;
            render.shadowCastingMode = sombra ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return objeto.transform;
        }

        private static float Superficie(int[] contorno)
        {
            float doble = 0f;
            int n = contorno.Length / 2;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                doble += (float)contorno[2 * i] * contorno[2 * j + 1] - (float)contorno[2 * j] * contorno[2 * i + 1];
            }
            return Mathf.Abs(doble) * 0.5f * E * E;
        }

        private void ConstruirCiudad()
        {
            Sociedad s = _sim.Estado.Sociedad;
            Mapa mapa = s.Mapa;
            bool real = _sim.Estado.Escenario.Plano != null;
            float ancho = mapa.Ancho * E, largo = mapa.Largo * E;
            _raiz = new GameObject("Ciudad").transform;

            Pieza(PrimitiveType.Cube, "Suelo", new Vector3(ancho / 2f, -0.5f, largo / 2f), new Vector3(ancho + 160f, 1f, largo + 160f),
                Material(real ? new Color(0.74f, 0.72f, 0.66f) : new Color(0.36f, 0.52f, 0.3f)), false);

            var calles = new MallaCiudad(E);
            for (int i = 0; i < mapa.Calles.Count; i++)
            {
                Calle c = mapa.Calles[i];
                calles.AgregarCinta(new Vector2(mapa.NodoX(c.NodoA), mapa.NodoY(c.NodoA)),
                    new Vector2(mapa.NodoX(c.NodoB), mapa.NodoY(c.NodoB)), c.Ancho, 0.12f);
            }
            Objeto("Calles", calles.Crear("Calles"), Material(new Color(0.3f, 0.3f, 0.32f)), false);

            var verdes = new MallaCiudad(E);
            for (int i = 0; i < mapa.AreasVerdes.Count; i++) verdes.AgregarPlano(mapa.AreasVerdes[i], 0.05f);
            if (!verdes.Vacia) Objeto("Áreas verdes", verdes.Crear("Áreas verdes"), Material(new Color(0.42f, 0.62f, 0.36f)), false);

            // Edificios que nadie de la simulación ocupa: una sola malla, más apagada.
            var fondo = new MallaCiudad(E);
            for (int i = 0; i < mapa.EdificiosDeFondo.Count; i++)
            {
                int[] contorno = mapa.EdificiosDeFondo[i];
                fondo.AgregarPrisma(contorno, Superficie(contorno) > 500f ? 14f + i % 4 * 3f : 4f + i % 3 * 1.5f);
            }
            if (!fondo.Vacia) Objeto("Edificios sin uso en la simulación", fondo.Crear("Fondo"), Material(new Color(0.62f, 0.61f, 0.58f)), true);

            Material[] casas =
            {
                Material(new Color(0.9f, 0.8f, 0.62f)), Material(new Color(0.86f, 0.68f, 0.54f)),
                Material(new Color(0.94f, 0.88f, 0.76f)), Material(new Color(0.78f, 0.62f, 0.48f))
            };
            Material[] locales =
            {
                Material(new Color(0.42f, 0.56f, 0.78f)), Material(new Color(0.5f, 0.6f, 0.74f)), Material(new Color(0.36f, 0.48f, 0.68f))
            };
            Material plaza = Material(new Color(0.5f, 0.72f, 0.42f));
            _edificios = new Transform[mapa.Lugares.Count];
            _alturas = new float[mapa.Lugares.Count];
            for (int i = 0; i < mapa.Lugares.Count; i++)
            {
                Lugar l = mapa.Lugares[i];
                var malla = new MallaCiudad(E);
                if (l.Tipo == TipoLugar.Plaza)
                {
                    malla.AgregarPlano(l.Contorno, 0.08f);
                    _edificios[i] = Objeto("Plaza", malla.Crear("Plaza"), plaza, false);
                    _alturas[i] = 0f;
                    continue;
                }
                // Prisma de altura 1: la altura real se da con la escala, para poder cambiarla.
                malla.AgregarPrisma(l.Contorno, 1f);
                bool empresa = l.Tipo == TipoLugar.Empresa;
                _edificios[i] = Objeto(empresa ? "Empresa " + l.EmpresaId : "Vivienda " + i, malla.Crear("Lugar " + i),
                    empresa ? locales[i % locales.Length] : casas[i % casas.Length], true);
                _alturas[i] = empresa ? 10f : 4.5f + i % 3 * 1.5f;
                _edificios[i].localScale = new Vector3(1f, _alturas[i], 1f);
            }

            _materialesEstado = new[]
            {
                Material(ColorCompleta), Material(ColorParcial), Material(ColorPlazoFijo), Material(ColorSinContrato), Material(ColorVacaciones)
            };
            int n = s.Habitantes.Count;
            _ciudadanos = new Transform[n];
            _renderers = new Renderer[n];
            _planes = new List<Viaje>[n];
            _lugarDeTrabajo = new int[n];
            _jornadaParcial = new bool[n];
            _deFeriado = new bool[n];
            for (int i = 0; i < n; i++)
            {
                _ciudadanos[i] = Pieza(PrimitiveType.Capsule, "Habitante " + i, Vector3.zero, Vector3.one, _materialesEstado[3], false);
                _renderers[i] = _ciudadanos[i].GetComponent<Renderer>();
                _planes[i] = new List<Viaje>(6);
            }
            _marca = Pieza(PrimitiveType.Cylinder, "Selección", Vector3.zero, new Vector3(9f, 0.15f, 9f), Material(new Color(1f, 1f, 1f)), false);
            _marca.gameObject.SetActive(false);

            // Se parte mirando la plaza y sus alrededores, no el sector completo: así se distingue a la gente.
            Lugar centro = mapa.Lugares[mapa.PlazaId];
            _camara.orthographicSize = Mathf.Min(largo * 0.46f, 190f);
            float metrosPorPixel = 2f * _camara.orthographicSize / Mathf.Max(Screen.height, 1);
            _foco = new Vector3(centro.X * E - AnchoPanel * 0.5f * metrosPorPixel, 0f, centro.Y * E);
        }

        /// <summary>El alto del local de cada empresa refleja su dotación.</summary>
        private void ActualizarEdificios()
        {
            Sociedad s = _sim.Estado.Sociedad;
            var dotacion = new int[s.Empresas.Count];
            for (int i = 0; i < s.Habitantes.Count; i++)
            {
                Contrato c = s.ContratoDe(s.Habitantes[i]);
                if (c != null) dotacion[c.EmpresaId]++;
            }
            for (int e = 0; e < s.Empresas.Count; e++)
            {
                int lugar = s.Empresas[e].LugarId;
                _alturas[lugar] = 6f + dotacion[e] * 1.1f;
                _edificios[lugar].localScale = new Vector3(1f, _alturas[lugar], 1f);
            }
        }

        // ------------------------------------------------------------------ cada frame

        private void Update()
        {
            bool comparando = _comparacion != null && _comparacion.enabled;
            if (_enMarcha && !comparando)
            {
                _hora += Time.unscaledDeltaTime * (HoraFin - HoraInicio) / _segundosPorDia;
                int dias = 0;
                while (_hora >= HoraFin && dias < 4)
                {
                    float sobrante = _hora - HoraFin;
                    NuevoDia();
                    _hora = HoraInicio + sobrante;
                    dias++;
                }
                if (_hora >= HoraFin) _hora = HoraInicio;
            }
            UbicarHabitantes();
            Ambientar();
        }

        private void LateUpdate()
        {
            if (_seguir && _habitanteElegido >= 0)
            {
                Vector3 p = _ciudadanos[_habitanteElegido].localPosition;
                float metrosPorPixel = 2f * _camara.orthographicSize / Mathf.Max(Screen.height, 1);
                _foco = new Vector3(p.x - AnchoPanel * 0.5f * metrosPorPixel, 0f, p.z);
            }
            _camara.transform.position = _foco - _camara.transform.forward * 1200f;
        }

        private void UbicarHabitantes()
        {
            Mapa mapa = _sim.Estado.Sociedad.Mapa;
            IReadOnlyList<Habitante> habitantes = _sim.Estado.Sociedad.Habitantes;

            // De lejos los habitantes se dibujan más grandes, para que no desaparezcan.
            float escala = Mathf.Clamp(_camara.orthographicSize / 60f, 1.3f, 5f);
            bool cambioEscala = Mathf.Abs(escala - _escalaHabitantes) > 0.01f;
            _escalaHabitantes = escala;
            _marca.localScale = new Vector3(escala * 3.2f, 0.15f, escala * 3.2f);

            Lugar plaza = mapa.Lugares[mapa.PlazaId];
            Vector2 radioPlaza = RadioDe(plaza) * 0.6f;
            for (int i = 0; i < _ciudadanos.Length; i++)
            {
                List<Viaje> plan = _planes[i];
                int lugar = habitantes[i].ViviendaId;
                bool enCamino = false;
                Vector3 posicion = Vector3.zero;
                for (int k = 0; k < plan.Count; k++)
                {
                    Viaje v = plan[k];
                    if (_hora < v.Salida) break;
                    if (_hora <= v.Llegada)
                    {
                        posicion = SobreLaRuta(v, (_hora - v.Salida) / (v.Llegada - v.Salida));
                        enCamino = true;
                        break;
                    }
                    lugar = v.Hasta;
                }

                bool visible = enCamino;
                if (enCamino)
                {
                    // Cada uno camina un poco corrido hacia un lado, para que no se tapen entre sí.
                    float lado = (i * 7 % 11 - 5) * 0.5f;
                    posicion += new Vector3(lado, 0f, lado);
                }
                else if (lugar == mapa.PlazaId)
                {
                    posicion = new Vector3(plaza.X * E + (i * 37 % 41 - 20) / 20f * radioPlaza.x, 0f,
                        plaza.Y * E + (i * 53 % 43 - 21) / 21f * radioPlaza.y);
                    visible = true;
                }
                else
                {
                    Lugar l = mapa.Lugares[lugar];
                    posicion = new Vector3(l.X * E, 0f, l.Y * E);
                }

                // Quien está dentro de un edificio no se dibuja, salvo el elegido, que se muestra sobre el techo.
                bool elegido = i == _habitanteElegido;
                float suelo = visible ? 0f : _alturas[lugar];
                posicion.y = suelo + escala;
                _ciudadanos[i].localPosition = posicion;
                if (cambioEscala) _ciudadanos[i].localScale = new Vector3(escala, escala, escala);
                if (_renderers[i].enabled != (visible || elegido)) _renderers[i].enabled = visible || elegido;
                if (elegido) _marca.localPosition = new Vector3(posicion.x, suelo + 0.3f, posicion.z);
            }
            if (_habitanteElegido < 0 && _lugarElegido >= 0)
            {
                Lugar l = mapa.Lugares[_lugarElegido];
                _marca.localPosition = new Vector3(l.X * E, _alturas[_lugarElegido] + 0.3f, l.Y * E);
            }
        }

        /// <summary>Mitad del ancho y del largo del rectángulo que encierra un lugar, en metros.</summary>
        private static Vector2 RadioDe(Lugar l)
        {
            int minX = int.MaxValue, maxX = int.MinValue, minY = int.MaxValue, maxY = int.MinValue;
            for (int i = 0; i + 1 < l.Contorno.Length; i += 2)
            {
                minX = Mathf.Min(minX, l.Contorno[i]);
                maxX = Mathf.Max(maxX, l.Contorno[i]);
                minY = Mathf.Min(minY, l.Contorno[i + 1]);
                maxY = Mathf.Max(maxY, l.Contorno[i + 1]);
            }
            return new Vector2((maxX - minX) * 0.5f * E, (maxY - minY) * 0.5f * E);
        }

        private static Vector3 SobreLaRuta(Viaje v, float avance)
        {
            int[] p = v.Puntos;
            float falta = Mathf.Clamp01(avance) * v.Largo;
            for (int i = 2; i < p.Length; i += 2)
            {
                float tramo = new Vector2(p[i] - p[i - 2], p[i + 1] - p[i - 1]).magnitude * E;
                if (falta <= tramo && tramo > 0f)
                {
                    float t = falta / tramo;
                    return new Vector3(Mathf.Lerp(p[i - 2], p[i], t) * E, 0f, Mathf.Lerp(p[i - 1], p[i + 1], t) * E);
                }
                falta -= tramo;
            }
            return new Vector3(p[p.Length - 2] * E, 0f, p[p.Length - 1] * E);
        }

        /// <summary>Luz según la hora: amanece hacia las 6 y oscurece hacia las 21.</summary>
        private void Ambientar()
        {
            float dia = Mathf.Clamp01(Mathf.Min((_hora - 5f) / 2f, (21.5f - _hora) / 2.5f));
            _sol.intensity = Mathf.Lerp(0.25f, 1.15f, dia);
            _camara.backgroundColor = Color.Lerp(new Color(0.05f, 0.06f, 0.12f), new Color(0.55f, 0.72f, 0.86f), dia);
        }

        // ------------------------------------------------------------------ interfaz

        private void OnGUI()
        {
            if (_comparacion != null && _comparacion.enabled) return;
            if (_titulo == null)
            {
                _titulo = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold };
                _pequeno = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true };
                _subtitulo = new GUIStyle(_pequeno) { fontStyle = FontStyle.Bold, fontSize = 12 };
                _enlace = new GUIStyle(GUI.skin.button) { fontSize = 11, wordWrap = true, alignment = TextAnchor.MiddleLeft };
            }
            AtenderEntrada(Event.current);

            GUI.color = new Color(0f, 0f, 0f, 0.78f);
            GUI.DrawTexture(new Rect(0, 0, AnchoPanel, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUILayout.BeginArea(new Rect(10, 8, AnchoPanel - 20, Screen.height - 16));

            EstadoMundo e = _sim.Estado;
            Sociedad s = e.Sociedad;
            GUILayout.BeginHorizontal();
            if (_logo != null) GUILayout.Label(_logo, GUILayout.Width(40), GUILayout.Height(38));
            GUILayout.BeginVertical();
            GUILayout.Label(DiasSemana[Motor.Legal.Plazos.DiaSemana(_fechaMostrada.DiaAbsoluto)] + " " + _fechaMostrada, _titulo);
            int minutos = Mathf.FloorToInt(_hora * 60f);
            GUILayout.Label((minutos / 60).ToString("00", Formato) + ":" + (minutos % 60).ToString("00", Formato) +
                            (_diaLaboral ? " · día laboral" : " · no laboral"));
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(_enMarcha ? "Pausar" : "Correr", GUILayout.Height(26))) _enMarcha = !_enMarcha;
            if (GUILayout.Button("+1 día", GUILayout.Height(26))) _pendiente = NuevoDia;
            if (GUILayout.Button("+1 mes", GUILayout.Height(26)))
                _pendiente = () =>
                {
                    int meses = s.Meses.Count;
                    for (int i = 0; i < 32 && s.Meses.Count == meses; i++) NuevoDia();
                };
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Segundos por día: " + _segundosPorDia.ToString("0.0", Formato), GUILayout.Width(150));
            _segundosPorDia = GUILayout.HorizontalSlider(_segundosPorDia, 0.3f, 30f);
            GUILayout.EndHorizontal();

            int reformaElegida = GUILayout.SelectionGrid(_reforma - 1, TitulosReforma, 1) + 1;
            int elegido = GUILayout.Toolbar(_escenario, NombresEscenario);
            int mapaElegido = _plano != null ? GUILayout.Toolbar(_mapaElegido, NombresMapa) : 1;
            GUILayout.BeginHorizontal();
            GUILayout.Label("Semilla", GUILayout.Width(50));
            _semillaTexto = GUILayout.TextField(_semillaTexto, GUILayout.Width(80));
            bool reiniciar = GUILayout.Button("Reiniciar");
            if (GUILayout.Button("Comparar")) AbrirComparacion();
            GUILayout.EndHorizontal();
            if (elegido != _escenario || reformaElegida != _reforma || mapaElegido != _mapaElegido || reiniciar)
            {
                _escenario = elegido;
                _reforma = reformaElegida;
                _mapaElegido = mapaElegido;
                if (ulong.TryParse(_semillaTexto, NumberStyles.None, Formato, out ulong nueva)) _semilla = nueva;
                _semillaTexto = _semilla.ToString(Formato);
                Reiniciar();
                GUILayout.EndArea();
                return;
            }

            GUILayout.Space(6);
            int conContrato = 0;
            for (int i = 0; i < s.Habitantes.Count; i++) if (s.Habitantes[i].ContratoId >= 0) conContrato++;
            GUILayout.Label("Jornada máxima: " + s.JornadaMaximaVigente + " h · con contrato " + conContrato + " · sin contrato " +
                            (s.Habitantes.Count - conContrato));
            if (s.Meses.Count > 0)
            {
                EstadisticasMes m = s.Meses[s.Meses.Count - 1];
                GUILayout.Label("Último mes (" + m.Anio + "-" + m.Mes.ToString("00", Formato) + "): " + m.Liquidaciones + " liquidaciones, líquido " +
                                Millones(m.SueldosLiquidos) + ", horas extra " + Millones(m.PagoHorasExtra) + ", impuesto " + Millones(m.Impuestos) +
                                ", " + m.Terminos + " términos, indemnizaciones " + Millones(m.Indemnizaciones) + ".", _pequeno);
            }
            GUILayout.Label("Auditor: " + s.Hallazgos.Count + " hallazgos en " + s.Liquidaciones.Count + " liquidaciones y " + s.Finiquitos.Count +
                            " finiquitos. Dinero: " + Millones(e.Libro.SumaDeSaldos()) + " (se conserva).", _pequeno);

            if (s.Meses.Count > 0)
            {
                EstadisticasMes m = s.Meses[s.Meses.Count - 1];
                GUILayout.Label("Economía: precios " + (m.IndicePrecios / 10.0).ToString("0.0", Formato) + " (base 100) · producción " +
                                Miles(m.Produccion) + " · consumo de hogares " + Miles(m.ConsumoReal) + " unidades en el mes.", _pequeno);
            }
            if (_impacto != null)
            {
                GUILayout.Label("Impacto hasta hoy: " + TitulosReforma[_reforma - 1], _subtitulo);
                GrupoImpacto todos = _impacto.Grupos[0];
                if (todos.Ganan + todos.Pierden + todos.TrabajanMenos == 0)
                    GUILayout.Label("Todavía ninguno: los dos escenarios son idénticos hasta que la reforma rige (julio de 2028) y empieza a notarse.", _pequeno);
                else
                    GUILayout.Label("Precios " + PorCiento(_impacto.Agregados[0].VariacionPorMil) + " · producción " +
                                    PorCiento(_impacto.Agregados[1].VariacionPorMil) + " · horas trabajadas " + PorCiento(todos.VariacionHorasPorMil) +
                                    " · consumo real " + PorCiento(todos.VariacionConsumoPorMil) + ".\nConsumen más " + todos.Ganan +
                                    " personas y menos " + todos.Pierden + "; trabajan menos horas " + todos.TrabajanMenos +
                                    ". Quintil de sueldos más bajo " + PorCiento(_impacto.Grupos[1].VariacionConsumoPorMil) + ", más alto " +
                                    PorCiento(_impacto.Grupos[Impacto.Quintiles].VariacionConsumoPorMil) + ", dueños " +
                                    PorCiento(_impacto.Grupos[Impacto.Quintiles + 3].VariacionConsumoPorMil) + " (consumo real).", _pequeno);
            }

            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            Leyenda(ColorCompleta, "completa");
            Leyenda(ColorParcial, "parcial");
            Leyenda(ColorPlazoFijo, "plazo fijo");
            Leyenda(ColorSinContrato, "sin contrato");
            Leyenda(ColorVacaciones, "vacaciones");
            GUILayout.EndHorizontal();

            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Buscar persona", GUILayout.Width(100));
            _busqueda = GUILayout.TextField(_busqueda);
            GUILayout.EndHorizontal();
            if (_busqueda.Length >= 2)
            {
                int encontrados = 0;
                for (int i = 0; i < s.Habitantes.Count && encontrados < 5; i++)
                {
                    if (s.Habitantes[i].Nombre.IndexOf(_busqueda, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    encontrados++;
                    int id = i;
                    if (GUILayout.Button(s.Habitantes[i].Nombre, _enlace))
                        _pendiente = () =>
                        {
                            _busqueda = "";
                            GUIUtility.keyboardControl = 0;
                            ElegirHabitante(id);
                        };
                }
                if (encontrados == 0) GUILayout.Label("Nadie con ese nombre.", _pequeno);
            }

            GUILayout.Space(4);
            _scrollFicha = GUILayout.BeginScrollView(_scrollFicha, GUILayout.ExpandHeight(true));
            GUILayout.Label(_detalle.Length > 0 ? _detalle : "Haz clic en una persona o en un edificio, o búscala por su nombre.", _pequeno);
            if (_habitanteElegido >= 0) _seguir = GUILayout.Toggle(_seguir, " Seguir con la cámara");
            for (int i = 0; i < _enlaces.Count; i++)
            {
                Enlace enlace = _enlaces[i];
                if (enlace.Tipo < 0) GUILayout.Label(enlace.Texto, _subtitulo);
                else if (enlace.Tipo == 0) GUILayout.Label(enlace.Texto, _pequeno);
                else if (GUILayout.Button(enlace.Texto, _enlace)) _pendiente = () => Abrir(enlace);
            }
            GUILayout.EndScrollView();

            GUILayout.Space(4);
            GUILayout.Label("Novedades", _subtitulo);
            for (int i = _novedades.Count - 1; i >= 0; i--) GUILayout.Label(_novedades[i], _pequeno);
            GUILayout.Label("Rueda: acercar · arrastrar con botón derecho o flechas: mover · espacio: pausar", _pequeno);
            GUILayout.EndArea();

            // Explicación del documento abierto, a la derecha.
            if (_explicacion.Count > 0)
            {
                Rect marco = RectExplicacion();
                GUI.color = new Color(0f, 0f, 0f, 0.86f);
                GUI.DrawTexture(marco, Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUILayout.BeginArea(new Rect(marco.x + 10, marco.y + 8, marco.width - 20, marco.height - 16));
                _scrollExplicacion = GUILayout.BeginScrollView(_scrollExplicacion);
                for (int i = 0; i < _explicacion.Count; i++)
                    GUILayout.Label(_explicacion[i], i == 0 || _explicacion[i].StartsWith("Auditor:", StringComparison.Ordinal) ? _subtitulo : _pequeno);
                GUILayout.EndScrollView();
                if (GUILayout.Button("Cerrar")) _pendiente = _explicacion.Clear;
                GUILayout.EndArea();
            }

            // Atribución de los datos del mapa (la licencia de OpenStreetMap exige mostrarla).
            string fuente = s.Mapa.Nombre + " · " + s.Mapa.Fuente;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(AnchoPanel, Screen.height - 20, Screen.width - AnchoPanel, 20), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(AnchoPanel + 8, Screen.height - 20, Screen.width - AnchoPanel - 16, 20), fuente, _pequeno);

            if (_pendiente != null)
            {
                Action accion = _pendiente;
                _pendiente = null;
                accion();
            }
        }

        private static Rect RectExplicacion()
        {
            float ancho = Mathf.Min(440f, Screen.width - AnchoPanel - 20f);
            return new Rect(Screen.width - ancho - 10f, 10f, ancho, Mathf.Min(Screen.height - 40f, 480f));
        }

        /// <summary>Abre lo que señala un enlace de la ficha: un documento explicado o la ficha de otra persona.</summary>
        private void Abrir(Enlace enlace)
        {
            Sociedad s = _sim.Estado.Sociedad;
            if (enlace.Tipo == 3)
            {
                ElegirHabitante(enlace.Id);
                return;
            }
            _explicacion.Clear();
            _scrollExplicacion = Vector2.zero;
            if (enlace.Tipo == 1) Explicador.Liquidacion(s, _sim.Estado.Escenario.Parametros, s.Liquidaciones[enlace.Id], _explicacion);
            else Explicador.Finiquito(s, s.Finiquitos[enlace.Id], _explicacion);
        }

        private void ElegirHabitante(int id)
        {
            _habitanteElegido = id;
            _lugarElegido = -1;
            _seguir = true;
            _scrollFicha = Vector2.zero;
            _marca.gameObject.SetActive(true);
            ActualizarDetalle();
        }

        private void Leyenda(Color color, string texto)
        {
            GUI.color = color;
            GUILayout.Label("■", GUILayout.Width(14));
            GUI.color = Color.white;
            GUILayout.Label(texto, _pequeno);
        }

        private void AbrirComparacion()
        {
            if (_comparacion == null) _comparacion = gameObject.AddComponent<PanelSimulacion>();
            _comparacion.enabled = true;
        }

        private void AtenderEntrada(Event ev)
        {
            float metrosPorPixel = 2f * _camara.orthographicSize / Screen.height;
            bool sobreElPanel = ev.mousePosition.x < AnchoPanel || (_explicacion.Count > 0 && RectExplicacion().Contains(ev.mousePosition));
            switch (ev.type)
            {
                case EventType.ScrollWheel:
                    if (sobreElPanel) break;
                    _camara.orthographicSize = Mathf.Clamp(_camara.orthographicSize * (1f + ev.delta.y * 0.04f), 20f, 900f);
                    ev.Use();
                    break;
                case EventType.MouseDrag:
                    if (sobreElPanel || ev.button == 0) break;
                    _seguir = false;
                    _foco.x -= ev.delta.x * metrosPorPixel;
                    _foco.z += ev.delta.y * metrosPorPixel / Mathf.Sin(55f * Mathf.Deg2Rad);
                    ev.Use();
                    break;
                case EventType.MouseDown:
                    if (sobreElPanel || ev.button != 0) break;
                    Elegir(ev.mousePosition);
                    ev.Use();
                    break;
                case EventType.KeyDown:
                    if (GUIUtility.keyboardControl != 0) break; // se está escribiendo en un campo de texto
                    float paso = _camara.orthographicSize * 0.12f;
                    if (ev.keyCode == KeyCode.LeftArrow || ev.keyCode == KeyCode.A) _foco.x -= paso;
                    else if (ev.keyCode == KeyCode.RightArrow || ev.keyCode == KeyCode.D) _foco.x += paso;
                    else if (ev.keyCode == KeyCode.UpArrow || ev.keyCode == KeyCode.W) _foco.z += paso;
                    else if (ev.keyCode == KeyCode.DownArrow || ev.keyCode == KeyCode.S) _foco.z -= paso;
                    else if (ev.keyCode == KeyCode.Space) _enMarcha = !_enMarcha;
                    else break;
                    ev.Use();
                    break;
            }
        }

        /// <summary>Selecciona el habitante visible más cercano al clic o, si no hay, el edificio bajo el clic.</summary>
        private void Elegir(Vector2 posicionGui)
        {
            Ray rayo = _camara.ScreenPointToRay(new Vector3(posicionGui.x, Screen.height - posicionGui.y, 0f));
            if (!new Plane(Vector3.up, Vector3.zero).Raycast(rayo, out float distancia)) return;
            Vector3 punto = rayo.GetPoint(distancia);

            _habitanteElegido = -1;
            _lugarElegido = -1;
            _seguir = false;
            _scrollFicha = Vector2.zero;
            float alcance = Mathf.Max(4f, _escalaHabitantes * 2.5f);
            float mejor = alcance * alcance;
            for (int i = 0; i < _ciudadanos.Length; i++)
            {
                if (!_renderers[i].enabled) continue;
                Vector3 p = _ciudadanos[i].localPosition;
                float d = (p.x - punto.x) * (p.x - punto.x) + (p.z - punto.z) * (p.z - punto.z);
                if (d < mejor) { mejor = d; _habitanteElegido = i; }
            }
            if (_habitanteElegido < 0)
            {
                IReadOnlyList<Lugar> lugares = _sim.Estado.Sociedad.Mapa.Lugares;
                for (int i = 0; i < lugares.Count && _lugarElegido < 0; i++)
                    if (Dentro(lugares[i].Contorno, punto.x / E, punto.z / E)) _lugarElegido = i;
            }
            _marca.gameObject.SetActive(_habitanteElegido >= 0 || _lugarElegido >= 0);
            ActualizarDetalle();
        }

        /// <summary>¿Está el punto dentro del contorno? (regla par-impar)</summary>
        private static bool Dentro(int[] contorno, float x, float y)
        {
            bool dentro = false;
            int n = contorno.Length / 2;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                float xi = contorno[2 * i], yi = contorno[2 * i + 1], xj = contorno[2 * j], yj = contorno[2 * j + 1];
                if ((yi > y) != (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi) + xi) dentro = !dentro;
            }
            return dentro;
        }

        /// <summary>Arma la ficha de lo que está seleccionado: texto y enlaces a documentos y personas.</summary>
        private void ActualizarDetalle()
        {
            EstadoMundo e = _sim.Estado;
            Sociedad s = e.Sociedad;
            _enlaces.Clear();
            _detalle = "";
            if (_habitanteElegido >= 0)
            {
                Habitante h = s.Habitantes[_habitanteElegido];
                Contrato c = s.ContratoDe(h);
                string t = h.Nombre + "\n" + Explicador.Edad(h, e.Fecha) + " años" + (h.Profesional ? " · profesional o técnico" : "") +
                           "\nTiene " + Pesos(e.Libro.Saldo(h.Cuenta)) + " en su cuenta.";
                if (c == null) t += "\nSin contrato: busca trabajo.";
                else
                {
                    t += "\nTrabaja en " + s.Empresas[c.EmpresaId].Nombre + " desde el " + Explicador.Dia(c.FechaInicio) + ".\nContrato " +
                         Explicador.DescribirContrato(s, c) + ".";
                    if (s.DeFeriado(h, e.Tick)) t += "\nEstá de vacaciones: le quedan " + c.FeriadoDiasRestantes + " días hábiles.";
                }
                _detalle = t;

                // La misma persona en el otro escenario: lo que cambia se debe a la reforma.
                Habitante gemelo = _gemela.Estado.Sociedad.Habitantes[h.Id];
                bool aquiReforma = _escenario == 1;
                var aqui = new IndicadoresPersona(e, h);
                var alla = new IndicadoresPersona(_gemela.Estado, gemelo);
                IndicadoresPersona sin = aquiReforma ? alla : aqui, con = aquiReforma ? aqui : alla;
                _enlaces.Add(new Enlace { Texto = "Con la reforma frente a la ley vigente", Tipo = -1 });
                _enlaces.Add(new Enlace
                {
                    Texto = "Consumo real: " + Miles(con.ConsumoReal) + " frente a " + Miles(sin.ConsumoReal) + " unidades (" +
                            PorCiento(Impacto.VariacionPorMil(sin.ConsumoReal, con.ConsumoReal)) + ")\nHoras trabajadas: " +
                            Miles(con.MinutosTrabajados / 60) + " frente a " + Miles(sin.MinutosTrabajados / 60) + " (" +
                            PorCiento(Impacto.VariacionPorMil(sin.MinutosTrabajados, con.MinutosTrabajados)) + ")\nIngresos: " +
                            Pesos(con.Ingreso) + " frente a " + Pesos(sin.Ingreso) + " (" + PorCiento(Impacto.VariacionPorMil(sin.Ingreso, con.Ingreso)) +
                            ")\nDías con contrato: " + con.DiasConContrato + " frente a " + sin.DiasConContrato +
                            (h.EmpresaPropiaId >= 0 ? "\nEs dueño de " + s.Empresas[h.EmpresaPropiaId].Nombre + ": retiró " + Pesos(h.Retiros) + " de utilidades." : "")
                });

                _enlaces.Add(new Enlace { Texto = "Su historia", Tipo = -1 });
                IReadOnlyList<Hito> hitos = s.HitosDe(h.Id);
                for (int i = hitos.Count - 1; i >= 0; i--)
                {
                    Hito hito = hitos[i];
                    var enlace = new Enlace { Texto = Explicador.Hito(s, e.FechaInicio, hito) };
                    if (hito.Tipo == TipoHito.ContratoTerminado || hito.Tipo == TipoHito.FiniquitoOtorgado)
                    {
                        enlace.Tipo = 2;
                        enlace.Id = (int)hito.A;
                    }
                    else if (hito.Tipo == TipoHito.Hallazgo)
                    {
                        Hallazgo hallazgo = s.Hallazgos[(int)hito.A];
                        enlace.Tipo = hallazgo.Documento == TipoDocumento.Liquidacion ? 1 : 2;
                        enlace.Id = hallazgo.DocumentoId;
                    }
                    _enlaces.Add(enlace);
                }

                int mostradas = 0;
                for (int i = s.Liquidaciones.Count - 1; i >= 0 && mostradas < 6; i--)
                {
                    Liquidacion l = s.Liquidaciones[i];
                    if (l.HabitanteId != h.Id) continue;
                    if (mostradas++ == 0) _enlaces.Add(new Enlace { Texto = "Sus últimas liquidaciones", Tipo = -1 });
                    _enlaces.Add(new Enlace { Texto = Explicador.Mes(l.Anio, l.Mes) + " · líquido " + Pesos(l.Liquido), Tipo = 1, Id = l.Id });
                }
            }
            else if (_lugarElegido >= 0)
            {
                Lugar l = s.Mapa.Lugares[_lugarElegido];
                if (l.Tipo == TipoLugar.Empresa)
                {
                    Empresa em = s.Empresas[l.EmpresaId];
                    int dotacion = 0;
                    long masa = 0;
                    _enlaces.Add(new Enlace { Texto = "Trabajan aquí", Tipo = -1 });
                    for (int i = 0; i < s.Habitantes.Count; i++)
                    {
                        Contrato c = s.ContratoDe(s.Habitantes[i]);
                        if (c == null || c.EmpresaId != em.Id) continue;
                        dotacion++;
                        masa += c.SueldoBase;
                        _enlaces.Add(new Enlace { Texto = s.Habitantes[i].Nombre + " · " + Pesos(c.SueldoBase), Tipo = 3, Id = i });
                    }
                    long deuda = 0;
                    for (int i = 0; i < s.Obligaciones.Count; i++)
                        if (!s.Obligaciones[i].Pagada && s.Obligaciones[i].EmpresaId == em.Id) deuda += s.Obligaciones[i].Monto;
                    _detalle = em.Nombre + (em.DuenoId >= 0 ? "\nDueño: " + s.Habitantes[em.DuenoId].Nombre : "") + "\nPrecio: " + Pesos(em.Precio) +
                               " por unidad (costo laboral " + Pesos(em.CostoUnitario) + ").\nEn bodega: " + Miles(em.Inventario) + " unidades; el mes pasado produjo " +
                               Miles(em.ProduccionMesAnterior) + " y vendió " + Miles(em.VentasMesAnterior) + ".\nDotación: " + dotacion + " de " + em.PlantaObjetivo + " que busca tener.\nCaja: " +
                               Pesos(e.Libro.Saldo(em.Cuenta)) + "\nSueldos base del mes: " + Pesos(masa) + "\nPagos pendientes: " + Pesos(deuda);
                }
                else if (l.Tipo == TipoLugar.Vivienda)
                {
                    _detalle = "Vivienda";
                    _enlaces.Add(new Enlace { Texto = "Viven aquí", Tipo = -1 });
                    for (int i = 0; i < s.Habitantes.Count; i++)
                        if (s.Habitantes[i].ViviendaId == l.Id) _enlaces.Add(new Enlace { Texto = s.Habitantes[i].Nombre, Tipo = 3, Id = i });
                }
                else _detalle = "Plaza";
            }
        }

        private static string[] CrearTitulosReforma()
        {
            var titulos = new string[CatalogoEscenarios.Nombres.Length - 1];
            for (int i = 0; i < titulos.Length; i++) titulos[i] = CatalogoEscenarios.Titulo(CatalogoEscenarios.Nombres[i + 1]);
            return titulos;
        }

        private static string Miles(long cantidad) => cantidad.ToString("N0", Formato).Replace(',', '.');

        private static string PorCiento(long porMil) => (porMil >= 0 ? "+" : "−") + (Mathf.Abs(porMil) / 10f).ToString("0.0", Formato) + " %";

        private static string Pesos(long monto) => "$" + monto.ToString("N0", Formato).Replace(',', '.');

        private static string Millones(long pesos) => "$" + (pesos / 1000000.0).ToString("0.0", Formato) + " MM";
    }
}
