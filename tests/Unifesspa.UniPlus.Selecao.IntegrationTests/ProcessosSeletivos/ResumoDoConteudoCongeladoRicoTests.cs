namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Text;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.EnvelopeDeReferencia;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.NormalizadorDeIdsDoEnvelope;

/// <summary>
/// Fixa o resumo SHA-256 do conteúdo congelado do processo seletivo, o mesmo cálculo que grava
/// <c>HashConfiguracao</c> na versão publicada, ao lado da comparação byte a byte dos arquivos de
/// referência. Não é o resumo da versão do termo de consentimento: nas versões novas, ele cobre texto e base legal;
/// resumos já gravados, que também incorporavam a forma de aceite, são preservados.
/// Nos processos de referência os identificadores gerados a cada execução são
/// normalizados antes do resumo, como nos arquivos; no exemplo rico os bytes são os próprios do envelope.
/// </summary>
public sealed class ResumoDoConteudoCongeladoRicoTests
{
    private const string ResumoDoExemploRico = "a291c5d5b3a6e9076df2893c6b8f87ccae78e74cb0f899392d32c8491d0db45d";
    private const string ResumoDoExemploDeReferencia = "42166f231c07bf10de80737f833bbf6cadd8ebc476162e6c93274b24ba0cebae";
    private const string ResumoDoExemploComPreenchimento = "d89d96a214bcccdf92aeb1dcd94293ee809efc2b37aa7991ed927843e8670aea";

    [Fact(DisplayName = "Exemplo rico, com dois termos exigidos, tem o resumo do conteúdo congelado igual ao literal")]
    public void ExemploRico_ResumoDoConteudoCongelado_IgualAoLiteral()
    {
        SnapshotCanonico snapshot = ExemploDeProcessoSeletivo.Canonicalizador.Canonicalizar(
            ExemploDeProcessoSeletivoEntrada.Entrada(ExemploDeProcessoSeletivoProcessoRico.ProcessoRico()));

        ConferirResumo(HashCanonicalComputer.ComputeSha256Hex(snapshot.Bytes), ResumoDoExemploRico, nameof(ResumoDoExemploRico));
    }

    [Fact(DisplayName = "Exemplo de referência tem o resumo do conteúdo congelado igual ao literal")]
    public void ExemploDeReferencia_ResumoDoConteudoCongelado_IgualAoLiteral() =>
        ConferirResumo(ResumoDoEnvelopeNormalizado(CanonicalizarReferencia()), ResumoDoExemploDeReferencia, nameof(ResumoDoExemploDeReferencia));

    [Fact(DisplayName = "Exemplo de referência com preenchimento das vagas tem o resumo do conteúdo congelado igual ao literal")]
    public void ExemploComPreenchimento_ResumoDoConteudoCongelado_IgualAoLiteral() =>
        ConferirResumo(ResumoDoEnvelopeNormalizado(GerarReferenciaComPreenchimento()), ResumoDoExemploComPreenchimento, nameof(ResumoDoExemploComPreenchimento));

    private static void ConferirResumo(string obtido, string esperado, string literal) =>
        obtido.Should().Be(esperado, $"para aprovar {literal}, copie o resumo completo: {obtido}");

    private static string ResumoDoEnvelopeNormalizado(SnapshotCanonico snapshot) =>
        HashCanonicalComputer.ComputeSha256Hex(Encoding.UTF8.GetBytes(NormalizarIds(snapshot.Bytes)));
}
