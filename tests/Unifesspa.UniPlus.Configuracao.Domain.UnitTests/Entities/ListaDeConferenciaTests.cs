namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;

public sealed class ListaDeConferenciaTests
{
    [Fact]
    public void Criar_RecusasIndependentes_AcumulaNaOrdem()
    {
        Result<ListaDeConferencia> resultado = ListaDeConferencia.Criar("inválido", "", null,
            [new("a", ""), new("a", "texto")]);
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(ListaDeConferenciaErrorCodes.CodigoFormatoInvalido,
            ListaDeConferenciaErrorCodes.NomeObrigatorio, ListaDeConferenciaErrorCodes.TextoObrigatorio, ListaDeConferenciaErrorCodes.ChaveRepetida);
    }

    [Fact]
    public void Criar_TresEstadosDeCondicao_PreservaDeclaracao()
    {
        ListaDeConferencia lista = ListaDeConferencia.Criar("LISTA", "Lista", null,
            [new("geral", "Geral"), new("nunca", "Nunca", []), new("condicional", "Condicional", Condicoes())]).Value!;
        ItemDaListaDeConferencia[] itens = [.. lista.Itens];
        itens[0].Predicado.Should().BeNull();
        itens[1].Predicado!.Clausulas.Should().BeEmpty();
        itens[2].Predicado!.Clausulas.Should().ContainSingle();
        lista.Ativo.Should().BeTrue();
    }

    [Fact]
    public void Atualizar_ReordenaEAlteraCondicao_ConservaIdentidades()
    {
        ListaDeConferencia lista = ListaDeConferencia.Criar("LISTA", "Lista", null,
            [new("a", "A", Condicoes()), new("b", "B")]).Value!;
        ItemDaListaDeConferencia original = lista.Itens.Single(i => i.Chave.Valor == "a");
        Guid comparacao = original.Condicoes.Single().Id;
        lista.Atualizar("Lista", null, [new("b", "B"), new("a", "Novo", Condicoes())]).IsSuccess.Should().BeTrue();
        ItemDaListaDeConferencia mantido = lista.Itens.Single(i => i.Chave.Valor == "a");
        mantido.Id.Should().Be(original.Id);
        mantido.Posicao.Should().Be(2);
        mantido.Condicoes.Single().Id.Should().Be(comparacao);
    }

    [Fact]
    public void Atualizar_EntradaInvalida_NaoMudaLista()
    {
        ListaDeConferencia lista = ListaDeConferencia.Criar("LISTA", "Antes", null, [new("a", "A")]).Value!;
        lista.Atualizar("Depois", null, [new("a", "")]).IsFailure.Should().BeTrue();
        lista.Nome.Should().Be("Antes");
        lista.Itens.Single().Texto.Should().Be("A");
    }

    [Fact]
    public void Atualizar_EntradaReordenada_DevolveColecoesNaOrdemDeclarada()
    {
        ListaDeConferencia lista = ListaDeConferencia.Criar("LISTA", "Lista", null,
            [new("b", "B"), ComAlternativas("a", "SP", "PA")]).Value!;
        ConferirOrdem(lista, "b", "a", "SP", "PA");
        lista.Atualizar("Lista", null, [ComAlternativas("a", "PA", "SP"), new("b", "B")]).IsSuccess.Should().BeTrue();
        ConferirOrdem(lista, "a", "b", "PA", "SP");
    }

    private static void ConferirOrdem(ListaDeConferencia lista, string primeira, string segunda, string valor1, string valor2)
    {
        lista.Itens.Select(static item => item.Chave.Valor).Should().Equal(primeira, segunda);
        ItemDaListaDeConferencia item = lista.Itens.Single(static item => item.Chave.Valor == "a");
        item.Condicoes.Select(static condicao => (condicao.Alternativa, condicao.Posicao))
            .Should().Equal((1, 1), (1, 2), (2, 1));
        item.Condicoes.First().Valores.Select(static valor => valor.Texto).Should().Equal(valor1, valor2);
        item.Condicoes.First().Valores.Select(static valor => valor.Posicao).Should().Equal(1, 2);
    }

    private static ItemDaListaDeclarado ComAlternativas(string chave, string valor1, string valor2) => new(chave, "A", [
        [new("UF", "ALGUM_DE", JsonSerializer.SerializeToElement(new[] { valor1, valor2 })),
         new("IDADE", "IGUAL", JsonSerializer.SerializeToElement(18))],
        [new("OUTRO", "IGUAL", JsonSerializer.SerializeToElement(true))]]);

    private static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> Condicoes() =>
        [[new("DADO", "IGUAL", JsonSerializer.SerializeToElement("VALOR"))]];
}
