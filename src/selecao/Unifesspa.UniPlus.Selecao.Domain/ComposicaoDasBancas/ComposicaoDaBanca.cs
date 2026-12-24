namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ComposicaoDaBanca
{
    private readonly DesignacoesDaBanca _designacoes;
    private readonly SubstituicoesDaBanca _substituicoes;

    public Guid BancaId { get; }
    public IReadOnlyList<DesignacaoNaBanca> Designacoes => _designacoes.Itens;
    public IReadOnlyList<SubstituicaoNaBanca> Substituicoes => _substituicoes.Itens;

    public ComposicaoDaBanca(Guid bancaId, IEnumerable<DesignacaoNaBanca> designacoes,
        IEnumerable<SubstituicaoNaBanca> substituicoes)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(bancaId, Guid.Empty);
        BancaId = bancaId;
        _designacoes = new(designacoes);
        _substituicoes = new(substituicoes, _designacoes.Itens, bancaId);
        if (_designacoes.Itens.Any(d => d.BancaId != bancaId) || _substituicoes.Itens.Any(s => s.BancaId != bancaId))
        {
            throw new ArgumentException("As designações e substituições devem pertencer à banca.", nameof(bancaId));
        }
    }

    public IReadOnlyList<FieldError> ConferirInclusao(PessoaDaBanca? pessoa, TitularidadeNaBanca? titularidade,
        FuncaoNaBanca? funcao, DateTimeOffset? inicio, DateTimeOffset? fim) =>
        _designacoes.Conferir(pessoa, titularidade, funcao, inicio, fim);

    public Result<DesignacaoNaBanca> Incluir(PessoaDaBanca pessoa, TitularidadeNaBanca titularidade,
        FuncaoNaBanca funcao, DateTimeOffset inicio, DateTimeOffset? fim) =>
        _designacoes.Incluir(BancaId, pessoa, titularidade, funcao, inicio, fim);

    public Result<DesignacaoNaBanca> Retirar(Guid designacaoId) => _designacoes.Retirar(designacaoId);

    public Result Revogar(Guid designacaoId, PessoaDaBanca autora, DateTimeOffset instante)
    {
        Result resultado = _designacoes.Revogar(designacaoId, autora, instante);
        if (resultado.IsFailure) { return resultado; }
        _substituicoes.EncerrarDaDesignacao(designacaoId, instante);
        return Result.Success();
    }

    internal Result<PeriodoDaSubstituicao> ConferirSubstituicao(Guid substituidaId, Guid substitutaId,
        DateTimeOffset inicio, DateTimeOffset fim, string? motivo, AtuacaoEmBancaParalela.Contexto? atuacoes) =>
        _substituicoes.Conferir(substituidaId, substitutaId, inicio, fim, motivo, atuacoes);

    internal List<FieldError> ConferirSubstituida(Guid id) => _substituicoes.ConferirSubstituida(id);

    internal Result<PeriodoDaSubstituicao> ConferirSubstitutaAvulsa(Guid id, DesignacaoNaBanca substituta,
        (DateTimeOffset Inicio, DateTimeOffset Fim, string? Motivo) pedido, AtuacaoEmBancaParalela.Contexto? atuacoes) =>
        _substituicoes.ConferirSubstitutaAvulsa(id, substituta, pedido, atuacoes);

    public Result<SubstituicaoNaBanca> RegistrarSubstituicao(Guid substituidaId, Guid substitutaId,
        PeriodoDaSubstituicao periodo, PessoaDaBanca autora, TextoSensivelCifrado motivoCifrado, DateTimeOffset instanteDoAto) =>
        _substituicoes.Registrar(substituidaId, substitutaId, periodo, autora, motivoCifrado, instanteDoAto);

    internal IReadOnlyList<DesignacaoNaBanca> EmMontagem => _designacoes.EmMontagem;

    internal IReadOnlyList<DesignacaoNaBanca> ConjuntoEm(DateTimeOffset instante) => _designacoes.Conjunto(instante);

    /// <summary>
    /// Copia para outra banca as pessoas que compõem esta no instante, em montagem ou já designadas, com a mesma função e o mesmo período.
    /// As cópias ficam em montagem: cada banca é confirmada à parte.
    /// </summary>
    internal IReadOnlyList<DesignacaoNaBanca> CopiarPara(Guid outraBancaId, DateTimeOffset instante) =>
        [.. ConjuntoEm(instante).Select(designacao => DesignacaoNaBanca.Criar(outraBancaId, designacao.Pessoa, designacao.Titularidade,
            designacao.FuncaoNaBanca, designacao.VigenteDe, designacao.VigenteAte))];

    /// <summary>
    /// Se a banca pode receber convocados no instante: tem quem atue pelos titulares que o edital exige e, quando exigida, quem
    /// exerça a presidência. O substituto em exercício conta pelo lugar de quem ele substitui; a designação que ainda vai
    /// começar não conta. Sem composição declarada, basta um lugar atendido.
    /// </summary>
    internal bool ProntaParaReceberConvocados(ComposicaoDeclarada? declarada, DateTimeOffset instante)
    {
        LugaresDaBanca lugares = LugaresDaBanca.Em(this, instante);
        bool temPresidencia = lugares.LugarDeQuemExerceAPresidencia is not null;

        // O lugar da presidência está atendido enquanto alguém a exerce, seja a titular, seja o vice em exercício.
        int atendidos = lugares.ComQuemVote.Count(static lugar => lugar.FuncaoDoVoto != FuncaoNaBanca.Presidencia) + (temPresidencia ? 1 : 0);
        return atendidos > 0 && (declarada?.Completa(atendidos, temPresidencia) ?? true);
    }

    /// <summary>
    /// As designações em exercício no instante, com a função que cada uma exerce: a presidência, a vice-presidência e os demais, em ordem
    /// alfabética; quem não tem nome gravado vem por último na função. Quem está em exercício é decidido por quem chama.
    /// </summary>
    internal IReadOnlyList<IntegranteEmExercicio> IntegrantesEmExercicio(IReadOnlyList<DesignacaoNaBanca> emExercicio, DateTimeOffset instante) =>
    [
        .. emExercicio
            .Select(designacao => (designacao.Id, Integrante: new IntegranteEmExercicio(designacao.Pessoa.Nome, FuncaoExercida(designacao, instante))))
            .OrderBy(static item => item.Integrante.Funcao)
            .ThenBy(static item => item.Integrante.Nome is null)
            .ThenBy(static item => OrdemAlfabetica.Chave(item.Integrante.Nome ?? string.Empty), StringComparer.Ordinal)
            .ThenBy(static item => item.Id)
            .Select(static item => item.Integrante),
    ];

    // Quem substitui exerce a função de quem é substituído.
    private FuncaoNaBanca FuncaoExercida(DesignacaoNaBanca designacao, DateTimeOffset instante)
    {
        IEnumerable<Guid> substituidas = Substituicoes.Where(SubstituicaoNaBanca.EmCursoNoInstante(instante).Compile())
            .Where(substituicao => substituicao.DesignacaoSubstitutaId == designacao.Id)
            .Select(static substituicao => substituicao.DesignacaoSubstituidaId);
        return Designacoes.Where(substituida => substituidas.Contains(substituida.Id))
            .Select(static substituida => substituida.FuncaoNaBanca).DefaultIfEmpty(designacao.FuncaoNaBanca).Min();
    }

    internal IReadOnlyList<FieldError> ConferirConfirmacao(FatosDaConfirmacao fatos, DateTimeOffset instante) =>
        ConferenciaDaConfirmacao.Erros(_designacoes, fatos, instante);

    /// <summary>Designa, no mesmo instante e pela mesma portaria e versão, todas as linhas em montagem.</summary>
    internal void Confirmar(Guid portariaId, Guid versaoConfiguracaoId, PessoaDaBanca autora, DateTimeOffset instante)
    {
        foreach (DesignacaoNaBanca linha in _designacoes.EmMontagem) { linha.Designar(portariaId, versaoConfiguracaoId, autora, instante); }
    }

    /// <summary>Inclui como suplente, já designada, a pessoa que só constava na portaria geral, pelo período da substituição.</summary>
    internal Result<DesignacaoNaBanca> IncluirSuplenteDaPortaria(PessoaDaBanca pessoa, PeriodoDaSubstituicao periodo,
        (Guid PortariaId, Guid VersaoConfiguracaoId) ato, (PessoaDaBanca Autora, DateTimeOffset Instante) autoria)
    {
        ArgumentNullException.ThrowIfNull(periodo);
        Result<DesignacaoNaBanca> incluida = _designacoes.Incluir(BancaId, pessoa, TitularidadeNaBanca.Suplente, FuncaoNaBanca.Integrante, periodo.Inicio, periodo.Fim);
        incluida.Value?.Designar(ato.PortariaId, ato.VersaoConfiguracaoId, autoria.Autora, autoria.Instante);
        return incluida;
    }

    public Result AnteciparFimDaSubstituicao(Guid substituicaoId, DateTimeOffset instante) =>
        _substituicoes.AnteciparFimDaSubstituicao(substituicaoId, instante);
}
