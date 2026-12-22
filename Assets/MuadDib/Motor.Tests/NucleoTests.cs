using System;
using System.IO;
using MuadDib.Motor.Azar;
using MuadDib.Motor.Dinero;
using MuadDib.Motor.Eventos;
using MuadDib.Motor.Nucleo;
using MuadDib.Motor.Tiempo;
using NUnit.Framework;

namespace MuadDib.Motor.Tests
{
    public class Pcg32Tests
    {
        [Test]
        public void CoincideConElVectorDeReferenciaDePcg()
        {
            // Salida de pcg32-demo (pcg-c-basic) con semilla 42 y flujo 54.
            var rng = new Pcg32(42UL, 54UL);
            uint[] esperado = { 0xa15c02b7, 0x7b47f409, 0xba1d3330, 0x83d2f293, 0xbfa4784b, 0xcbed606e };
            for (int i = 0; i < esperado.Length; i++)
                Assert.AreEqual(esperado[i], rng.SiguienteUInt32(), "extracción " + i);
        }

        [Test]
        public void AcotadoYRangoRespetanSusLimites()
        {
            var rng = new Pcg32(7UL, 1UL);
            for (int i = 0; i < 10000; i++)
            {
                Assert.Less(rng.Entero(6), 6);
                long r = rng.Rango(-3, 3);
                Assert.GreaterOrEqual(r, -3);
                Assert.LessOrEqual(r, 3);
            }
        }

        [Test]
        public void RangoCubreTodosLosValores()
        {
            var rng = new Pcg32(7UL, 1UL);
            var vistos = new bool[7];
            for (int i = 0; i < 1000; i++) vistos[rng.Rango(-3, 3) + 3] = true;
            CollectionAssert.DoesNotContain(vistos, false);
        }

        [Test]
        public void OcurreEnLosExtremos()
        {
            var rng = new Pcg32(1UL, 1UL);
            for (int i = 0; i < 1000; i++)
            {
                Assert.IsFalse(rng.Ocurre(0, 10));
                Assert.IsTrue(rng.Ocurre(10, 10));
            }
        }

        [Test]
        public void OcurreSeAcercaALaProbabilidadPedida()
        {
            var rng = new Pcg32(2028UL, 3UL);
            int veces = 0;
            for (int i = 0; i < 100000; i++) if (rng.Ocurre(1, 4)) veces++;
            Assert.That(veces, Is.InRange(24000, 26000));
        }
    }

    public class FuenteAzarTests
    {
        [Test]
        public void LaMismaClaveDaElMismoFlujo()
        {
            var a = new FuenteAzar(99UL).Flujo(1UL, 2UL, 3UL);
            var b = new FuenteAzar(99UL).Flujo(1UL, 2UL, 3UL);
            for (int i = 0; i < 100; i++) Assert.AreEqual(a.SiguienteUInt32(), b.SiguienteUInt32());
        }

        [Test]
        public void CadaComponenteDeLaClaveCambiaElFlujo()
        {
            ulong Primero(ulong semilla, ulong dominio, ulong entidad, ulong tick)
            {
                var f = new FuenteAzar(semilla).Flujo(dominio, entidad, tick);
                return f.SiguienteUInt64();
            }

            ulong baseline = Primero(99UL, 1UL, 2UL, 3UL);
            Assert.AreNotEqual(baseline, Primero(98UL, 1UL, 2UL, 3UL));
            Assert.AreNotEqual(baseline, Primero(99UL, 2UL, 2UL, 3UL));
            Assert.AreNotEqual(baseline, Primero(99UL, 1UL, 3UL, 3UL));
            Assert.AreNotEqual(baseline, Primero(99UL, 1UL, 2UL, 4UL));
            // Intercambiar componentes no debe colisionar.
            Assert.AreNotEqual(Primero(99UL, 2UL, 1UL, 3UL), Primero(99UL, 1UL, 2UL, 3UL));
        }

        [Test]
        public void DominioEsEstableEntreProcesos()
        {
            // FNV-1a de 64 bits de "a": valor publicado del algoritmo.
            Assert.AreEqual(0xaf63dc4c8601ec8cUL, DominioAzar.De("a"));
            Assert.AreNotEqual(DominioAzar.De("despidos"), DominioAzar.De("contrataciones"));
        }
    }

    public class FechaTests
    {
        [Test]
        public void DiaAbsolutoDeFechasConocidas()
        {
            Assert.AreEqual(0, new Fecha(1970, 1, 1).DiaAbsoluto);
            Assert.AreEqual(11017, new Fecha(2000, 3, 1).DiaAbsoluto);
            Assert.AreEqual(new Fecha(2000, 3, 1), Fecha.DesdeDiaAbsoluto(11017));
        }

