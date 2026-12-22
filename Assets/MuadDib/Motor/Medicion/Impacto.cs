using System;
using System.Collections.Generic;
using MuadDib.Motor.Dominio;
using MuadDib.Motor.Nucleo;

namespace MuadDib.Motor.Medicion
{
    /// <summary>Lo que le pasó a una persona en una corrida, en las dimensiones que se comparan.</summary>
    public readonly struct IndicadoresPersona
    {
        /// <summary>Unidades de bienes que compró: su consumo real.</summary>
        public long ConsumoReal { get; }
        /// <summary>Sueldos líquidos, indemnizaciones, prestaciones y retiros, en pesos.</summary>
        public long Ingreso { get; }
        public long MinutosTrabajados { get; }
        public int DiasConContrato { get; }
        /// <summary>Saldo en su cuenta al final, en pesos.</summary>
        public long Saldo { get; }

        public IndicadoresPersona(EstadoMundo estado, Habitante h)
        {
            ConsumoReal = h.UnidadesConsumidas;
            Ingreso = h.IngresoLiquido + h.Indemnizaciones + h.Prestaciones + h.Retiros;
            MinutosTrabajados = h.MinutosTrabajados;
            DiasConContrato = h.DiasConContrato;
            Saldo = estado.Libro.Saldo(h.Cuenta);
        }
    }

    /// <summary>Un grupo de personas, comparado entre el escenario base y el alternativo.</summary>
    public sealed class GrupoImpacto
    {
        public string Nombre { get; internal set; } = "";
        public int Personas { get; internal set; }
        // Sumas del grupo en cada escenario.
        public long ConsumoRealBase { get; internal set; }
        public long ConsumoRealAlt { get; internal set; }
        public long IngresoBase { get; internal set; }
        public long IngresoAlt { get; internal set; }
        public long MinutosBase { get; internal set; }
        public long MinutosAlt { get; internal set; }
        public long DiasConContratoBase { get; internal set; }
        public long DiasConContratoAlt { get; internal set; }
        /// <summary>Personas cuyo consumo real sube más de un 1 %.</summary>
        public int Ganan { get; internal set; }
        /// <summary>Personas cuyo consumo real baja más de un 1 %.</summary>
        public int Pierden { get; internal set; }
        /// <summary>Personas que trabajan menos horas.</summary>
        public int TrabajanMenos { get; internal set; }

        /// <summary>Variación del consumo real del grupo, en tanto por mil.</summary>
        public long VariacionConsumoPorMil => Impacto.VariacionPorMil(ConsumoRealBase, ConsumoRealAlt);
        public long VariacionIngresoPorMil => Impacto.VariacionPorMil(IngresoBase, IngresoAlt);
        public long VariacionHorasPorMil => Impacto.VariacionPorMil(MinutosBase, MinutosAlt);
    }

    /// <summary>Una magnitud agregada en ambos escenarios.</summary>
    public readonly struct LineaImpacto
    {
        public string Nombre { get; }
        public long Base { get; }
        public long Alt { get; }
        /// <summary>Por cuánto dividir para mostrarla (1, 1000, 1 000 000…).</summary>
        public long Divisor { get; }
        public string Unidad { get; }
        public long VariacionPorMil => Impacto.VariacionPorMil(Base, Alt);

        public LineaImpacto(string nombre, long valorBase, long valorAlt, long divisor, string unidad)
        {
            Nombre = nombre;
            Base = valorBase;
            Alt = valorAlt;
            Divisor = divisor;
            Unidad = unidad;
        }
    }

    public sealed class InformeImpacto
    {
        public string EscenarioBase { get; internal set; } = "";
        public string EscenarioAlt { get; internal set; } = "";
        public List<LineaImpacto> Agregados { get; } = new List<LineaImpacto>();
        /// <summary>El primero es "Todos".</summary>
        public List<GrupoImpacto> Grupos { get; } = new List<GrupoImpacto>();
        /// <summary>Desigualdad del consumo real entre personas (Gini, en tanto por mil).</summary>
        public long GiniBasePorMil { get; internal set; }
        public long GiniAltPorMil { get; internal set; }
    }

