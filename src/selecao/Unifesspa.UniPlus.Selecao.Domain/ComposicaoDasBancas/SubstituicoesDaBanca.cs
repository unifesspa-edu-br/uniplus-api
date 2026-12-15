namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class SubstituicoesDaBanca(IEnumerable<SubstituicaoNaBanca> substituicoes,
    IReadOnlyList<DesignacaoNaBanca> designacoes, Guid bancaId)
{
    private readonly List<SubstituicaoNaBanca> _substituicoes = [.. substituicoes.OrderBy(s => s.CreatedAt).ThenBy(s => s.Id)];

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
        DateTimeOffset fim, string? motivo, AtuacaoEmBancaParalela.Contexto? atuacoes)
    {
        return ConferirMotivo(ConferirDesignacoesEPeriodo(substituidaId, substitutaId, inicio, fim, atuacoes), motivo);
    }

    /// <summary>As mesmas conferências, para uma substituta que ainda não faz parte da composição (inclusão recusada).</summary>
    internal Result<PeriodoDaSubstituicao> ConferirSubstitutaAvulsa(Guid substituidaId, DesignacaoNaBanca substituta,
        (DateTimeOffset Inicio, DateTimeOffset Fim, string? Motivo) pedido, AtuacaoEmBancaParalela.Contexto? atuacoes) =>
        ConferirMotivo(ConferirPapeisEPeriodo(substituidaId, substituta.Id, substituta, (pedido.Inicio, pedido.Fim), atuacoes), pedido.Motivo);

    private static Result<PeriodoDaSubstituicao> ConferirMotivo(Result<PeriodoDaSubstituicao> conferencia, string? motivo)
    {
        if (TextoSensivel.EhValido(motivo)) { return conferencia; }
        List<FieldError> erros = [.. conferencia.Errors, new(null, ComposicaoDaBancaErrors.MotivoInvalido())];
        return Result<PeriodoDaSubstituicao>.ValidationFailure(erros);
    }

    /// <summary>As recusas do período e do motivo, que não dependem de quem substitui.</summary>
    internal static List<FieldError> ConferirPeriodoEMotivo(DateTimeOffset inicio, DateTimeOffset fim, string? motivo)
    {
        List<FieldError> erros = [];
        CriarPeriodo(erros, inicio, fim);
        if (!TextoSensivel.EhValido(motivo)) { erros.Add(new(null, ComposicaoDaBancaErrors.MotivoInvalido())); }
        return erros;
    }

    /// <summary>A recusa de a substituída não ser titular registrada da banca, que não depende de quem substitui.</summary>
    internal List<FieldError> ConferirSubstituida(Guid substituidaId) =>
        EhTitularRegistrada(designacoes.FirstOrDefault(d => d.Id == substituidaId))
            ? [] : [new(null, ComposicaoDaBancaErrors.SubstituidaNaoETitular(substituidaId))];

    public Result<PeriodoDaSubstituicao> ConferirDesignacoesEPeriodo(Guid substituidaId, Guid substitutaId,
        DateTimeOffset inicio, DateTimeOffset fim, AtuacaoEmBancaParalela.Contexto? atuacoes)
    {
        return ConferirPapeisEPeriodo(substituidaId, substitutaId, designacoes.FirstOrDefault(d => d.Id == substitutaId), (inicio, fim), atuacoes);
    }

    private Result<PeriodoDaSubstituicao> ConferirPapeisEPeriodo(Guid substituidaId, Guid substitutaId, DesignacaoNaBanca? substituta,
        (DateTimeOffset Inicio, DateTimeOffset Fim) datas, AtuacaoEmBancaParalela.Contexto? atuacoes)
    {
        DesignacaoNaBanca? substituida = designacoes.FirstOrDefault(d => d.Id == substituidaId);
        List<FieldError> erros = ConferirPapeis(substituidaId, substitutaId, substituida, substituta);
        PeriodoDaSubstituicao? periodo = CriarPeriodo(erros, datas.Inicio, datas.Fim);
        if (periodo is not null) { ConferirPeriodo(erros, periodo, (substituida, substituta), atuacoes); }
        return erros.Count > 0 ? Result<PeriodoDaSubstituicao>.ValidationFailure(erros) : Result<PeriodoDaSubstituicao>.Success(periodo!);
    }

    public Result<SubstituicaoNaBanca> Registrar(Guid substituidaId, Guid substitutaId,
        PeriodoDaSubstituicao periodo, PessoaDaBanca autora, TextoSensivelCifrado motivoCifrado, DateTimeOffset instanteDoAto)
    {
        ArgumentNullException.ThrowIfNull(periodo);
        ArgumentNullException.ThrowIfNull(autora);
        ArgumentNullException.ThrowIfNull(motivoCifrado);
        Result<PeriodoDaSubstituicao> conferencia = ConferirDesignacoesEPeriodo(substituidaId, substitutaId, periodo.Inicio, periodo.Fim, null);
        if (conferencia.IsFailure) { return Result<SubstituicaoNaBanca>.ValidationFailure(conferencia.Errors); }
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
        if (!EhTitularRegistrada(substituida))
        { erros.Add(new(null, ComposicaoDaBancaErrors.SubstituidaNaoETitular(substituidaId))); }
        if (!EhSubstitutaDoPapelEsperado(substituida, substituta))
        { erros.Add(new(null, ErroDaSubstituta(substituida, substitutaId))); }
        return erros;
    }

    private static DomainError ErroDaSubstituta(DesignacaoNaBanca? substituida, Guid substitutaId) =>
        EhPresidencia(substituida) ? ComposicaoDaBancaErrors.SubstitutaNaoEVice(substitutaId) :
            ComposicaoDaBancaErrors.SubstitutaNaoESuplente(substitutaId);

    private static bool EhPresidencia(DesignacaoNaBanca? designacao) => designacao?.FuncaoNaBanca == FuncaoNaBanca.Presidencia;

    private static bool EhSubstitutaDoPapelEsperado(DesignacaoNaBanca? substituida, DesignacaoNaBanca? substituta) =>
        EhPresidencia(substituida) ? EhRegistrada(substituta, TitularidadeNaBanca.Titular, FuncaoNaBanca.VicePresidencia) :
            EhRegistrada(substituta, TitularidadeNaBanca.Suplente, FuncaoNaBanca.Integrante);

    private static bool EhTitularRegistrada(DesignacaoNaBanca? designacao) =>
        designacao is not null && designacao.Titularidade == TitularidadeNaBanca.Titular && designacao.Estado == EstadoDaDesignacaoNaBanca.Designada;

    private static bool EhRegistrada(DesignacaoNaBanca? designacao, TitularidadeNaBanca titularidade, FuncaoNaBanca funcao) =>
        designacao is not null && designacao.Titularidade == titularidade && designacao.FuncaoNaBanca == funcao &&
        designacao.Estado == EstadoDaDesignacaoNaBanca.Designada;

    private void ConferirPeriodo(List<FieldError> erros, PeriodoDaSubstituicao periodo,
        (DesignacaoNaBanca? Substituida, DesignacaoNaBanca? Substituta) papeis, AtuacaoEmBancaParalela.Contexto? atuacoes)
    {
        if (EhTitularRegistrada(papeis.Substituida)) { ConferirCobertura(erros, periodo, papeis.Substituida!); }
        if (EhSubstitutaDoPapelEsperado(papeis.Substituida, papeis.Substituta)) { ConferirCobertura(erros, periodo, papeis.Substituta!); }
        ConferirSobreposicaoDaSubstituida(erros, periodo, papeis.Substituida?.Id ?? Guid.Empty);
        ConferirSobreposicaoDaSubstituta(erros, periodo, papeis.Substituta?.Id ?? Guid.Empty);
        ConferirBancaParalela(erros, periodo, atuacoes);
    }

    private static void ConferirCobertura(List<FieldError> erros, PeriodoDaSubstituicao periodo, DesignacaoNaBanca designacao)
    {
        if (!periodo.EstaDentroDe(designacao.VigenteDe, designacao.VigenteAte))
        { erros.Add(new(null, ComposicaoDaBancaErrors.PeriodoForaDaVigencia(designacao.Id))); }
    }

    private static void ConferirBancaParalela(List<FieldError> erros, PeriodoDaSubstituicao periodo, AtuacaoEmBancaParalela.Contexto? atuacoes)
    {
        if (atuacoes is not null && AtuacaoEmBancaParalela.EstaNoPeriodo(atuacoes, periodo))
        { erros.Add(new(null, ComposicaoDaBancaErrors.AtuaEmBancaParalelaNoPeriodo())); }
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
