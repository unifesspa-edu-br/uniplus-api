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
        ItemDaListaDeConferencia[] itens = [.. lista.Itens.OrderBy(i => i.Posicao)];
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

    private static IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>> Condicoes() =>
        [[new("DADO", "IGUAL", JsonSerializer.SerializeToElement("VALOR"))]];
}
