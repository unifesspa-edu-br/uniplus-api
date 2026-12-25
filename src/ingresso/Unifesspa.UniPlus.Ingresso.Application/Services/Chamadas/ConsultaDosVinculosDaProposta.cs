namespace Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Ingresso.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Ingresso.Application.Permissoes;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// O vínculo ativo de graduação de quem um curso da proposta convocaria. A lista dos convocados não espera esta consulta. O
/// acesso a cada inscrição é registrado antes; sem o registro, nada se consulta nem se entrega.
/// </summary>
public sealed class ConsultaDosVinculosDaProposta(
    LeituraDaProposta leitura, IAcessoNaFaseDoProcesso acessos, INumerosDasInscricoes numeros, IConsultaDoVinculoDasInscricoes vinculos)
{
    public async Task<Result<VinculosDaPropostaDto>> ConsultarAsync(
        PedidoDaProposta pedido, Guid ofertaCursoId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        Result<PropostaLida> lida = await leitura.LerAsync(pedido, cancellationToken).ConfigureAwait(false);
        if (lida.IsFailure)
        {
            return Result<VinculosDaPropostaDto>.ValidationFailure(lida.Errors);
        }

        Result<OfertaNaVersaoVigente> curso = lida.Value!.Curso(ofertaCursoId);
        return curso.IsFailure
            ? Result<VinculosDaPropostaDto>.Failure(curso.Error!)
            : await RegistrarEConsultarAsync(pedido, lida.Value, Ids(lida.Value, ofertaCursoId), cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<VinculosDaPropostaDto>> RegistrarEConsultarAsync(
        PedidoDaProposta pedido, PropostaLida lida, Guid[] inscricoes, CancellationToken cancellationToken)
    {
        AcessoNaFase acesso = await DecidirERegistrarAsync(pedido, inscricoes, cancellationToken).ConfigureAwait(false);

        return acesso.Resultado != ResultadoDoAcesso.Permitido
            ? Result<VinculosDaPropostaDto>.Failure(acesso.Recusa!)
            : Result<VinculosDaPropostaDto>.Success(new VinculosDaPropostaDto(
                lida.Proposta.CalcularResumo(),
                await LerAsync(pedido.ProcessoSeletivoId, lida, inscricoes, cancellationToken).ConfigureAwait(false)));
    }

    // Sem a decisão de cada classe, os campos protegidos não saem na resposta.
    private async Task<AcessoNaFase> DecidirERegistrarAsync(PedidoDaProposta pedido, Guid[] inscricoes, CancellationToken cancellationToken)
    {
        DecisoesDaProjecao decisoes = await acessos
            .DecidirClassesAsync(
                new PortaDosDadosDosConvocados(), ProtecaoDeclaradaNoDto.Pares<VinculoDoConvocadoDto>(), pedido.ProcessoSeletivoId,
                pedido.FaseId, cancellationToken)
            .ConfigureAwait(false);
        return await acessos
            .RegistrarInscricoesExibidasAsync(
                PortaDosDadosDosConvocados.PermissaoExercida(decisoes), pedido.ProcessoSeletivoId, pedido.FaseId, inscricoes, cancellationToken)
            .ConfigureAwait(false);
    }

    // O sistema acadêmico só recebe o CPF de alguém quando o edital depende da resposta.
    private async Task<IReadOnlyList<VinculoDoConvocadoDto>> LerAsync(
        Guid processoSeletivoId, PropostaLida lida, Guid[] inscricoes, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, string> numerados = await numeros
            .LerAsync(processoSeletivoId, inscricoes, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, SituacaoDoVinculoAtivo> situacoes = lida.Fase.AlgumDocumentoDependeDoVinculo && inscricoes.Length > 0
            ? await vinculos.ConsultarAsync(processoSeletivoId, inscricoes, cancellationToken).ConfigureAwait(false)
            : inscricoes.ToDictionary(static id => id, static _ => SituacaoDoVinculoAtivo.NaoSeAplica);

        return [.. inscricoes.Select(id => new VinculoDoConvocadoDto
        {
            NumeroInscricao = Exigir(numerados, id, "o número"),
            VinculoAtivo = CodigoComRotulo<SituacaoDoVinculoAtivo>.De(Exigir(situacoes, id, "a situação do vínculo")),
        })];
    }

    private static Guid[] Ids(PropostaLida lida, Guid ofertaCursoId) =>
        [.. lida.ConvocadosDoCurso(ofertaCursoId).Select(static convocado => convocado.InscricaoId)];

    private static T Exigir<T>(IReadOnlyDictionary<Guid, T> lidos, Guid inscricaoId, string dado) =>
        lidos.TryGetValue(inscricaoId, out T? lido)
            ? lido
            : throw new InvalidOperationException($"Há convocado na proposta sem {dado}.");
}
