namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Recusa registrar o parecer, devolver o cadastro ou concluir o reexame de uma inscrição cancelada.</summary>
public sealed class ConferenciaDaInscricaoDoCadastro(IInscricaoRepository inscricoes)
{
    /// <summary>A recusa quando a inscrição está cancelada; nula quando não está.</summary>
    internal async Task<DomainError?> RecusaDaCanceladaAsync(Guid inscricaoId, CancellationToken cancellationToken)
    {
        VinculoDaInscricao inscricao = await inscricoes.ObterVinculoAsync(inscricaoId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"A inscrição {inscricaoId} do cadastro não foi encontrada.");
        return inscricao.ConferirNaoCancelada();
    }
}
