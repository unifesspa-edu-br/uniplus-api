namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using Xunit;

public sealed class OrigemDeDecisaoDeRecursoDaNotaTests
{
    [Fact]
    public void RegistrarPorDecisaoDeRecurso_DadosValidos_RegistraOrigemCorrespondente()
    {
        Guid decisao = Guid.NewGuid(), inscricao = Guid.NewGuid(), etapa = Guid.NewGuid();
        LancamentoDeNota lancamento = LancamentoDeNota.RegistrarPorDecisaoDeRecurso(
            decisao, "ENEM_2024", inscricao, etapa, AreaDoEnem.Redacao, 600m, SituacaoDaProvaNoEnem.Presente);
        lancamento.TipoDeOrigem.Should().Be(TipoDeOrigemDoLancamento.DecisaoDeRecurso);
        lancamento.OrigemDeImportacao.Should().BeNull();
        OrigemDeDecisaoDeRecursoDaNota origem = lancamento.OrigemDeDecisao ?? throw new InvalidOperationException("A origem da decisão deve existir.");
        origem.LancamentoId.Should().Be(lancamento.Id);
        origem.TipoDeOrigem.Should().Be(lancamento.TipoDeOrigem);
        origem.DecisaoId.Should().Be(decisao);
        origem.EdicaoCodigo.Should().Be("ENEM_2024");
        origem.InscricaoId.Should().Be(inscricao);
        origem.EtapaProcessoId.Should().Be(etapa);
        origem.ItemCodigo.Should().Be(lancamento.ItemCodigo);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1001)]
    [InlineData(1.00001)]
    public void RegistrarPorDecisaoDeRecurso_NotaInvalida_Recusa(decimal nota)
    {
        Action registrar = () => LancamentoDeNota.RegistrarPorDecisaoDeRecurso(
            Guid.NewGuid(), "ENEM_2024", Guid.NewGuid(), Guid.NewGuid(), AreaDoEnem.Redacao, nota, SituacaoDaProvaNoEnem.Presente);
        registrar.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void RegistrarPorDecisaoDeRecurso_SituacaoDesconhecida_Recusa()
    {
        Action registrar = () => LancamentoDeNota.RegistrarPorDecisaoDeRecurso(
            Guid.NewGuid(), "ENEM_2024", Guid.NewGuid(), Guid.NewGuid(), AreaDoEnem.Redacao, 0m, (SituacaoDaProvaNoEnem)999);
        registrar.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void RegistrarPorDecisaoDeRecurso_AreaDesconhecida_Recusa()
    {
        Action registrar = () => LancamentoDeNota.RegistrarPorDecisaoDeRecurso(
            Guid.NewGuid(), "ENEM_2024", Guid.NewGuid(), Guid.NewGuid(), "DESCONHECIDA", 0m, SituacaoDaProvaNoEnem.Presente);
        registrar.Should().Throw<ArgumentException>();
    }
}
