namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Permissoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

public sealed class PermissoesDasBancasTests
{
    [Theory]
    [InlineData(PermissaoSelecao.BancasDesignar, "selecao:bancas:designar", ClassificacaoDeProtecao.Pessoal)]
    [InlineData(PermissaoSelecao.BancasConsultar, "selecao:bancas:consultar", ClassificacaoDeProtecao.Pessoal)]
    [InlineData(PermissaoSelecao.TermosDaBancaConsultar, "selecao:termos-da-banca:consultar", ClassificacaoDeProtecao.Pessoal)]
    [InlineData(PermissaoSelecao.SessoesDaBancaAgendar, "selecao:sessoes-da-banca:agendar", ClassificacaoDeProtecao.Pessoal)]
    [InlineData(PermissaoSelecao.SessoesDaBancaConsultar, "selecao:sessoes-da-banca:consultar", ClassificacaoDeProtecao.Pessoal)]
    [InlineData(PermissaoSelecao.SessoesDaBancaRegistrarPresenca, "selecao:sessoes-da-banca:registrar-presenca", ClassificacaoDeProtecao.Pessoal)]
    public void Catalogo_PermissaoDaBanca_ExigeUnidadeEProtecao(PermissaoSelecao permissao, string codigo, ClassificacaoDeProtecao classificacao)
    {
        DefinicaoDePermissao definicao = CatalogoDePermissoes<PermissaoSelecao>.Obter(permissao);

        definicao.Codigo.Should().Be(codigo);
        definicao.Requisito.Sensibilidade.Should().Be(classificacao);
        definicao.Requisito.EscopoContextoObrigatorio.Should().Equal(CamposDeContexto.UnidadeProprietariaId);
        definicao.Nome.Should().NotBeNullOrWhiteSpace();
        definicao.Descricao.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void Catalogo_TermoDaBanca_EAcaoSemNaturezaParaNaoDisputarOParDoArquivoSensivel()
    {
        CatalogoDePermissoes<PermissaoSelecao>.Obter(PermissaoSelecao.TermosDaBancaConsultar)
            .Natureza.Should().Be(NaturezaDoItem.Nenhuma);
    }
}
