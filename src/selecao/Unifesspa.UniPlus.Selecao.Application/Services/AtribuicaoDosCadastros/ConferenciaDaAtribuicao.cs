namespace Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal sealed record AtribuicaoConferida(DesignacaoNaBanca? Destino, IReadOnlyList<AvaliacaoDaConvocacao> Avaliacoes, IReadOnlyList<FieldError> Recusas);

/// <summary>Reúne, na ordem do contrato, as recusas de quem atribui cadastros: as do pedido, da versão vigente, do destino e dos cadastros.</summary>
public sealed class ConferenciaDaAtribuicao(IProcessoSeletivoRepository processos, ConferenciaDoDestino doDestino, ConferenciaDosCadastros dosCadastros)
{
    internal async Task<AtribuicaoConferida> ConferirAsync(AtribuirCadastrosCommand command, AtribuicaoPreparada preparada,
        DateTimeOffset instante, CancellationToken cancellationToken)
    {
        DomainError? daVersao = await ConfiguracaoDaBancaDoAto.RecusaDaVersaoAsync(
            processos, command.AtoAutorizado, command.ProcessoSeletivoId, instante, cancellationToken).ConfigureAwait(false);
        DestinoConferido destino = await doDestino.ConferirAsync(command.ProcessoSeletivoId, command.AtoAutorizado.Vinculos.BancaId,
            command.DesignacaoId, instante, cancellationToken).ConfigureAwait(false);
        CadastrosConferidos cadastros = await dosCadastros
            .ConferirAsync(command, preparada, destino.Designacao, instante, cancellationToken).ConfigureAwait(false);
        IEnumerable<FieldError> recusaDaVersao = daVersao is null ? [] : [new(null, daVersao)];
        return new(destino.Designacao, cadastros.Avaliacoes,
            [.. preparada.Pedido.Recusas, .. recusaDaVersao, .. destino.Recusas, .. cadastros.Recusas]);
    }
}
