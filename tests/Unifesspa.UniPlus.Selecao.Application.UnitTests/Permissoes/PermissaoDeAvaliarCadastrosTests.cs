namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Permissoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

public sealed class PermissaoDeAvaliarCadastrosTests
{
    [Fact(DisplayName = "Avaliar os cadastros exige a banca da etapa e a designação a ela, e protege como dado sensível")]
    public void Catalogo_AvaliarCadastros_ExigeBancaDaEtapaEDesignacao()
    {
        DefinicaoDePermissao definicao = CatalogoDePermissoes<PermissaoSelecao>.Obter(PermissaoSelecao.AvaliacoesAvaliar);

        definicao.Codigo.Should().Be("selecao:avaliacoes:avaliar");
        definicao.Requisito.Sensibilidade.Should().Be(ClassificacaoDeProtecao.Sensivel);
        definicao.Requisito.EscopoContextoObrigatorio.Should().Equal(CamposDeContexto.UnidadeProprietariaId, "processoId",
            CamposDeContexto.FaseId, CamposDeContexto.EtapaId, CamposDeContexto.BancaId);
        definicao.Requisito.VerificacoesDeContexto.Should().Equal(DesignacaoNaBancaCheck.NomeCanonico);
        definicao.Requisito.BaseLegalPadrao.Should().NotBeNullOrWhiteSpace();
        definicao.Natureza.Should().Be(NaturezaDoItem.Nenhuma);
    }
}
