namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ComposicaoDaBanca
{
    private readonly DesignacoesDaBanca _designacoes;
    private readonly SubstituicoesDaPresidencia _substituicoes;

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

    public Result AnteciparFimDaSubstituicao(Guid substituicaoId, DateTimeOffset instante) =>
        _substituicoes.AnteciparFimDaSubstituicao(substituicaoId, instante);

    public Result<PeriodoDaSubstituicao> ConferirSubstituicao(Guid substituidaId, Guid substitutaId,
        DateTimeOffset inicio, DateTimeOffset fim, string? motivo) =>
        _substituicoes.Conferir(substituidaId, substitutaId, inicio, fim, motivo);

    public Result<SubstituicaoNaBanca> RegistrarSubstituicao(Guid substituidaId, Guid substitutaId,
        PeriodoDaSubstituicao periodo, PessoaDaBanca autora, TextoSensivelCifrado motivoCifrado, DateTimeOffset instanteDoAto)
    {
        ArgumentNullException.ThrowIfNull(periodo);
        ArgumentNullException.ThrowIfNull(autora);
        ArgumentNullException.ThrowIfNull(motivoCifrado);
        Result<PeriodoDaSubstituicao> conferencia = _substituicoes.ConferirDesignacoesEPeriodo(substituidaId, substitutaId, periodo.Inicio, periodo.Fim);
        return conferencia.IsFailure ? Result<SubstituicaoNaBanca>.ValidationFailure(conferencia.Errors) :
            _substituicoes.RegistrarSubstituicao(substituidaId, substitutaId, periodo, autora, motivoCifrado, instanteDoAto);
    }
}
