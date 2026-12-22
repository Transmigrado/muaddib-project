using System;
using System.Collections.Generic;
using MuadDib.Motor.Legal;
using MuadDib.Motor.Tiempo;

namespace MuadDib.Motor.Reglas
{
    /// <summary>
    /// Parámetros de un escenario. Los valores monetarios son ilustrativos: no son
    /// proyecciones oficiales. Las probabilidades van en tanto por mil.
    /// </summary>
    public sealed class ParametrosEscenario
    {
        // --- Población inicial ---
        public int Habitantes = 500;
        public int Empresas = 20;

        // --- Valores legales (capa legal: insumos de las reglas) ---
        /// <summary>Ingreso mínimo mensual, en pesos.</summary>
        public long IngresoMinimo = 560000;
        /// <summary>Valor de la UF, en pesos (tope de 90 UF del art. 172).</summary>
        public long ValorUF = 41000;
        /// <summary>Valor de la UTM, en pesos (impuesto único).</summary>
        public long ValorUTM = 72000;
        /// <summary>Lectura de la base del recargo del art. 168.</summary>
        public LecturaRecargo LecturaRecargo = LecturaRecargo.SobreLaQueCorresponda;

        /// <summary>
        /// Máximo de años que paga la indemnización por años de servicio. La ley fija 11
        /// (330 días, art. 163); otro valor es una reforma hipotética, y 0 significa sin tope.
        /// </summary>
        public long TopeAniosIndemnizacion = 11;

        /// <summary>Meses de servicio que hay que superar para tener feriado ("más de un año": 12 u 11 según la lectura).</summary>
        public long UmbralMesesFeriado = 12;

        // --- Capa económica ---
        /// <summary>Cotizaciones previsionales y de salud de cargo del trabajador (no están formalizadas en Lean).</summary>
        public long CotizacionPorMil = 180;
        /// <summary>Parte de su saldo que cada habitante gasta por semana.</summary>
        public long ConsumoSemanalPorMil = 200;
        /// <summary>Precio inicial de una unidad de bienes, en pesos; base del índice de precios.</summary>
        public long PrecioReferencia = 1000;
        /// <summary>Margen sobre el costo laboral con que parte cada empresa.</summary>
        public long MargenInicialPorCien = 15;
        /// <summary>Margen bajo el cual la empresa sube el precio.</summary>
        public long MargenMinimoPorCien = 5;
        /// <summary>Cuánto puede mover su precio una empresa en un mes.</summary>
        public long AjustePrecioMensualPorMil = 20;
        /// <summary>Semanas efectivamente trabajadas al año (descontados feriados y vacaciones), para fijar la productividad.</summary>
        public long SemanasEfectivasAlAnio = 46;
        /// <summary>
        /// Supuesto central de una rebaja de jornada: qué parte de las horas que se dejan de
        /// trabajar se recupera con más producción por hora. 0 = nada, 100 = todo.
        /// </summary>
        public long RecuperacionProductividadPorCien = 0;
        /// <summary>Horas extra al mes que una empresa pide a cada trabajador cuando no dio abasto.</summary>
        public long MaxHorasExtraPorDemanda = 20;
        /// <summary>Parte de la caja sobrante que el dueño retira cada mes.</summary>
        public long RetiroDeExcedentePorCien = 50;
        /// <summary>Parte de la inflación de los últimos doce meses que se traspasa a los sueldos cada enero.</summary>
        public long ReajusteSueldosPorCien = 100;
        /// <summary>Parte de esa inflación en que se reajusta el ingreso mínimo cada enero.</summary>
        public long ReajusteIngresoMinimoPorCien = 100;
        /// <summary>Empresas entre las que cada comprador elige la más barata.</summary>
        public int CandidatosDeCompra = 2;
        /// <summary>Prestación mensual a quien no tiene contrato, como parte del ingreso mínimo.</summary>
        public long PrestacionCesantiaPorCien = 50;
        /// <summary>Meses de masa salarial en caja bajo los cuales la empresa despide.</summary>
        public long MesesCajaMinima = 2;
        /// <summary>Meses de masa salarial en caja que la empresa exige para contratar.</summary>
        public long MesesCajaParaContratar = 3;
        public int MaxContratacionesPorMes = 3;

        // --- Capa de conducta ---
        public long ProbHorasExtraPorMil = 250;
        public int MaxHorasExtraEsporadicas = 16;
        public long ProbPlazoFijoPorMil = 400;
        public long ProbJornadaParcialPorMil = 200;
        public long ProbRenovacionPorMil = 600;
        public long ProbRenunciaPorMil = 8;
        public long ProbDespidoNecesidadesPorMil = 4;
        public long ProbDespidoArt160PorMil = 3;
        public long ProbAvisoPrevioPorMil = 500;
        /// <summary>Probabilidad de que un despido por el art. 160 sea declarado injustificado.</summary>
        public long ProbDeclaradoInjustificadoPorMil = 300;
        /// <summary>Probabilidad de que una empresa pague las horas extra de un trabajador sin recargo.</summary>
        public long ProbHorasExtraSinRecargoPorMil = 10;
        public int DiasHabilesFiniquitoMin = 2;
        public int DiasHabilesFiniquitoMax = 11;

