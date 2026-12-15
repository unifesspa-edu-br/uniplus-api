namespace Unifesspa.UniPlus.Regras.UnitTests;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed class DominiosConhecidosNoCadastroTests
{
    [Theory]
    [InlineData("PA", true)]
    [InlineData("XX", false)]
    public void ConferirCadastro_UfConhecida_ConferePertencimento(string uf, bool valida)
    {
        var vocabulario = new Dictionary<string, DescritorDadoCandidato> { ["UF"] = DescritorDadoCandidato.Criar("UF", TipoDominioDado.CategoricoDinamico, null).Value! };
        var dominios = new Dictionary<string, DominioDeValores> { ["UF"] = DominioDeValores.Enumerado(["PA", "SP"]) };
        PredicadoDnf predicado = LeituraDasCondicoesDoItem.Ler([[new("UF", "IGUAL", JsonSerializer.SerializeToElement(uf))]], "condicoes").Valor!;
        PredicadoDnfValidador.ConferirCadastro(predicado, vocabulario, dominios).Count.Should().Be(valida ? 0 : 1);
    }
}
