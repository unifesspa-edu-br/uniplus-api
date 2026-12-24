namespace Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;

using Domain.Entities;
using Domain.Enums;
using Domain.Errors;
using Domain.Leiautes;
using Domain.Services;
using Domain.ValueObjects;

using Kernel.Results;

using Services;
using Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Regras.Services;

public sealed record EscopoDeNotasDoEnem(
    Guid ProcessoSeletivoId,
    Guid EtapaProcessoId,
    string EdicaoCodigo,
    Guid VersaoConfiguracaoId,
    ConfiguracaoPublicada Configuracao,
    JanelaDaInscricao? Inscricao,
    int NumeroDaVersao);

public sealed record EscopoDaEtapaDoEnem(
    Guid ProcessoSeletivoId,
    Guid EtapaProcessoId,
    Guid VersaoConfiguracaoId,
    ConfiguracaoPublicada Configuracao,
    JanelaDaInscricao? Inscricao,
    int NumeroDaVersao);

public sealed class ResolvedorDoEscopoDeNotasDoEnem(ConfiguracaoVigenteDoProcesso vigentes, TimeProvider relogio)
{
    /// <summary>
    /// O escopo na versão vigente neste instante: a mesma versão em que a autorização decide, e não a de maior número, que
    /// pode ser uma retificação ainda por vigorar. Quem grava resolve depois de bloquear o processo, e o instante é lido então.
    /// Se a versão vigente já não é a que autorizou o ato, a recusa é <see cref="AtoDaBancaErrorCodes.ConfiguracaoMudou"/>.
    /// </summary>
    /// <param name="versaoConfiguracaoAutorizadaId">A versão da configuração em que o acesso ao ato foi decidido.</param>
    /// <param name="exigeNotaDoEnem">
    /// Verdadeiro para quem grava (envio e importação). A consulta de histórico dispensa: listar o
    /// que há numa etapa que não recebe nota do ENEM devolve só uma lista vazia.
    /// </param>
    public async Task<Result<EscopoDeNotasDoEnem>> ResolverAsync(
        Guid processoSeletivoId, Guid etapaProcessoId, string edicaoCodigo, Guid versaoConfiguracaoAutorizadaId,
        bool exigeNotaDoEnem, CancellationToken cancellationToken)
    {
        (Result<EscopoDeNotasDoEnem> resultado, _) = await ResolverComEtapaAsync(processoSeletivoId, etapaProcessoId,
            edicaoCodigo, versaoConfiguracaoAutorizadaId, exigeNotaDoEnem, cancellationToken).ConfigureAwait(false);
        return resultado;
    }

    public async Task<(Result<EscopoDeNotasDoEnem> Resultado, EscopoDaEtapaDoEnem? Etapa)> ResolverComEtapaAsync(
        Guid processoSeletivoId, Guid etapaProcessoId, string edicaoCodigo, Guid versaoConfiguracaoAutorizadaId,
        bool exigeNotaDoEnem, CancellationToken cancellationToken)
    {
        Result<EscopoDaEtapaDoEnem> etapa = await ResolverDaEtapaNaVersaoAsync(
            processoSeletivoId, etapaProcessoId, exigeNotaDoEnem, versaoConfiguracaoAutorizadaId, cancellationToken).ConfigureAwait(false);
        if (etapa.IsFailure) return (Result<EscopoDeNotasDoEnem>.Failure(etapa.Error!), null);
        EscopoDaEtapaDoEnem escopo = etapa.Value!;
        DomainError? recusa = ConferirEdicao(escopo.Configuracao, edicaoCodigo);
        if (recusa is not null) return (Result<EscopoDeNotasDoEnem>.Failure(recusa), escopo);
        if (exigeNotaDoEnem && escopo.Inscricao is null)
            return (Result<EscopoDeNotasDoEnem>.Failure(new DomainError(
                InscricaoErrorCodes.ProcessoSemInscricao, "Este processo seletivo não recebe inscrição pelo sistema.")), escopo);
        return (Result<EscopoDeNotasDoEnem>.Success(new(processoSeletivoId, etapaProcessoId, edicaoCodigo,
            escopo.VersaoConfiguracaoId, escopo.Configuracao, exigeNotaDoEnem ? escopo.Inscricao : null, escopo.NumeroDaVersao)), escopo);
    }

    public Task<Result<EscopoDaEtapaDoEnem>> ResolverDaEtapaAsync(
        Guid processoSeletivoId, Guid etapaProcessoId, bool exigeNotaDoEnem, CancellationToken cancellationToken) =>
        ResolverDaEtapaNaVersaoAsync(processoSeletivoId, etapaProcessoId, exigeNotaDoEnem, null, cancellationToken);

    private async Task<Result<EscopoDaEtapaDoEnem>> ResolverDaEtapaNaVersaoAsync(
        Guid processoSeletivoId, Guid etapaProcessoId, bool exigeNotaDoEnem, Guid? versaoAutorizadaId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await vigentes.LerAsync(processoSeletivoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure) return Result<EscopoDaEtapaDoEnem>.Failure(vigente.Error!);
        return versaoAutorizadaId is { } autorizada && vigente.Value!.VersaoConfiguracaoId != autorizada
            ? Result<EscopoDaEtapaDoEnem>.Failure(AtoAutorizadoDaBanca.ConfiguracaoMudou)
            : Montar(processoSeletivoId, etapaProcessoId, exigeNotaDoEnem, vigente.Value!);
    }

