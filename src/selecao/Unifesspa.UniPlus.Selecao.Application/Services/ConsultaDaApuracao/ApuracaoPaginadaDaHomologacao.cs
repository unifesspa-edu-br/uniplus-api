namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

using System.Globalization;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ApuracaoPaginadaDaHomologacao(ConfiguracaoVigenteDoProcesso configuracoes, ResolvedorDaOcorrenciaDaHomologacao resolvedor,
    ProjetorDaApuracao projetor, ApuradorDaConsulta apurador, IPaginadorEmMemoria paginador,
    TimeProvider relogio)
{
    internal async Task<Result<PaginaApuradaDaHomologacao>> ApurarPaginaAsync(PedidoDaApuracaoPaginada query, CancellationToken cancellationToken)
    {
        DateTimeOffset instante = relogio.GetUtcNow();
        Result<ConfiguracaoVigente> vigente = await configuracoes.LerAsync(query.ProcessoSeletivoId, instante, cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure) return Result<PaginaApuradaDaHomologacao>.ValidationFailure(vigente.Errors);
        DecisoesDaProjecao decisoes = await projetor.DecidirAsync(query.ProcessoSeletivoId, query.Ato, cancellationToken).ConfigureAwait(false);
        if (decisoes.DecisaoDo(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Interno) is null)
            return Result<PaginaApuradaDaHomologacao>.Failure(AcessoAoProcesso.NaoEncontrado());
        if (query.Ato.RecusaPorConfiguracaoAlterada(vigente.Value!.VersaoConfiguracaoId) is { } recusa)
            return Result<PaginaApuradaDaHomologacao>.ValidationFailure([new FieldError(null, recusa)]);
        return await ApurarAsync(query, vigente.Value!, decisoes, instante, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<PaginaApuradaDaHomologacao>> ApurarAsync(PedidoDaApuracaoPaginada query,
        ConfiguracaoVigente vigente, DecisoesDaProjecao decisoes, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<HomologacaoResolvida> ocorrencia = await resolvedor.ResolverDaFaseAsync(query.ProcessoSeletivoId,
            query.Ato.TipoFaseOrigemId, vigente.NumeroDaVersao, cancellationToken).ConfigureAwait(false);
        if (ocorrencia.IsFailure) throw new InvalidOperationException("A ocorrência da homologação é inconsistente.");
        Result<ConjuntoApurado> conjunto = await apurador.ApurarAsync(ocorrencia.Value!.Ocorrencia, vigente.NumeroDaVersao, instante, AlcanceDaBancaNasInscricoes.FiltroDa(vigente, query.Ato), cancellationToken).ConfigureAwait(false);
        if (conjunto.IsFailure) return Result<PaginaApuradaDaHomologacao>.ValidationFailure(conjunto.Errors);
        return Paginar(query, vigente, ocorrencia.Value, conjunto.Value!, decisoes);
    }

    private Result<PaginaApuradaDaHomologacao> Paginar(PedidoDaApuracaoPaginada query,
        ConfiguracaoVigente vigente, HomologacaoResolvida ocorrencia, ConjuntoApurado conjunto, DecisoesDaProjecao decisoes)
    {
        string?[] forma = [vigente.VersaoConfiguracaoId.ToString("D"), ocorrencia.Ciclo.Numero.ToString(CultureInfo.InvariantCulture),
            query.Filtro.Sugestao?.Codigo(), query.Filtro.SituacaoDoParecer?.Codigo(), query.Filtro.NumeroDaInscricao];
        PaginaEmMemoria<LinhaApurada> pagina = paginador.Paginar(conjunto.Filtrar(query.Filtro).Itens, query.Pagina, forma);
        return Result<PaginaApuradaDaHomologacao>.Success(new(pagina, vigente.VersaoConfiguracaoId,
            ocorrencia.Ciclo.Numero, decisoes, ocorrencia.Ciclo.EstaPublicado));
    }
}
