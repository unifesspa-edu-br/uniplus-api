namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

/// <summary>Cada código declarado vira a cópia do cadastro; o desconhecido e o repetido são recusados com a banca e o valor citados.</summary>
public sealed class ModalidadesDaBancaTests
{
    private static readonly Dictionary<string, ModalidadeDaConvocacaoCopiada> Cadastro = new[] { "AC", "AC_PCD" }
        .ToDictionary(static codigo => codigo, static codigo => ModalidadeDaConvocacaoCopiada.Criar(codigo, Guid.CreateVersion7()));

    private static Result<IReadOnlyList<ModalidadeDaConvocacaoCopiada>> Resolver(params string[] codigos) =>
        ModalidadesDaBanca.Resolver(codigos, codigo => Cadastro.GetValueOrDefault(codigo), "fases[0].bancasRequeridas[1]", "Banca 1");

    [Fact(DisplayName = "Códigos conhecidos viram as cópias do cadastro, na ordem declarada")]
    public void Validos_ViramCopias() =>
        Resolver("AC_PCD", "AC").Value!.Select(static copia => copia.Codigo).Should().Equal("AC_PCD", "AC");

    [Theory]
    [InlineData(true, "fases[0].bancasRequeridas[1]")]
    [InlineData(false, "fases[0].bancasRequeridas[1]")]
    [InlineData(true, "etapas[2].bancas[1]")]
    [InlineData(false, "etapas[2].bancas[1]")]
    public void Resolver_ListaAusenteOuVazia_RecusaNoCampo(bool ausente, string campo)
    {
        Result<IReadOnlyList<ModalidadeDaConvocacaoCopiada>> resultado = ModalidadesDaBanca.Resolver(
            ausente ? null : [], codigo => Cadastro.GetValueOrDefault(codigo), campo, "Banca");

        FieldError erro = resultado.Errors.Should().ContainSingle().Subject;
        erro.Error.Code.Should().Be(BancaErrorCodes.ModalidadeDaConvocacaoObrigatoria);
        erro.Field.Should().Be($"{campo}.modalidadesDaConvocacao");
    }

    [Fact(DisplayName = "O código desconhecido é recusado na posição dele, citando a banca e o valor")]
    public void Desconhecido_Recusa()
    {
        FieldError erro = Resolver("AC", "XX").Errors.Should().ContainSingle().Subject;

        erro.Field.Should().Be("fases[0].bancasRequeridas[1].modalidadesDaConvocacao[1]");
        erro.Error.Code.Should().Be(BancaErrorCodes.ModalidadeDaConvocacaoDesconhecida);
        erro.Error.Message.Should().Contain("'Banca 1'").And.Contain("'XX'").And.EndWith("Selecione uma modalidade ativa no cadastro.");
    }

    [Fact(DisplayName = "O código repetido na lista é recusado na posição da repetição")]
    public void Repetido_Recusa()
    {
        FieldError erro = Resolver("AC", "AC_PCD", "AC").Errors.Should().ContainSingle().Subject;

        erro.Field.Should().EndWith("modalidadesDaConvocacao[2]");
        erro.Error.Code.Should().Be(BancaErrorCodes.ModalidadeDaConvocacaoRepetida);
        erro.Error.Message.Should().EndWith("Declare cada modalidade uma única vez nesta lista.");
    }

    [Fact(DisplayName = "Desconhecido e repetido acumulam, o desconhecido primeiro, e o valor longo é cortado")]
    public void Acumula_ECortaValorLongo()
    {
        string longo = new('Z', 200);

        IReadOnlyList<FieldError> erros = Resolver(longo, "AC", "AC").Errors;

        erros.Select(static erro => erro.Error.Code).Should().Equal(BancaErrorCodes.ModalidadeDaConvocacaoDesconhecida, BancaErrorCodes.ModalidadeDaConvocacaoRepetida);
        erros[0].Error.Message.Should().NotContain(longo).And.Contain("…");
    }

    [Fact(DisplayName = "A cópia recusa código vazio, longo demais e origem vazia")]
    public void Copia_RecusaInvalidos()
    {
        FluentActions.Invoking(() => ModalidadeDaConvocacaoCopiada.Criar(" ", Guid.CreateVersion7())).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => ModalidadeDaConvocacaoCopiada.Criar(new string('A', 61), Guid.CreateVersion7())).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => ModalidadeDaConvocacaoCopiada.Criar("AC", Guid.Empty)).Should().Throw<ArgumentException>();
    }
}
