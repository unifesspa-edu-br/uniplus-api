namespace Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Ingresso.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Ingresso.Application.Permissoes;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// Quem um curso da proposta convocaria, com os dados das pessoas, para a unidade conferir antes de publicar. O acesso a
/// cada inscrição é registrado antes de os dados serem lidos e decifrados; sem o registro, nada se lê nem se entrega.
/// </summary>
public sealed class ConsultaDosConvocadosDaProposta(
    LeituraDaProposta leitura, IAcessoNaFaseDoProcesso acessos, DadosDosConvocados dados)
{
    public async Task<Result<ConvocadosDaPropostaDto>> ListarAsync(
        PedidoDaProposta pedido, Guid ofertaCursoId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        Result<PropostaLida> lida = await leitura.LerAsync(pedido, cancellationToken).ConfigureAwait(false);
        if (lida.IsFailure)
        {
            return Result<ConvocadosDaPropostaDto>.ValidationFailure(lida.Errors);
        }

        Result<OfertaNaVersaoVigente> oferta = lida.Value!.Curso(ofertaCursoId);
        return oferta.IsFailure
            ? Result<ConvocadosDaPropostaDto>.Failure(oferta.Error!)
            : await RegistrarEEntregarAsync(pedido, lida.Value, oferta.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ConvocadosDaPropostaDto>> RegistrarEEntregarAsync(
        PedidoDaProposta pedido, PropostaLida lida, OfertaNaVersaoVigente oferta, CancellationToken cancellationToken)
    {
        ConvocadoNaProposta[] convocados = [.. lida.ConvocadosDoCurso(oferta.OfertaCursoId)];
        DecisoesDaProjecao decisoes = await DecidirClassesAsync(pedido, lida, cancellationToken).ConfigureAwait(false);
        AcessoNaFase acesso = await RegistrarAsync(pedido, convocados, decisoes, cancellationToken).ConfigureAwait(false);

        return acesso.Resultado != ResultadoDoAcesso.Permitido
            ? Result<ConvocadosDaPropostaDto>.Failure(acesso.Recusa!)
            : await EntregarAsync(pedido, lida, oferta, convocados, decisoes, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ConvocadosDaPropostaDto>> EntregarAsync(
        PedidoDaProposta pedido, PropostaLida lida, OfertaNaVersaoVigente oferta, ConvocadoNaProposta[] convocados,
        DecisoesDaProjecao decisoes, CancellationToken cancellationToken)
    {
        DadosLidosDosConvocados lidos = await dados
            .LerAsync(
                pedido.ProcessoSeletivoId, oferta.OfertaCursoId, lida.Fase.DadoDeElegibilidadeDoFada, Ids(convocados), decisoes,
                cancellationToken)
            .ConfigureAwait(false);
        return Result<ConvocadosDaPropostaDto>.Success(new ConvocadosDaPropostaDto(
            lida.Proposta.CalcularResumo(), MontagemDosConvocados.Montar(convocados, oferta, lidos)));
    }

    private Task<DecisoesDaProjecao> DecidirClassesAsync(
        PedidoDaProposta pedido, PropostaLida lida, CancellationToken cancellationToken) =>
        acessos.DecidirClassesAsync(
            new PortaDosDadosDosConvocados(), ClassesDaLista(lida), pedido.ProcessoSeletivoId, pedido.FaseId, cancellationToken);

    // O pedido do FADA é o único dado sensível da lista: no processo sem o acréscimo ele não sai, e a permissão dele não é
    // exercida nem registrada.
    private static IEnumerable<(NaturezaDoItem Natureza, ClassificacaoDeProtecao Classificacao)> ClassesDaLista(PropostaLida lida) =>
        ProtecaoDeclaradaNoDto.Pares<ConvocadoDaPropostaDto>()
            .Where(par => lida.Fase.DadoDeElegibilidadeDoFada is not null || par.Classificacao != ClassificacaoDeProtecao.Sensivel);

    // Cada inscrição tem um registro só, com a classe mais alta que a linha mostra.
    private Task<AcessoNaFase> RegistrarAsync(
        PedidoDaProposta pedido, ConvocadoNaProposta[] convocados, DecisoesDaProjecao decisoes, CancellationToken cancellationToken) =>
        acessos.RegistrarInscricoesExibidasAsync(
            PortaDosDadosDosConvocados.PermissaoExercida(decisoes), pedido.ProcessoSeletivoId, pedido.FaseId, Ids(convocados),
            cancellationToken);

    private static Guid[] Ids(ConvocadoNaProposta[] convocados) =>
        [.. convocados.Select(static convocado => convocado.InscricaoId)];
}
