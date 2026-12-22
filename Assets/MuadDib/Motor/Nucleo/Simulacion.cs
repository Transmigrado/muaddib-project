using System;
using System.Collections.Generic;
using MuadDib.Motor.Azar;
using MuadDib.Motor.Dinero;
using MuadDib.Motor.Dominio;
using MuadDib.Motor.Eventos;
using MuadDib.Motor.Reglas;
using MuadDib.Motor.Tiempo;

namespace MuadDib.Motor.Nucleo
{
    /// <summary>
    /// Estado completo del mundo simulado. Las colecciones de entidades (habitantes,
    /// empresas, contratos) se agregarán aquí como listas indexadas por identificador
    /// correlativo: se recorren siempre en ese orden, nunca en el de un Dictionary o HashSet.
    /// </summary>
    public sealed class EstadoMundo
    {
        public EstadoMundo(Fecha fechaInicio, ulong semilla)
        {
            FechaInicio = fechaInicio;
            Azar = new FuenteAzar(semilla);
            Registro = new RegistroEventos();
            Libro = new LibroMayor(Registro);
            Sociedad = new Sociedad();
        }

        public Fecha FechaInicio { get; }

        /// <summary>Días simulados completos desde el inicio. El tick en curso procesa <see cref="Fecha"/>.</summary>
        public int Tick { get; internal set; }

        /// <summary>Fecha del tick en curso.</summary>
        public Fecha Fecha => FechaInicio.SumarDias(Tick);

        public FuenteAzar Azar { get; }
        public RegistroEventos Registro { get; }
        public LibroMayor Libro { get; }
        public Sociedad Sociedad { get; }

        /// <summary>Escenario que rige la corrida (null en corridas que solo usan el núcleo).</summary>
        public Escenario Escenario { get; internal set; }

        /// <summary>Huella del estado actual, para comparar dos corridas en un mismo tick.</summary>
        public ulong Huella()
        {
            var h = new Huella();
            h.Agregar((long)FechaInicio.Clave);
            h.Agregar((long)Tick);
            h.Agregar(unchecked((long)Azar.Semilla));
            Libro.AgregarA(ref h);
            Sociedad.AgregarA(ref h);
            return h.Valor;
        }
    }

    /// <summary>
    /// Una pieza de lógica que se ejecuta una vez por tick. Debe ser determinista: su
    /// único azar es <see cref="EstadoMundo.Azar"/> y su único reloj es <see cref="EstadoMundo.Fecha"/>.
    /// </summary>
    public interface ISistema
    {
        string Nombre { get; }
        void Ejecutar(EstadoMundo estado);
    }

    /// <summary>
    /// Bucle de simulación: 1 tick = 1 día. No conoce el frame rate ni el reloj real;
    /// quien la aloja (Unity, un test, una corrida por lotes) decide cuándo avanzar.
    /// </summary>
    public sealed class Simulacion
    {
        public const string EventoInicio = "simulacion.inicio";
        public const string EventoIntervencion = "simulacion.intervencion";

        private readonly List<ISistema> _sistemas;

        /// <param name="sistemas">Se ejecutan cada tick en el orden dado.</param>
        public Simulacion(EstadoMundo estado, IEnumerable<ISistema> sistemas)
        {
            Estado = estado ?? throw new ArgumentNullException(nameof(estado));
            _sistemas = new List<ISistema>(sistemas ?? throw new ArgumentNullException(nameof(sistemas)));
            Estado.Registro.TickActual = Estado.Tick;
            var datos = new long[] { Estado.FechaInicio.Clave, unchecked((long)Estado.Azar.Semilla) };
            var nombres = new List<string>(_sistemas.Count);
            for (int i = 0; i < _sistemas.Count; i++) nombres.Add(_sistemas[i].Nombre);
            Estado.Registro.Registrar(EventoInicio, string.Join(",", nombres), datos);
        }

        public EstadoMundo Estado { get; }

        /// <summary>Simula un día y comprueba los invariantes.</summary>
        public void Avanzar()
        {
            Estado.Registro.TickActual = Estado.Tick;
            Fecha hoy = Estado.Fecha;
            for (int i = 0; i < _sistemas.Count; i++)
            {
                // Un paquete de reglas solo se aplica mientras rige.
                if (_sistemas[i] is PaqueteReglas paquete && !paquete.Vigencia.Rige(hoy)) continue;
                _sistemas[i].Ejecutar(Estado);
            }
            Estado.Libro.VerificarConservacion();
            Estado.Tick++;
            Estado.Registro.TickActual = Estado.Tick;
        }

        /// <summary>
        /// Cambia un parámetro del escenario desde fuera (la interfaz, un experimento).
        /// Queda en el registro: repetir la corrida exige repetir las mismas intervenciones
        /// en los mismos ticks.
        /// </summary>
        public void Intervenir(string parametro, long valor)
        {
            if (Estado.Escenario == null) throw new InvalidOperationException("La corrida no tiene escenario.");
            Estado.Escenario.Parametros.Fijar(parametro, valor);
            Estado.Registro.Registrar(EventoIntervencion, parametro, valor);
        }

        public void Avanzar(int dias)
        {
            if (dias < 0) throw new ArgumentOutOfRangeException(nameof(dias));
            for (int i = 0; i < dias; i++) Avanzar();
        }
    }
}
