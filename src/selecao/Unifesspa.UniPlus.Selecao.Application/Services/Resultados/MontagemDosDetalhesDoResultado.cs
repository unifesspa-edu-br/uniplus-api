namespace Unifesspa.UniPlus.Selecao.Application.Services.Resultados;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Resultados;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Os cursos, o parecer e quem responde pelo resultado de uma inscrição numa publicação.</summary>
internal sealed record DetalhesDoResultado(
    IReadOnlyList<ResultadoNoCursoDto> Cursos, ParecerDoResultadoDto? Parecer, ResponsavelPeloResultadoDto Responsavel);

/// <summary>
/// Nomeia o que o cálculo diz da inscrição pelas versões publicadas que ele cita, nunca pelo cadastro atual.
/// </summary>
public sealed class MontagemDosDetalhesDoResultado(
    ConfiguracaoVigenteDoProcesso configuracoes, IMotivoDeDecisaoDoProcessoRepository motivos, ICifradorDeTextoSensivel cifrador)
{
    internal VersoesCitadasNoResultado AbrirVersoes(Guid processoSeletivoId, IReadOnlyList<PublicacaoDaClassificacao> publicadas) =>
        new(processoSeletivoId, configuracoes, motivos, publicadas.Select(static publicacao => publicacao.Vigente));

    internal async Task<DetalhesDoResultado> MontarAsync(
        PublicacaoDaClassificacao publicacao,
        ResultadoDaPessoaNaClassificacao? daPessoa,
        VersoesCitadasNoResultado versoes,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ResultadoNoCursoDto> cursos = await CursosAsync(publicacao.UltimoAtoId, daPessoa, versoes, cancellationToken).ConfigureAwait(false);

        return daPessoa?.Parecer is { } parecer
            ? await ComParecerAsync(cursos, parecer, versoes, cancellationToken).ConfigureAwait(false)
            : new(cursos, Parecer: null, ResponsavelPeloResultado.DaFaseDoItem(publicacao));
    }

    private static async Task<IReadOnlyList<ResultadoNoCursoDto>> CursosAsync(
        Guid atoId,
        ResultadoDaPessoaNaClassificacao? daPessoa,
        VersoesCitadasNoResultado versoes,
        CancellationToken cancellationToken)
    {
        if (daPessoa is not { Cursos.Count: > 0 })
        {
            return [];
        }

        ConfiguracaoVigente versao = await versoes.LerAsync(daPessoa.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);

        return
        [
            .. daPessoa.Cursos
                .OrderBy(static noCurso => noCurso.NumeroDaOpcao)
                .Select(noCurso => CursoDaVersaoPublicada.Descrever(versao, atoId, noCurso)),
        ];
    }

    private async Task<DetalhesDoResultado> ComParecerAsync(
        IReadOnlyList<ResultadoNoCursoDto> cursos,
        ParecerDaPessoaNaClassificacao parecer,
        VersoesCitadasNoResultado versoes,
        CancellationToken cancellationToken)
    {
        ConfiguracaoVigente versao = await versoes.LerAsync(parecer.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        BancaNaVersaoPublicada banca = BancaNaVersaoPublicada.Achar(versao, parecer.BancaId);
        MotivoDeDecisaoDoProcesso motivo = ParecerDaVersaoPublicada.Motivo(
            await versoes.ListarMotivosAsync(versao, cancellationToken).ConfigureAwait(false), parecer, banca);

        return new(
            cursos,
            await ParecerDaVersaoPublicada.DescreverAsync(parecer, motivo, cifrador, cancellationToken).ConfigureAwait(false),
            ResponsavelPeloResultado.DaBanca(banca, versao.VersaoConfiguracaoId));
    }
}
