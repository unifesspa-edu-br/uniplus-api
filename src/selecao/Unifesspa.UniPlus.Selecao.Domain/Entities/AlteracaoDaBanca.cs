namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A mudança de um dado do cadastro da banca: quem a fez, quando, e o valor de antes e de depois. Nunca se altera nem se apaga.</summary>
public sealed class AlteracaoDaBanca : IForensicEntity
{
    private AlteracaoDaBanca() { }

    public Guid Id { get; private init; }

    public Guid BancaId { get; private init; }

    public DadoDaBanca Dado { get; private init; }

    /// <summary>O valor de antes; nulo quando o dado não estava informado.</summary>
    public string? ValorAnterior { get; private init; }

    /// <summary>O valor de depois; nulo quando a unidade retirou o dado.</summary>
    public string? ValorNovo { get; private init; }

    public string FeitaPorEmissor { get; private init; } = null!;

    public string FeitaPorContaId { get; private init; } = null!;

    /// <summary>O nome de quem fez a mudança, naquele momento.</summary>
    public string? FeitaPorNome { get; private init; }

    public DateTimeOffset FeitaEm { get; private init; }

    /// <exception cref="ArgumentException">Falta a banca ou o instante, o dado não existe ou o valor não mudou.</exception>
    public static AlteracaoDaBanca Registrar(Guid bancaId, ValorAlterado alterado, PessoaDaBanca autora, DateTimeOffset instante)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(bancaId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(alterado);
        ArgumentNullException.ThrowIfNull(autora);
        ArgumentOutOfRangeException.ThrowIfEqual(instante, default);
        if (!Enum.IsDefined(alterado.Dado) || !alterado.Mudou)
        {
            throw new ArgumentException("A mudança deve ser de um dado conhecido e ter valor diferente do anterior.", nameof(alterado));
        }

        return new(alterado, autora) { Id = Guid.CreateVersion7(), BancaId = bancaId, FeitaEm = JanelaDeTempo.EmUtc(instante)!.Value };
    }

    private AlteracaoDaBanca(ValorAlterado alterado, PessoaDaBanca autora)
    {
        Dado = alterado.Dado;
        ValorAnterior = alterado.Anterior;
        ValorNovo = alterado.Novo;
        FeitaPorEmissor = autora.Emissor;
        FeitaPorContaId = autora.ContaId;
        FeitaPorNome = autora.Nome;
    }
}
