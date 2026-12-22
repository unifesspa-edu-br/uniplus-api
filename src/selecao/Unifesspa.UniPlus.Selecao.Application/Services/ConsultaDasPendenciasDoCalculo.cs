namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Diz quais inscrições impedem o cálculo da classificação, com a mesma conferência do pedido de cálculo, e registra o acesso a cada
/// inscrição mostrada. Não trava o processo: lê tudo no mesmo instante, e a resposta vale para ele.
/// </summary>
public sealed class ConsultaDasPendenciasDoCalculo(ConfiguracaoVigenteDoProcesso configuracoes, ConferenciaDoCalculoDaClassificacao conferencia,
    ILeituraNoMesmoInstante leitura, IPaginadorEmMemoria paginador, IVerificadorDeAcesso verificador, TimeProvider relogio)
{
    /// <returns>A página, vazia quando ninguém tem a pendência, ou o que impede conferir as inscrições.</returns>
    internal async Task<Result<PaginaDePendenciasDoCalculo>> ListarAsync(ListarPendenciasDoCalculoQuery query, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> lida = await configuracoes.LerDaVersaoAsync(query.ProcessoSeletivoId, query.Item.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        if (lida.IsFailure) return Result<PaginaDePendenciasDoCalculo>.Failure(lida.Error!);
        Result<CalculoConferido> conferido = await leitura.LerAsync(cancelamento => conferencia.ConferirAsync(
            query.ProcessoSeletivoId, query.Item.ProdutoId, lida.Value!, relogio.GetUtcNow(), cancelamento), cancellationToken).ConfigureAwait(false);
        if (conferido.IsFailure) return Result<PaginaDePendenciasDoCalculo>.Failure(conferido.Error!);
        if (conferido.Value!.Inscricoes is not { } inscricoes)
            return Result<PaginaDePendenciasDoCalculo>.ValidationFailure([.. conferido.Value.Recusas.Select(static recusa => new FieldError(null, recusa))]);
        PaginaEmMemoria<LinhaDaPendencia> pagina = paginador.Paginar(Linhas(inscricoes.Pendencias, query.Causa), query.Pagina,
            [query.Item.VersaoConfiguracaoId.ToString("D"), query.Item.ProdutoId.ToString("D"), query.Causa.Codigo()]);
        return await RegistrarAcessoAsync(query, pagina, cancellationToken).ConfigureAwait(false)
            ? Result<PaginaDePendenciasDoCalculo>.Success(Montar(pagina, lida.Value!.Configuracao.Vagas))
            : Result<PaginaDePendenciasDoCalculo>.Failure(AcessoAoProcesso.NaoEncontrado());
    }

    private static LinhaDaPendencia[] Linhas(IReadOnlyList<PendenciaDoCalculo> pendencias, CausaDaPendenciaDoCalculo causa) =>
        [.. pendencias.Where(item => item.Causa == causa).GroupBy(static item => item.InscricaoId)
            .Select(static grupo => new LinhaDaPendencia(grupo.Key, [.. grupo])).OrderBy(static linha => linha.InscricaoId)];

    // O filtro da rota já registrou o acesso à classificação; aqui, um registro por inscrição mostrada, como nas outras listagens.
    private async Task<bool> RegistrarAcessoAsync(ListarPendenciasDoCalculoQuery query, PaginaEmMemoria<LinhaDaPendencia> pagina, CancellationToken cancellationToken)
    {
        if (pagina.Itens.Count == 0) return true;
        DecisaoDeAcesso decisao = await verificador.AvaliarAsync(PermissaoSelecao.ClassificacaoConsultar.Requisito,
            AcessoAoProcesso.ResourceDaClassificacao(query.Item.Fase, query.ProcessoSeletivoId), cancellationToken).ConfigureAwait(false);
        if (decisao is not DecisaoPermitida permitida) return false;
        await verificador.RegistrarParaCadaAsync(permitida, ResourceTiposSelecao.Inscricao,
            [.. pagina.Itens.Select(static linha => linha.InscricaoId)], resourceEhInscricao: true, cancellationToken).ConfigureAwait(false);
        return true;
    }

    private static PaginaDePendenciasDoCalculo Montar(PaginaEmMemoria<LinhaDaPendencia> pagina, VagasDeclaradas vagas)
    {
        IReadOnlyDictionary<Guid, string> cursos = RecusasDasPendenciasDoCalculo.NomesDosCursos(vagas);
        return new([.. pagina.Itens.Select(linha => new PendenciaDaInscricaoNoCalculoDto(linha.InscricaoId, linha.Pendencias[0].NumeroInscricao,
            [.. linha.Pendencias.OrderBy(static item => item.Opcao).Select(static item => item.OfertaCursoOrigemId).Distinct()
                .Select(curso => new CursoDaPendenciaDto(curso, cursos[curso]))],
            [.. linha.Pendencias.Select(static item => item.Edicao?.Codigo).OfType<string>().Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)]))],
            pagina.Anterior, pagina.Proximo, pagina.Total);
    }

    private sealed record LinhaDaPendencia(Guid InscricaoId, IReadOnlyList<PendenciaDoCalculo> Pendencias) : ILinhaDaInscricao;
}
