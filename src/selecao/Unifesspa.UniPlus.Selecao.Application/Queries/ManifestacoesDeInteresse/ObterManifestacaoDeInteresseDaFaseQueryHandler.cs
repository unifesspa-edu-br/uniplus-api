namespace Unifesspa.UniPlus.Selecao.Application.Queries.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ManifestacoesDeInteresse;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

/// <summary>Lê a declaração da mesma versão usada para autorizar a fase.</summary>
public sealed class ObterManifestacaoDeInteresseDaFaseQueryHandler(ConferenciaDaChamadaConsultada chamadas)
{
    private static readonly PermissaoSelecao[] Permissoes =
        [PermissaoSelecao.ManifestacoesDeInteresseConsultar, PermissaoSelecao.ManifestacoesDeInteresseDefinirPrazo];

    public async Task<Result<ManifestacaoDeInteresseDaFaseDto>> Handle(
        ObterManifestacaoDeInteresseDaFaseQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        Result<(ConfiguracaoVigente Vigente, FaseCronograma Fase)> lida = await chamadas
            .ConferirFaseAsync(query.ProcessoSeletivoId, query.FaseId, Permissoes, cancellationToken).ConfigureAwait(false);
        if (lida.IsFailure)
        {
            return Result<ManifestacaoDeInteresseDaFaseDto>.ValidationFailure(lida.Errors);
        }

        FieldError[] recusas = ConferenciaDoPrazoDaManifestacao.RecusasDaFase(lida.Value.Fase.OrganizadaEmChamadas);
        return recusas.Length > 0 ? Result<ManifestacaoDeInteresseDaFaseDto>.ValidationFailure(recusas) : Resposta(lida.Value.Vigente);
    }

    private static Result<ManifestacaoDeInteresseDaFaseDto> Resposta(ConfiguracaoVigente vigente) =>
        Result<ManifestacaoDeInteresseDaFaseDto>.Success(new()
        {
            ManifestacaoDeInteresse = vigente.Configuracao.ManifestacaoDeInteresse is { } declaracao
                ? CodigoComRotulo<ManifestacaoDeInteresse>.De(declaracao) : null,
        });
}
