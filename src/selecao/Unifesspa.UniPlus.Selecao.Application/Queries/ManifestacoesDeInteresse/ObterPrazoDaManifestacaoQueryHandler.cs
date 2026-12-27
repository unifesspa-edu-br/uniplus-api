namespace Unifesspa.UniPlus.Selecao.Application.Queries.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.ManifestacoesDeInteresse;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

/// <summary>
/// Lê o prazo atual da chamada, pela fase organizada em chamadas. O prazo gravado em outra fase responde como o prazo não
/// encontrado.
/// </summary>
public sealed class ObterPrazoDaManifestacaoQueryHandler(
    ConferenciaDaChamadaConsultada chamadas, IPrazosDaManifestacaoDeInteresseRepository prazos)
{
    // Quem define o prazo também o consulta; as mesmas permissões estão na rota.
    private static readonly PermissaoSelecao[] PermissoesQueConsultam =
        [PermissaoSelecao.ManifestacoesDeInteresseConsultar, PermissaoSelecao.ManifestacoesDeInteresseDefinirPrazo];

    public async Task<Result<PrazoDaManifestacaoDto>> Handle(ObterPrazoDaManifestacaoQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        Result<ChamadaConsultada> chamada = await chamadas
            .ConferirAsync(query.ProcessoSeletivoId, query.FaseId, query.NumeroDaChamada, PermissoesQueConsultam, cancellationToken)
            .ConfigureAwait(false);
        if (chamada.IsFailure)
        {
            return Result<PrazoDaManifestacaoDto>.ValidationFailure(chamada.Errors);
        }

        PrazoDaManifestacaoDeInteresse? prazo = await prazos
            .ObterVigenteAsync(query.ProcessoSeletivoId, chamada.Value!.Numero, cancellationToken).ConfigureAwait(false);
        return PrazoDaFase(prazo, chamada.Value.FaseChave);
    }

    // O prazo gravado em outra fase não se alcança por esta: a resposta é a do prazo não encontrado.
    private static Result<PrazoDaManifestacaoDto> PrazoDaFase(PrazoDaManifestacaoDeInteresse? prazo, ChaveLocal faseChave) =>
        prazo is null || prazo.FaseChave != faseChave
            ? Result<PrazoDaManifestacaoDto>.Failure(NaoEncontrado())
            : Result<PrazoDaManifestacaoDto>.Success(new(prazo.NumeroDaChamada.Valor, prazo.Inicio, prazo.Fim, prazo.DefinidoEm));

    private static DomainError NaoEncontrado() => new(
        ManifestacaoDeInteresseErrorCodes.PrazoNaoEncontrado,
        "Esta chamada ainda não tem prazo de manifestação de interesse definido.");
}
