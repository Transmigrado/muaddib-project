using System.Collections.Generic;
using MuadDib.Motor.Azar;
using MuadDib.Motor.Dominio;
using MuadDib.Motor.Legal;
using MuadDib.Motor.Nucleo;
using MuadDib.Motor.Reglas;
using MuadDib.Motor.Tiempo;

namespace MuadDib.Motor.Paquetes
{
    /// <summary>
    /// Contratación: el primer día de cada mes, las empresas con vacantes y caja
    /// suficiente contratan entre quienes no tienen trabajo.
    /// </summary>
    public sealed class PaqueteContratacion : PaqueteReglas
    {
        private static readonly ulong DominioContratacion = DominioAzar.De("conducta.contratacion");

        public override string Id => "conducta.contratacion";
        public override Capa Capa => Capa.Conducta;
        public override string Fuente => "modelo; límites de LeyesChile/Trabajo/Remuneraciones.lean y Trabajo/PlazoFijo.lean";
        public override string[] Lee => new[] { "habitantes", "empresas", "saldos", "jornadaMaximaVigente", "ingresoMinimo" };
        public override string[] Produce => new[] { "contratos" };

        public override void Ejecutar(EstadoMundo estado)
        {
            Fecha hoy = estado.Fecha;
            if (!hoy.EsPrimerDiaDelMes || estado.Tick == 0) return;
            Sociedad s = estado.Sociedad;
            ParametrosEscenario p = estado.Escenario.Parametros;

            var sinTrabajo = new List<int>();
            for (int i = 0; i < s.ListaHabitantes.Count; i++)
                if (s.ListaHabitantes[i].ContratoId < 0) sinTrabajo.Add(i);
            s.CalcularDotaciones(out long[] masa, out int[] empleados);
            long[] deuda = s.DeudaPorEmpresa();

            for (int e = 0; e < s.ListaEmpresas.Count && sinTrabajo.Count > 0; e++)
            {
                Empresa empresa = s.ListaEmpresas[e];
                Pcg32 azar = estado.Azar.Flujo(DominioContratacion, (ulong)empresa.Id, (ulong)estado.Tick);
                int vacantes = empresa.PlantaObjetivo - empleados[e];
                if (vacantes > p.MaxContratacionesPorMes) vacantes = p.MaxContratacionesPorMes;
                long caja = estado.Libro.Saldo(empresa.Cuenta) - deuda[e];

                for (int k = 0; k < vacantes && sinTrabajo.Count > 0; k++)
                {
                    int posicion = azar.Entero(sinTrabajo.Count);
                    Habitante candidato = s.ListaHabitantes[sinTrabajo[posicion]];
                    Contrato oferta = Ofertas.Proponer(estado, empresa, candidato, ref azar);
                    if (caja < p.MesesCajaParaContratar * (masa[e] + oferta.SueldoBase)) break;
                    Ofertas.Celebrar(estado, oferta, hoy);
                    masa[e] += oferta.SueldoBase;
                    sinTrabajo.RemoveAt(posicion);
                }
            }
        }
    }

    /// <summary>
    /// Término de contratos, el último día de cada mes: vencimiento o renovación del
    /// plazo fijo, renuncias, despidos disciplinarios, y despidos por necesidades de la
    /// empresa (algunos al azar y los que impone la falta de caja). Decide los hechos;
    /// las consecuencias legales las calcula <see cref="PaqueteFiniquito"/>.
    /// </summary>
    public sealed class PaqueteTerminacion : PaqueteReglas
    {
        private static readonly ulong DominioTermino = DominioAzar.De("conducta.terminacion");

        public override string Id => "conducta.terminacion";
        public override Capa Capa => Capa.Conducta;
        public override string Fuente => "modelo; transformación del plazo fijo de LeyesChile/Trabajo/PlazoFijo.lean";
        public override string[] Lee => new[] { "contratos", "saldos", "obligaciones" };
        public override string[] Produce => new[] { "terminosDecididos", "contratos.renovaciones", "contratos.tipo" };

