namespace Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;

using Domain.Entities;
using Domain.Errors;
using Domain.Leiautes;
using Domain.Services;
using Domain.ValueObjects;

using Kernel.Results;

using Services;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Regras.Services;

public sealed record EscopoDeNotasDoEnem(
    Guid ProcessoSeletivoId,
    Guid EtapaProcessoId,
    string EdicaoCodigo,
    Guid VersaoConfiguracaoId,
    ConfiguracaoPublicada Configuracao,
    JanelaDaInscricao? Inscricao);

public sealed record EscopoDaEtapaDoEnem(
    Guid ProcessoSeletivoId,
    Guid EtapaProcessoId,
    Guid VersaoConfiguracaoId,
    ConfiguracaoPublicada Configuracao,
    JanelaDaInscricao? Inscricao);

public sealed class ResolvedorDoEscopoDeNotasDoEnem(ConfiguracaoVigenteDoProcesso vigentes, TimeProvider relogio)
{
    /// <summary>
    /// O escopo na versão vigente neste instante: a mesma versão em que a autorização decide, e não a de maior número, que
    /// pode ser uma retificação ainda por vigorar. Quem grava resolve depois de bloquear o processo, e o instante é lido então.
    /// </summary>
    /// <param name="exigeNotaDoEnem">
    /// Verdadeiro para quem grava (envio e importação). A consulta de histórico dispensa: listar o
    /// que há numa etapa que não recebe nota do ENEM devolve só uma lista vazia.
    /// </param>
    public async Task<Result<EscopoDeNotasDoEnem>> ResolverAsync(
        Guid processoSeletivoId, Guid etapaProcessoId, string edicaoCodigo,
        bool exigeNotaDoEnem, CancellationToken cancellationToken)
    {
        Result<EscopoDaEtapaDoEnem> etapa = await ResolverDaEtapaAsync(
            processoSeletivoId, etapaProcessoId, exigeNotaDoEnem, cancellationToken).ConfigureAwait(false);
        if (etapa.IsFailure) return Result<EscopoDeNotasDoEnem>.Failure(etapa.Error!);
        EscopoDaEtapaDoEnem escopo = etapa.Value!;
        DomainError? recusa = ConferirEdicao(escopo.Configuracao, edicaoCodigo);
        if (recusa is not null) return Result<EscopoDeNotasDoEnem>.Failure(recusa);
        if (exigeNotaDoEnem && escopo.Inscricao is null)
        {
            return Result<EscopoDeNotasDoEnem>.Failure(new DomainError(
                InscricaoErrorCodes.ProcessoSemInscricao, "Este processo seletivo não recebe inscrição pelo sistema."));
        }
        return Result<EscopoDeNotasDoEnem>.Success(new(processoSeletivoId, etapaProcessoId, edicaoCodigo,
            escopo.VersaoConfiguracaoId, escopo.Configuracao, exigeNotaDoEnem ? escopo.Inscricao : null));
    }

    public async Task<Result<EscopoDaEtapaDoEnem>> ResolverDaEtapaAsync(
        Guid processoSeletivoId, Guid etapaProcessoId, bool exigeNotaDoEnem, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await vigentes.LerAsync(processoSeletivoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        return vigente.IsFailure
            ? Result<EscopoDaEtapaDoEnem>.Failure(vigente.Error!)
            : Montar(processoSeletivoId, etapaProcessoId, exigeNotaDoEnem, vigente.Value!);
    }

    private static Result<EscopoDaEtapaDoEnem> Montar(Guid processoId, Guid etapaId, bool exigeNota, ConfiguracaoVigente vigente)
    {
        DomainError? recusa = ConferirEtapa(vigente.Configuracao, etapaId, exigeNota);
        if (recusa is not null) return Result<EscopoDaEtapaDoEnem>.Failure(recusa);
        Result<JanelaDaInscricao> periodo = JanelaDaInscricao.Da(vigente.Configuracao, vigente.Dados);
        return Result<EscopoDaEtapaDoEnem>.Success(new(processoId, etapaId, vigente.VersaoConfiguracaoId,
            vigente.Configuracao, periodo.IsSuccess ? periodo.Value : null));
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
            ? null : new(NotasDoEnemErrorCodes.EdicaoNaoAdmitida, "A edição informada não é uma das edições do ENEM que o processo admite.");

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
