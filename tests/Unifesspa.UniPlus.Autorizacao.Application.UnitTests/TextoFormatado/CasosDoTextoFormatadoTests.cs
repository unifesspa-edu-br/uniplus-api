namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests.TextoFormatado;

using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Application.TextoFormatado;

public sealed class CasosDoTextoFormatadoTests
{
    [Fact]
    public void Conferir_CasosCompartilhados_RespeitaAsRecusas()
    {
        using var documento = JsonDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "casos-do-texto-formatado.json")));
        var conferencia = new ConferenciaDoTextoFormatado();
        foreach (JsonElement caso in documento.RootElement.GetProperty("casos").EnumerateArray())
        {
            string nome = caso.GetProperty("nome").GetString()!;
            string texto = caso.GetProperty("texto").GetString()!;
            texto.Should().Be(texto.Normalize(NormalizationForm.FormC).Trim(), nome);
            texto.Should().NotContain("\r", nome);
            texto.Split('\n').Should().OnlyContain(linha => linha == linha.TrimEnd(), nome);
            (int Linha, string Mensagem)[] esperado = caso.GetProperty("recusas").EnumerateArray()
                .Select(r => (Linha: r.GetProperty("linha").GetInt32(), Mensagem: r.GetProperty("motivo").GetString()!)).ToArray();
            conferencia.Conferir(texto).Select(r => (r.Linha, r.Mensagem)).Should().Equal(esperado, nome);
        }
    }
}
