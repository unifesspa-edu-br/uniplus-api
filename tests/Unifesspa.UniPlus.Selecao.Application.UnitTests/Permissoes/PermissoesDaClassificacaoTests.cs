namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Permissoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

/// <summary>Calcular e consultar a classificação valem na unidade da fase, sem designação em banca, e entram no registro de acessos.</summary>
public sealed class PermissoesDaClassificacaoTests
{
    [Theory(DisplayName = "Calcular e consultar a classificação tratam dado pessoal e exigem a unidade e o processo, sem banca")]
    [InlineData(PermissaoSelecao.ClassificacaoConsultar, "selecao:classificacao:consultar")]
    [InlineData(PermissaoSelecao.ClassificacaoCalcular, "selecao:classificacao:calcular")]
    public void Catalogo_Classificacao_PessoalNaUnidadeSemBanca(PermissaoSelecao permissao, string codigo)
    {
        DefinicaoDePermissao definicao = CatalogoDePermissoes<PermissaoSelecao>.Obter(permissao);

        definicao.Codigo.Should().Be(codigo);
        definicao.Requisito.Sensibilidade.Should().Be(ClassificacaoDeProtecao.Pessoal);
        definicao.Requisito.EscopoContextoObrigatorio.Should().Equal(CamposDeContexto.UnidadeProprietariaId, "processoId");
        definicao.Requisito.VerificacoesDeContexto.Should().BeEmpty();
        definicao.Requisito.BaseLegalPadrao.Should().NotBeNullOrWhiteSpace();
        definicao.Descricao.Should().Contain("unidade responsável pela fase");
    }
}
