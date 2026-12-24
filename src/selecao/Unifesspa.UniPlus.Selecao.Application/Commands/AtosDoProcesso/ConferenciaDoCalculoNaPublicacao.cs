namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Abstractions;

using Domain.Enums;
using Domain.Errors;
using Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Domain.ValueObjects;

using DTOs;

using Services;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Confere, antes da primeira publicação de um item, se ele exige o cálculo da classificação e se o último cálculo dele pode ser publicado
/// (ADR-0196). A correção não passa por aqui: ela repete o cálculo do ato corrigido.
/// </summary>
/// <remarks>
/// Quem publica mantém o processo travado em modo exclusivo desde antes de ler a versão vigente, então nenhum cálculo do processo é gravado
/// entre a conferência e a gravação do ato.
/// </remarks>
public sealed class ConferenciaDoCalculoNaPublicacao(
    ILeitorDoUltimoCalculoDaClassificacao ultimos, ComparacaoDoCalculoComOsDadosAtuais comparacao)
{
    private static readonly DomainError Ausente = new(
        PublicacaoDoResultadoErrorCodes.CalculoAusente, "Este resultado ainda não tem cálculo da classificação.");

    private static readonly DomainError NaoChegouAoFim = new(
        PublicacaoDoResultadoErrorCodes.CalculoNaoChegouAoFim, "O cálculo da classificação parou num empate sem decisão na última vaga.");

    internal async Task<CalculoNaPublicacaoConferido> ConferirAsync(
        PedidoDoAtoConferido pedido, ProdutoDoEditalConferido produto, CancellationToken cancellationToken)
    {
        if (pedido.Pedido.Correcao.Situacao != SituacaoDaCorrecaoPedida.SemCorrecao || produto is not { DoItem.Count: 0, Declarado: { } declarado })
            return CalculoNaPublicacaoConferido.SemCalculo;
        ExigenciaDoCalculoNaPublicacao exigencia = ConferenciaDaExigenciaDoCalculo.Conferir(declarado.Vigente.Configuracao, declarado.Produto.Id);
        if (exigencia.Recusas.Count > 0) return CalculoNaPublicacaoConferido.Recusado(exigencia.Recusas);
        return exigencia.CalculoExigido
            ? await DoUltimoCalculoAsync(pedido, declarado, cancellationToken).ConfigureAwait(false)
            : CalculoNaPublicacaoConferido.SemCalculo;
    }

    private async Task<CalculoNaPublicacaoConferido> DoUltimoCalculoAsync(
        PedidoDoAtoConferido pedido, ItemDeclaradoPelaVersaoVigente declarado, CancellationToken cancellationToken)
    {
        OcorrenciaDoItemDoEdital item = declarado.Ocorrencia(pedido.Dados.ProcessoSeletivoId);
        UltimoCalculoDaClassificacao? calculo = await ultimos.LerAsync(item, cancellationToken).ConfigureAwait(false);
        if (calculo is null) return CalculoNaPublicacaoConferido.Recusado(Ausente);
        Result<CalculoComparado> comparado = await comparacao.CompararAsync(pedido.Dados.ProcessoSeletivoId, declarado.Produto.Id,
            declarado.Vigente, calculo, pedido.Estado!.Value.Instante.Instante, cancellationToken).ConfigureAwait(false);
        return comparado.IsSuccess
            ? Decidir(new(calculo.Id, item), calculo.Situacao, comparado.Value!)
            : CalculoNaPublicacaoConferido.Recusado(comparado.Error!);
    }

    // O cálculo desatualizado será refeito: se ele parou num empate já não importa.
    private static CalculoNaPublicacaoConferido Decidir(CalculoAPublicar calculo, SituacaoDoCalculo situacao, CalculoComparado comparado)
    {
        if (comparado.Motivo is { } motivo)
            return CalculoNaPublicacaoConferido.Recusado([Desatualizado(motivo), .. comparado.Causas ?? []]);
        return situacao == SituacaoDoCalculo.Concluido
            ? new([], calculo)
            : CalculoNaPublicacaoConferido.Recusado(NaoChegouAoFim);
    }

    private static DomainError Desatualizado(MotivoDaDesatualizacaoDoCalculo motivo) => new(PublicacaoDoResultadoErrorCodes.CalculoDesatualizado,
        $"O cálculo da classificação está desatualizado e terá de ser refeito. {motivo.Rotulo()}.");
}
