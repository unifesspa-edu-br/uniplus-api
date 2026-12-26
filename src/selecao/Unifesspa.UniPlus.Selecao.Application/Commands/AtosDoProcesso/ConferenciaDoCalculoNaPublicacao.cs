namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Services;

/// <summary>
/// Confere, antes da primeira publicação de um item, se ele exige o cálculo da classificação e se o último cálculo dele pode ser publicado,
/// no resultado preliminar com o parecer sobre cada inscrição quando alguma banca avalia a classificação (ADR-0196). A correção não passa
/// por aqui: ela repete o cálculo do ato corrigido. A recusa do tipo de ato ou do prazo de recurso não a impede: as recusas saem juntas.
/// </summary>
/// <remarks>
/// Quem publica mantém o processo travado em modo exclusivo desde antes de ler a versão vigente, então nenhum cálculo do processo é gravado
/// entre a conferência e a gravação do ato. Do item já recusado o cálculo não é conferido; com o documento do resultado informado, apura-se
/// só se o item exige cálculo, para a recusa do documento sair junto das demais.
/// </remarks>
public sealed class ConferenciaDoCalculoNaPublicacao(ConferenciaDoUltimoCalculo doUltimo)
{
    internal async Task<CalculoNaPublicacaoConferido> ConferirAsync(
        PedidoDoAtoConferido pedido, ProdutoDoEditalConferido produto, bool informaODocumento, CancellationToken cancellationToken)
    {
        bool recusadaNoCiclo = produto.PublicacaoNoCicloRecusada;
        if (pedido.Pedido.Correcao.Situacao != SituacaoDaCorrecaoPedida.SemCorrecao || produto.Declarado is not { } declarado
            || (recusadaNoCiclo && !informaODocumento))
            return CalculoNaPublicacaoConferido.SemCalculo;
        ExigenciaDoCalculoNaPublicacao exigencia = ConferenciaDaExigenciaDoCalculo.Conferir(declarado.Vigente.Configuracao, declarado.Produto.Id);
        if (exigencia is { Recusas.Count: 0, CalculoExigido: false }) return CalculoNaPublicacaoConferido.NaoExigidoPeloItem;
        if (recusadaNoCiclo) return CalculoNaPublicacaoConferido.SemCalculo;
        return exigencia.Recusas.Count > 0
            ? CalculoNaPublicacaoConferido.Recusado(exigencia.Recusas)
            : await doUltimo.ConferirAsync(declarado.Ocorrencia(pedido.Dados.ProcessoSeletivoId), declarado.Produto.Id, declarado.Vigente,
                pedido.Estado!.Value.Instante.Instante, cancellationToken).ConfigureAwait(false);
    }
}
