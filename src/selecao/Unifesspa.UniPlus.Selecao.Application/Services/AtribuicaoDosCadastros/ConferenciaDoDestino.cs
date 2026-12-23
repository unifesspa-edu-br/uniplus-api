namespace Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>A designação de destino, nula quando não foi informada ou não é da banca, e as recusas que dependem só dela.</summary>
internal sealed record DestinoConferido(DesignacaoNaBanca? Designacao, IReadOnlyList<FieldError> Recusas);

/// <summary>
/// Confere quem vai receber os cadastros: está em exercício na banca e não tem inscrição enviada no processo. As duas recusas são
/// independentes quando a designação é da banca.
/// </summary>
public sealed class ConferenciaDoDestino(IDesignacoesDeQuemAvaliaRepository designacoes, IInscricaoDoSujeitoNoProcesso inscricoes)
{
    internal async Task<DestinoConferido> ConferirAsync(AtribuirCadastrosCommand command, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        if (command.DesignacaoId is not { } designacaoId)
        {
            return new(null, []);
        }

        DesignacaoNaBanca? designacao = await designacoes
            .ObterDaBancaAsync(designacaoId, command.AtoAutorizado.Vinculos.BancaId, cancellationToken).ConfigureAwait(false);
        return designacao is null
            ? new(null, [Recusa(AvaliacaoDaConvocacaoErrors.DestinoIndisponivel())])
            : new(designacao, await RecusasAsync(command.ProcessoSeletivoId, designacao, instante, cancellationToken).ConfigureAwait(false));
    }

    private async Task<IReadOnlyList<FieldError>> RecusasAsync(Guid processoId, DesignacaoNaBanca designacao, DateTimeOffset instante,
        CancellationToken cancellationToken)
    {
        DesignacaoNaBanca? emExercicio = await designacoes
            .ObterEmExercicioAsync(designacao.BancaId, designacao.Pessoa, instante, cancellationToken).ConfigureAwait(false);
        bool inscrita = await inscricoes
            .TemInscricaoEnviadaAsync(designacao.Pessoa.Emissor, designacao.Pessoa.ContaId, processoId, cancellationToken).ConfigureAwait(false);
        List<FieldError> recusas = [];
        if (emExercicio?.Id != designacao.Id) recusas.Add(Recusa(AvaliacaoDaConvocacaoErrors.DestinoIndisponivel()));
        if (inscrita) recusas.Add(Recusa(ComposicaoDaBancaErrors.ImpedidaPorInscricaoNoProcesso()));
        return recusas;
    }

    private static FieldError Recusa(DomainError erro) => new("designacaoId", erro);
}
