using System;
using System.Collections.Generic;
using MuadDib.Motor.Nucleo;
using MuadDib.Motor.Paquetes;
using MuadDib.Motor.Reglas;
using MuadDib.Motor.Tiempo;

namespace MuadDib.Motor.Escenarios
{
    /// <summary>
    /// Escenarios disponibles. Cada llamada devuelve una instancia nueva, con sus propios
    /// parámetros: intervenir una corrida no altera a las demás.
    /// </summary>
    public static class CatalogoEscenarios
    {
        public const string Base = "chile-2028";
        public const string Jornada36 = "chile-2028-jornada-36";

        public static readonly string[] Nombres = { Base, Jornada36 };

        /// <summary>Chile desde el 1-1-2028 con la ley vigente (la jornada baja a 40 horas el 26-4-2028).</summary>
        public static Escenario Chile2028(Plano plano = null)
        {
            return Construir(Base, null, plano);
        }

        /// <summary>Igual al base, más una reforma hipotética: jornada máxima de 36 horas desde el 1-7-2028.</summary>
        public static Escenario Chile2028Jornada36(Plano plano = null)
        {
            return Construir(Jornada36, new PaqueteJornada36Horas(new Fecha(2028, 7, 1)), plano);
        }

        /// <param name="plano">Plano real del sector, o null para el damero sintético.</param>
        public static Escenario PorNombre(string nombre, Plano plano = null)
        {
            switch (nombre)
            {
                case Base: return Chile2028(plano);
                case Jornada36: return Chile2028Jornada36(plano);
                default: throw new ArgumentException("Escenario desconocido: " + nombre);
            }
        }

        private static Escenario Construir(string nombre, PaqueteReglas reforma, Plano plano)
        {
            var inicio = new Fecha(2028, 1, 1);
            // El orden es parte del escenario: los paquetes se ejecutan así cada día.
            var paquetes = new List<PaqueteReglas> { new PaqueteJornadaLey21561() };
            if (reforma != null) paquetes.Add(reforma);
            paquetes.Add(new PaquetePlanDeLaEmpresa());
            paquetes.Add(new PaqueteGastoPublico());
            paquetes.Add(new PaqueteContratacion());
            paquetes.Add(new PaqueteFeriadoAnual());
            paquetes.Add(new PaqueteProduccion());
            paquetes.Add(new PaqueteConsumoSemanal());
            paquetes.Add(new PaqueteHorasExtraDelMes());
            paquetes.Add(new PaqueteLiquidacionMensual());
            paquetes.Add(new PaqueteCobranza());
            paquetes.Add(new PaqueteRetiroDeUtilidades());
            paquetes.Add(new PaqueteTerminacion());
            paquetes.Add(new PaqueteFiniquito());
            paquetes.Add(new PaqueteAuditoriaMensual());
            paquetes.Add(new PaqueteEstadisticas());
            return new Escenario(nombre, "CL", inicio, new ParametrosEscenario(), paquetes, FeriadosCL(inicio.Anio - 1, inicio.Anio + 5), plano);
        }

        /// <summary>
        /// Feriados de fecha fija. Faltan los móviles (Viernes y Sábado Santo, los que se
        /// trasladan al lunes, elecciones), así que el cómputo de días hábiles es aproximado.
        /// </summary>
        public static IReadOnlyList<int> FeriadosCL(int desdeAnio, int hastaAnio)
        {
            int[,] fijos = { { 1, 1 }, { 5, 1 }, { 5, 21 }, { 7, 16 }, { 8, 15 }, { 9, 18 }, { 9, 19 }, { 11, 1 }, { 12, 8 }, { 12, 25 } };
            var dias = new List<int>();
            for (int anio = desdeAnio; anio <= hastaAnio; anio++)
                for (int i = 0; i < fijos.GetLength(0); i++)
                    dias.Add(new Fecha(anio, fijos[i, 0], fijos[i, 1]).DiaAbsoluto);
            return dias;
        }
    }

    /// <summary>Arma una corrida lista para avanzar.</summary>
    public static class Corrida
    {
        public const string EventoEscenario = "simulacion.escenario";

        public static Simulacion Crear(Escenario escenario, ulong semilla)
        {
            var estado = new EstadoMundo(escenario.FechaInicio, semilla) { Escenario = escenario };
            var nombres = new List<string>();
            for (int i = 0; i < escenario.Paquetes.Count; i++) nombres.Add(escenario.Paquetes[i].Nombre);
            estado.Registro.Registrar(EventoEscenario, escenario.Nombre + " [" + string.Join(" ", nombres) + "]");
            GeneradorPueblo.Poblar(estado);
            return new Simulacion(estado, escenario.Paquetes);
        }
    }
}