    private static Result<EscopoDaEtapaDoEnem> Montar(Guid processoId, Guid etapaId, bool exigeNota, ConfiguracaoVigente vigente)
    {
        DomainError? recusa = ConferirEtapa(vigente.Configuracao, etapaId, exigeNota);
        if (recusa is not null) return Result<EscopoDaEtapaDoEnem>.Failure(recusa);
        Result<JanelaDaInscricao> periodo = JanelaDaInscricao.Da(vigente.Configuracao, vigente.Dados);
        return Result<EscopoDaEtapaDoEnem>.Success(new(processoId, etapaId, vigente.VersaoConfiguracaoId,
            vigente.Configuracao, periodo.IsSuccess ? periodo.Value : null, vigente.NumeroDaVersao));
    }

    private static DomainError? ConferirEtapa(ConfiguracaoPublicada configuracao, Guid etapaId, bool exigeNota)
    {
        EtapaProcesso? etapa = configuracao.Avaliacao.Etapas.FirstOrDefault(e => e.Id == etapaId);
        if (etapa is null)
            return new(NotasDoEnemErrorCodes.EtapaNaoEncontrada, "A etapa informada não pertence a este processo seletivo.");
        if (exigeNota && !etapa.DeclaraNotaDoEnem)
            return new(NotasDoEnemErrorCodes.EtapaSemNotaDoEnem, "A etapa informada não recebe a nota do ENEM.");
        return null;
    }

    private static DomainError? ConferirEdicao(ConfiguracaoPublicada configuracao, string edicao) =>
        configuracao.Coleta.OpcoesDeclaradas.Any(o => string.Equals(o.DadoCodigo, EdicaoDoEnem.Dado, StringComparison.Ordinal)
            && string.Equals(o.Codigo, edicao, StringComparison.Ordinal))
            ? null : new(NotasDoEnemErrorCodes.EdicaoNaoAdmitida, "A edição do exame não está entre as edições previstas para a etapa.");

    public static DomainError? ConferirPeriodoDaFase(EscopoDeNotasDoEnem escopo, Guid faseId, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(escopo);
        return ConferirPeriodoDaFase(escopo.Configuracao, faseId, agora);
    }

    public static DomainError? ConferirPeriodoDaFase(ConfiguracaoPublicada configuracao, Guid faseId, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        FaseCronograma? fase = configuracao.Cronograma.CronogramaFases.FirstOrDefault(fase => fase.Id == faseId);
        JanelaDeTempo periodo = new(fase?.Inicio, fase?.Fim);
        return periodo.Completa && periodo.PosicaoDe(agora) == PosicaoNaJanela.Dentro
            ? null : new(NotasDoEnemErrorCodes.ForaDoPeriodoDaFase,
                "A fase da banca de importação das notas do ENEM está fora do período publicado. Gere, baixe, importe ou resolva as divergências dentro do período da fase.");
    }

    public static DomainError? ConferirInscricoesEncerradas(
        EscopoDeNotasDoEnem escopo, DateTimeOffset agora, IResolvedorFusoInstitucional resolvedorFuso)
    {
        ArgumentNullException.ThrowIfNull(escopo);
        ArgumentNullException.ThrowIfNull(resolvedorFuso);

        if (escopo.Inscricao is null)
        {
            throw new InvalidOperationException("O escopo da consulta não resolve a janela de inscrição; só o de quem grava a resolve.");
        }

        Result<TimeZoneInfo> fuso = resolvedorFuso.Resolver();
        return fuso.IsFailure
            ? fuso.Error
            : escopo.Inscricao.ConferirEncerrada(
                agora, fuso.Value!, NotasDoEnemErrorCodes.InscricoesEmAndamento,
                "O envio ao INEP e a importação das notas do ENEM só são feitos depois do encerramento.");
    }

    /// <summary>O leiaute pelo código e versão, que precisa estar ativo e ser do tipo da operação.</summary>
    public static Result<ILeiauteDeArquivoDoInep> ObterLeiaute(string? codigo, string? versao, TipoDeLeiauteDoInep tipo)
    {
        ILeiauteDeArquivoDoInep? leiaute = CatalogoDeLeiautesDoInep.Padrao.Obter(codigo ?? string.Empty, versao ?? string.Empty, tipo);

        return leiaute is { Ativo: true }
            ? Result<ILeiauteDeArquivoDoInep>.Success(leiaute)
            : Falha<ILeiauteDeArquivoDoInep>(
                NotasDoEnemErrorCodes.LeiauteIndisponivel,
                "O leiaute informado não existe, foi desativado ou não é do tipo desta operação.");
    }

    private static Result<T> Falha<T>(string codigo, string mensagem) => Result<T>.Failure(new DomainError(codigo, mensagem));
}
