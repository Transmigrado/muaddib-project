using System.Collections.Generic;
using MuadDib.Motor.Azar;
using MuadDib.Motor.Dominio;
using MuadDib.Motor.Nucleo;
using MuadDib.Motor.Paquetes;
using MuadDib.Motor.Reglas;
using MuadDib.Motor.Tiempo;

namespace MuadDib.Motor.Escenarios
{
    /// <summary>
    /// Crea el pueblo inicial: habitantes, empresas, contratos con antigüedad y la
    /// dotación de dinero. Es un generador sintético provisional; más adelante la
    /// población saldrá del Censo y la Casen, sin cambiar lo demás.
    /// </summary>
    public static class GeneradorPueblo
    {
        private static readonly ulong DominioEmpresas = DominioAzar.De("generador.empresas");
        private static readonly ulong DominioHabitantes = DominioAzar.De("generador.habitantes");
        private static readonly ulong DominioDotacion = DominioAzar.De("generador.dotacion");
        private static readonly ulong DominioIdentidad = DominioAzar.De("generador.identidad");
        private static readonly ulong DominioDuenos = DominioAzar.De("generador.duenos");

        // Nombres y apellidos frecuentes, combinados al azar: no corresponden a personas reales.
        private static readonly string[] Nombres =
        {
            "Camila", "Valentina", "Javiera", "Constanza", "Francisca", "Catalina", "Daniela", "Carolina", "Paula", "Fernanda",
            "María José", "Macarena", "Claudia", "Marcela", "Patricia", "Rosa", "Gloria", "Verónica", "Antonia", "Isidora",
            "Matías", "Sebastián", "Benjamín", "Nicolás", "Felipe", "Cristóbal", "Diego", "Ignacio", "Tomás", "Vicente",
            "José", "Juan", "Luis", "Carlos", "Jorge", "Pedro", "Rodrigo", "Marcelo", "Héctor", "Manuel"
        };
        private static readonly string[] Apellidos =
        {
            "González", "Muñoz", "Rojas", "Díaz", "Pérez", "Soto", "Contreras", "Silva", "Martínez", "Sepúlveda",
            "Morales", "Rodríguez", "López", "Fuentes", "Hernández", "Torres", "Araya", "Flores", "Espinoza", "Valenzuela",
            "Castillo", "Tapia", "Reyes", "Gutiérrez", "Castro", "Pizarro", "Álvarez", "Vásquez", "Sánchez", "Fernández",
            "Ramírez", "Carrasco", "Gómez", "Cortés", "Herrera", "Núñez", "Jara", "Vergara", "Rivera", "Figueroa"
        };
        private static readonly string[] Rubros =
        {
            "Panadería", "Ferretería", "Almacén", "Farmacia", "Café", "Librería", "Constructora", "Taller mecánico", "Imprenta",
            "Transportes", "Restaurante", "Lavandería", "Botillería", "Verdulería", "Estudio contable", "Clínica dental",
            "Bazar", "Mueblería", "Óptica", "Veterinaria"
        };