        [Test]
        public void IdaYVueltaDiaPorDiaDuranteCuatroAnios()
        {
            var fecha = new Fecha(2028, 1, 1);
            int inicio = fecha.DiaAbsoluto;
            Fecha anterior = fecha;
            for (int i = 1; i <= 1461; i++)
            {
                Fecha actual = Fecha.DesdeDiaAbsoluto(inicio + i);
                Assert.AreEqual(inicio + i, actual.DiaAbsoluto);
                Assert.IsTrue(actual > anterior);
                anterior = actual;
            }
            // 2028 es bisiesto: 4 años = 1461 días.
            Assert.AreEqual(new Fecha(2032, 1, 1), anterior);
        }

        [Test]
        public void Bisiestos()
        {
            Assert.AreEqual(29, Fecha.DiasDelMes(2028, 2));
            Assert.AreEqual(28, Fecha.DiasDelMes(2027, 2));
            Assert.AreEqual(28, Fecha.DiasDelMes(2100, 2));
            Assert.AreEqual(29, Fecha.DiasDelMes(2000, 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Fecha(2027, 2, 29));
            Assert.AreEqual(new Fecha(2028, 3, 1), new Fecha(2028, 2, 28).SumarDias(2));
        }

        [Test]
        public void ClaveFinDeMesYTexto()
        {
            var f = new Fecha(2028, 2, 29);
            Assert.AreEqual(20280229, f.Clave);
            Assert.IsTrue(f.EsUltimoDiaDelMes);
            Assert.IsFalse(f.EsPrimerDiaDelMes);
            Assert.IsTrue(f.SumarDias(1).EsPrimerDiaDelMes);
            Assert.AreEqual("2028-02-29", f.ToString());
        }
    }

    public class LibroMayorTests
    {
        [Test]
        public void TransferirConservaElDinero()
        {
            var registro = new RegistroEventos();
            var libro = new LibroMayor(registro);
            int empresa = libro.AbrirCuenta();
            int habitante = libro.AbrirCuenta();
            libro.Emitir(empresa, 1000000, "capital inicial");
            libro.Transferir(empresa, habitante, 250000, "sueldo");

            Assert.AreEqual(750000, libro.Saldo(empresa));
            Assert.AreEqual(250000, libro.Saldo(habitante));
            Assert.AreEqual(1000000, libro.TotalEmitido);
            Assert.AreEqual(1000000, libro.SumaDeSaldos());
            libro.VerificarConservacion();
            Assert.AreEqual(2, registro.Cantidad);
            Assert.AreEqual("1\t0\tdinero.transferencia\t0,1,250000\tsueldo", registro.Eventos[1].ALinea());
        }

        [Test]
        public void RechazaOperacionesInvalidasSinAlterarElEstado()
        {
            var registro = new RegistroEventos();
            var libro = new LibroMayor(registro);
            int a = libro.AbrirCuenta();
            int b = libro.AbrirCuenta();
            libro.Emitir(a, 100, "inicial");
            ulong huella = registro.Huella;

            Assert.IsFalse(libro.PuedePagar(a, 101));
            Assert.IsTrue(libro.PuedePagar(a, 100));
            Assert.Throws<InvalidOperationException>(() => libro.Transferir(a, b, 101, "sin fondos"));
            Assert.Throws<ArgumentOutOfRangeException>(() => libro.Transferir(a, b, 0, "cero"));
            Assert.Throws<ArgumentOutOfRangeException>(() => libro.Transferir(a, b, -5, "negativo"));
            Assert.Throws<ArgumentException>(() => libro.Transferir(a, a, 10, "a sí mismo"));
            Assert.Throws<ArgumentOutOfRangeException>(() => libro.Emitir(a, 0, "cero"));

            Assert.AreEqual(100, libro.Saldo(a));
            Assert.AreEqual(0, libro.Saldo(b));
            Assert.AreEqual(huella, registro.Huella);
            libro.VerificarConservacion();
        }
    }

    public class RegistroEventosTests
    {
        [Test]
        public void LaHuellaDependeDelContenidoYDelOrden()
        {
            var a = new RegistroEventos();
            var b = new RegistroEventos();
            var c = new RegistroEventos();
            a.Registrar("x", "uno", 1, 2);
            a.Registrar("y", "dos", 3);
            b.Registrar("x", "uno", 1, 2);
            b.Registrar("y", "dos", 3);
            c.Registrar("y", "dos", 3);
            c.Registrar("x", "uno", 1, 2);

            Assert.AreEqual(a.Huella, b.Huella);
            Assert.AreNotEqual(a.Huella, c.Huella);
        }

        [Test]
        public void NoAdmiteSeparadoresEnLosCampos()
        {
            var registro = new RegistroEventos();
            Assert.Throws<ArgumentException>(() => registro.Registrar("tipo", "con\ttabulador"));
            Assert.Throws<ArgumentException>(() => registro.Registrar("tipo", "con\nsalto"));
            Assert.Throws<ArgumentException>(() => registro.Registrar("", "sin tipo"));
            Assert.AreEqual(0, registro.Cantidad);
        }

