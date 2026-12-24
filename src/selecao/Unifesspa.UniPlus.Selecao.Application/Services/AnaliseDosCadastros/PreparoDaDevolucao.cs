namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A devolução com a justificativa já cifrada, pronta para ser gravada depois das conferências sob os bloqueios.</summary>
internal sealed record DevolucaoPreparada(Guid DevolucaoId, TextoSensivelCifrado Justificativa);

/// <summary>
/// O que se faz antes dos bloqueios: conferir a justificativa e cifrá-la. A cifra depende de outro serviço e não deve prender as
/// linhas. A recusa da justificativa só é respondida por quem chama, junto das recusas pela situação do cadastro.
/// </summary>
public sealed class PreparoDaDevolucao(ICifradorDoParecer cifrador)
{
    private const string CampoDaJustificativa = "justificativa";

    internal async Task<Result<DevolucaoPreparada>> PrepararAsync(string? justificativa, CancellationToken cancellationToken)
    {
        Result<TextoSensivel> conferida = JustificativaDeQuemConduz.Conferir(justificativa);
        if (conferida.IsFailure)
        {
            return Result<DevolucaoPreparada>.ValidationFailure([new(CampoDaJustificativa, conferida.Error!)]);
        }

        // O conteúdo cifrado leva o identificador da devolução.
        Guid devolucaoId = Guid.CreateVersion7();
        TextoSensivelCifrado cifrada = await cifrador
            .CifrarAsync(new ConteudoDaDevolucao(devolucaoId, conferida.Value!), cancellationToken).ConfigureAwait(false);
        return Result<DevolucaoPreparada>.Success(new(devolucaoId, cifrada));
    }
}
