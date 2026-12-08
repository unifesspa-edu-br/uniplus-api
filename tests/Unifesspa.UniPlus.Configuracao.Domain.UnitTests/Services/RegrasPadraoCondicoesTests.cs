namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed class RegrasPadraoCondicoesTests
{
    [Fact]
    public void Validar_CondicoesDesconhecidasEmClausulasDiferentes_RecusaCadaCondicao()
    {
        CondicaoDnf primeira = CondicaoDnf.Criar("DESCONHECIDO", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!;
        CondicaoDnf valida = CondicaoDnf.Criar("DADO", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!;
        CondicaoDnf segunda = CondicaoDnf.Criar("OUTRO", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!;
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, primeira), (1, valida), (1, segunda)]).Value!;
        DadoCandidato derivado = DadoDeTesteDaAlteracao.Derivado("DERIVADO");
        CatalogoDeDados catalogo = new([DadoDeTesteDaAlteracao.Declarado("DADO"), derivado], []);
        Result resultado = ValidadorRegrasPadrao.Validar(derivado, RegraPadraoLida.DasGravadas([RegraDerivacao.CriarBooleana(predicado)]), catalogo);
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("regras[0].quando[0][0].dado", "PredicadoDnf.DadoDesconhecido"),
            ("regras[0].quando[1][1].dado", "PredicadoDnf.DadoDesconhecido"));
    }
}
