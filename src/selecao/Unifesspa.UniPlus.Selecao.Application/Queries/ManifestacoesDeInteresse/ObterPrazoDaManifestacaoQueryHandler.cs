namespace Unifesspa.UniPlus.Selecao.Application.Queries.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

/// <summary>
/// Lê o prazo atual da chamada. O prazo é do processo e da chamada, e a permissão vale na unidade da fase: por isso a
/// consulta só responde pela fase organizada em chamadas, e não pela de outra unidade do mesmo processo.
/// </summary>
public sealed class ObterPrazoDaManifestacaoQueryHandler(
    ConfiguracaoVigenteDoProcesso configuracoes, IPrazosDaManifestacaoDeInteresseRepository prazos, TimeProvider relogio)
{
    public async Task<Result<PrazoDaManifestacaoDto>> Handle(ObterPrazoDaManifestacaoQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        Result<NumeroDaChamada> numero = await ConferirAsync(query, cancellationToken).ConfigureAwait(false);
        if (numero.IsFailure)
        {
            return Result<PrazoDaManifestacaoDto>.ValidationFailure(numero.Errors);
        }

        PrazoDaManifestacaoDeInteresse? prazo = await prazos
            .ObterVigenteAsync(query.ProcessoSeletivoId, numero.Value!, cancellationToken).ConfigureAwait(false);
        return prazo is null
            ? Result<PrazoDaManifestacaoDto>.Failure(NaoEncontrado())
            : Result<PrazoDaManifestacaoDto>.Success(new(prazo.NumeroDaChamada.Valor, prazo.Inicio, prazo.Fim, prazo.DefinidoEm));
    }

    private async Task<Result<NumeroDaChamada>> ConferirAsync(ObterPrazoDaManifestacaoQuery query, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await configuracoes
            .LerAsync(query.ProcessoSeletivoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure)
        {
            return Result<NumeroDaChamada>.Failure(vigente.Error!);
        }

        FaseCronograma? fase = vigente.Value!.Configuracao.Cronograma.CronogramaFases.FirstOrDefault(f => f.Id == query.FaseId);
        return fase is null
            ? Result<NumeroDaChamada>.Failure(AcessoAoProcesso.NaoEncontrado())
            : ConferenciaDoPrazoDaManifestacao.ConferirConsulta(fase.OrganizadaEmChamadas, query.NumeroDaChamada);
    }

    private static DomainError NaoEncontrado() => new(
        ManifestacaoDeInteresseErrorCodes.PrazoNaoEncontrado,
        "Esta chamada ainda não tem prazo de manifestação de interesse definido.");
}
