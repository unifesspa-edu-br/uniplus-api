namespace Unifesspa.UniPlus.Selecao.Application.Services.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Monta as linhas da lista só com os campos permitidos, sem ler o nome nem o CPF das inscrições.</summary>
public sealed class LinhasDasManifestacoesDaChamada(IInscricaoRepository inscricoes, ContextoDaVersaoFixadaResolver versoes)
{
    internal async Task<IReadOnlyList<ManifestacaoDaChamadaDto>> MontarAsync(Guid processoSeletivoId,
        IReadOnlyList<ManifestacaoDeInteresseRecebida> pagina, DecisoesDaProjecao decisoes, CancellationToken cancellationToken)
    {
        IReadOnlyList<ResumoDaInscricaoDoProcesso> resumos = await inscricoes.ObterResumosAsync(processoSeletivoId,
            [.. pagina.Select(static m => m.InscricaoId)], new(Nome: false, Cpf: false), cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, CursoDaManifestacaoDto?> cursos = decisoes.PermitePropriedade<ManifestacaoDaChamadaDto>(nameof(ManifestacaoDaChamadaDto.Curso))
            ? await CursosAsync(processoSeletivoId, resumos, cancellationToken).ConfigureAwait(false)
            : [];
        Dictionary<Guid, string?> numeros = resumos.ToDictionary(static r => r.Id, static r => r.NumeroInscricao);

        return [.. pagina.Select(m => Linha(m, numeros[m.InscricaoId], cursos.GetValueOrDefault(m.InscricaoId), decisoes))];
    }

    private static ManifestacaoDaChamadaDto Linha(
        ManifestacaoDeInteresseRecebida manifestacao, string? numero, CursoDaManifestacaoDto? curso, DecisoesDaProjecao decisoes) =>
        new(manifestacao.Id,
            decisoes.PermitePropriedade<ManifestacaoDaChamadaDto>(nameof(ManifestacaoDaChamadaDto.NumeroInscricao)) ? numero : null,
            curso,
            decisoes.PermitePropriedade<ManifestacaoDaChamadaDto>(nameof(ManifestacaoDaChamadaDto.ConfirmadaEm)) ? manifestacao.ConfirmadaEm : null);

    // Cada inscrição tem o curso nomeado pela versão em que foi enviada, e a página mistura versões.
    private async Task<Dictionary<Guid, CursoDaManifestacaoDto?>> CursosAsync(
        Guid processoSeletivoId, IReadOnlyList<ResumoDaInscricaoDoProcesso> resumos, CancellationToken cancellationToken)
    {
        Dictionary<(Guid ProcessoSeletivoId, Guid VersaoFormularioId), IReadOnlyList<OfertaDeCursoCertameDto>> ofertas = await versoes
            .OfertasDasVersoesAsync(resumos.Select(r => (processoSeletivoId, r.VersaoFormularioId)), cancellationToken).ConfigureAwait(false);
        return resumos.ToDictionary(static r => r.Id, r => CursoDaManifestacao.De(
            OpcoesDeCursoDaInscricao.Reidratar(r.OfertaCursoId, r.OfertaCursoSegundaOpcaoId, r.OfertaCursoListaDeEsperaId),
            ofertas.GetValueOrDefault((processoSeletivoId, r.VersaoFormularioId), [])));
    }
}
