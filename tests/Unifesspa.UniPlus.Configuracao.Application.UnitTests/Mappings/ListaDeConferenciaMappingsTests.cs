namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Mappings;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;

public sealed class ListaDeConferenciaMappingsTests
{
    [Fact]
    public void ToDto_CondicoesOmitidasEVazias_PreservaEstadosEOrdem()
    {
        ListaDeConferencia lista = ListaDeConferencia.Criar("LISTA", "Lista", null,
            [new("primeiro", "Primeiro"), new("segundo", "Segundo", [])]).Value!;
        ListaDeConferenciaDto dto = lista.ToDto();
        dto.Itens.Select(static item => item.Chave).Should().Equal("primeiro", "segundo");
        dto.Itens[0].Condicoes.Should().BeNull();
        dto.Itens[1].Condicoes.Should().BeEmpty();
    }
}
