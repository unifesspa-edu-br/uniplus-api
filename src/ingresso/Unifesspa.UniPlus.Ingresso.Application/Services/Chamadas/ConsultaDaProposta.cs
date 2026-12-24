namespace Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Ingresso.Application.DTOs;
using Unifesspa.UniPlus.Ingresso.Application.Permissoes;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// Os totais da lista que a próxima chamada teria, sem as pessoas, e, para quem pode ver os dados sensíveis, as análises
/// que não têm banca para elas.
/// </summary>
public sealed class ConsultaDaProposta(
    LeituraDaProposta leitura, IAcessoNaFaseDoProcesso acessos, IAnalisesSemBancaDosConvocados semBanca, TimeProvider relogio)
{
    public async Task<Result<PropostaDaChamadaDto>> ObterAsync(PedidoDaProposta pedido, CancellationToken cancellationToken)
    {
        Result<PropostaLida> lida = await leitura.LerAsync(pedido, cancellationToken).ConfigureAwait(false);

        return lida.IsFailure
            ? Result<PropostaDaChamadaDto>.ValidationFailure(lida.Errors)
            : Result<PropostaDaChamadaDto>.Success(PropostaDaChamadaDto.De(lida.Value!.Proposta,
                await SemBancaAsync(pedido, lida.Value.Proposta, cancellationToken).ConfigureAwait(false)));
    }

    // A falta de banca é dado sensível (ADR-0187): sem a permissão, as bancas não são consultadas e o campo não vem.
    private async Task<AnalisesSemBanca?> SemBancaAsync(
        PedidoDaProposta pedido, PropostaDaChamada proposta, CancellationToken cancellationToken) =>
        await PodeVerDadoSensivelAsync(pedido, cancellationToken).ConfigureAwait(false)
            ? await semBanca.ApurarAsync(pedido.ProcessoSeletivoId, pedido.FaseId, proposta.VersaoConfiguracaoId,
                [.. proposta.Cursos.SelectMany(static curso => curso.Convocados)
                    .Select(static convocado => convocado.Grupo.Modalidade.Codigo).Distinct(StringComparer.Ordinal)],
                relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false)
            : null;

    private async Task<bool> PodeVerDadoSensivelAsync(PedidoDaProposta pedido, CancellationToken cancellationToken)
    {
        DecisoesDaProjecao decisoes = await acessos.DecidirClassesAsync(
            new PortaDosDadosDosConvocados(), [(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Sensivel)],
            pedido.ProcessoSeletivoId, pedido.FaseId, cancellationToken).ConfigureAwait(false);

        return decisoes.Permite(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Sensivel);
    }
}
