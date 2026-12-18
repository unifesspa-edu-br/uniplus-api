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

public sealed class ConsultaDaHomologacao(ConfiguracaoVigenteDoProcesso configuracoes, ResolvedorDaOcorrenciaDaHomologacao resolvedor,
    ProjetorDaApuracao projetor, ApuradorDaConsulta apurador, IPaginadorDaApuracao paginador,
    IProcessoSeletivoRepository processos, TimeProvider relogio)
{
    private static readonly DomainError NumeroNaoConsultavel = new(ApuracaoDaHomologacaoErrorCodes.NumeroNaoConsultavel,
        "Você não tem permissão para consultar o número de inscrição. Retire esse filtro.");

    internal async Task<Result<ConsultarApuracaoDaHomologacaoResult>> ConsultarAsync(ConsultarApuracaoDaHomologacaoQuery query, CancellationToken cancellationToken)
    {
        DateTimeOffset instante = relogio.GetUtcNow();
        Result<ConfiguracaoVigente> vigente = await configuracoes.LerAsync(query.ProcessoSeletivoId, instante, cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure) return Result<ConsultarApuracaoDaHomologacaoResult>.ValidationFailure(vigente.Errors);
        UnidadeENomeDoProcesso? processo = await processos.ObterUnidadeENomeAsync(query.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (processo is null) return Result<ConsultarApuracaoDaHomologacaoResult>.Failure(AcessoAoProcesso.NaoEncontrado());
        DecisoesDaProjecao decisoes = await projetor.DecidirAsync(query.ProcessoSeletivoId, processo.UnidadeId, cancellationToken).ConfigureAwait(false);
        FieldError[] recusas = Recusas(query, vigente.Value!, decisoes);
        if (recusas.Length > 0) return Result<ConsultarApuracaoDaHomologacaoResult>.ValidationFailure(recusas);
        return await ApurarAsync(query, vigente.Value!, decisoes, instante, cancellationToken).ConfigureAwait(false);
    }

    private static FieldError[] Recusas(ConsultarApuracaoDaHomologacaoQuery query, ConfiguracaoVigente vigente, DecisoesDaProjecao decisoes)
    {
        List<FieldError> recusas = [];
        if (vigente.VersaoConfiguracaoId != query.Ato.VersaoConfiguracaoId) recusas.Add(new FieldError(null, AtoAutorizadoDaBanca.ConfiguracaoMudou));
        if (query.NumeroDaInscricao is not null && !ProjetorDaApuracao.NumeroConsultavel(decisoes)) recusas.Add(new FieldError("numeroDaInscricao", NumeroNaoConsultavel));
        return [.. recusas];
    }

    private async Task<Result<ConsultarApuracaoDaHomologacaoResult>> ApurarAsync(ConsultarApuracaoDaHomologacaoQuery query,
        ConfiguracaoVigente vigente, DecisoesDaProjecao decisoes, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<HomologacaoResolvida> ocorrencia = await resolvedor.ResolverDaFaseAsync(query.ProcessoSeletivoId,
            query.Ato.TipoFaseOrigemId, vigente.NumeroDaVersao, cancellationToken).ConfigureAwait(false);
        if (ocorrencia.IsFailure) return Result<ConsultarApuracaoDaHomologacaoResult>.ValidationFailure(ocorrencia.Errors);
        Result<ConjuntoApurado> conjunto = await apurador.ApurarAsync(ocorrencia.Value!.Ocorrencia, vigente.NumeroDaVersao, instante, cancellationToken).ConfigureAwait(false);
        if (conjunto.IsFailure) return Result<ConsultarApuracaoDaHomologacaoResult>.ValidationFailure(conjunto.Errors);
        return await PaginarAsync(query, vigente, ocorrencia.Value, conjunto.Value!, decisoes, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ConsultarApuracaoDaHomologacaoResult>> PaginarAsync(ConsultarApuracaoDaHomologacaoQuery query,
        ConfiguracaoVigente vigente, HomologacaoResolvida ocorrencia, ConjuntoApurado conjunto, DecisoesDaProjecao decisoes, CancellationToken cancellationToken)
    {
        FiltroDaApuracao filtro = new(query.Sugestao, query.NumeroDaInscricao);
        string[] forma = [vigente.VersaoConfiguracaoId.ToString("D"), ocorrencia.CicloVigenteDoItem.ToString(CultureInfo.InvariantCulture),
            query.Sugestao.ToString(), query.NumeroDaInscricao is null ? "ausente" : $"presente:{query.NumeroDaInscricao}"];
        PaginaDaApuracao pagina = paginador.Paginar(conjunto.Filtrar(filtro), query.Pagina, forma);
        ApuracaoDaInscricaoDto[] itens = pagina.Itens.Select(linha => ConversaoDaApuracao.Converter(linha, ProjetorDaApuracao.NumeroConsultavel(decisoes))).ToArray();
        await projetor.RegistrarAsync(query.ProcessoSeletivoId, query.Ato, pagina.Itens, cancellationToken).ConfigureAwait(false);
        return Result<ConsultarApuracaoDaHomologacaoResult>.Success(new(itens, pagina.Anterior, pagina.Proximo, pagina.Total,
            vigente.VersaoConfiguracaoId, ocorrencia.CicloVigenteDoItem));
    }
}