        public override void Ejecutar(EstadoMundo estado)
        {
            Fecha hoy = estado.Fecha;
            if (!hoy.EsUltimoDiaDelMes) return;
            Sociedad s = estado.Sociedad;
            ParametrosEscenario p = estado.Escenario.Parametros;
            var decidido = new bool[s.ListaContratos.Count];

            for (int i = 0; i < s.ListaHabitantes.Count; i++)
            {
                Habitante h = s.ListaHabitantes[i];
                Contrato c = s.ContratoDe(h);
                if (c == null) continue;
                Pcg32 azar = estado.Azar.Flujo(DominioTermino, (ulong)h.Id, (ulong)estado.Tick);
                // Las extracciones se hacen siempre en el mismo orden, se usen o no, para
                // que el azar de cada habitante no dependa de su situación contractual.
                bool renueva = azar.Ocurre((uint)p.ProbRenovacionPorMil, 1000);
                int mesesNuevos = (int)azar.Rango(3, 12);
                bool renuncia = azar.Ocurre((uint)p.ProbRenunciaPorMil, 1000);
                bool disciplinario = azar.Ocurre((uint)p.ProbDespidoArt160PorMil, 1000);
                int numeral = new[] { 1, 3, 7 }[azar.Entero(3)];
                bool injustificado = azar.Ocurre((uint)p.ProbDeclaradoInjustificadoPorMil, 1000);
                bool sinMotivo = azar.Ocurre(300, 1000);
                bool necesidades = azar.Ocurre((uint)p.ProbDespidoNecesidadesPorMil, 1000);
                bool conAviso = azar.Ocurre((uint)p.ProbAvisoPrevioPorMil, 1000);
                int demora = (int)azar.Rango(p.DiasHabilesFiniquitoMin, p.DiasHabilesFiniquitoMax);

                if (c.Tipo == TipoContrato.PlazoFijo && c.FechaTermino == hoy)
                {
                    if (!renueva)
                    {
                        Decidir(s, decidido, c, Causal.Art159(4), false, false, false, demora);
                        continue;
                    }
                    c.Renovaciones++;
                    if (PlazoFijo.Calificar(c.Renovaciones, false) == Calificacion.Indefinido)
                    {
                        c.Tipo = TipoContrato.Indefinido;
                        estado.Registro.Registrar(TiposEvento.ContratoTransformado, "segunda renovación", c.Id);
                        s.Anotar(h.Id, estado.Tick, TipoHito.ContratoTransformado, c.Id);
                    }
                    else
                    {
                        c.MesesPlazo = mesesNuevos;
                        c.FechaTermino = hoy.SumarDias(1).SumarMeses(mesesNuevos).SumarDias(-1);
                        estado.Registro.Registrar(TiposEvento.ContratoRenovado, "", c.Id, c.Renovaciones, c.FechaTermino.Clave);
                        s.Anotar(h.Id, estado.Tick, TipoHito.ContratoRenovado, c.Id, c.FechaTermino.Clave);
                    }
                }

                if (renuncia)
                    Decidir(s, decidido, c, Causal.Art159(2), false, false, false, demora);
                else if (disciplinario)
                    Decidir(s, decidido, c, Causal.Art160(numeral), false, injustificado, injustificado && sinMotivo, demora);
                else if (necesidades)
                    Decidir(s, decidido, c, Causal.NecesidadesEmpresa, conAviso, false, false, demora);
            }

            DespedirPorFaltaDeCaja(estado, decidido);
            DespedirPorSobredotacion(estado, decidido);
        }