    /// <summary>
    /// Mide el impacto de un escenario comparándolo con otro corrido con la misma semilla:
    /// como el azar de cada persona es el mismo en ambos mundos, cada habitante se compara
    /// consigo mismo. Lo que difiere se debe a las reglas que cambian y a lo que desencadenan.
    /// Son indicadores, no reglas: nada de lo que se calcula aquí vuelve a la simulación.
    /// </summary>
    public static class Impacto
    {
        public const int Quintiles = 5;

        public static long VariacionPorMil(long valorBase, long valorAlt)
        {
            return valorBase == 0 ? 0 : (valorAlt - valorBase) * 1000 / valorBase;
        }

        public static InformeImpacto Comparar(Simulacion corridaBase, Simulacion corridaAlt)
        {
            EstadoMundo a = corridaBase.Estado, b = corridaAlt.Estado;
            Sociedad sa = a.Sociedad, sb = b.Sociedad;
            if (a.Azar.Semilla != b.Azar.Semilla || a.Tick != b.Tick || sa.Habitantes.Count != sb.Habitantes.Count)
                throw new ArgumentException("Las corridas deben tener la misma semilla, la misma población y el mismo día.");

            var informe = new InformeImpacto { EscenarioBase = a.Escenario.Nombre, EscenarioAlt = b.Escenario.Nombre };
            int n = sa.Habitantes.Count;

            // Grupos según cómo partió cada persona, que es igual en ambos escenarios.
            var todos = new GrupoImpacto { Nombre = "Todos" };
            var sinContrato = new GrupoImpacto { Nombre = "Partieron sin contrato" };
            var parcial = new GrupoImpacto { Nombre = "Partieron con jornada parcial" };
            var duenos = new GrupoImpacto { Nombre = "Dueños de empresa" };
            var quintiles = new GrupoImpacto[Quintiles];
            for (int q = 0; q < Quintiles; q++)
                quintiles[q] = new GrupoImpacto { Nombre = "Sueldo inicial, quintil " + (q + 1) + (q == 0 ? " (más bajo)" : q == Quintiles - 1 ? " (más alto)" : "") };

            var conSueldo = new List<int>();
            for (int i = 0; i < n; i++) if (sa.Habitantes[i].SueldoInicial > 0) conSueldo.Add(i);
            conSueldo.Sort((x, y) =>
            {
                int porSueldo = sa.Habitantes[x].SueldoInicial.CompareTo(sa.Habitantes[y].SueldoInicial);
                return porSueldo != 0 ? porSueldo : x.CompareTo(y);
            });
            var quintilDe = new int[n];
            for (int i = 0; i < n; i++) quintilDe[i] = -1;
            for (int k = 0; k < conSueldo.Count; k++) quintilDe[conSueldo[k]] = (int)((long)k * Quintiles / conSueldo.Count);

            var consumoBase = new long[n];
            var consumoAlt = new long[n];
            for (int i = 0; i < n; i++)
            {
                Habitante h = sa.Habitantes[i];
                var enBase = new IndicadoresPersona(a, h);
                var enAlt = new IndicadoresPersona(b, sb.Habitantes[i]);
                consumoBase[i] = enBase.ConsumoReal;
                consumoAlt[i] = enAlt.ConsumoReal;
                Sumar(todos, enBase, enAlt);
                if (quintilDe[i] >= 0) Sumar(quintiles[quintilDe[i]], enBase, enAlt);
                else Sumar(sinContrato, enBase, enAlt);
                if (h.JornadaParcialInicial) Sumar(parcial, enBase, enAlt);
                if (h.EmpresaPropiaId >= 0) Sumar(duenos, enBase, enAlt);
            }
            informe.Grupos.Add(todos);
            informe.Grupos.AddRange(quintiles);
            informe.Grupos.Add(parcial);
            informe.Grupos.Add(sinContrato);
            informe.Grupos.Add(duenos);
            informe.GiniBasePorMil = GiniPorMil(consumoBase);
            informe.GiniAltPorMil = GiniPorMil(consumoAlt);

            IReadOnlyList<EstadisticasMes> ma = sa.Meses, mb = sb.Meses;
            List<LineaImpacto> l = informe.Agregados;
            if (ma.Count > 0 && mb.Count > 0)
                l.Add(new LineaImpacto("Nivel de precios al final", ma[ma.Count - 1].IndicePrecios, mb[mb.Count - 1].IndicePrecios, 10, "base 100"));
            l.Add(new LineaImpacto("Producción", Suma(ma, m => m.Produccion), Suma(mb, m => m.Produccion), 1000, "miles de unidades"));
            l.Add(new LineaImpacto("Consumo real de los hogares", todos.ConsumoRealBase, todos.ConsumoRealAlt, 1000, "miles de unidades"));
            l.Add(new LineaImpacto("Horas trabajadas", todos.MinutosBase / 60, todos.MinutosAlt / 60, 1000, "miles de horas"));
            l.Add(new LineaImpacto("Empleo promedio", Promedio(ma, m => m.Empleados), Promedio(mb, m => m.Empleados), 1, "personas"));
            l.Add(new LineaImpacto("Sueldos líquidos", Suma(ma, m => m.SueldosLiquidos), Suma(mb, m => m.SueldosLiquidos), 1000000, "MM$"));
            l.Add(new LineaImpacto("Pago de horas extra", Suma(ma, m => m.PagoHorasExtra), Suma(mb, m => m.PagoHorasExtra), 1000000, "MM$"));
            l.Add(new LineaImpacto("Utilidades retiradas", Suma(ma, m => m.Retiros), Suma(mb, m => m.Retiros), 1000000, "MM$"));
            l.Add(new LineaImpacto("Impuesto único recaudado", Suma(ma, m => m.Impuestos), Suma(mb, m => m.Impuestos), 1000000, "MM$"));
            l.Add(new LineaImpacto("Cotizaciones", Suma(ma, m => m.Cotizaciones), Suma(mb, m => m.Cotizaciones), 1000000, "MM$"));
            l.Add(new LineaImpacto("Términos de contrato", Suma(ma, m => m.Terminos), Suma(mb, m => m.Terminos), 1, "contratos"));
            l.Add(new LineaImpacto("Indemnizaciones", Suma(ma, m => m.Indemnizaciones), Suma(mb, m => m.Indemnizaciones), 1000000, "MM$"));
            l.Add(new LineaImpacto("Hallazgos del auditor", sa.Hallazgos.Count, sb.Hallazgos.Count, 1, "documentos objetados"));
            return informe;
        }

