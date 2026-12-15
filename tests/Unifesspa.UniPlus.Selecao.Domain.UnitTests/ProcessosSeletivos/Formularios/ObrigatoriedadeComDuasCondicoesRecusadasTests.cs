namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

public sealed class ObrigatoriedadeComDuasCondicoesRecusadasTests
{
    [Fact]
    public void Obrigatoriedade_DuasCondicoesETipoInvalidos_RecusaNaOrdem()
    {
        CondicaoSobreDadoNoDocumento condicao = new("COR", "INVALIDO", JsonSerializer.SerializeToElement(true));
        ObrigatoriedadeNoDocumento entrada = new("INVALIDO", [[condicao, condicao]]);

        (Obrigatoriedade? Obrigatoriedade, IReadOnlyList<FieldError> Recusas, PredicadoDnf? Predicado) resultado = CondicoesDoDocumento.Obrigatoriedade(entrada, "obrigatoriedade", "DadoColetado.ObrigatoriedadeInvalida");

        resultado.Obrigatoriedade.Should().BeNull();
        resultado.Recusas.Select(static r => (r.Field, r.Error.Code)).Should().Equal(
            ("obrigatoriedade.quando[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("obrigatoriedade.quando[0][1].operador", "CondicaoDnf.OperadorInvalido"),
            ("obrigatoriedade", "DadoColetado.ObrigatoriedadeInvalida"));
    }

    [Theory]
    [InlineData("SEMPRE")]
    [InlineData("QUANDO")]
    public void Obrigatoriedade_AlternativasVazias_MantemRecusaUnica(string tipo)
    {
        (Obrigatoriedade? Obrigatoriedade, IReadOnlyList<FieldError> Recusas, PredicadoDnf? Predicado) resultado = CondicoesDoDocumento.Obrigatoriedade(new(tipo, []), "obrigatoriedade", "DadoColetado.ObrigatoriedadeInvalida");

        resultado.Recusas.Select(static r => (r.Field, r.Error.Code, r.Error.Message)).Should().Equal(
            ("obrigatoriedade.quando", "ClausulaDnf.ClausulaVazia", "Neste campo, a condição precisa de ao menos uma alternativa; omita-a para valer sempre."));
    }
}