        /// <summary>
        /// Una empresa con más gente que la planta que busca (porque no vende lo que produce)
        /// despide por necesidades de la empresa al contrato más reciente, uno por mes.
        /// </summary>
        private static void DespedirPorSobredotacion(EstadoMundo estado, bool[] decidido)
        {
            Sociedad s = estado.Sociedad;
            ParametrosEscenario p = estado.Escenario.Parametros;
            var dotacion = new int[s.ListaEmpresas.Count];
            var masReciente = new Contrato[s.ListaEmpresas.Count];
            for (int i = 0; i < s.ListaHabitantes.Count; i++)
            {
                Contrato c = s.ContratoDe(s.ListaHabitantes[i]);
                if (c == null || decidido[c.Id]) continue;
                dotacion[c.EmpresaId]++;
                Contrato m = masReciente[c.EmpresaId];
                if (m == null || c.FechaInicio > m.FechaInicio || (c.FechaInicio == m.FechaInicio && c.Id > m.Id)) masReciente[c.EmpresaId] = c;
            }
            for (int e = 0; e < dotacion.Length; e++)
            {
                if (dotacion[e] <= s.ListaEmpresas[e].PlantaObjetivo || masReciente[e] == null) continue;
                Pcg32 azar = estado.Azar.Flujo(DominioTermino, (ulong)(2000000 + e), (ulong)estado.Tick);
                bool conAviso = azar.Ocurre((uint)p.ProbAvisoPrevioPorMil, 1000);
                int demora = (int)azar.Rango(p.DiasHabilesFiniquitoMin, p.DiasHabilesFiniquitoMax);
                Decidir(s, decidido, masReciente[e], Causal.NecesidadesEmpresa, conAviso, false, false, demora);
            }
        }

        /// <summary>
        /// Una empresa con menos caja que <c>MesesCajaMinima</c> meses de sueldos despide por
        /// necesidades de la empresa, empezando por los contratos más recientes, hasta un
        /// quinto de su dotación por mes.
        /// </summary>
        private static void DespedirPorFaltaDeCaja(EstadoMundo estado, bool[] decidido)
        {
            Sociedad s = estado.Sociedad;
            ParametrosEscenario p = estado.Escenario.Parametros;
            long[] deuda = s.DeudaPorEmpresa();
            var porEmpresa = new List<Contrato>[s.ListaEmpresas.Count];
            var masa = new long[s.ListaEmpresas.Count];
            for (int e = 0; e < porEmpresa.Length; e++) porEmpresa[e] = new List<Contrato>();
            for (int i = 0; i < s.ListaHabitantes.Count; i++)
            {
                Contrato c = s.ContratoDe(s.ListaHabitantes[i]);
                if (c == null || decidido[c.Id]) continue;
                porEmpresa[c.EmpresaId].Add(c);
                masa[c.EmpresaId] += c.SueldoBase;
            }

            for (int e = 0; e < porEmpresa.Length; e++)
            {
                Empresa empresa = s.ListaEmpresas[e];
                List<Contrato> contratos = porEmpresa[e];
                long caja = estado.Libro.Saldo(empresa.Cuenta) - deuda[e];
                if (caja >= p.MesesCajaMinima * masa[e]) continue;

                // Orden total (fecha de inicio y luego identificador): el resultado no depende del algoritmo de ordenación.
                contratos.Sort((a, b) =>
                {
                    int porFecha = b.FechaInicio.CompareTo(a.FechaInicio);
                    return porFecha != 0 ? porFecha : b.Id.CompareTo(a.Id);
                });
                int maximo = contratos.Count / 5 > 0 ? contratos.Count / 5 : 1;
                Pcg32 azar = estado.Azar.Flujo(DominioTermino, (ulong)(1000000 + e), (ulong)estado.Tick);
                for (int k = 0; k < contratos.Count && k < maximo && caja < p.MesesCajaMinima * masa[e]; k++)
                {
                    bool conAviso = azar.Ocurre((uint)p.ProbAvisoPrevioPorMil, 1000);
                    int demora = (int)azar.Rango(p.DiasHabilesFiniquitoMin, p.DiasHabilesFiniquitoMax);
                    Decidir(s, decidido, contratos[k], Causal.NecesidadesEmpresa, conAviso, false, false, demora);
                    masa[e] -= contratos[k].SueldoBase;
                }
            }
        }