        [Test]
        public void LosDatosDelEventoNoCambianSiElLlamadorReutilizaSuArreglo()
        {
            var registro = new RegistroEventos();
            var datos = new long[] { 1, 2 };
            Evento evento = registro.Registrar("x", "", datos);
            datos[0] = 99;
            Assert.AreEqual(1, evento.Datos[0]);
        }
    }

    public class SimulacionTests
    {
        /// <summary>Sistema de prueba: cada día, algunas cuentas pagan un monto al azar a otra.</summary>
        private sealed class PagosAlAzar : ISistema
        {
            private static readonly ulong DominioPagos = DominioAzar.De("pruebas.pagos");

            public string Nombre => "pruebas.pagos";

            public void Ejecutar(EstadoMundo estado)
            {
                int cuentas = estado.Libro.CantidadCuentas;
                for (int origen = 0; origen < cuentas; origen++)
                {
                    Pcg32 azar = estado.Azar.Flujo(DominioPagos, (ulong)origen, (ulong)estado.Tick);
                    if (!azar.Ocurre(1, 3)) continue;
                    long saldo = estado.Libro.Saldo(origen);
                    if (saldo == 0) continue;
                    int destino = (origen + 1 + azar.Entero(cuentas - 1)) % cuentas;
                    long monto = azar.Rango(1, saldo);
                    estado.Libro.Transferir(origen, destino, monto, "pago de prueba");
                }
            }
        }

        private static Simulacion Crear(ulong semilla)
        {
            var estado = new EstadoMundo(new Fecha(2028, 1, 1), semilla);
            for (int i = 0; i < 50; i++)
            {
                int cuenta = estado.Libro.AbrirCuenta();
                estado.Libro.Emitir(cuenta, 500000 + 1000 * i, "dotación inicial");
            }
            return new Simulacion(estado, new ISistema[] { new PagosAlAzar() });
        }

        private static string Volcar(RegistroEventos registro)
        {
            var salida = new StringWriter();
            registro.EscribirEn(salida);
            return salida.ToString();
        }

        [Test]
        public void MismaSemillaMismaHistoria()
        {
            Simulacion a = Crear(2028UL);
            Simulacion b = Crear(2028UL);
            a.Avanzar(731);
            b.Avanzar(731);

            Assert.AreEqual(a.Estado.Registro.Huella, b.Estado.Registro.Huella);
            Assert.AreEqual(a.Estado.Huella(), b.Estado.Huella());
            Assert.AreEqual(Volcar(a.Estado.Registro), Volcar(b.Estado.Registro));
            Assert.Greater(a.Estado.Registro.Cantidad, 1000, "la corrida debe haber hecho algo");
        }

        [Test]
        public void AvanzarDeAUnoEquivaleAAvanzarEnBloque()
        {
            Simulacion a = Crear(5UL);
            Simulacion b = Crear(5UL);
            a.Avanzar(90);
            for (int i = 0; i < 90; i++) b.Avanzar();
            Assert.AreEqual(a.Estado.Registro.Huella, b.Estado.Registro.Huella);
        }

        [Test]
        public void DistintaSemillaDistintaHistoria()
        {
            Simulacion a = Crear(2028UL);
            Simulacion b = Crear(2029UL);
            a.Avanzar(60);
            b.Avanzar(60);
            Assert.AreNotEqual(a.Estado.Registro.Huella, b.Estado.Registro.Huella);
            Assert.AreNotEqual(a.Estado.Huella(), b.Estado.Huella());
        }

        [Test]
        public void ElDineroSeConservaYElTiempoAvanzaUnDiaPorTick()
        {
            Simulacion sim = Crear(11UL);
            long emitido = sim.Estado.Libro.TotalEmitido;
            sim.Avanzar(731);

            Assert.AreEqual(emitido, sim.Estado.Libro.TotalEmitido);
            Assert.AreEqual(emitido, sim.Estado.Libro.SumaDeSaldos());
            Assert.AreEqual(731, sim.Estado.Tick);
            Assert.AreEqual(new Fecha(2030, 1, 1), sim.Estado.Fecha);
        }

        [Test]
        public void ElRegistroEmpiezaConLosParametrosDeLaCorrida()
        {
            Simulacion sim = Crear(2028UL);
            Evento inicio = sim.Estado.Registro.Eventos[50]; // después de las 50 emisiones de la dotación inicial
            Assert.AreEqual(Simulacion.EventoInicio, inicio.Tipo);
            Assert.AreEqual(20280101, inicio.Datos[0]);
            Assert.AreEqual(2028, inicio.Datos[1]);
            Assert.AreEqual("pruebas.pagos", inicio.Texto);
        }
    }
}
