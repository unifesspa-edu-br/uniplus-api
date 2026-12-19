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
    private const string ResumoDoExemploRico = "db841e70d718d8079bf4e0d03dd102ff616faa6e9ff542612fac251c838af644";
    private const string ResumoDoExemploDeReferencia = "83496795a09399ed6c8afd0c8a8af09dec56638ac2692a66343b3aabf3448e55";
    private const string ResumoDoExemploComPreenchimento = "918d7b9ae7be942a624fda0997df6e9c8bfe22c3c8441fdf9a27fe670a5c4bba";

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
        ConferirResumo(ResumoDoEnvelopeNormalizado(CanonicalizarReferenciaComPreenchimento()), ResumoDoExemploComPreenchimento, nameof(ResumoDoExemploComPreenchimento));

    private static void ConferirResumo(string obtido, string esperado, string literal) =>
        obtido.Should().Be(esperado, $"para aprovar {literal}, copie o resumo completo: {obtido}");

    private static string ResumoDoEnvelopeNormalizado(SnapshotCanonico snapshot) =>
        HashCanonicalComputer.ComputeSha256Hex(Encoding.UTF8.GetBytes(NormalizarIds(snapshot.Bytes)));
}
