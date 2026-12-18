namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Permissoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

public sealed class PermissoesDaHomologacaoTests
{
    [Fact(DisplayName = "Emitir o parecer sobre a inscrição na homologação exige a banca da fase, a designação a ela e protege como dado pessoal")]
    public void Catalogo_EmitirParecer_ExigeBancaDaFaseEDesignacao()
    {
        DefinicaoDePermissao definicao = CatalogoDePermissoes<PermissaoSelecao>.Obter(PermissaoSelecao.InscricoesEmitirParecerDeHomologacaoInscricao);

        definicao.Codigo.Should().Be("selecao:inscricoes:emitir-parecer-de-homologacao-inscricao");
        definicao.Requisito.Sensibilidade.Should().Be(ClassificacaoDeProtecao.Pessoal);
        definicao.Requisito.EscopoContextoObrigatorio.Should().Equal(
            CamposDeContexto.UnidadeProprietariaId, "processoId", CamposDeContexto.FaseId, CamposDeContexto.BancaId);
        definicao.Requisito.EscopoContextoObrigatorio.Should().NotContain(CamposDeContexto.EtapaId);
        definicao.Requisito.VerificacoesDeContexto.Should().Equal(DesignacaoNaBancaCheck.NomeCanonico);
        definicao.Requisito.BaseLegalPadrao.Should().NotBeNullOrWhiteSpace();
        definicao.Natureza.Should().Be(NaturezaDoItem.Nenhuma);
        definicao.Descricao.Should().Contain("unidade responsável pela fase");
    }
}
