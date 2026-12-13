namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A leitura devolve os itens na ordem declarada e as modalidades só quando foram declaradas: ausente, vazia e preenchida são três respostas.</summary>
public sealed class ProjecaoDosItensEDasModalidadesDaBancaTests
{
    private static ModalidadeDaConvocacaoCopiada Copia(string codigo) => ModalidadeDaConvocacaoCopiada.Criar(codigo, Guid.CreateVersion7());

    private static ItemDeConferencia Item(string chave, int posicao, params string[]? modalidades) =>
        ItemDeConferencia.Criar(ChaveLocal.Criar(chave).Value, $"Texto {chave}.", posicao, modalidades is null ? null : [.. modalidades.Select(Copia)]);

    [Fact(DisplayName = "As modalidades da banca saem ausentes, vazias ou em ordem de código, conforme a declaração")]
    public void ModalidadesDaBanca_AusenteVaziaEOrdenada()
    {
        ProjecaoDasModalidadesDaBanca.Codigos(false, [Copia("AC")]).Should().BeNull();
        ProjecaoDasModalidadesDaBanca.Codigos(true, []).Should().NotBeNull().And.BeEmpty();
        ProjecaoDasModalidadesDaBanca.Codigos(true, [Copia("AC_PCD"), Copia("AC")]).Should().Equal("AC", "AC_PCD");
    }

    [Fact(DisplayName = "Os itens saem na ordem da posição, com as modalidades só nos que declararam o filtro")]
    public void Itens_NaOrdemDaPosicao()
    {
        IReadOnlyList<ItemDeConferenciaDto> itens = ProjecaoDosItensDeConferencia.De([Item("c", 3, "AC"), Item("a", 1), Item("b", 2, null!)])!;

        itens.Select(static item => item.Chave).Should().Equal("a", "b", "c");
        itens.Select(static item => item.Texto).Should().Equal("Texto a.", "Texto b.", "Texto c.");
        itens[0].ModalidadesDaConvocacao.Should().NotBeNull().And.BeEmpty();
        itens[1].ModalidadesDaConvocacao.Should().BeNull();
        itens[2].ModalidadesDaConvocacao.Should().Equal("AC");
    }

    [Fact(DisplayName = "A banca sem itens não traz a lista")]
    public void SemItens_SemLista() => ProjecaoDosItensDeConferencia.De([]).Should().BeNull();
}
