namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Prepara a publicação do resultado definitivo de uma chamada, sem gravá-la.</summary>
public sealed class PreparacaoDaPublicacaoDoDefinitivoDaChamada(
    ConferenciaDoPedidoDoAto pedidos, LocalizacaoDaChamada localizacao, LeituraDosCiclosDosItens ciclos,
    ConferenciaDosPreliminaresDoDefinitivoDaChamada preliminares, ConferenciaDoTipoDoItem tipos,
    IUserContext usuario, JulgamentosDosRecursosDosPreliminares julgamentos)
{
    internal async Task<Result<AtoAPublicar>> PrepararAsync(
        PublicarResultadoDefinitivoDaChamadaCommand pedido, Guid faseId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        PedidoDoAtoConferido conferido = await pedidos.ConferirAsync(pedido, [], faseId, cancellationToken).ConfigureAwait(false);
        return conferido.Estado is { } estado
            ? await LocalizarAsync(pedido, faseId, conferido, estado.Instante, cancellationToken).ConfigureAwait(false)
            : conferido.Reunir([], [], static () => throw new InvalidOperationException("O pedido sem estado conferido não monta ato."));
    }

    private async Task<Result<AtoAPublicar>> LocalizarAsync(PublicarResultadoDefinitivoDaChamadaCommand pedido, Guid faseId,
        PedidoDoAtoConferido conferido, InstanteDoComando instante, CancellationToken cancellationToken)
    {
        Result<ChamadaDoDefinitivoLocalizada> chamada = await localizacao.LocalizarDefinitivoAsync(
            pedido.ProcessoSeletivoId, faseId, pedido.ChamadaId, pedido.ProdutoId, instante.Instante, cancellationToken).ConfigureAwait(false);
        if (chamada.IsFailure) return Result<AtoAPublicar>.Failure(chamada.Error!);
        Result<CiclosDosItensDoEdital> lidos = await ciclos.LerAsync(pedido.ProcessoSeletivoId,
            chamada.Value!.Origem.NumeroDaVersaoVigente, cancellationToken).ConfigureAwait(false);
        return lidos.IsFailure ? Result<AtoAPublicar>.Failure(lidos.Error!)
            : await ConferirAsync(pedido, conferido, chamada.Value, lidos.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<AtoAPublicar>> ConferirAsync(PublicarResultadoDefinitivoDaChamadaCommand pedido,
        PedidoDoAtoConferido conferido, ChamadaDoDefinitivoLocalizada chamada, CiclosDosItensDoEdital lidos, CancellationToken cancellationToken)
    {
        IdentidadeDoItemDoEdital identidade = Identidade(chamada);
        if (lidos.Cadeias.PublicacoesOriginaisDe(new(identidade.Chave, pedido.ChamadaId, BancaId: null)).Count > 0)
            return Result<AtoAPublicar>.Failure(ResultadoDaChamadaErrors.JaPublicado());
        ResultadoDaConferenciaDosPreliminares resultado = await preliminares.ConferirAsync(chamada, lidos, cancellationToken).ConfigureAwait(false);
        return await ReunirAsync(pedido, conferido, chamada, resultado, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<AtoAPublicar>> ReunirAsync(PublicarResultadoDefinitivoDaChamadaCommand pedido, PedidoDoAtoConferido conferido,
        ChamadaDoDefinitivoLocalizada chamada, ResultadoDaConferenciaDosPreliminares preliminares, CancellationToken cancellationToken)
    {
        Result<TipoAtoPublicadoView> tipo = await tipos.TipoAsync(
            ProjecaoDosProdutosPrevistos.ProdutoDeclarado(chamada.Versao.Lida.Configuracao, pedido.ProdutoId)!,
            chamada.Versao.Lida.DadosDeCatalogo.TiposDeAtoCongelados!, conferido.Estado!.Value.Instante.Dia, cancellationToken).ConfigureAwait(false);
        PoliticaConferida politica = tipo.IsSuccess ? ConfirmacaoDaPoliticaDeDivulgacao.Conferir(tipo.Value!,
            pedido.PoliticaDeDivulgacaoConfirmada, usuario.UserId, chamada.Versao.Lida.Configuracao) : PoliticaConferida.NaoConferida;
        Result<AtoAPublicar> preparado = (conferido with { Impedimentos = preliminares.Recusas }).Reunir(tipo.Errors, politica.Recusas,
            () => Montar(conferido, chamada, preliminares.PublicacoesVigentes, tipo.Value!, politica.ContaId));
        return preparado.IsFailure ? preparado : await ComporAsync(preparado.Value!, preliminares.PublicacoesOriginaisPorPreliminar, pedido.ChamadaId, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<AtoAPublicar>> ComporAsync(AtoAPublicar preparado,
        IReadOnlyList<AtoDoProcesso>[] publicacoes, Guid chamadaId, CancellationToken cancellationToken)
    {
        IReadOnlyList<JulgamentoComposto> encontrados = await julgamentos.ListarAsync(
            preparado.Dados.ProcessoSeletivoId, publicacoes, chamadaId, cancellationToken).ConfigureAwait(false);
        return Result<AtoAPublicar>.Success(preparado with
        {
            JulgamentosCompostos = encontrados,
        });
    }

    private static AtoAPublicar Montar(PedidoDoAtoConferido pedido, ChamadaDoDefinitivoLocalizada chamada,
        AtoDoProcesso?[] atuais, TipoAtoPublicadoView tipo, string? contaId) =>
        pedido.Ato(tipo, PublicacaoDoItemDoEdital.Original(Identidade(chamada), PublicacaoDoItemDoEdital.PrimeiroCiclo,
            contexto: new ContextoDaPublicacao(chamada.Chamada.ChamadaId, chamada.Versao.Congelada.Id)), contaId) with
        {
            Orgao = chamada.Origem.SiglaDaUnidade,
            PreliminaresDoDefinitivo = [.. atuais.Select(static ato => ato!.Id)],
        };

    private static IdentidadeDoItemDoEdital Identidade(ChamadaDoDefinitivoLocalizada chamada) =>
        IdentidadeDoItemDoEdital.Dos(chamada.Versao.Lida.Configuracao.Cronograma.CronogramaFases,
            chamada.Versao.Lida.Configuracao.Avaliacao.Etapas)[chamada.Produto.ItemId];
}
