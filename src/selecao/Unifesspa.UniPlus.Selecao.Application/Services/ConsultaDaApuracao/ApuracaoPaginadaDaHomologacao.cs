namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

using System.Globalization;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ApuracaoPaginadaDaHomologacao(ConfiguracaoVigenteDoProcesso configuracoes, ResolvedorDaOcorrenciaDaHomologacao resolvedor,
    ProjetorDaApuracao projetor, ApuradorDaConsulta apurador, IPaginadorDaApuracao paginador,
    IProcessoSeletivoRepository processos, TimeProvider relogio)
{
    private static readonly DomainError NumeroNaoConsultavel = new(ApuracaoDaHomologacaoErrorCodes.NumeroNaoConsultavel,
        "Você não tem permissão para consultar o número de inscrição. Retire esse filtro.");

    internal async Task<Result<PaginaApuradaDaHomologacao>> ApurarPaginaAsync(PedidoDaApuracaoPaginada query, CancellationToken cancellationToken)
    {
        DateTimeOffset instante = relogio.GetUtcNow();
        Result<ConfiguracaoVigente> vigente = await configuracoes.LerAsync(query.ProcessoSeletivoId, instante, cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure) return Result<PaginaApuradaDaHomologacao>.ValidationFailure(vigente.Errors);
        UnidadeENomeDoProcesso? processo = await processos.ObterUnidadeENomeAsync(query.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (processo is null) return Result<PaginaApuradaDaHomologacao>.Failure(AcessoAoProcesso.NaoEncontrado());
        DecisoesDaProjecao decisoes = await projetor.DecidirAsync(query.ProcessoSeletivoId, processo.UnidadeId, cancellationToken).ConfigureAwait(false);
        FieldError[] recusas = Recusas(query, vigente.Value!);
        if (recusas.Length > 0) return Result<PaginaApuradaDaHomologacao>.ValidationFailure(recusas);
        return await ApurarAsync(query, vigente.Value!, decisoes, instante, cancellationToken).ConfigureAwait(false);
    }

    private static FieldError[] Recusas(PedidoDaApuracaoPaginada query, ConfiguracaoVigente vigente)
    {
        List<FieldError> recusas = [];
        if (vigente.VersaoConfiguracaoId != query.Ato.VersaoConfiguracaoId) recusas.Add(new FieldError(null, AtoAutorizadoDaBanca.ConfiguracaoMudou));
        return [.. recusas];
    }

    private async Task<Result<PaginaApuradaDaHomologacao>> ApurarAsync(PedidoDaApuracaoPaginada query,
        ConfiguracaoVigente vigente, DecisoesDaProjecao decisoes, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<HomologacaoResolvida> ocorrencia = await resolvedor.ResolverDaFaseAsync(query.ProcessoSeletivoId,
            query.Ato.TipoFaseOrigemId, vigente.NumeroDaVersao, cancellationToken).ConfigureAwait(false);
        if (ocorrencia.IsFailure) return Result<PaginaApuradaDaHomologacao>.ValidationFailure(ocorrencia.Errors);
        if (query.NumeroDaInscricao is not null && !ProjetorDaApuracao.NumeroConsultavel(decisoes))
            return Result<PaginaApuradaDaHomologacao>.ValidationFailure([new FieldError("numeroDaInscricao", NumeroNaoConsultavel)]);
        Result<ConjuntoApurado> conjunto = await apurador.ApurarAsync(ocorrencia.Value!.Ocorrencia, vigente.NumeroDaVersao, instante, AlcanceDaBancaNasInscricoes.FiltroDa(vigente, query.Ato), cancellationToken).ConfigureAwait(false);
        if (conjunto.IsFailure) return Result<PaginaApuradaDaHomologacao>.ValidationFailure(conjunto.Errors);
        return Paginar(query, vigente, ocorrencia.Value, conjunto.Value!, decisoes);
    }

    private Result<PaginaApuradaDaHomologacao> Paginar(PedidoDaApuracaoPaginada query,
        ConfiguracaoVigente vigente, HomologacaoResolvida ocorrencia, ConjuntoApurado conjunto, DecisoesDaProjecao decisoes)
    {
        FiltroDaApuracao filtro = new(query.Sugestao, query.NumeroDaInscricao);
        string[] forma = [vigente.VersaoConfiguracaoId.ToString("D"), ocorrencia.Ciclo.Numero.ToString(CultureInfo.InvariantCulture),
            query.Sugestao.ToString(), query.NumeroDaInscricao is null ? "ausente" : $"presente:{query.NumeroDaInscricao}"];
        PaginaDaApuracao pagina = paginador.Paginar(conjunto.Filtrar(filtro), query.Pagina, forma);
        return Result<PaginaApuradaDaHomologacao>.Success(new(pagina, vigente.VersaoConfiguracaoId,
            ocorrencia.Ciclo.Numero, decisoes));
    }
}
