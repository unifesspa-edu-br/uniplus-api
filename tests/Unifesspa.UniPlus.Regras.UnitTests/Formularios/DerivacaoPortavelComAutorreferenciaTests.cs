namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;

using static Unifesspa.UniPlus.Regras.UnitTests.Formularios.PortavelDeTeste;

public sealed class DerivacaoPortavelComAutorreferenciaTests
{
    [Fact]
    public void ParaDefinicao_RegraRecusadaEAutorreferencia_RetornaAmbas()
    {
        JsonElement valor = JsonSerializer.SerializeToElement(true);
        DerivacaoPortavel derivacao = new("DERIVADO", true,
        [
            new([ [new("", "IGUAL", valor), new("DERIVADO", "IGUAL", valor)] ], null),
            new([ [new("DERIVADO", "IGUAL", valor)] ], null),
        ]);
        Result<DefinicaoFormulario> resultado = (Formulario(Item("CAMPO")) with { Derivacoes = [derivacao] }).ParaDefinicao();

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("derivacoes[0].regras[0].quando[0][0].dado", "CondicaoDnf.DadoObrigatorio"),
            ("derivacoes[0]", FormularioPortavelErrorCodes.DerivacaoInvalida));
    }

    [Fact]
    public void ParaDefinicao_RegrasNulas_RetornaRecusaSemExcecao()
    {
        DerivacaoPortavel derivacao = new("DERIVADO", true, null!);
        Result<DefinicaoFormulario> resultado = (Formulario(Item("CAMPO")) with { Derivacoes = [derivacao] }).ParaDefinicao();

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("derivacoes[0]", FormularioPortavelErrorCodes.DerivacaoInvalida));
    }

    [Fact]
    public void ParaDefinicao_RegraEQuandoNulos_RetornaRecusasDeForma()
    {
        DerivacaoPortavel derivacao = new("DERIVADO", true, [null!, new(null!, null)]);
        Result<DefinicaoFormulario> resultado = (Formulario(Item("CAMPO")) with { Derivacoes = [derivacao] }).ParaDefinicao();

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("derivacoes[0].regras[0]", FormularioPortavelErrorCodes.EstruturaInvalida),
            ("derivacoes[0].regras[1].quando", CodigosDeValidacao.Obrigatorio));
    }
}
