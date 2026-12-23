namespace Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Ingresso.Application.DTOs;
using Unifesspa.UniPlus.Ingresso.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Ingresso.Application.Permissoes;
using Unifesspa.UniPlus.Ingresso.Application.Queries.Chamadas;
using Unifesspa.UniPlus.Ingresso.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// Os convocados de uma chamada, pelo número da inscrição. Cada inscrição exibida é registrada antes de a página ser
/// entregue; sem o registro, nada se entrega.
/// </summary>
public sealed class ConsultaDosConvocados(
    ConsultaDasChamadas chamadas,
    IChamadasDaFaseReader leitor,
    INumerosDasInscricoes numeros,
    IAcessoNaFaseDoProcesso acessos)
{
    public async Task<Result<PaginaDeConvocacoesDto>> ListarAsync(ListarConvocacoesDaChamadaQuery pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        Result<ResumoDaChamada> chamada = await chamadas
            .LocalizarAsync(pedido.ProcessoSeletivoId, pedido.FaseId, pedido.ChamadaId, cancellationToken)
            .ConfigureAwait(false);

        return chamada.IsFailure
            ? Result<PaginaDeConvocacoesDto>.Failure(chamada.Error!)
            : await RegistrarEEntregarAsync(
                    pedido, await LerPaginaAsync(pedido, cancellationToken).ConfigureAwait(false), cancellationToken)
                .ConfigureAwait(false);
    }

    private Task<PaginaDeConvocados> LerPaginaAsync(ListarConvocacoesDaChamadaQuery pedido, CancellationToken cancellationToken) =>
        leitor.ListarConvocadosAsync(
            pedido.ChamadaId, pedido.AfterSortKey, pedido.AfterId, pedido.Limit, pedido.Direction, cancellationToken);

    private async Task<Result<PaginaDeConvocacoesDto>> RegistrarEEntregarAsync(
        ListarConvocacoesDaChamadaQuery pedido, PaginaDeConvocados pagina, CancellationToken cancellationToken)
    {
        Guid[] inscricoes = [.. pagina.Itens.Select(static convocado => convocado.InscricaoId)];
        IReadOnlyDictionary<Guid, string> lidos = await numeros
            .LerAsync(pedido.ProcessoSeletivoId, inscricoes, cancellationToken)
            .ConfigureAwait(false);
        DecisoesDaProjecao decisoes = await DecidirClassesAsync(pedido, cancellationToken).ConfigureAwait(false);
        AcessoNaFase acesso = await RegistrarAsync(pedido, inscricoes, decisoes, cancellationToken).ConfigureAwait(false);

        return acesso.Resultado == ResultadoDoAcesso.Permitido
            ? Result<PaginaDeConvocacoesDto>.Success(Montar(pagina, lidos, decisoes))
            : Result<PaginaDeConvocacoesDto>.Failure(acesso.Recusa!);
    }

    private Task<DecisoesDaProjecao> DecidirClassesAsync(ListarConvocacoesDaChamadaQuery pedido, CancellationToken cancellationToken) =>
        acessos.DecidirClassesAsync(
            new PortaDosDadosDosConvocados(), ProtecaoDeclaradaNoDto.Pares<ConvocacaoDaChamadaDto>(),
            pedido.ProcessoSeletivoId, pedido.FaseId, cancellationToken);

    // Cada inscrição tem um registro só, com a classe mais alta que a linha mostra.
    private Task<AcessoNaFase> RegistrarAsync(
        ListarConvocacoesDaChamadaQuery pedido, Guid[] inscricoes, DecisoesDaProjecao decisoes, CancellationToken cancellationToken)
    {
        PermissionRequirement exercida = decisoes.Permitidas
            .Select(static permitida => permitida.Requisito)
            .MaxBy(static requisito => requisito.Sensibilidade) ?? PermissaoIngresso.ConvocacoesConsultar.Requisito;

        return acessos.RegistrarInscricoesExibidasAsync(
            exercida, pedido.ProcessoSeletivoId, pedido.FaseId, inscricoes, cancellationToken);
    }

    // Só se convoca inscrição enviada, que tem número: faltar um é erro de programa.
    private static PaginaDeConvocacoesDto Montar(
        PaginaDeConvocados pagina, IReadOnlyDictionary<Guid, string> numeros, DecisoesDaProjecao decisoes) => new(
        [.. pagina.Itens.Select(convocado => ConvocacaoDaChamadaDto.De(convocado, numeros[convocado.InscricaoId], decisoes))],
        pagina.Anterior,
        pagina.Proximo);
}
