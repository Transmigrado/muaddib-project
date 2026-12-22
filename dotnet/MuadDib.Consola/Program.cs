using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using MuadDib.Motor.Dominio;
using MuadDib.Motor.Escenarios;
using MuadDib.Motor.Legal;
using MuadDib.Motor.Medicion;
using MuadDib.Motor.Nucleo;
using MuadDib.Motor.Reglas;
using MuadDib.Motor.Relato;

namespace MuadDib.Consola
{
    internal static class Program
    {
        private static readonly CultureInfo Chile = CultureInfo.InvariantCulture;

        private static int Main(string[] args)
        {
            ulong semilla = 2028;
            int dias = 731;
            string escenario = "ambos";
            string carpetaRegistro = null;
            Plano plano = null;
            int persona = -1;
            int semillas = 0;
            string parametro = null;
            string reforma = CatalogoEscenarios.Jornada36;
            long[] valores = null;
            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--semilla": semilla = ulong.Parse(args[++i], Chile); break;
                    case "--dias": dias = int.Parse(args[++i], Chile); _diasCorrida = dias; break;
                    case "--escenario": escenario = args[++i]; break;
                    case "--registro": carpetaRegistro = args[++i]; break;
                    case "--mapa":
                        using (var lector = new StreamReader(args[++i])) plano = Plano.Leer(lector);
                        break;
                    case "--semillas": semillas = int.Parse(args[++i], Chile); break;
                    case "--parametro":
                    {
                        string[] partes = args[++i].Split('=');
                        parametro = partes[0];
                        valores = Array.ConvertAll(partes[1].Split(','), v => long.Parse(v, Chile));
                        break;
                    }
                    case "--reforma": reforma = args[++i]; break;
                    case "--persona": persona = int.Parse(args[++i], Chile); break;
                    case "--paquetes": ListarPaquetes(); return 0;
                    default:
                        Console.WriteLine("Uso: [--semilla N] [--dias N] [--escenario " + string.Join("|", CatalogoEscenarios.Nombres) +
                                          "|ambos] [--reforma NOMBRE|todas] [--mapa PLANO.txt] [--persona N] [--semillas N] [--parametro Nombre=v1,v2,…] [--registro CARPETA] [--paquetes]");
                        return args[i] == "--ayuda" ? 0 : 1;
                }
            }

