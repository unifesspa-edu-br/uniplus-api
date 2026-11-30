namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.DadosCandidato;

/// <summary>O código de um dado criado pelo teste, que não colide com o seed nem com outro teste da coleção.</summary>
internal static class DadoCandidatoCodigoDeTeste
{
    internal static string CodigoUnico() => $"DADO_{Guid.NewGuid().ToString("N")[..12].ToUpperInvariant()}";
}