        private static void Sumar(GrupoImpacto g, in IndicadoresPersona enBase, in IndicadoresPersona enAlt)
        {
            g.Personas++;
            g.ConsumoRealBase += enBase.ConsumoReal;
            g.ConsumoRealAlt += enAlt.ConsumoReal;
            g.IngresoBase += enBase.Ingreso;
            g.IngresoAlt += enAlt.Ingreso;
            g.MinutosBase += enBase.MinutosTrabajados;
            g.MinutosAlt += enAlt.MinutosTrabajados;
            g.DiasConContratoBase += enBase.DiasConContrato;
            g.DiasConContratoAlt += enAlt.DiasConContrato;
            long variacion = VariacionPorMil(enBase.ConsumoReal, enAlt.ConsumoReal);
            if (variacion > 10) g.Ganan++;
            else if (variacion < -10) g.Pierden++;
            if (enAlt.MinutosTrabajados < enBase.MinutosTrabajados) g.TrabajanMenos++;
        }

        /// <summary>Coeficiente de Gini en tanto por mil, con aritmética entera.</summary>
        public static long GiniPorMil(long[] valores)
        {
            var orden = (long[])valores.Clone();
            Array.Sort(orden);
            long total = 0, ponderada = 0;
            int n = orden.Length;
            for (int i = 0; i < n; i++)
            {
                total += orden[i];
                ponderada = checked(ponderada + (2L * (i + 1) - n - 1) * orden[i]);
            }
            return total == 0 ? 0 : ponderada * 1000 / (n * total);
        }

        private static long Suma(IReadOnlyList<EstadisticasMes> meses, Func<EstadisticasMes, long> campo)
        {
            long total = 0;
            for (int i = 0; i < meses.Count; i++) total += campo(meses[i]);
            return total;
        }

        private static long Promedio(IReadOnlyList<EstadisticasMes> meses, Func<EstadisticasMes, long> campo)
        {
            return meses.Count == 0 ? 0 : Suma(meses, campo) / meses.Count;
        }
    }
}
