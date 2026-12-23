namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Permissoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

public sealed class PermissaoDeConduzirAAvaliacaoTests
{
    [Fact(DisplayName = "Conduzir a avaliação dos cadastros exige a banca da etapa e a condução dela, e protege como dado sensível")]
    public void Catalogo_ConduzirAAvaliacao_ExigeBancaDaEtapaEConducao()
    {
        DefinicaoDePermissao definicao = CatalogoDePermissoes<PermissaoSelecao>.Obter(PermissaoSelecao.AvaliacoesConduzir);

        definicao.Codigo.Should().Be("selecao:avaliacoes:conduzir");
        definicao.Requisito.Sensibilidade.Should().Be(ClassificacaoDeProtecao.Sensivel);
        definicao.Requisito.EscopoContextoObrigatorio.Should().Equal(CamposDeContexto.UnidadeProprietariaId, "processoId",
            CamposDeContexto.FaseId, CamposDeContexto.EtapaId, CamposDeContexto.BancaId);
        definicao.Requisito.VerificacoesDeContexto.Should().Equal(ConducaoDoTrabalhoDaBancaCheck.NomeDaVerificacao);
        definicao.Requisito.BaseLegalPadrao.Should().NotBeNullOrWhiteSpace();
        definicao.Natureza.Should().Be(NaturezaDoItem.Nenhuma);
    }
}
