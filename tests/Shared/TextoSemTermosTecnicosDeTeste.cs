namespace Unifesspa.UniPlus.Testes.Compartilhado;

using AwesomeAssertions;

internal static class TextoSemTermosTecnicosDeTeste
{
    private static readonly string[] Termos = ["If-Match", "ETag", "entity-tag", "cabeçalho", "precondição", "mutação", "recurso", "RFC"];

    internal static void Conferir(string texto, string esperado)
    {
        texto.Should().Be(esperado);
        foreach (string termo in Termos)
        {
            texto.Contains(termo, StringComparison.OrdinalIgnoreCase).Should().BeFalse();
        }
    }
}
