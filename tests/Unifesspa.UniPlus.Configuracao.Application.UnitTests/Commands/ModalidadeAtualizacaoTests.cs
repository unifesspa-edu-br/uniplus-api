namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class ModalidadeAtualizacaoTests
{
    [Fact]
    public void Atualizar_CamposComEspacos_Normaliza()
    {
        Modalidade modalidade = ModalidadesEntregues.PorCodigo("AC_PCD");
        Result resultado = modalidade.Atualizar(new("  Nome novo  ", "   ", "  "));
        resultado.IsSuccess.Should().BeTrue();
        modalidade.Nome.Should().Be("Nome novo");
        modalidade.Descricao.Should().BeNull();
        modalidade.BaseLegal.Should().BeNull();
    }

    [Fact]
    public void Atualizar_CamposEditaveis_PreservaEstrutura()
    {
        Modalidade modalidade = ModalidadesEntregues.PorCodigo("AC_PCD");
        Modalidade original = ModalidadesEntregues.PorCodigo("AC_PCD");
        modalidade.Atualizar(new("Nome novo", "Descrição", "Base")).IsSuccess.Should().BeTrue();
        modalidade.NaturezaLegal.Should().Be(original.NaturezaLegal);
        modalidade.ComposicaoVagas.Should().Be(original.ComposicaoVagas);
        modalidade.ComposicaoOrigem.Should().Be(original.ComposicaoOrigem);
        modalidade.RegraRemanejamento.Should().Be(original.RegraRemanejamento);
        modalidade.RemanejamentoParametros.Should().Be(original.RemanejamentoParametros);
        modalidade.RegraDeAplicabilidade.MesmoConteudo(original.RegraDeAplicabilidade).Should().BeTrue();
        modalidade.AcaoQuandoIndeferido.Should().Be(original.AcaoQuandoIndeferido);
    }

    [Fact]
    public void Atualizar_SemNome_RecusaSemAlterar()
    {
        Modalidade modalidade = ModalidadesEntregues.PorCodigo("AC_PCD");
        string nome = modalidade.Nome;
        string? descricao = modalidade.Descricao;
        string? baseLegal = modalidade.BaseLegal;
        Result resultado = modalidade.Atualizar(new(" ", "Outra descrição", "Outra base"));
        resultado.Error!.Code.Should().Be(ModalidadeErrorCodes.NomeObrigatorio);
        modalidade.Nome.Should().Be(nome);
        modalidade.Descricao.Should().Be(descricao);
        modalidade.BaseLegal.Should().Be(baseLegal);
    }

    [Fact]
    public void Atualizar_CotaDaLei_NomeEditavelEIdentidadePreservada()
    {
        Modalidade modalidade = ModalidadesEntregues.PorCodigo("LB_PPI");
        Guid id = modalidade.Id;
        Result resultado = modalidade.Atualizar(new("Nome novo", "Descrição", "Base"));
        resultado.IsSuccess.Should().BeTrue();
        modalidade.Nome.Should().Be("Nome novo");
        modalidade.Codigo.Valor.Should().Be("LB_PPI");
        modalidade.Id.Should().Be(id);
    }
}
