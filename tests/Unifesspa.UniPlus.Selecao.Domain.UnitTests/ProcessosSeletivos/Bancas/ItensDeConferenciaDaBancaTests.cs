namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

/// <summary>Cada item declarado vira a linha da banca, na ordem; a forma é conferida, e a chave mantém a mesma linha.</summary>
public sealed class ItensDeConferenciaDaBancaTests
{
    private static Result<IReadOnlyList<ItemDeConferencia>> Resolver(params ItemDeConferenciaDeclarado[] itens) =>
        ItensDeConferenciaDaBanca.Resolver(itens, "etapas[0].bancas[1]");

    private static ItemDeConferenciaDeclarado Item(string? chave, string? texto = "Verificar.") => new(chave, texto);

    [Fact(DisplayName = "Itens válidos viram linhas na ordem declarada, com posição a partir de 1")]
    public void Validos_NaOrdemDeclarada() =>
        Resolver(Item("segundo"), Item("primeiro")).Value!.Select(static item => (item.Chave.Valor, item.Posicao)).Should().Equal(("segundo", 1), ("primeiro", 2));

    [Fact(DisplayName = "Sem itens, a lista é vazia e válida")]
    public void SemItens_Vazia() => Resolver().Value.Should().BeEmpty();

    [Fact(DisplayName = "O texto de 500 caracteres é aceito e o de 501 é recusado como acima do limite")]
    public void Texto_NoLimiteEAcima()
    {
        Resolver(Item("a", new string('x', 500))).IsSuccess.Should().BeTrue();

        FieldError erro = Resolver(Item("a", new string('x', 501))).Errors.Should().ContainSingle().Subject;

        erro.Field.Should().Be("etapas[0].bancas[1].itensDeConferencia[0].texto");
        erro.Error.Code.Should().Be(DocumentoDaConfiguracaoErrorCodes.AcimaDoLimite);
    }

    [Theory(DisplayName = "Texto ausente ou em branco é recusado como valor inválido")]
    [InlineData(null)]
    [InlineData("  ")]
    public void TextoVazio_Recusa(string? texto) =>
        Resolver(Item("a", texto)).Errors.Should().ContainSingle().Which.Error.Code.Should().Be(DocumentoDaConfiguracaoErrorCodes.ValorInvalido);

    [Fact(DisplayName = "Chave inválida e chave repetida são recusadas na posição do item, a repetida a partir da segunda ocorrência")]
    public void Chave_InvalidaERepetida()
    {
        IReadOnlyList<FieldError> erros = Resolver(Item("A-b"), Item(null), Item("a"), Item("a")).Errors;

        erros.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("etapas[0].bancas[1].itensDeConferencia[0].chave", DocumentoDaConfiguracaoErrorCodes.ValorInvalido),
            ("etapas[0].bancas[1].itensDeConferencia[1].chave", DocumentoDaConfiguracaoErrorCodes.ValorInvalido),
            ("etapas[0].bancas[1].itensDeConferencia[3].chave", DocumentoDaConfiguracaoErrorCodes.ChaveRepetida));
    }

    [Fact(DisplayName = "A mesma chave em bancas diferentes não conflita, porque a conferência é por lista")]
    public void MesmaChaveEmOutraLista_Valida()
    {
        Resolver(Item("a")).IsSuccess.Should().BeTrue();
        Resolver(Item("a")).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "O item recusa construção com texto longo, posição zero ou texto vazio")]
    public void Criar_RecusaInvalidos()
    {
        FluentActions.Invoking(() => ItemDeConferencia.Criar(ChaveLocal.Criar("a").Value, new string('x', 501), 1)).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => ItemDeConferencia.Criar(ChaveLocal.Criar("a").Value, "ok", 0)).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => ItemDeConferencia.Criar(ChaveLocal.Criar("a").Value, " ", 1)).Should().Throw<ArgumentException>();
    }
}
