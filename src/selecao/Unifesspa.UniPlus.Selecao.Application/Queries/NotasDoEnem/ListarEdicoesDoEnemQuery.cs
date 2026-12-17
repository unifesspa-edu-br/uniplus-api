namespace Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;

using Commands.NotasDoEnem;

using Domain.Interfaces;
using Domain.Services;
using Domain.ValueObjects;

using DTOs.NotasDoEnem;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Regras.Services;

public sealed record ListarEdicoesDoEnemQuery(Guid ProcessoSeletivoId, Guid EtapaProcessoId)
    : IQuery<Result<IReadOnlyList<EdicaoDoEnemDto>>>;

public static class ListarEdicoesDoEnemQueryHandler
{
    public static async Task<Result<IReadOnlyList<EdicaoDoEnemDto>>> Handle(
        ListarEdicoesDoEnemQuery query, ResolvedorDoEscopoDeNotasDoEnem escopos,
        ILeitorDasEdicoesDoEnem leitor, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(escopos);
        ArgumentNullException.ThrowIfNull(leitor);
        Result<EscopoDaEtapaDoEnem> resultado = await escopos.ResolverDaEtapaAsync(
            query.ProcessoSeletivoId, query.EtapaProcessoId, true, cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure) return Result<IReadOnlyList<EdicaoDoEnemDto>>.Failure(resultado.Error!);
        EscopoDaEtapaDoEnem escopo = resultado.Value!;
        string[] codigos = [.. escopo.Configuracao.Coleta.OpcoesDeclaradas
            .Where(o => string.Equals(o.DadoCodigo, EdicaoDoEnem.Dado, StringComparison.Ordinal)).Select(o => o.Codigo)];
        IReadOnlyList<ResumoDaEdicaoDoEnem> resumos = await leitor.ResumirAsync(
            query.ProcessoSeletivoId, query.EtapaProcessoId, codigos, cancellationToken).ConfigureAwait(false);
        Dictionary<string, ResumoDaEdicaoDoEnem> porEdicao = resumos.ToDictionary(r => r.EdicaoCodigo, StringComparer.Ordinal);
        return Result<IReadOnlyList<EdicaoDoEnemDto>>.Success(
            [.. codigos.Select(codigo => MontarDto(porEdicao[codigo], escopo.Inscricao))]);
    }
    private static EdicaoDoEnemDto MontarDto(ResumoDaEdicaoDoEnem resumo, JanelaDaInscricao? periodo)
    {
        ResumoDoUltimoEnvio? envio = resumo.UltimoEnvio;
        bool depoisDoEncerramento = envio is not null && periodo?.Encerrou(envio.GeradoEm) == true;
        SituacaoDaConsultaAoInepDto situacao = (SituacaoDaConsultaAoInepDto)SituacaoDaConsultaAoInepRegra.Calcular(
            resumo.TotalDeInscricoes, depoisDoEncerramento, envio?.TotalDePartes ?? 0, resumo.PartesRecebidas);
        UltimoEnvioDaEdicaoDto? ultimo = envio is null ? null : new(envio.Id, envio.GeradoEm,
            envio.TotalDeCpfs, envio.TotalDePartes, depoisDoEncerramento);
        return new(resumo.EdicaoCodigo, resumo.TotalDeInscricoes, periodo?.Fim,
            situacao, ultimo, resumo.PartesRecebidas, resumo.TotalDeOcorrencias);
    }

}
