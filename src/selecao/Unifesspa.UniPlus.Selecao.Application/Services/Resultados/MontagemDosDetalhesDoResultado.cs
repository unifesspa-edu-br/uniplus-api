namespace Unifesspa.UniPlus.Selecao.Application.Services.Resultados;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Resultados;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>A vaga, o parecer e quem responde pelo resultado de uma inscrição numa publicação.</summary>
internal sealed record DetalhesDoResultado(
    VagaDoResultadoDto? Vaga, ParecerDoResultadoDto? Parecer, ResponsavelPeloResultadoDto Responsavel);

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
        VagaDoResultadoDto? vaga = await VagaAsync(publicacao.UltimoAtoId, daPessoa, versoes, cancellationToken).ConfigureAwait(false);

        return daPessoa?.Parecer is { } parecer
            ? await ComParecerAsync(vaga, parecer, versoes, cancellationToken).ConfigureAwait(false)
            : new(vaga, Parecer: null, ResponsavelPeloResultado.DaFaseDoItem(publicacao));
    }

    private static async Task<VagaDoResultadoDto?> VagaAsync(
        Guid atoId,
        ResultadoDaPessoaNaClassificacao? daPessoa,
        VersoesCitadasNoResultado versoes,
        CancellationToken cancellationToken)
    {
        if (daPessoa is not { Situacao: SituacaoNaClassificacao.Classificada })
        {
            return null;
        }

        VagaNaClassificacao vaga = daPessoa.Vaga ?? throw SemAVagaExigida(atoId);
        ConfiguracaoVigente versao = await versoes.LerAsync(vaga.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);

        return VagaDaVersaoPublicada.Descrever(versao, vaga);
    }

    private static InvalidOperationException SemAVagaExigida(Guid atoId) =>
        new($"O resultado da classificação ligado ao ato {atoId} não traz a vaga que a situação exige.");

    private async Task<DetalhesDoResultado> ComParecerAsync(
        VagaDoResultadoDto? vaga,
        ParecerDaPessoaNaClassificacao parecer,
        VersoesCitadasNoResultado versoes,
        CancellationToken cancellationToken)
    {
        ConfiguracaoVigente versao = await versoes.LerAsync(parecer.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        BancaNaVersaoPublicada banca = BancaNaVersaoPublicada.Achar(versao, parecer.BancaId);
        MotivoDeDecisaoDoProcesso motivo = ParecerDaVersaoPublicada.Motivo(
            await versoes.ListarMotivosAsync(versao, cancellationToken).ConfigureAwait(false), parecer, banca);

        return new(
            vaga,
            await ParecerDaVersaoPublicada.DescreverAsync(parecer, motivo, cifrador, cancellationToken).ConfigureAwait(false),
            ResponsavelPeloResultado.DaBanca(banca, versao.VersaoConfiguracaoId));
    }
}
