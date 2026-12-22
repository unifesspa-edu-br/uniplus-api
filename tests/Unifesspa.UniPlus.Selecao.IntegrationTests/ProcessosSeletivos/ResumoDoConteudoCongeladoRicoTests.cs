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
    private const string ResumoDoExemploRico = "df5e1c48eff48b11548c43fc26757d587556b9a6ac4e933d7618e0025bbfa8e4";
    private const string ResumoDoExemploDeReferencia = "1235e18ef3acf8bc422f6d9e711195cf1e83e8eaa235a45e14419be9894bb4cb";
    private const string ResumoDoExemploComPreenchimento = "e41ff1c320b7c47a15dc87a08feb7c9d04cef67a36e1d90a85a173f7395b6302";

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
