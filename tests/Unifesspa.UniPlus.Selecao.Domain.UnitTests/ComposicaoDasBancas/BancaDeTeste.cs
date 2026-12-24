namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Uma banca com designações e substituições registradas, com as datas contadas em dias.</summary>
internal sealed class BancaDeTeste(Guid? id = null)
{
    private static readonly DateTimeOffset Inicio = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly PessoaDaBanca Autora = new("emissor", "autora");
    private readonly List<DesignacaoNaBanca> _designacoes = [];
    private readonly List<SubstituicaoNaBanca> _substituicoes = [];
    private readonly Dictionary<string, string> _nomes = [];

    internal Guid Id { get; } = id ?? Guid.CreateVersion7();

    internal static DateTimeOffset Dia(int dia) => Inicio.AddDays(dia);

    /// <summary>Dá nome à conta nas designações criadas depois; a conta sem nome dado fica sem ele.</summary>
    internal void Nomear(string conta, string nome) => _nomes[conta] = nome;

    internal DesignacaoNaBanca Titular(string conta, FuncaoNaBanca funcao = FuncaoNaBanca.Integrante, int designadaNoDia = 0, int? de = null, int? ate = null)
    {
        DesignacaoNaBanca designacao = EmMontagem(conta, TitularidadeNaBanca.Titular, funcao, (de ?? designadaNoDia, ate));
        designacao.Designar(Guid.CreateVersion7(), Guid.CreateVersion7(), Autora, Dia(designadaNoDia));
        return designacao;
    }

    internal DesignacaoNaBanca Suplente(string conta)
    {
        DesignacaoNaBanca designacao = EmMontagem(conta, TitularidadeNaBanca.Suplente, FuncaoNaBanca.Integrante, (0, null));
        designacao.Designar(Guid.CreateVersion7(), Guid.CreateVersion7(), Autora, Dia(0));
        return designacao;
    }

    internal DesignacaoNaBanca TitularEmMontagem(string conta) =>
        EmMontagem(conta, TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, (0, null));

    internal SubstituicaoNaBanca Substituir(
        DesignacaoNaBanca substituida, DesignacaoNaBanca substituta, int de, int ate, int? registradaNoDia = null)
    {
        SubstituicaoNaBanca substituicao = SubstituicaoNaBanca.Criar(Id, substituida.Id, substituta.Id,
            PeriodoDaSubstituicao.Criar(Dia(de), Dia(ate)), Autora, TextoSensivelCifrado.Reidratar([1]), Dia(registradaNoDia ?? de));
        _substituicoes.Add(substituicao);
        return substituicao;
    }

    internal void AnteciparFim(SubstituicaoNaBanca substituicao, int dia)
    {
        if (Composicao.AnteciparFimDaSubstituicao(substituicao.Id, Dia(dia)).IsFailure)
        {
            throw new InvalidOperationException("A antecipação do fim foi recusada.");
        }
    }

    internal void Revogar(DesignacaoNaBanca designacao, int dia)
    {
        if (Composicao.Revogar(designacao.Id, Autora, Dia(dia)).IsFailure) { throw new InvalidOperationException("A revogação foi recusada."); }
    }

    internal LugaresDaBanca LugaresNoDia(int dia) => LugaresDaBanca.Em(Composicao, Dia(dia));

    internal ComposicaoDaBanca Composicao => new(Id, _designacoes, _substituicoes);

    private DesignacaoNaBanca EmMontagem(string conta, TitularidadeNaBanca titularidade, FuncaoNaBanca funcao, (int De, int? Ate) dias)
    {
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(Id, new("emissor", conta, _nomes.GetValueOrDefault(conta)), titularidade, funcao,
            Dia(dias.De), dias.Ate is { } ate ? Dia(ate) : null);
        _designacoes.Add(designacao);
        return designacao;
    }
}
