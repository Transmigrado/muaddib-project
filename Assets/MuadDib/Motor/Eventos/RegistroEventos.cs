using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace MuadDib.Motor.Eventos
{
    /// <summary>Un hecho ocurrido en la simulación. Inmutable.</summary>
    public sealed class Evento
    {
        /// <summary>Posición en el registro, desde 0.</summary>
        public long Secuencia { get; }
        /// <summary>Día simulado en que ocurrió.</summary>
        public int Tick { get; }
        /// <summary>Tipo de evento, p. ej. "dinero.transferencia".</summary>
        public string Tipo { get; }
        /// <summary>Datos enteros (identificadores, montos en pesos). El significado lo fija el tipo.</summary>
        public IReadOnlyList<long> Datos { get; }
        /// <summary>Texto libre opcional (concepto, artículo citado). Sin tabuladores ni saltos de línea.</summary>
        public string Texto { get; }

        internal Evento(long secuencia, int tick, string tipo, long[] datos, string texto)
        {
            Secuencia = secuencia;
            Tick = tick;
            Tipo = tipo;
            Datos = datos;
            Texto = texto;
        }

        /// <summary>Línea canónica: secuencia, tick, tipo, datos y texto separados por tabulador.</summary>
        public string ALinea()
        {
            var sb = new StringBuilder();
            sb.Append(Secuencia.ToString(CultureInfo.InvariantCulture)).Append('\t');
            sb.Append(Tick.ToString(CultureInfo.InvariantCulture)).Append('\t');
            sb.Append(Tipo).Append('\t');
            for (int i = 0; i < Datos.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(Datos[i].ToString(CultureInfo.InvariantCulture));
            }
            sb.Append('\t').Append(Texto);
            return sb.ToString();
        }
    }

    /// <summary>
    /// Registro de eventos de una corrida: solo se agrega, nunca se modifica.
    ///
    /// Una corrida queda determinada por su estado inicial, su semilla, su escenario y
    /// las intervenciones externas; todo eso se registra aquí. Repetirla debe producir
    /// el mismo registro, lo que se comprueba comparando <see cref="Huella"/>.
    /// </summary>
    public sealed class RegistroEventos
    {
        private readonly List<Evento> _eventos = new List<Evento>();
        private Huella _huella;

        /// <summary>Tick con el que se sellan los eventos nuevos. Lo fija la simulación.</summary>
        public int TickActual { get; internal set; }

        public IReadOnlyList<Evento> Eventos => _eventos;

        public int Cantidad => _eventos.Count;

        /// <summary>Huella encadenada de todos los eventos registrados hasta ahora.</summary>
        public ulong Huella => _huella.Valor;

        public Evento Registrar(string tipo, string texto, params long[] datos)
        {
            if (string.IsNullOrEmpty(tipo)) throw new ArgumentException("El tipo de evento es obligatorio.", nameof(tipo));
            ValidarCampo(tipo, nameof(tipo));
            texto = texto ?? string.Empty;
            ValidarCampo(texto, nameof(texto));

            long[] copia = datos == null ? new long[0] : (long[])datos.Clone();
            var evento = new Evento(_eventos.Count, TickActual, tipo, copia, texto);
            _eventos.Add(evento);

            _huella.Agregar(evento.Secuencia);
            _huella.Agregar((long)evento.Tick);
            _huella.Agregar(evento.Tipo);
            _huella.Agregar((long)copia.Length);
            for (int i = 0; i < copia.Length; i++) _huella.Agregar(copia[i]);
            _huella.Agregar(evento.Texto);
            return evento;
        }

        /// <summary>Escribe el registro completo, una línea canónica por evento.</summary>
        public void EscribirEn(TextWriter salida)
        {
            for (int i = 0; i < _eventos.Count; i++)
            {
                salida.Write(_eventos[i].ALinea());
                salida.Write('\n');
            }
        }

        private static void ValidarCampo(string valor, string nombre)
        {
            if (valor.IndexOf('\t') >= 0 || valor.IndexOf('\n') >= 0 || valor.IndexOf('\r') >= 0)
                throw new ArgumentException("No se permiten tabuladores ni saltos de línea.", nombre);
        }
    }
}
