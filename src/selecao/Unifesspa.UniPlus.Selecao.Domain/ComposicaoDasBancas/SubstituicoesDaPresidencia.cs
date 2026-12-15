namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class SubstituicoesDaPresidencia(IEnumerable<SubstituicaoNaBanca> substituicoes,
    IReadOnlyList<DesignacaoNaBanca> designacoes, Guid bancaId)
{
    private readonly List<SubstituicaoNaBanca> _substituicoes = [.. substituicoes];

    public IReadOnlyList<SubstituicaoNaBanca> Itens => _substituicoes.AsReadOnly();

    public Result AnteciparFimDaSubstituicao(Guid substituicaoId, DateTimeOffset instante)
    {
        SubstituicaoNaBanca? substituicao = _substituicoes.Find(s => s.Id == substituicaoId);
        return substituicao is null ? Result.Failure(ComposicaoDaBancaErrors.SubstituicaoNaoEncontrada(substituicaoId)) :
            substituicao.AnteciparFim(instante);
    }

    public void EncerrarDaDesignacao(Guid designacaoId, DateTimeOffset instante)
    {
        foreach (SubstituicaoNaBanca substituicao in _substituicoes.Where(s =>
            (s.DesignacaoSubstituidaId == designacaoId || s.DesignacaoSubstitutaId == designacaoId) && s.Periodo.TemEfeitoApos(instante)))
        {
            substituicao.AnteciparFim(instante);
        }
    }

    public Result<PeriodoDaSubstituicao> Conferir(Guid substituidaId, Guid substitutaId, DateTimeOffset inicio,
        DateTimeOffset fim, string? motivo)
    {
        Result<PeriodoDaSubstituicao> conferencia = ConferirDesignacoesEPeriodo(substituidaId, substitutaId, inicio, fim);
        if (TextoSensivel.EhValido(motivo)) { return conferencia; }
        List<FieldError> erros = [.. conferencia.Errors, new(null, ComposicaoDaBancaErrors.MotivoInvalido())];
        return Result<PeriodoDaSubstituicao>.ValidationFailure(erros);
    }

    public Result<PeriodoDaSubstituicao> ConferirDesignacoesEPeriodo(Guid substituidaId, Guid substitutaId,
        DateTimeOffset inicio, DateTimeOffset fim)
    {
        DesignacaoNaBanca? substituida = designacoes.FirstOrDefault(d => d.Id == substituidaId);
        DesignacaoNaBanca? substituta = designacoes.FirstOrDefault(d => d.Id == substitutaId);
        List<FieldError> erros = ConferirPapeis(substituidaId, substitutaId, substituida, substituta);
        PeriodoDaSubstituicao? periodo = CriarPeriodo(erros, inicio, fim);
        if (periodo is not null) { ConferirPeriodo(erros, periodo, substituidaId, substitutaId, substituida, substituta); }
        return erros.Count > 0 ? Result<PeriodoDaSubstituicao>.ValidationFailure(erros) : Result<PeriodoDaSubstituicao>.Success(periodo!);
    }

    public Result<SubstituicaoNaBanca> RegistrarSubstituicao(Guid substituidaId, Guid substitutaId,
        PeriodoDaSubstituicao periodo, PessoaDaBanca autora, TextoSensivelCifrado motivoCifrado, DateTimeOffset instanteDoAto)
    {
        SubstituicaoNaBanca substituicao = SubstituicaoNaBanca.Criar(bancaId, substituidaId, substitutaId, periodo, autora, motivoCifrado, instanteDoAto);
        _substituicoes.Add(substituicao);
        return Result<SubstituicaoNaBanca>.Success(substituicao);
    }

    private static PeriodoDaSubstituicao? CriarPeriodo(List<FieldError> erros, DateTimeOffset inicio, DateTimeOffset fim)
    {
        if (PeriodoDaSubstituicao.EhValido(inicio, fim)) { return PeriodoDaSubstituicao.Criar(inicio, fim); }
        erros.Add(new(null, ComposicaoDaBancaErrors.PeriodoDaSubstituicaoInvalido()));
        return null;
    }

    private static List<FieldError> ConferirPapeis(Guid substituidaId, Guid substitutaId,
        DesignacaoNaBanca? substituida, DesignacaoNaBanca? substituta)
    {
        List<FieldError> erros = [];
        if (!EhDaFuncao(substituida, FuncaoNaBanca.Presidencia))
        { erros.Add(new(null, ComposicaoDaBancaErrors.SubstituidaNaoEPresidencia(substituidaId))); }
        if (!EhDaFuncao(substituta, FuncaoNaBanca.VicePresidencia))
        { erros.Add(new(null, ComposicaoDaBancaErrors.SubstitutaNaoEVice(substitutaId))); }
        return erros;
    }

    private static bool EhDaFuncao(DesignacaoNaBanca? designacao, FuncaoNaBanca funcao) =>
        designacao is not null && designacao.FuncaoNaBanca == funcao && designacao.Estado == EstadoDaDesignacaoNaBanca.Designada;

    private void ConferirPeriodo(List<FieldError> erros, PeriodoDaSubstituicao periodo, Guid substituidaId,
        Guid substitutaId, DesignacaoNaBanca? substituida, DesignacaoNaBanca? substituta)
    {
        ConferirCobertura(erros, periodo, substituida, FuncaoNaBanca.Presidencia);
        ConferirCobertura(erros, periodo, substituta, FuncaoNaBanca.VicePresidencia);
        ConferirSobreposicaoDaSubstituida(erros, periodo, substituidaId);
        ConferirSobreposicaoDaSubstituta(erros, periodo, substitutaId);
    }

    private static void ConferirCobertura(List<FieldError> erros, PeriodoDaSubstituicao periodo,
        DesignacaoNaBanca? designacao, FuncaoNaBanca funcao)
    {
        if (EhDaFuncao(designacao, funcao) && !periodo.EstaDentroDe(designacao!.VigenteDe, designacao.VigenteAte))
        { erros.Add(new(null, ComposicaoDaBancaErrors.PeriodoForaDaVigencia(designacao.Id))); }
    }

    private void ConferirSobreposicaoDaSubstituida(List<FieldError> erros, PeriodoDaSubstituicao periodo, Guid id)
    {
        if (_substituicoes.Any(s => s.DesignacaoSubstituidaId == id && s.Periodo.Sobrepoe(periodo)))
        { erros.Add(new(null, ComposicaoDaBancaErrors.PeriodoSobreposto(id))); }
    }

    private void ConferirSobreposicaoDaSubstituta(List<FieldError> erros, PeriodoDaSubstituicao periodo, Guid id)
    {
        if (_substituicoes.Any(s => s.DesignacaoSubstitutaId == id && s.Periodo.Sobrepoe(periodo)))
        { erros.Add(new(null, ComposicaoDaBancaErrors.PeriodoSobreposto(id))); }
    }
}
