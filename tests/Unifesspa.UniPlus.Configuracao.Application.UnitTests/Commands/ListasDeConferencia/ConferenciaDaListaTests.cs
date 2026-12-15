namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands.ListasDeConferencia;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Application.Commands.ListasDeConferencia;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;

public sealed class ConferenciaDaListaTests
{
    [Fact]
    public void Conferir_FormaCatalogoECodigoRepetido_AcumulaNaOrdem()
    {
        IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>> condicoes =
            [[new("DESCONHECIDO", "INVALIDO", JsonSerializer.SerializeToElement("valor"))]];
        List<FieldError> erros = ConferenciaDaLista.Conferir("LISTA", "", null, [new("a", "", condicoes)], [], (true, true));
        erros[0].Error.Code.Should().Be(ListaDeConferenciaErrorCodes.NomeObrigatorio);
        erros.Should().Contain(e => e.Error.Code == PredicadoDnfErrorCodes.DadoDesconhecido && e.Field == "itens[0].condicoes[0][0].codigoDoDado");
        erros[^1].Error.Code.Should().Be(ListaDeConferenciaErrorCodes.CodigoJaExiste);
    }
    [Fact]
    public void Conferir_CondicoesDesconhecidas_MantemOrdemDaEntrada()
    {
        IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>> condicoes =
            [[new("PRIMEIRO", "IGUAL", JsonSerializer.SerializeToElement(true)), new("SEGUNDO", "IGUAL", JsonSerializer.SerializeToElement(true))]];
        List<FieldError> erros = ConferenciaDaLista.Conferir("LISTA", "Lista", null, [new("a", "A", condicoes)], [], (true, false));
        erros.Select(e => e.Field).Should().Equal("itens[0].condicoes[0][0].codigoDoDado", "itens[0].condicoes[0][1].codigoDoDado");
    }

}
