namespace Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;

/// <summary>Um valor do PDF. Dois valores são iguais quando significam o mesmo, ainda que escritos de modo diferente.</summary>
public abstract record ValorDoPdf
{
    public sealed record Nulo : ValorDoPdf;

    public sealed record Booleano(bool Valor) : ValorDoPdf;

    public sealed record Numero(decimal Valor) : ValorDoPdf
    {
        /// <summary>Diz se foi escrito como inteiro. Não entra na comparação, que é só do valor.</summary>
        public bool EscritoSemPonto { get; init; }

        public bool Equals(Numero? other) => other is not null && Valor == other.Valor;

        public override int GetHashCode() => Valor.GetHashCode();
    }

    /// <param name="Valor">O nome sem a barra, com cada byte decodificado em um caractere.</param>
    public sealed record Nome(string Valor) : ValorDoPdf;

    public sealed record Referencia(int NumeroDoObjeto, int Geracao) : ValorDoPdf;

    /// <param name="Bytes">O texto decodificado, escrito entre parênteses ou em hexadecimal.</param>
    public sealed record Texto(ReadOnlyMemory<byte> Bytes) : ValorDoPdf
    {
        /// <summary>
        /// Onde está no arquivo o texto escrito em hexadecimal: a posição do <c>&lt;</c> e a seguinte ao <c>&gt;</c>. Nula nas
        /// outras escritas. Não entra na comparação, que é só dos bytes.
        /// </summary>
        public (int Inicio, int Fim)? PosicaoEmHexadecimal { get; init; }

        public bool Equals(Texto? other) => other is not null && Bytes.Span.SequenceEqual(other.Bytes.Span);

        public override int GetHashCode() => ResumoDosBytes(Bytes);
    }

    public sealed record Lista(IReadOnlyList<ValorDoPdf> Itens) : ValorDoPdf
    {
        public bool Equals(Lista? other) => other is not null && Itens.SequenceEqual(other.Itens);

        public override int GetHashCode() => Itens.Aggregate(Itens.Count, HashCode.Combine);

        /// <summary>A mesma lista com mais um item no fim.</summary>
        public Lista Com(ValorDoPdf item) => new([.. Itens, item]);
    }

    public sealed record Dicionario(IReadOnlyDictionary<string, ValorDoPdf> Valores) : ValorDoPdf
    {
        /// <summary>O valor da chave, de qualquer tipo, ou nulo quando ela não existe.</summary>
        public ValorDoPdf? this[string chave] => Valores.GetValueOrDefault(chave);

        /// <exception cref="FormatException">Quando o texto não é um dicionário do PDF.</exception>
        internal static Dicionario De(ReadOnlySpan<byte> escrito) =>
            ComoTipo<Dicionario>(new LeitorDeValoresDoPdf(escrito.ToArray(), 0).LerValor());

        public bool Equals(Dicionario? other) =>
            other is not null
            && Valores.Count == other.Valores.Count
            && Valores.All(par => other.Valores.TryGetValue(par.Key, out ValorDoPdf? valor) && par.Value.Equals(valor));

        public override int GetHashCode() =>
            Valores.Aggregate(Valores.Count, static (resumo, par) => resumo ^ HashCode.Combine(par.Key, par.Value));

        /// <summary>O mesmo dicionário sem a chave, tenha ele a chave ou não.</summary>
        public Dicionario Sem(string chave) => new(Valores.Where(par => par.Key != chave).ToDictionary(StringComparer.Ordinal));

        internal bool TemOsValoresDe(Dicionario outro) => outro.Valores.All(par => par.Value == this[par.Key]);

        /// <summary>O valor da chave, ou nulo quando ela não existe.</summary>
        /// <exception cref="FormatException">Quando o valor é de outro tipo.</exception>
        public T? Facultativo<T>(string chave)
            where T : ValorDoPdf =>
            Valores.TryGetValue(chave, out ValorDoPdf? valor) ? ComoTipo<T>(valor) : null;

        /// <exception cref="FormatException">Quando a chave não existe ou o valor é de outro tipo.</exception>
        public T Obrigatorio<T>(string chave)
            where T : ValorDoPdf => ComoTipo<T>(Valores.GetValueOrDefault(chave));

        /// <exception cref="FormatException">Quando a chave não existe ou não traz um inteiro a partir de zero.</exception>
        public int InteiroObrigatorio(string chave) => ComoInteiro(Obrigatorio<Numero>(chave));

        /// <exception cref="FormatException">Quando a chave não existe ou não traz só inteiros a partir de zero.</exception>
        public int[] InteirosObrigatorios(string chave) =>
            [.. Obrigatorio<Lista>(chave).Itens.Select(static item => ComoInteiro(ComoTipo<Numero>(item)))];

        private static T ComoTipo<T>(ValorDoPdf? valor)
            where T : ValorDoPdf => valor as T ?? throw new FormatException("O valor falta ou é de outro tipo.");

        private static int ComoInteiro(Numero numero) =>
            numero is { EscritoSemPonto: true, Valor: >= 0 and <= int.MaxValue }
                ? (int)numero.Valor
                : throw new FormatException("O número não é um inteiro a partir de zero.");
    }

    /// <param name="Dados">O dicionário que descreve o conteúdo.</param>
    /// <param name="Conteudo">Os bytes como estão no arquivo, sem descompactar.</param>
    public sealed record StreamDoPdf(Dicionario Dados, ReadOnlyMemory<byte> Conteudo) : ValorDoPdf
    {
        public bool Equals(StreamDoPdf? other) =>
            other is not null && Dados.Equals(other.Dados) && Conteudo.Span.SequenceEqual(other.Conteudo.Span);

        public override int GetHashCode() => HashCode.Combine(Dados, ResumoDosBytes(Conteudo));

        public bool EDoTipo(string tipo) => Dados["Type"] == new Nome(tipo);
    }

    private static int ResumoDosBytes(ReadOnlyMemory<byte> bytes)
    {
        HashCode resumo = default;
        resumo.AddBytes(bytes.Span);

        return resumo.ToHashCode();
    }
}