        private static void Decidir(Sociedad s, bool[] decidido, Contrato c, Causal causal, bool conAviso,
            bool injustificado, bool sinMotivo, int demora)
        {
            if (decidido[c.Id]) return;
            decidido[c.Id] = true;
            s.TerminosDecididos.Add(new DecisionTermino
            {
                ContratoId = c.Id, Causal = causal, ConAvisoPrevio = conAviso, DeclaradoInjustificado = injustificado,
                SinMotivoPlausible = sinMotivo, DiasHabilesHastaOtorgar = demora
            });
        }
    }

    /// <summary>
    /// Reajuste anual: cada 1 de enero los sueldos, el nivel de sueldos que ofrece cada
    /// empresa y el ingreso mínimo suben según la inflación de los últimos doce meses.
    /// Es conducta y política, no una regla del Código del Trabajo: la ley no obliga a
    /// reajustar los sueldos del sector privado, y el ingreso mínimo se fija por ley cada vez.
    /// La productividad no cambia con el reajuste.
    /// </summary>
    public sealed class PaqueteReajusteAnual : PaqueteReglas
    {
        public override string Id => "conducta.reajuste-anual";
        public override Capa Capa => Capa.Conducta;
        public override string Fuente => "modelo";
        public override string[] Lee => new[] { "meses.indicePrecios", "contratos", "reajusteSueldosPorCien", "reajusteIngresoMinimoPorCien" };
        public override string[] Produce => new[] { "contratos.sueldo", "empresas.nivelSueldo", "ingresoMinimo" };

        public override void Ejecutar(EstadoMundo estado)
        {
            Fecha hoy = estado.Fecha;
            if (estado.Tick == 0 || hoy.Mes != 1 || hoy.Dia != 1) return;
            Sociedad s = estado.Sociedad;
            ParametrosEscenario p = estado.Escenario.Parametros;
            IReadOnlyList<EstadisticasMes> meses = s.Meses;
            if (meses.Count == 0) return;
            long ahora = meses[meses.Count - 1].IndicePrecios;
            long antes = meses.Count > 12 ? meses[meses.Count - 13].IndicePrecios : 1000;
            long inflacionPorMil = (ahora - antes) * 1000 / antes;
            if (inflacionPorMil <= 0) return; // los sueldos no bajan
            estado.Registro.Registrar(TiposEvento.ReajusteAnual, "", inflacionPorMil);

            long sueldosPorCienMil = inflacionPorMil * p.ReajusteSueldosPorCien; // tanto por cien mil
            if (sueldosPorCienMil > 0)
            {
                for (int i = 0; i < s.ListaHabitantes.Count; i++)
                {
                    Contrato c = s.ContratoDe(s.ListaHabitantes[i]);
                    if (c == null) continue;
                    c.SueldoBase += c.SueldoBase * sueldosPorCienMil / 100000;
                    s.Anotar(c.HabitanteId, estado.Tick, TipoHito.SueldoReajustado, c.Id, c.SueldoBase);
                }
                for (int e = 0; e < s.ListaEmpresas.Count; e++)
                    s.ListaEmpresas[e].NivelSueldo += s.ListaEmpresas[e].NivelSueldo * sueldosPorCienMil / 100000;
            }
            long minimo = p.IngresoMinimo + p.IngresoMinimo * inflacionPorMil * p.ReajusteIngresoMinimoPorCien / 100000;
            if (minimo != p.IngresoMinimo)
            {
                p.IngresoMinimo = minimo;
                estado.Registro.Registrar(TiposEvento.IngresoMinimo, "reajuste", minimo);
            }
        }
    }
}
