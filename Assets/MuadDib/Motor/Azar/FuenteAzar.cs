namespace MuadDib.Motor.Azar
{
    /// <summary>
    /// Origen de todo el azar de una corrida. No tiene estado mutable: cada flujo se
    /// deriva de (semilla, dominio, entidad, tick).
    ///
    /// Consecuencias buscadas:
    /// * El azar de un habitante no depende de cuántos otros habitantes se procesaron
    ///   antes ni de en qué orden, así que dos escenarios con la misma semilla solo
    ///   divergen donde las reglas divergen (comparación base vs. alternativo).
    /// * No hay estado de PRNG que guardar en un snapshot.
    /// * Se puede simular en detalle solo una parte de la población sin alterar el
    ///   azar del resto.
    /// </summary>
    public readonly struct FuenteAzar
    {
        public ulong Semilla { get; }

        public FuenteAzar(ulong semilla)
        {
            Semilla = semilla;
        }

        /// <summary>
        /// Flujo independiente para una decisión. <paramref name="dominio"/> identifica
        /// al modelo que pide azar (ver <see cref="DominioAzar.De"/>), <paramref name="entidad"/>
        /// al sujeto (habitante, empresa) y <paramref name="tick"/> al día.
        /// </summary>
        public Pcg32 Flujo(ulong dominio, ulong entidad, ulong tick)
        {
            ulong h = Mezclar(Semilla);
            h = Mezclar(h ^ dominio);
            h = Mezclar(h ^ entidad);
            h = Mezclar(h ^ tick);
            return new Pcg32(h, Mezclar(h ^ 0xD6E8FEB86659FD93UL));
        }

        /// <summary>Finalizador de SplitMix64.</summary>
        private static ulong Mezclar(ulong z)
        {
            unchecked
            {
                z += 0x9E3779B97F4A7C15UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }
    }

    /// <summary>Identificadores estables de dominio de azar.</summary>
    public static class DominioAzar
    {
        /// <summary>
        /// Hash FNV-1a de 64 bits del nombre. No se usa string.GetHashCode porque
        /// cambia entre procesos y rompería el determinismo.
        /// </summary>
        public static ulong De(string nombre)
        {
            unchecked
            {
                ulong h = 14695981039346656037UL;
                for (int i = 0; i < nombre.Length; i++)
                {
                    h ^= nombre[i];
                    h *= 1099511628211UL;
                }
                return h;
            }
        }
    }
}