        public static void Poblar(EstadoMundo estado)
        {
            Sociedad s = estado.Sociedad;
            ParametrosEscenario p = estado.Escenario.Parametros;
            Fecha inicio = estado.FechaInicio;
            s.JornadaMaximaVigente = Legal.Jornada.JornadaMaximaSemanal(inicio);

            s.CuentaFisco = estado.Libro.AbrirCuenta();
            s.CuentaPrevision = estado.Libro.AbrirCuenta();

            for (int i = 0; i < p.Empresas; i++)
            {
                Pcg32 azar = estado.Azar.Flujo(DominioEmpresas, (ulong)i, 0);
                Pcg32 identidad = estado.Azar.Flujo(DominioIdentidad, (ulong)(1000000 + i), 0);
                s.ListaEmpresas.Add(new Empresa
                {
                    Id = i, Cuenta = estado.Libro.AbrirCuenta(),
                    Nombre = Rubros[i % Rubros.Length] + " " + Apellidos[identidad.Entero(Apellidos.Length)],
                    PlantaObjetivo = (int)azar.Rango(8, 2L * p.Habitantes / p.Empresas - 12),
                    NivelSueldo = azar.Rango(550, 1100) * 1000
                });
            }
            for (int i = 0; i < p.Habitantes; i++)
            {
                Pcg32 azar = estado.Azar.Flujo(DominioHabitantes, (ulong)i, 0);
                // La identidad usa un flujo aparte: agregarla no cambia el resto de la historia.
                Pcg32 identidad = estado.Azar.Flujo(DominioIdentidad, (ulong)i, 0);
                string nombre = Nombres[identidad.Entero(Nombres.Length)] + " " + Apellidos[identidad.Entero(Apellidos.Length)] +
                                " " + Apellidos[identidad.Entero(Apellidos.Length)];
                Fecha nacimiento = inicio.SumarMeses(-12 * (int)identidad.Rango(18, 62)).SumarDias(-identidad.Entero(365));
                s.ListaHabitantes.Add(new Habitante
                {
                    Id = i, Nombre = nombre, FechaNacimiento = nacimiento, Cuenta = estado.Libro.AbrirCuenta(),
                    Profesional = azar.Ocurre(250, 1000)
                });
                s.HitosPorHabitante.Add(new List<Hito>());
            }

            GeneradorMapa.Trazar(estado);

            // Dotación inicial: cada empresa parte con cerca del 80 % de su planta, con
            // antigüedades de hasta 20 años para que existan indemnizaciones con tope.
            var sinTrabajo = new List<int>();
            for (int i = 0; i < p.Habitantes; i++) sinTrabajo.Add(i);
            Fecha primerDia = inicio.PrimerDiaDelMes;
            for (int e = 0; e < s.ListaEmpresas.Count; e++)
            {
                Empresa empresa = s.ListaEmpresas[e];
                Pcg32 azar = estado.Azar.Flujo(DominioDotacion, (ulong)e, 0);
                int dotacion = empresa.PlantaObjetivo * 92 / 100;
                for (int k = 0; k < dotacion && sinTrabajo.Count > 0; k++)
                {
                    int posicion = azar.Entero(sinTrabajo.Count);
                    Habitante h = s.ListaHabitantes[sinTrabajo[posicion]];
                    sinTrabajo.RemoveAt(posicion);
                    Contrato c = Ofertas.Proponer(estado, empresa, h, ref azar);
                    long a = azar.Rango(0, 240);
                    long b = azar.Rango(0, 240);
                    int antiguedad = (int)(a < b ? a : b);
                    if (c.Tipo == TipoContrato.PlazoFijo && antiguedad >= c.MesesPlazo)
                        c.Tipo = TipoContrato.Indefinido; // un plazo ya vencido con el trabajador en funciones es indefinido
                    Fecha ingreso = primerDia.SumarMeses(-antiguedad);
                    Ofertas.Celebrar(estado, c, ingreso);
                    // Nadie empezó a trabajar antes de los 18 años.
                    if (h.FechaNacimiento.SumarMeses(12 * 18) > ingreso) h.FechaNacimiento = ingreso.SumarMeses(-12 * 18);
                }
            }
            s.ContratosContados = s.ListaContratos.Count;

            // Cada empresa parte vendiendo lo que produce, al precio de referencia y con medio mes en bodega.
            var produccion = new long[s.ListaEmpresas.Count];
            for (int i = 0; i < s.ListaContratos.Count; i++)
            {
                Contrato c = s.ListaContratos[i];
                produccion[c.EmpresaId] += c.UnidadesPorMilHoras * c.JornadaSemanal * p.SemanasEfectivasAlAnio / 12 / 1000;
            }
            var duenos = new List<int>();
            for (int i = 0; i < p.Habitantes; i++) duenos.Add(i);
            Pcg32 azarDuenos = estado.Azar.Flujo(DominioDuenos, 0, 0);
            for (int e = 0; e < s.ListaEmpresas.Count; e++)
            {
                Empresa empresa = s.ListaEmpresas[e];
                empresa.Precio = p.PrecioReferencia;
                empresa.CostoUnitario = p.PrecioReferencia * 100 / (100 + p.MargenInicialPorCien);
                empresa.ProduccionMesAnterior = produccion[e];
                empresa.VentasMesAnterior = produccion[e];
                empresa.VentasTendencia = produccion[e];
                empresa.Inventario = produccion[e] / 2;
                if (duenos.Count == 0) continue;
                int posicion = azarDuenos.Entero(duenos.Count);
                empresa.DuenoId = duenos[posicion];
                s.ListaHabitantes[duenos[posicion]].EmpresaPropiaId = e;
                duenos.RemoveAt(posicion);
            }

            // Dinero: es la única emisión de toda la corrida.
            s.CalcularDotaciones(out long[] masa, out int[] _);
            for (int e = 0; e < s.ListaEmpresas.Count; e++)
                estado.Libro.Emitir(s.ListaEmpresas[e].Cuenta, 5 * masa[e] + 20000000, "capital inicial");
            for (int i = 0; i < s.ListaHabitantes.Count; i++)
            {
                Habitante h = s.ListaHabitantes[i];
                Contrato c = s.ContratoDe(h);
                // Cerca de mes y medio de ingresos: el saldo con que el gasto semanal iguala al ingreso.
                long ingreso = c != null ? c.SueldoBase : p.IngresoMinimo * p.PrestacionCesantiaPorCien / 100;
                h.SueldoInicial = c != null ? c.SueldoBase : 0;
                h.JornadaParcialInicial = c != null && !c.JornadaCompleta;
                estado.Libro.Emitir(h.Cuenta, ingreso * 16 / 10, "ahorros iniciales");
            }
            // La dotación que cada empresa busca parte siendo la que tiene: de ahí en adelante la mueve la demanda.
            s.CalcularDotaciones(out long[] _, out int[] dotaciones);
            long masaTotal = 0;
            for (int e = 0; e < s.ListaEmpresas.Count; e++)
            {
                s.ListaEmpresas[e].PlantaObjetivo = dotaciones[e];
                masaTotal += masa[e];
            }
            // La previsión parte con las cotizaciones de un mes, para gastar desde el primer día.
            estado.Libro.Emitir(s.CuentaPrevision, masaTotal * 125 / 100 * p.CotizacionPorMil / 1000, "fondo inicial de la previsión");
        }
    }
}