            if (semillas > 0 || reforma == "todas" || (valores != null && valores.Length > 1))
            {
                for (int k = 1; k < CatalogoEscenarios.Nombres.Length; k++)
                    if (reforma == "todas" || reforma == CatalogoEscenarios.Nombres[k])
                        Robustez(CatalogoEscenarios.Nombres[k], semilla, semillas > 0 ? semillas : 1, dias, plano, parametro, valores);
                return 0;
            }
            // «ambos»: la ley vigente y la reforma elegida, con la misma semilla.
            var nombres = escenario == "ambos" ? new[] { CatalogoEscenarios.Base, reforma } : new[] { escenario };
            var corridas = new List<Simulacion>();
            foreach (string nombre in nombres)
            {
                Simulacion sim = Corrida.Crear(CatalogoEscenarios.PorNombre(nombre, plano), semilla);
                if (parametro != null) sim.Intervenir(parametro, valores[0]);
                sim.Avanzar(dias);
                corridas.Add(sim);
                if (persona >= 0) { Biografia(sim, persona); continue; }
                Informar(sim, semilla);
                if (carpetaRegistro != null)
                {
                    Directory.CreateDirectory(carpetaRegistro);
                    string ruta = Path.Combine(carpetaRegistro, nombre + "-" + semilla.ToString(Chile) + ".tsv");
                    using (var salida = new StreamWriter(ruta)) sim.Estado.Registro.EscribirEn(salida);
                    Console.WriteLine("Registro de eventos: " + ruta);
                    Console.WriteLine();
                }
            }
            if (corridas.Count == 2 && persona < 0)
            {
                Comparar(corridas[0], corridas[1]);
                Console.WriteLine();
                MostrarImpacto(Impacto.Comparar(corridas[0], corridas[1]));
            }
            return 0;
        }

        private static string PorCiento(long porMil) => (porMil >= 0 ? "+" : "−") + (Math.Abs(porMil) / 10.0).ToString("0.0", Chile) + " %";

        private static void MostrarImpacto(InformeImpacto informe)
        {
            Console.WriteLine("=== Impacto: " + informe.EscenarioAlt + " frente a " + informe.EscenarioBase + " (misma semilla, persona a persona) ===");
            Console.WriteLine(string.Format(Chile, "  {0,-30} {1,12} {2,12} {3,9}  {4}", "", "base", "alternativo", "variación", ""));
            foreach (LineaImpacto l in informe.Agregados)
                Console.WriteLine(string.Format(Chile, "  {0,-30} {1,12:0.0} {2,12:0.0} {3,9}  {4}", l.Nombre, (double)l.Base / l.Divisor,
                    (double)l.Alt / l.Divisor, PorCiento(l.VariacionPorMil), l.Unidad));
            Console.WriteLine(string.Format(Chile, "  {0,-30} {1,12:0.000} {2,12:0.000}", "Desigualdad del consumo (Gini)", informe.GiniBasePorMil / 1000.0,
                informe.GiniAltPorMil / 1000.0));
            Console.WriteLine();
            Console.WriteLine("  Por grupo, según cómo partió cada persona:");
            Console.WriteLine(string.Format(Chile, "  {0,-34} {1,8} {2,9} {3,9} {4,9} {5,12} {6,7} {7,8}", "", "personas", "consumo", "ingreso $",
                "horas", "h/semana", "ganan", "pierden"));
            foreach (GrupoImpacto g in informe.Grupos)
            {
                if (g.Personas == 0) continue;
                // Horas por semana y por persona: minutos del grupo repartidos en las semanas de la corrida.
                double semanas = Math.Max(1, DiasDe(informe)) / 7.0;
                string horas = (g.MinutosBase / 60.0 / g.Personas / semanas).ToString("0.0", Chile) + "→" +
                               (g.MinutosAlt / 60.0 / g.Personas / semanas).ToString("0.0", Chile);
                Console.WriteLine(string.Format(Chile, "  {0,-34} {1,8} {2,9} {3,9} {4,9} {5,12} {6,7} {7,8}", g.Nombre, g.Personas,
                    PorCiento(g.VariacionConsumoPorMil), PorCiento(g.VariacionIngresoPorMil), PorCiento(g.VariacionHorasPorMil), horas, g.Ganan, g.Pierden));
            }
            Console.WriteLine("  «consumo» es consumo real (unidades de bienes); «ganan» y «pierden», personas cuyo consumo real cambia más de un 1 %.");
            Console.WriteLine();
        }

        private static int _diasCorrida = 731;
        private static int DiasDe(InformeImpacto informe) => _diasCorrida;

        /// <summary>
        /// Repite la comparación con varias semillas (y, si se pide, con varios valores de un
        /// supuesto) para separar el efecto de la regla del ruido de una corrida.
        /// </summary>
        private static void Robustez(string reforma, ulong semilla, int semillas, int dias, Plano plano, string parametro, long[] valores)
        {
            if (valores == null) valores = new long[] { -1 };
            string[] nombres = { "Nivel de precios", "Producción", "Consumo real", "Horas trabajadas", "Empleo promedio",
                "Consumo real, quintil 1", "Consumo real, quintil 5", "Consumo real, sin contrato", "Consumo real, dueños", "Ingreso nominal",
                "Indemnizaciones", "Desigualdad (Gini)" };
            string[] par2 = { CatalogoEscenarios.Base, reforma };
            Console.WriteLine("=== " + CatalogoEscenarios.Titulo(reforma) + " frente a la ley vigente · " + semillas +
                              " semillas desde " + semilla.ToString(Chile) + " · " + dias + " días ===");
            Console.WriteLine("Variación porcentual: promedio [mínimo … máximo] entre semillas.");
            foreach (long valor in valores)
            {
                var series = new List<long>[nombres.Length];
                for (int k = 0; k < series.Length; k++) series[k] = new List<long>();
                for (int n = 0; n < semillas; n++)
                {
                    var par = new Simulacion[2];
                    for (int k = 0; k < 2; k++)
                    {
                        par[k] = Corrida.Crear(CatalogoEscenarios.PorNombre(par2[k], plano), semilla + (ulong)n);
                        if (parametro != null) par[k].Intervenir(parametro, valor);
                        par[k].Avanzar(dias);
                    }
                    InformeImpacto informe = Impacto.Comparar(par[0], par[1]);
                    series[0].Add(informe.Agregados[0].VariacionPorMil);
                    series[1].Add(informe.Agregados[1].VariacionPorMil);
                    series[2].Add(informe.Grupos[0].VariacionConsumoPorMil);
                    series[3].Add(informe.Grupos[0].VariacionHorasPorMil);
                    series[4].Add(informe.Agregados[4].VariacionPorMil);
                    series[5].Add(informe.Grupos[1].VariacionConsumoPorMil);
                    series[6].Add(informe.Grupos[Impacto.Quintiles].VariacionConsumoPorMil);
                    series[7].Add(informe.Grupos[Impacto.Quintiles + 2].VariacionConsumoPorMil);
                    series[8].Add(informe.Grupos[Impacto.Quintiles + 3].VariacionConsumoPorMil);
                    series[9].Add(informe.Grupos[0].VariacionIngresoPorMil);
                    series[10].Add(informe.Agregados[11].VariacionPorMil);
                    series[11].Add(Impacto.VariacionPorMil(informe.GiniBasePorMil, informe.GiniAltPorMil));
                }
                Console.WriteLine();
                if (parametro != null) Console.WriteLine("  " + parametro + " = " + valor.ToString(Chile));
                for (int k = 0; k < nombres.Length; k++)
                {
                    long suma = 0, minimo = long.MaxValue, maximo = long.MinValue;
                    foreach (long v in series[k])
                    {
                        suma += v;
                        if (v < minimo) minimo = v;
                        if (v > maximo) maximo = v;
                    }
                    Console.WriteLine(string.Format(Chile, "  {0,-28} {1,8}  [{2} … {3}]", nombres[k], PorCiento(suma / series[k].Count),
                        PorCiento(minimo), PorCiento(maximo)));
                }
            }
            Console.WriteLine();
        }

        /// <summary>La historia de una persona, con su última liquidación y su último finiquito explicados.</summary>
        private static void Biografia(Simulacion sim, int id)
        {
            EstadoMundo e = sim.Estado;
            Sociedad s = e.Sociedad;
            if (id >= s.Habitantes.Count) { Console.WriteLine("No hay habitante " + id + "."); return; }
            var lineas = new List<string>();
            lineas.Add("== " + e.Escenario.Nombre + " ==");
            Explicador.Persona(s, e.FechaInicio, e.Fecha, s.Habitantes[id], lineas);
            for (int i = s.Liquidaciones.Count - 1; i >= 0; i--)
            {
                if (s.Liquidaciones[i].HabitanteId != id) continue;
                lineas.Add("");
                Explicador.Liquidacion(s, e.Escenario.Parametros, s.Liquidaciones[i], lineas);
                break;
            }
            for (int i = s.Finiquitos.Count - 1; i >= 0; i--)
            {
                if (s.Finiquitos[i].HabitanteId != id) continue;
                lineas.Add("");
                Explicador.Finiquito(s, s.Finiquitos[i], lineas);
                break;
            }
            foreach (string linea in lineas) Console.WriteLine(linea);
            Console.WriteLine();
        }

        private static void ListarPaquetes()
        {
            foreach (string nombre in CatalogoEscenarios.Nombres)
            {
                Escenario e = CatalogoEscenarios.PorNombre(nombre);
                Console.WriteLine(e.Nombre + " (" + e.Jurisdiccion + ", desde " + e.FechaInicio + ")");
                foreach (PaqueteReglas p in e.Paquetes)
                {
                    Console.WriteLine("  [" + p.Capa.ToString().PadRight(9) + "] " + p.Nombre +
                                      (p.Vigencia.Desde.Anio > 1 ? "  desde " + p.Vigencia.Desde : ""));
                    Console.WriteLine("      fuente:  " + p.Fuente);
                    Console.WriteLine("      lee:     " + string.Join(", ", p.Lee));
                    Console.WriteLine("      produce: " + string.Join(", ", p.Produce));
                }
                Console.WriteLine();
            }
        }

        private static string M(long pesos) => (pesos / 1000000.0).ToString("0.0", Chile);

        private static void Informar(Simulacion sim, ulong semilla)
        {
            EstadoMundo e = sim.Estado;
            Sociedad s = e.Sociedad;
            Console.WriteLine("=== " + e.Escenario.Nombre + " · semilla " + semilla.ToString(Chile) + " · " +
                              e.FechaInicio + " a " + e.Fecha + " ===");
            Console.WriteLine("Mapa: " + s.Mapa.Nombre + " · " + s.Mapa.CantidadNodos + " nodos, " + s.Mapa.Calles.Count + " tramos de calle, " +
                              s.Mapa.Lugares.Count + " lugares · " + s.Mapa.Fuente);
            Console.WriteLine("Montos en millones de pesos.");
            Console.WriteLine("mes      jorn  empl  cesan  contr  term  imponible  líquido  h.extra  gratif  cotiz  impto  indemn  deuda  hallazgos");
            foreach (EstadisticasMes m in s.Meses)
            {
                Console.WriteLine(string.Format(Chile,
                    "{0}-{1:00}  {2,4}  {3,4}  {4,5}  {5,5}  {6,4}  {7,9}  {8,7}  {9,7}  {10,6}  {11,5}  {12,5}  {13,6}  {14,5}  {15,9}",
                    m.Anio, m.Mes, m.JornadaMaxima, m.Empleados, m.Desempleados, m.Contrataciones, m.Terminos,
                    M(m.MasaImponible), M(m.SueldosLiquidos), M(m.PagoHorasExtra), M(m.Gratificaciones),
                    M(m.Cotizaciones), M(m.Impuestos), M(m.Indemnizaciones), M(m.DeudaPendiente), m.Hallazgos));
            }

            Console.WriteLine("Economía real: unidades en miles; precios con base 1000; montos en millones de pesos.");
            Console.WriteLine("mes      producción  ventas  consumo  faltó  bodega  precios  h.trab(mil)  gasto  retiros  caja emp.  saldo hog.");
            foreach (EstadisticasMes m in s.Meses)
            {
                Console.WriteLine(string.Format(Chile,
                    "{0}-{1:00}  {2,10:0.0}  {3,6:0.0}  {4,7:0.0}  {5,5:0.0}  {6,6:0.0}  {7,7}  {8,11:0.0}  {9,5}  {10,7}  {11,9}  {12,10}",
                    m.Anio, m.Mes, m.Produccion / 1000.0, m.Ventas / 1000.0, m.ConsumoReal / 1000.0, m.DemandaInsatisfecha / 1000.0,
                    m.Inventario / 1000.0, m.IndicePrecios, m.MinutosTrabajados / 60000.0, M(m.GastoHogares), M(m.Retiros),
                    M(m.SaldoEmpresas), M(m.SaldoHabitantes)));
            }

            var porCodigo = new SortedDictionary<int, int>();
            foreach (Hallazgo h in s.Hallazgos)
            {
                porCodigo.TryGetValue((int)h.Observacion.Codigo, out int n);
                porCodigo[(int)h.Observacion.Codigo] = n + 1;
            }
            Console.WriteLine("Auditor: " + s.Liquidaciones.Count + " liquidaciones y " + s.Finiquitos.Count +
                              " finiquitos emitidos; " + s.Hallazgos.Count + " hallazgos.");
            foreach (KeyValuePair<int, int> par in porCodigo)
                Console.WriteLine("  " + (CodigoObservacion)par.Key + ": " + par.Value);
            Console.WriteLine("Dinero: emitido " + M(e.Libro.TotalEmitido) + ", suma de saldos " + M(e.Libro.SumaDeSaldos()) +
                              " (conservación verificada cada día).");
            Console.WriteLine("Eventos: " + e.Registro.Cantidad + " · huella del registro " + e.Registro.Huella.ToString("x16", Chile) +
                              " · huella del estado " + e.Huella().ToString("x16", Chile));
            Console.WriteLine();
        }

        private static void Comparar(Simulacion a, Simulacion b)
        {
            IReadOnlyList<EstadisticasMes> ma = a.Estado.Sociedad.Meses;
            IReadOnlyList<EstadisticasMes> mb = b.Estado.Sociedad.Meses;
            int iguales = 0;
            while (iguales < ma.Count && iguales < mb.Count && MismoMes(ma[iguales], mb[iguales])) iguales++;

            Console.WriteLine("=== Comparación: " + a.Estado.Escenario.Nombre + " frente a " + b.Estado.Escenario.Nombre + " ===");
            Console.WriteLine("Meses idénticos antes de divergir: " + iguales +
                              (iguales < ma.Count ? " (divergen desde " + ma[iguales].Anio + "-" + ma[iguales].Mes.ToString("00", Chile) + ")" : " (no divergen)"));
            Fila("Empleo promedio", Promedio(ma, m => m.Empleados), Promedio(mb, m => m.Empleados), "0.0");
            Fila("Masa imponible (MM$)", Suma(ma, m => m.MasaImponible) / 1e6, Suma(mb, m => m.MasaImponible) / 1e6, "0.0");
            Fila("Sueldos líquidos (MM$)", Suma(ma, m => m.SueldosLiquidos) / 1e6, Suma(mb, m => m.SueldosLiquidos) / 1e6, "0.0");
            Fila("Horas extra (miles de horas)", Suma(ma, m => m.MinutosExtra) / 60000.0, Suma(mb, m => m.MinutosExtra) / 60000.0, "0.0");
            Fila("Pago de horas extra (MM$)", Suma(ma, m => m.PagoHorasExtra) / 1e6, Suma(mb, m => m.PagoHorasExtra) / 1e6, "0.0");
            Fila("Impuesto único (MM$)", Suma(ma, m => m.Impuestos) / 1e6, Suma(mb, m => m.Impuestos) / 1e6, "0.0");
            Fila("Términos de contrato", Suma(ma, m => m.Terminos), Suma(mb, m => m.Terminos), "0");
            Fila("Despidos art. 161", Suma(ma, m => m.DespidosArt161), Suma(mb, m => m.DespidosArt161), "0");
            Fila("Indemnizaciones (MM$)", Suma(ma, m => m.Indemnizaciones) / 1e6, Suma(mb, m => m.Indemnizaciones) / 1e6, "0.0");
            Fila("Hallazgos del auditor", Suma(ma, m => m.Hallazgos), Suma(mb, m => m.Hallazgos), "0");
        }

        private static bool MismoMes(EstadisticasMes x, EstadisticasMes y)
        {
            return x.Empleados == y.Empleados && x.MasaImponible == y.MasaImponible && x.Impuestos == y.Impuestos &&
                   x.Terminos == y.Terminos && x.Indemnizaciones == y.Indemnizaciones && x.SaldoEmpresas == y.SaldoEmpresas;
        }

        private static double Suma(IReadOnlyList<EstadisticasMes> meses, Func<EstadisticasMes, long> campo)
        {
            long total = 0;
            foreach (EstadisticasMes m in meses) total += campo(m);
            return total;
        }

        private static double Promedio(IReadOnlyList<EstadisticasMes> meses, Func<EstadisticasMes, long> campo)
        {
            return meses.Count == 0 ? 0 : Suma(meses, campo) / meses.Count;
        }

        private static void Fila(string nombre, double a, double b, string formato)
        {
            double diferencia = b - a;
            Console.WriteLine(string.Format(Chile, "  {0,-30} {1,12} {2,12} {3,12}", nombre, a.ToString(formato, Chile),
                b.ToString(formato, Chile), (diferencia >= 0 ? "+" : "") + diferencia.ToString(formato, Chile)));
        }
    }
}
