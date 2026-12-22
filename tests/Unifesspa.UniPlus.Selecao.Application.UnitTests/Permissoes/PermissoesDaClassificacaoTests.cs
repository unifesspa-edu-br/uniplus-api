namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Permissoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

/// <summary>Consultar a classificação vale na unidade da fase, sem designação em banca, e entra no registro de acessos.</summary>
public sealed class PermissoesDaClassificacaoTests
{
    [Fact(DisplayName = "Consultar a classificação é dado pessoal e exige a unidade e o processo, sem banca")]
    public void Catalogo_Consultar_PessoalNaUnidadeSemBanca()
    {
        DefinicaoDePermissao definicao = CatalogoDePermissoes<PermissaoSelecao>.Obter(PermissaoSelecao.ClassificacaoConsultar);

        definicao.Codigo.Should().Be("selecao:classificacao:consultar");
        definicao.Requisito.Sensibilidade.Should().Be(ClassificacaoDeProtecao.Pessoal);
        definicao.Requisito.EscopoContextoObrigatorio.Should().Equal(CamposDeContexto.UnidadeProprietariaId, "processoId");
        definicao.Requisito.VerificacoesDeContexto.Should().BeEmpty();
        definicao.Requisito.BaseLegalPadrao.Should().NotBeNullOrWhiteSpace();
        definicao.Descricao.Should().Contain("unidade responsável pela fase");
    }
}
