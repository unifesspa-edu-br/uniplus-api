namespace Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

using System.Text.Json;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Uma convocação e a versão do edital que a chamada dela fixou.</summary>
internal sealed record ConvocacaoNaVersao(ConvocacaoView Convocacao, ConfiguracaoVigente Versao)
{
    // Dado protegido: não sai na impressão padrão.
    public override string ToString() => nameof(ConvocacaoNaVersao);
}

/// <summary>
/// O número, o nome e os tipos de deficiência de quem foi convocado, cada um numa leitura para todas as pessoas pedidas. Não confere
/// acesso: quem chama já autorizou.
/// </summary>
public sealed class DadosDasPessoasNaAnalise(INumerosDasInscricoes numeros, IIdentificacaoDasInscricoes identificacao,
    ILeitorDasRespostasDasInscricoes respostas)
{
    private static readonly RespostasPedidas SoADeficiencia = new(
        new HashSet<string>(StringComparer.Ordinal) { AtendimentoEspecializado.DadoTipoDeficiencia },
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal));

    internal Task<IReadOnlyDictionary<Guid, string>> NumerosAsync(
        Guid processoId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken) =>
        numeros.LerAsync(processoId, inscricaoIds, cancellationToken);

    /// <summary>O nome de exibição, por inscrição; a que não tem nome não aparece.</summary>
    internal Task<IReadOnlyDictionary<Guid, string>> NomesAsync(
        Guid processoId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken) =>
        identificacao.LerNomesAsync(processoId, inscricaoIds, cancellationToken);

    /// <summary>Por convocação, os tipos de deficiência informados na inscrição, com o nome que o edital da chamada lhes dá.</summary>
    internal async Task<IReadOnlyDictionary<Guid, IReadOnlyList<TipoDeDeficienciaNaAnaliseDto>>> DeficienciasAsync(
        IReadOnlyCollection<ConvocacaoNaVersao> convocacoes, CancellationToken cancellationToken)
    {
        Dictionary<Guid, IReadOnlyList<string>> informadas = await InformadasAsync(
            [.. convocacoes.Select(static item => item.Convocacao.InscricaoId).Distinct()], cancellationToken).ConfigureAwait(false);
        Dictionary<int, IReadOnlyDictionary<string, string>> rotulos = convocacoes.Select(static item => item.Versao)
            .DistinctBy(static versao => versao.NumeroDaVersao).ToDictionary(static versao => versao.NumeroDaVersao, Rotulos);
        return convocacoes.ToDictionary(static item => item.Convocacao.Id, item => Nomear(
            informadas.GetValueOrDefault(item.Convocacao.InscricaoId) ?? [], rotulos[item.Versao.NumeroDaVersao]));
    }

    private async Task<Dictionary<Guid, IReadOnlyList<string>>> InformadasAsync(Guid[] inscricaoIds, CancellationToken cancellationToken)
    {
        Dictionary<Guid, IReadOnlyList<string>> informadas = [];
        foreach (Guid[] parte in inscricaoIds.Chunk(ResolucaoDosDadosDasInscricoes.InscricoesPorLeitura))
        {
            IReadOnlyList<RespostasLidas> lidas = await respostas.LerAsync(parte, SoADeficiencia, cancellationToken).ConfigureAwait(false);
            foreach (RespostasLidas lida in lidas) informadas[lida.InscricaoId] = Codigos(lida);
        }

        return informadas;
    }

    private static IReadOnlyList<string> Codigos(RespostasLidas lida) =>
        lida.Formulario.Preenchimento.Respostas.TryGetValue(AtendimentoEspecializado.DadoTipoDeficiencia, out JsonElement resposta)
        && !RespostaDeCampo.EstaVazia(resposta)
            ? RespostaDeCampo.Codigos(resposta) ?? []
            : [];

    /// <summary>O nome de cada tipo de deficiência na versão do edital: o rótulo que ele declara ou, sem ele, o do catálogo.</summary>
    internal static IReadOnlyDictionary<string, string> Rotulos(ConfiguracaoVigente versao) =>
        DadosDaVersao.De(versao.Lida).Coletados.TryGetValue(AtendimentoEspecializado.DadoTipoDeficiencia, out DadoDoProcesso? dado)
            ? dado.Opcoes
            : new Dictionary<string, string>(StringComparer.Ordinal);

    internal static IReadOnlyList<TipoDeDeficienciaNaAnaliseDto> Nomear(IEnumerable<string> codigos, IReadOnlyDictionary<string, string> rotulos) =>
        [.. codigos.Select(codigo => new TipoDeDeficienciaNaAnaliseDto(codigo, rotulos.GetValueOrDefault(codigo, codigo)))];
}
