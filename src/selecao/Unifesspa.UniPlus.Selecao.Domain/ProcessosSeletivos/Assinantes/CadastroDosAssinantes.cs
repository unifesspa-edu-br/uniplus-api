namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;

using System.Collections.Frozen;

/// <summary>Dados do cadastro de assinantes usados na conferência da configuração.</summary>
public sealed record CadastroDosAssinantes
{
    private CadastroDosAssinantes(
        IReadOnlyDictionary<string, PessoaDoCadastroDeAssinantes> pessoas, EstruturaDasUnidadesAtivas estrutura,
        IReadOnlySet<Guid> fasesConferidas, bool foiLido)
    {
        Pessoas = pessoas;
        Estrutura = estrutura;
        FasesConferidas = fasesConferidas;
        FoiLido = foiLido;
    }

    public override string ToString() => nameof(CadastroDosAssinantes);

    internal static CadastroDosAssinantes NaoLido { get; } = new(
        FrozenDictionary<string, PessoaDoCadastroDeAssinantes>.Empty, new([]), FrozenSet<Guid>.Empty, false);

    internal IReadOnlyDictionary<string, PessoaDoCadastroDeAssinantes> Pessoas { get; }
    internal EstruturaDasUnidadesAtivas Estrutura { get; }
    internal IReadOnlySet<Guid> FasesConferidas { get; }
    internal bool FoiLido { get; }

    internal static CadastroDosAssinantes Lido(
        IReadOnlyDictionary<string, PessoaDoCadastroDeAssinantes> pessoas, EstruturaDasUnidadesAtivas estrutura,
        IReadOnlySet<Guid> fasesConferidas)
    {
        ArgumentNullException.ThrowIfNull(pessoas);
        ArgumentNullException.ThrowIfNull(estrutura);
        ArgumentNullException.ThrowIfNull(fasesConferidas);
        return new(pessoas.ToFrozenDictionary(StringComparer.Ordinal), estrutura, fasesConferidas.ToFrozenSet(), true);
    }
}