        /// <summary>Parámetros que se pueden cambiar durante una corrida, en orden estable.</summary>
        public static readonly string[] Intervenibles =
        {
            "ConsumoSemanalPorMil", "ProbDespidoNecesidadesPorMil", "ProbRenunciaPorMil",
            "ProbHorasExtraPorMil", "ProbHorasExtraSinRecargoPorMil", "IngresoMinimo", "RecuperacionProductividadPorCien",
            "ReajusteSueldosPorCien"
        };

        public long Leer(string nombre)
        {
            switch (nombre)
            {
                case "ConsumoSemanalPorMil": return ConsumoSemanalPorMil;
                case "ProbDespidoNecesidadesPorMil": return ProbDespidoNecesidadesPorMil;
                case "ProbRenunciaPorMil": return ProbRenunciaPorMil;
                case "ProbHorasExtraPorMil": return ProbHorasExtraPorMil;
                case "ProbHorasExtraSinRecargoPorMil": return ProbHorasExtraSinRecargoPorMil;
                case "IngresoMinimo": return IngresoMinimo;
                case "RecuperacionProductividadPorCien": return RecuperacionProductividadPorCien;
                case "ReajusteSueldosPorCien": return ReajusteSueldosPorCien;
                default: throw new ArgumentException("Parámetro no intervenible: " + nombre);
            }
        }

        internal void Fijar(string nombre, long valor)
        {
            if (valor < 0) throw new ArgumentOutOfRangeException(nameof(valor));
            bool esProbabilidad = nombre != "IngresoMinimo";
            if (esProbabilidad && valor > 1000) throw new ArgumentOutOfRangeException(nameof(valor), "Máximo 1000 por mil.");
            switch (nombre)
            {
                case "ConsumoSemanalPorMil": ConsumoSemanalPorMil = valor; break;
                case "ProbDespidoNecesidadesPorMil": ProbDespidoNecesidadesPorMil = valor; break;
                case "ProbRenunciaPorMil": ProbRenunciaPorMil = valor; break;
                case "ProbHorasExtraPorMil": ProbHorasExtraPorMil = valor; break;
                case "ProbHorasExtraSinRecargoPorMil": ProbHorasExtraSinRecargoPorMil = valor; break;
                case "IngresoMinimo": IngresoMinimo = valor; break;
                case "RecuperacionProductividadPorCien":
                    if (valor > 100) throw new ArgumentOutOfRangeException(nameof(valor), "Máximo 100 por cien.");
                    RecuperacionProductividadPorCien = valor;
                    break;
                case "ReajusteSueldosPorCien":
                    if (valor > 100) throw new ArgumentOutOfRangeException(nameof(valor), "Máximo 100 por cien.");
                    ReajusteSueldosPorCien = valor;
                    break;
                default: throw new ArgumentException("Parámetro no intervenible: " + nombre);
            }
        }
    }

    /// <summary>
    /// Un escenario: jurisdicción, fecha de inicio, parámetros y la lista ordenada de
    /// paquetes de reglas. Dos escenarios se comparan corriéndolos con la misma semilla.
    /// </summary>
    public sealed class Escenario
    {
        public string Nombre { get; }
        public string Jurisdiccion { get; }
        public Fecha FechaInicio { get; }
        public ParametrosEscenario Parametros { get; }
        public IReadOnlyList<PaqueteReglas> Paquetes { get; }
        /// <summary>Feriados de la jurisdicción, como números de día.</summary>
        public IReadOnlyList<int> Feriados { get; }
        /// <summary>Plano real del sector (OpenStreetMap), o null para un damero sintético.</summary>
        public Escenarios.Plano Plano { get; }

        /// <summary>¿Es día de trabajo (lunes a viernes, sin feriados)?</summary>
        public bool EsDiaLaboral(Fecha fecha)
        {
            return Plazos.EsHabil(Calendario.Administrativo, Feriados, fecha.DiaAbsoluto);
        }

        public Escenario(string nombre, string jurisdiccion, Fecha fechaInicio, ParametrosEscenario parametros,
            IEnumerable<PaqueteReglas> paquetes, IReadOnlyList<int> feriados, Escenarios.Plano plano = null)
        {
            Plano = plano;
            Nombre = nombre;
            Jurisdiccion = jurisdiccion;
            FechaInicio = fechaInicio;
            Parametros = parametros;
            var lista = new List<PaqueteReglas>(paquetes);
            for (int i = 0; i < lista.Count; i++)
                if (lista[i].Jurisdiccion != jurisdiccion)
                    throw new ArgumentException("El paquete " + lista[i].Nombre + " es de otra jurisdicción (" + lista[i].Jurisdiccion + ").");
            Paquetes = lista;
            Feriados = feriados;
        }
    }
}
