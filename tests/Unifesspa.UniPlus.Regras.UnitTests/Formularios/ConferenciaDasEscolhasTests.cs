namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;

using static Unifesspa.UniPlus.Regras.UnitTests.Formularios.PortavelDeTeste;

public sealed class ConferenciaDasEscolhasTests
{
    [Fact]
    public void Conferir_VariasViolacoes_PreservaOrdemEPosicoes()
    {
        LimitesDasEscolhas limites = new(true, new HashSet<string>(["A"], StringComparer.Ordinal), true, 5, 2, true);

        IReadOnlyList<FieldError> recusas = ConferenciaDasEscolhas.Conferir("ESCOLHAS", ["X", "X", "A"], limites);

        recusas.Select(r => (r.Field, r.Error.Code)).Should().Equal(
            ("ESCOLHAS[0]", "Inscricao.OpcaoNaoPermitida"), ("ESCOLHAS[1]", "Inscricao.OpcaoNaoPermitida"),
            ("ESCOLHAS[1]", "Inscricao.ValorRepetido"), ("ESCOLHAS", "Inscricao.QuantidadeAbaixoDoMinimo"),
            ("ESCOLHAS", "Inscricao.QuantidadeAcimaDoMaximo"));
    }

    [Theory]
    [InlineData(false, true, 0)]
    [InlineData(true, false, 0)]
    [InlineData(true, true, 1)]
    public void Avaliar_Minimo_DependeDeEnvioEVisibilidade(bool envio, bool visivel, int quantidade)
    {
        ItemPortavel item = Item("ESCOLHAS", exibicao: visivel ? null : [], oferta: ["A", "B"]) with { QuantidadeMinimaDeEscolhas = 2 };
        EntradaAvaliacaoFormulario entrada = EntradaAvaliacaoFormulario.SoComRespostas(Respostas(("ESCOLHAS", JsonSerializer.SerializeToElement(new[] { "A" }))));
        if (envio) entrada = entrada with { Envio = new(DateTimeOffset.UnixEpoch, TimeZoneInfo.Utc) };

        Result<AvaliacaoFormulario> resultado = Formulario(item).Avaliar(entrada);

        resultado.Value!.RecusasDasEscolhas.Should().HaveCount(quantidade);
    }

    [Theory]
    [InlineData("[\"X\",1,\"X\"]", true)]
    [InlineData("\"X\"", true)]
    [InlineData("[\"X\"]", false)]
    public void Avaliar_TipoInvalido_CortaDemaisRecusas(string json, bool multivalorado)
    {
        ItemPortavel item = Item("ESCOLHAS", oferta: ["A"]) with { Multivalorado = multivalorado, QuantidadeMaximaDeEscolhas = 1 };
        EntradaAvaliacaoFormulario entrada = EntradaAvaliacaoFormulario.SoComRespostas(Respostas(("ESCOLHAS", JsonDocument.Parse(json).RootElement.Clone())));

        Result<AvaliacaoFormulario> resultado = Formulario(item).Avaliar(entrada);

        resultado.Value!.RecusasDasEscolhas.Should().ContainSingle(e => e.Field == "ESCOLHAS" && e.Error.Code == CodigosDasEscolhas.ValorForaDoTipo);
    }

    [Fact]
    public void Conferir_ListaVazia_NaoRecusaMinimo()
    {
        IReadOnlyList<FieldError> recusas = ConferenciaDasEscolhas.Conferir("ESCOLHAS", [], new(true, null, true, 2, 3, true));

        recusas.Should().BeEmpty();
    }
}
